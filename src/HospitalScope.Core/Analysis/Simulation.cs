using HospitalScope.Core.Data;

namespace HospitalScope.Core.Analysis;

/// <summary>
/// 損益分岐点の分析（CVP 分析）。医業費用を、収益に比例して増える変動費（材料費と、経費の一部）と、
/// 患者が増えても変わらない固定費（給与費・減価償却費など）に分ける。
/// </summary>
/// <param name="Revenue">医業収益</param>
/// <param name="VariableCost">変動費</param>
/// <param name="FixedCost">固定費</param>
public sealed record BreakEven(long Revenue, long VariableCost, long FixedCost)
{
    /// <summary>限界利益率（1 − 変動費 ÷ 医業収益）。収益が 1 円増えると、利益がいくら増えるか</summary>
    public double MarginalRate => Revenue == 0 ? double.NaN : 1 - (double)VariableCost / Revenue;

    /// <summary>損益分岐点の医業収益（固定費 ÷ 限界利益率）</summary>
    public double BreakEvenRevenue => MarginalRate <= 0 ? double.NaN : FixedCost / MarginalRate;

    /// <summary>安全余裕率（今の収益が、損益分岐点からどれだけ上にあるか。マイナスなら赤字）</summary>
    public double SafetyMargin => Revenue == 0 ? double.NaN : (Revenue - BreakEvenRevenue) / Revenue * 100;

    public long Profit => Revenue - VariableCost - FixedCost;

    /// <summary>
    /// 費用を分ける。variableOverheadShare は、経費（委託費など）のうち患者数に比例すると見る割合。
    /// </summary>
    public static BreakEven Of(HospitalYear y, double variableOverheadShare = 0.2)
    {
        if (variableOverheadShare is < 0 or > 1) throw new ArgumentOutOfRangeException(nameof(variableOverheadShare), "0〜1 にしてください。");
        long variable = y.MaterialExpense + (long)Math.Round(y.OverheadExpense * variableOverheadShare);
        return new BreakEven(y.MedicalRevenue, variable, y.MedicalExpense - variable);
    }

    /// <summary>
    /// 損益分岐点になる病床利用率。外来・その他の医業収益と入院単価は今のまま、入院患者だけが増減すると見る。
    /// </summary>
    public static double BreakEvenOccupancy(Hospital h, HospitalYear y, double variableOverheadShare = 0.2)
    {
        if (!y.HasInpatient) return double.NaN;
        var be = Of(y, variableOverheadShare);
        double unit = (double)y.InpatientRevenue / y.InpatientDays;
        double neededInpatientRevenue = be.BreakEvenRevenue - y.OutpatientRevenue - y.OtherMedicalRevenue;
        if (double.IsNaN(neededInpatientRevenue) || unit <= 0) return double.NaN;
        return Math.Max(0, neededInpatientRevenue / unit / y.BedDays(h.Beds) * 100);
    }
}

/// <summary>「もしも」の変化（どれも、今の年度からの変化）</summary>
public sealed record Scenario
{
    /// <summary>病床利用率の変化（ポイント。+5 なら 75% → 80%）</summary>
    public double OccupancyPoints { get; init; }
    /// <summary>入院単価の変化（%）</summary>
    public double InpatientUnitPercent { get; init; }
    /// <summary>外来患者数の変化（%）</summary>
    public double OutpatientVisitsPercent { get; init; }
    /// <summary>外来単価の変化（%）</summary>
    public double OutpatientUnitPercent { get; init; }
    /// <summary>給与費の変化（%。賃上げ・人員の増減）</summary>
    public double SalaryPercent { get; init; }
    /// <summary>材料費の単価の変化（%。薬価・物価。患者数による増減とは別）</summary>
    public double MaterialPricePercent { get; init; }
    /// <summary>経費の変化（%。光熱水費・委託費の値上がりなど）</summary>
    public double OverheadPercent { get; init; }

    public static readonly Scenario None = new();
}

/// <summary>もしもの結果</summary>
public sealed record ScenarioResult(HospitalYear Before, HospitalYear After)
{
    public long MedicalProfitChange => After.MedicalProfit - Before.MedicalProfit;
}

