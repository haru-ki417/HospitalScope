using System.Globalization;
using HospitalScope.Core.Data;

namespace HospitalScope.Core.Analysis;

public enum Severity
{
    Good,
    Info,
    Warning,
    Critical,
}

/// <summary>分かったこと（数字から機械的に言えることだけを書く。原因の決めつけはしない）</summary>
/// <param name="Severity">重さ</param>
/// <param name="Title">見出し</param>
/// <param name="Detail">中身</param>
/// <param name="IndicatorId">関係する指標</param>
public sealed record Finding(Severity Severity, string Title, string Detail, string? IndicatorId = null);

/// <summary>指標の値と推移、比べる相手との差から、気づいたことを並べる</summary>
public static class Diagnosis
{
    private static string P(double v) => v.ToString("0.0", CultureInfo.InvariantCulture);

    public static IReadOnlyList<Finding> Run(Dataset data, Hospital h, int fiscalYear, PeerScope scope = PeerScope.SameKind)
    {
        var list = new List<Finding>();
        var y = data.YearOf(h.Id, fiscalYear);
        if (y is null) return list;
        var history = data.YearsOf(h.Id).Where(x => x.FiscalYear <= fiscalYear).ToList();
        double V(IndicatorDef d, HospitalYear x) => Indicators.Compute(d, h, x);

        // 収支
        double ord = V(Indicators.OrdinaryBalance, y);
        double med = V(Indicators.MedicalBalance, y);
        if (ord < 100)
            list.Add(new(Severity.Critical, "経常収支が赤字", $"経常収支比率は {P(ord)}% で、100% を下回っています。1 年で {Money(y.OrdinaryExpense - y.OrdinaryRevenue)} の不足です。", Indicators.OrdinaryBalance.Id));
        else
            list.Add(new(Severity.Good, "経常収支は黒字", $"経常収支比率は {P(ord)}% です。", Indicators.OrdinaryBalance.Id));
        if (ord >= 100 && med < 100)
            list.Add(new(Severity.Warning, "本業の医業収支は赤字", $"医業収支比率は {P(med)}% です。経常黒字は、医業外収益（補助金・負担金など）{Money(y.NonMedicalRevenue)} に支えられています。", Indicators.MedicalBalance.Id));

        // 連続して悪くなっている
        if (history.Count >= 3)
        {
            var last3 = history.TakeLast(3).Select(x => V(Indicators.MedicalBalance, x)).ToList();
            if (last3[0] > last3[1] && last3[1] > last3[2])
                list.Add(new(Severity.Warning, "医業収支が 3 年続けて下がっている", $"医業収支比率が {string.Join(" → ", last3.Select(P))}% と下がり続けています。", Indicators.MedicalBalance.Id));
            if (last3[0] < last3[1] && last3[1] < last3[2])
                list.Add(new(Severity.Good, "医業収支が 3 年続けて良くなっている", $"医業収支比率が {string.Join(" → ", last3.Select(P))}% と上がり続けています。", Indicators.MedicalBalance.Id));
        }

        // 病床利用率
        if (y.HasInpatient)
        {
            double occ = V(Indicators.BedOccupancy, y);
            if (occ < 70)
                list.Add(new(Severity.Warning, "病床利用率が低い", $"病床利用率は {P(occ)}% です。使われていない病床が 1 日平均 {(h.Beds * (1 - occ / 100)).ToString("0", CultureInfo.InvariantCulture)} 床あります。病床数が地域の需要に合っているか、検討の材料になります。", Indicators.BedOccupancy.Id));
            double beOcc = BreakEven.BreakEvenOccupancy(h, y);
            if (!double.IsNaN(beOcc))
                list.Add(new(Severity.Info, "損益分岐点の病床利用率", $"今の単価と費用の構成のままなら、医業収支がつり合う病床利用率は {P(beOcc)}% です（今は {P(occ)}%）。", Indicators.BedOccupancy.Id));
        }

        // 比べる相手より明らかに悪い指標（第 3 四分位の外側）
        foreach (var d in new[] { Indicators.SalaryRatio, Indicators.MaterialRatio, Indicators.AssetAging, Indicators.InpatientUnitRevenue })
        {
            var st = Peers.Stat(data, h, scope, d, fiscalYear);
            if (!st.HasPeers || st.Count < 4 || double.IsNaN(st.Value)) continue;
            bool worse = d.Direction == Direction.LowerIsBetter ? st.Value > st.Q3 : st.Value < st.Q1;
            if (worse)
                list.Add(new(Severity.Warning, $"{d.Name}が、似た病院の中で悪いほう", $"{d.Format(st.Value)}（{scope.Label()}の {st.Count} 病院の中央値 {d.Format(st.Median)}、{st.Rank} 位）。", d.Id));
        }

        // 老朽化・資金
        double aging = V(Indicators.AssetAging, y);
        if (aging >= 65)
            list.Add(new(Severity.Warning, "建物・設備の老朽化が進んでいる", $"有形固定資産減価償却率は {P(aging)}% です。更新の投資と、そのための資金の計画が必要です。", Indicators.AssetAging.Id));
        double eq = V(Indicators.EquipmentAging, y);
        if (eq >= 75)
            list.Add(new(Severity.Info, "医療機器の更新時期", $"器械備品減価償却率は {P(eq)}% です。機器の更新の投資判断には CapexScope が使えます。", Indicators.EquipmentAging.Id));
        double cur = V(Indicators.CurrentRatio, y);
        if (cur < 100)
            list.Add(new(Severity.Critical, "資金繰りに注意", $"流動比率は {P(cur)}% で、1 年以内に払う負債が、1 年以内にお金になる資産より多くなっています。", Indicators.CurrentRatio.Id));
        if (y.AccumulatedDeficit > 0)
        {
            var prev = history.Count >= 2 ? history[^2] : null;
            string trend = prev is null ? "" : y.AccumulatedDeficit > prev.AccumulatedDeficit ? "前の年度より増えています。" : y.AccumulatedDeficit < prev.AccumulatedDeficit ? "前の年度より減っています。" : "";
            list.Add(new(Severity.Warning, "累積欠損金がある", $"累積欠損金は {Money(y.AccumulatedDeficit)}（医業収益の {P(V(Indicators.DeficitRatio, y))}%）です。{trend}", Indicators.DeficitRatio.Id));
        }
        return [.. list.OrderByDescending(f => f.Severity)];
    }

    /// <summary>金額を「12.3 億円」「4,560 万円」のように</summary>
    public static string Money(long yen)
    {
        double a = Math.Abs(yen);
        string s = a >= 1e8 ? (a / 1e8).ToString("0.0", CultureInfo.InvariantCulture) + " 億円"
            : a >= 1e4 ? (a / 1e4).ToString("#,0", CultureInfo.InvariantCulture) + " 万円"
            : a.ToString("#,0", CultureInfo.InvariantCulture) + " 円";
        return (yen < 0 ? "△" : "") + s;
    }
}
