using HospitalScope.Core.Data;

namespace HospitalScope.Core.Analysis;

/// <summary>値が大きいほど良いか</summary>
public enum Direction
{
    HigherIsBetter,
    LowerIsBetter,
    /// <summary>大きくても小さくても良し悪しは言えない（規模や役割による）</summary>
    Neutral,
}

/// <summary>指標の分類</summary>
public enum IndicatorGroup
{
    /// <summary>経営の健全性・効率性（収支）</summary>
    Profitability,
    /// <summary>診療の効率・患者</summary>
    Operations,
    /// <summary>費用の構成</summary>
    CostStructure,
    /// <summary>資産・財務の健全性（老朽化・借入）</summary>
    Assets,
}

public static class IndicatorGroupText
{
    public static string Label(this IndicatorGroup g) => g switch
    {
        IndicatorGroup.Profitability => "収支",
        IndicatorGroup.Operations => "診療",
        IndicatorGroup.CostStructure => "費用の構成",
        IndicatorGroup.Assets => "資産・財務",
        _ => g.ToString(),
    };
}

/// <summary>指標の定義</summary>
/// <param name="Id">識別子</param>
/// <param name="Name">名前</param>
/// <param name="Unit">単位（%・円・日・人）</param>
/// <param name="Formula">計算式</param>
/// <param name="Meaning">意味と見方</param>
/// <param name="Direction">大きいほど良いか</param>
/// <param name="Group">分類</param>
/// <param name="Threshold">目安の線（経常収支比率の 100% など。なければ null）</param>
/// <param name="ThresholdLabel">目安の線の説明</param>
/// <param name="NeedsInpatient">入院のある病院だけの指標か</param>
public sealed record IndicatorDef(
    string Id, string Name, string Unit, string Formula, string Meaning, Direction Direction, IndicatorGroup Group,
    double? Threshold = null, string? ThresholdLabel = null, bool NeedsInpatient = false)
{
    public string Format(double v) => double.IsNaN(v) ? "—" : Unit switch
    {
        "%" => v.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + "%",
        "円" => v.ToString("#,0", System.Globalization.CultureInfo.InvariantCulture) + " 円",
        "日" => v.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " 日",
        "人" => v.ToString("#,0.0", System.Globalization.CultureInfo.InvariantCulture) + " 人",
        "千円" => (v / 1000).ToString("#,0", System.Globalization.CultureInfo.InvariantCulture) + " 千円",
        _ => v.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + Unit,
    };

    /// <summary>目安の線を満たしているか（目安がなければ null）</summary>
    public bool? MeetsThreshold(double v) => Threshold is not { } t || double.IsNaN(v) ? null
        : Direction == Direction.LowerIsBetter ? v <= t : v >= t;
}

/// <summary>
/// 病院の経営指標。考え方は総務省の「経営比較分析表」（病院事業）と、各地の公立病院の経営指標の説明に合わせている。
/// 公営企業・独立行政法人・民間で会計の細かい違いはあるが、ここでは同じ式で比べる。
/// </summary>
public static class Indicators
{
    public static readonly IndicatorDef OrdinaryBalance = new("ordinary", "経常収支比率", "%",
        "（医業収益 ＋ 医業外収益）÷（医業費用 ＋ 医業外費用）× 100",
        "ふだんの病院の活動全体で、費用を収益でまかなえているか。100% 以上なら単年度の黒字、100% 未満なら赤字で、経営の改善が必要。",
        Direction.HigherIsBetter, IndicatorGroup.Profitability, 100, "100%（黒字の線）");

    public static readonly IndicatorDef MedicalBalance = new("medical", "医業収支比率", "%",
        "医業収益 ÷ 医業費用 × 100",
        "本業の診療だけで、医業費用をどれだけまかなえているか。補助金や負担金を除いた、本業の収支の力。",
        Direction.HigherIsBetter, IndicatorGroup.Profitability, 100, "100%");

    public static readonly IndicatorDef AdjustedMedicalBalance = new("adjusted", "修正医業収支比率", "%",
        "（医業収益 − 他会計負担金）÷ 医業費用 × 100",
        "医業収益に入っている自治体からの負担金も除いた、純粋な診療の収支。公立病院の経営の自立度を見る。",
        Direction.HigherIsBetter, IndicatorGroup.Profitability, 100, "100%");