/// <summary>
/// 「もしも」の分析。入院・外来の患者数と単価、費用の変化から、医業収支を計算し直す。
/// 材料費と経費の一部は、患者の増減（収益の量）に比例して増減させる。
/// </summary>
public static class WhatIf
{
    public static ScenarioResult Apply(Hospital h, HospitalYear y, Scenario s, double variableOverheadShare = 0.2)
    {
        double bedDays = y.BedDays(h.Beds);
        double occ = y.HasInpatient && bedDays > 0 ? (double)y.InpatientDays / bedDays : 0;
        double newOcc = Math.Clamp(occ + s.OccupancyPoints / 100, 0, 1.05);
        long inDays = y.HasInpatient ? (long)Math.Round(bedDays * newOcc) : 0;
        double inUnit = y.HasInpatient ? (double)y.InpatientRevenue / y.InpatientDays : 0;
        double outUnit = y.OutpatientVisits > 0 ? (double)y.OutpatientRevenue / y.OutpatientVisits : 0;
        long outVisits = (long)Math.Round(y.OutpatientVisits * (1 + s.OutpatientVisitsPercent / 100));
        long inRev = (long)Math.Round(inDays * inUnit * (1 + s.InpatientUnitPercent / 100));
        long outRev = (long)Math.Round(outVisits * outUnit * (1 + s.OutpatientUnitPercent / 100));

        // 量の変化（単価の変化は材料費を増やさない。高い薬を使って単価が上がる場合は「材料費の単価」で別に入れる）
        double volumeBefore = y.InpatientRevenue + y.OutpatientRevenue;
        double volumeAfter = inDays * inUnit + outVisits * outUnit;
        double volumeRatio = volumeBefore == 0 ? 1 : volumeAfter / volumeBefore;

        long material = (long)Math.Round(y.MaterialExpense * volumeRatio * (1 + s.MaterialPricePercent / 100));
        double variableOverhead = y.OverheadExpense * variableOverheadShare;
        long overhead = (long)Math.Round(((y.OverheadExpense - variableOverhead) + variableOverhead * volumeRatio) * (1 + s.OverheadPercent / 100));
        long salary = (long)Math.Round(y.SalaryExpense * (1 + s.SalaryPercent / 100));

        var after = y with
        {
            InpatientDays = inDays,
            InpatientRevenue = inRev,
            OutpatientVisits = outVisits,
            OutpatientRevenue = outRev,
            MaterialExpense = material,
            OverheadExpense = overhead,
            SalaryExpense = salary,
            // 入退院の数は、在院日数を変えずに入院患者数に合わせる
            Admissions = y.InpatientDays == 0 ? 0 : (long)Math.Round(y.Admissions * (double)inDays / y.InpatientDays),
            Discharges = y.InpatientDays == 0 ? 0 : (long)Math.Round(y.Discharges * (double)inDays / y.InpatientDays),
        };
        return new ScenarioResult(y, after);
    }

    /// <summary>感度: それぞれの変化を ±step だけ動かしたときの、医業損益の変化（トルネード図に使う）</summary>
    public static IReadOnlyList<(string Lever, long Down, long Up)> Sensitivity(Hospital h, HospitalYear y, double step = 5, double variableOverheadShare = 0.2)
    {
        long baseProfit = y.MedicalProfit;
        (string, Func<double, Scenario>)[] levers =
        [
            ($"病床利用率 ±{step:0} ポイント", v => new Scenario { OccupancyPoints = v }),
            ($"入院単価 ±{step:0}%", v => new Scenario { InpatientUnitPercent = v }),
            ($"外来患者数 ±{step:0}%", v => new Scenario { OutpatientVisitsPercent = v }),
            ($"外来単価 ±{step:0}%", v => new Scenario { OutpatientUnitPercent = v }),
            ($"給与費 ±{step:0}%", v => new Scenario { SalaryPercent = v }),
            ($"材料費の単価 ±{step:0}%", v => new Scenario { MaterialPricePercent = v }),
            ($"経費 ±{step:0}%", v => new Scenario { OverheadPercent = v }),
        ];
        return [.. levers
            .Where(l => y.HasInpatient || !l.Item1.Contains("入院", StringComparison.Ordinal) && !l.Item1.Contains("病床", StringComparison.Ordinal))
            .Select(l => (l.Item1,
                Apply(h, y, l.Item2(-step), variableOverheadShare).After.MedicalProfit - baseProfit,
                Apply(h, y, l.Item2(step), variableOverheadShare).After.MedicalProfit - baseProfit))
            .OrderByDescending(r => Math.Abs(r.Item3 - r.Item2))];
    }
}