    public static readonly IndicatorDef DeficitRatio = new("deficit", "累積欠損金比率", "%",
        "累積欠損金 ÷ 医業収益 × 100",
        "過去の赤字の積み上げが、1 年の医業収益の何割あるか。0% が望ましく、ある場合は減らしていく必要がある。",
        Direction.LowerIsBetter, IndicatorGroup.Assets, 0, "0%");

    public static readonly IndicatorDef BedOccupancy = new("occupancy", "病床利用率", "%",
        "年延入院患者数 ÷ 年延病床数 × 100",
        "病床（施設）がどれだけ使われているか。低いと、建物や人の費用に見合う入院収益が得られていない。急性期病院ではおおむね 80% が目安とされる。",
        Direction.HigherIsBetter, IndicatorGroup.Operations, 80, "80%（目安）", NeedsInpatient: true);

    public static readonly IndicatorDef InpatientUnitRevenue = new("inUnit", "入院患者 1 人 1 日当たり収益", "円",
        "入院収益 ÷ 年延入院患者数",
        "入院の診療単価。手術や高度な医療が多いほど高くなる。病院の役割（急性期・療養）で大きく違うので、同じ種類の病院と比べる。",
        Direction.HigherIsBetter, IndicatorGroup.Operations, NeedsInpatient: true);

    public static readonly IndicatorDef OutpatientUnitRevenue = new("outUnit", "外来患者 1 人 1 日当たり収益", "円",
        "外来収益 ÷ 年延外来患者数",
        "外来の診療単価。高額な薬や検査が多いと高くなる。",
        Direction.HigherIsBetter, IndicatorGroup.Operations);

    public static readonly IndicatorDef AverageLengthOfStay = new("alos", "平均在院日数", "日",
        "年延入院患者数 ÷ {（新入院患者数 ＋ 退院患者数）÷ 2}",
        "入院してから退院するまでの平均の日数。急性期では短いほど効率がよいとされるが、病床利用率とのつり合いが大切。",
        Direction.Neutral, IndicatorGroup.Operations, NeedsInpatient: true);

    public static readonly IndicatorDef DailyInpatients = new("dailyIn", "1 日平均入院患者数", "人",
        "年延入院患者数 ÷ 年度の日数",
        "1 日にどれだけの患者が入院しているか。",
        Direction.Neutral, IndicatorGroup.Operations, NeedsInpatient: true);

    public static readonly IndicatorDef DailyOutpatients = new("dailyOut", "1 日平均外来患者数", "人",
        "年延外来患者数 ÷ 外来の診療日数",
        "1 日にどれだけの外来患者を診ているか。",
        Direction.Neutral, IndicatorGroup.Operations);

    public static readonly IndicatorDef SalaryRatio = new("salary", "職員給与費対医業収益比率", "%",
        "職員給与費 ÷ 医業収益 × 100",
        "医業収益のうち、人件費に使った割合。医療は人がする仕事なので大きな割合になるが、高すぎると収支を圧迫する。",
        Direction.LowerIsBetter, IndicatorGroup.CostStructure);

    public static readonly IndicatorDef MaterialRatio = new("material", "材料費対医業収益比率", "%",
        "材料費 ÷ 医業収益 × 100",
        "医業収益のうち、薬や診療材料に使った割合。抗がん剤などの高額な薬が多い病院では高くなる。",
        Direction.LowerIsBetter, IndicatorGroup.CostStructure);

    public static readonly IndicatorDef DepreciationRatio = new("depRatio", "減価償却費対医業収益比率", "%",
        "減価償却費 ÷ 医業収益 × 100",
        "建物や医療機器への投資が、毎年の医業収益に比べてどれだけ重いか。",
        Direction.LowerIsBetter, IndicatorGroup.CostStructure);

    public static readonly IndicatorDef AssetAging = new("aging", "有形固定資産減価償却率", "%",
        "有形固定資産の減価償却累計額 ÷ 償却資産の取得価額 × 100",
        "建物や設備がどれだけ古くなっているか。高いほど老朽化が進み、建て替えや更新の時期が近い。",
        Direction.LowerIsBetter, IndicatorGroup.Assets);

    public static readonly IndicatorDef EquipmentAging = new("eqAging", "器械備品減価償却率", "%",
        "器械備品の減価償却累計額 ÷ 器械備品の取得価額 × 100",
        "医療機器がどれだけ古くなっているか。高いと、機器の更新への投資が必要になる。",
        Direction.LowerIsBetter, IndicatorGroup.Assets);

    public static readonly IndicatorDef CurrentRatio = new("current", "流動比率", "%",
        "流動資産 ÷ 流動負債 × 100",
        "1 年以内に払う負債を、1 年以内にお金になる資産でまかなえるか。100% を下回ると、資金繰りが苦しい。",
        Direction.HigherIsBetter, IndicatorGroup.Assets, 100, "100%");

    public static readonly IndicatorDef DebtRatio = new("debt", "企業債残高対医業収益比率", "%",
        "企業債・長期借入金の残高 ÷ 医業収益 × 100",
        "借入の残高が、1 年の医業収益の何倍あるか。高いほど返済の負担が重い。",
        Direction.LowerIsBetter, IndicatorGroup.Assets);

    public static readonly IndicatorDef RevenuePerStaff = new("perStaff", "職員 1 人当たり医業収益", "千円",
        "医業収益 ÷ 職員数",
        "職員 1 人がどれだけの医業収益を生んでいるか（労働生産性）。",
        Direction.HigherIsBetter, IndicatorGroup.Operations);

    /// <summary>すべての指標（表示する順）</summary>
    public static readonly IReadOnlyList<IndicatorDef> All =
    [
        OrdinaryBalance, MedicalBalance, AdjustedMedicalBalance, DeficitRatio,
        BedOccupancy, InpatientUnitRevenue, OutpatientUnitRevenue, AverageLengthOfStay, DailyInpatients, DailyOutpatients, RevenuePerStaff,
        SalaryRatio, MaterialRatio, DepreciationRatio,
        AssetAging, EquipmentAging, CurrentRatio, DebtRatio,
    ];

    /// <summary>比較のレーダーチャートに使う、良し悪しの言える 8 つ</summary>
    public static readonly IReadOnlyList<IndicatorDef> Radar =
    [
        OrdinaryBalance, MedicalBalance, BedOccupancy, InpatientUnitRevenue, SalaryRatio, MaterialRatio, AssetAging, CurrentRatio,
    ];

    public static IndicatorDef Get(string id) => All.FirstOrDefault(d => d.Id == id) ?? throw new KeyNotFoundException(id);

    /// <summary>指標の値を計算する。計算できない（分母が 0・入院がない）ときは NaN</summary>
    public static double Compute(IndicatorDef def, Hospital h, HospitalYear y)
    {
        static double Ratio(double a, double b) => b == 0 ? double.NaN : a / b * 100;
        static double Div(double a, double b) => b == 0 ? double.NaN : a / b;
        if (def.NeedsInpatient && !y.HasInpatient) return double.NaN;
        return def.Id switch
        {
            "ordinary" => Ratio(y.OrdinaryRevenue, y.OrdinaryExpense),
            "medical" => Ratio(y.MedicalRevenue, y.MedicalExpense),
            "adjusted" => Ratio(y.MedicalRevenue - y.TransferInMedicalRevenue, y.MedicalExpense),
            "deficit" => Ratio(y.AccumulatedDeficit, y.MedicalRevenue),
            "occupancy" => Ratio(y.InpatientDays, y.BedDays(h.Beds)),
            "inUnit" => Div(y.InpatientRevenue, y.InpatientDays),
            "outUnit" => Div(y.OutpatientRevenue, y.OutpatientVisits),
            "alos" => Div(y.InpatientDays, (y.Admissions + y.Discharges) / 2.0),
            "dailyIn" => Div(y.InpatientDays, y.DaysInYear),
            "dailyOut" => Div(y.OutpatientVisits, y.OutpatientDays),
            "perStaff" => Div(y.MedicalRevenue, y.Staff),
            "salary" => Ratio(y.SalaryExpense, y.MedicalRevenue),
            "material" => Ratio(y.MaterialExpense, y.MedicalRevenue),
            "depRatio" => Ratio(y.DepreciationExpense, y.MedicalRevenue),
            "aging" => Ratio(y.AccumulatedDepreciation, y.DepreciableAssetsCost),
            "eqAging" => Ratio(y.EquipmentAccumulatedDepreciation, y.EquipmentCost),
            "current" => Ratio(y.CurrentAssets, y.CurrentLiabilities),
            "debt" => Ratio(y.LongTermDebt, y.MedicalRevenue),
            _ => double.NaN,
        };
    }
}
