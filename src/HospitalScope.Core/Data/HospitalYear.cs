namespace HospitalScope.Core.Data;

/// <summary>病院の種類（比べる相手を分けるのに使う）</summary>
public enum HospitalKind
{
    /// <summary>一般病院（急性期が中心）</summary>
    General,
    /// <summary>療養病院（長期の入院が中心）</summary>
    LongTermCare,
    /// <summary>精神科病院</summary>
    Psychiatric,
    /// <summary>無床の診療所（入院なし）</summary>
    Clinic,
}

/// <summary>経営の形</summary>
public enum Ownership
{
    /// <summary>自治体の病院（公営企業・地方独立行政法人）</summary>
    Public,
    /// <summary>医療法人・個人など</summary>
    Private,
}

public static class KindText
{
    public static string Label(this HospitalKind k) => k switch
    {
        HospitalKind.General => "一般病院",
        HospitalKind.LongTermCare => "療養病院",
        HospitalKind.Psychiatric => "精神科病院",
        HospitalKind.Clinic => "診療所",
        _ => k.ToString(),
    };

    public static string Label(this Ownership o) => o == Ownership.Public ? "公立" : "民間";

    /// <summary>病床の規模の区分（総務省の経営比較分析表の区分に近い分け方）</summary>
    public static string BedClass(int beds) => beds switch
    {
        0 => "無床",
        < 100 => "100 床未満",
        < 200 => "100〜199 床",
        < 300 => "200〜299 床",
        < 400 => "300〜399 床",
        < 500 => "400〜499 床",
        _ => "500 床以上",
    };
}

/// <summary>病院の基本の情報</summary>
/// <param name="Id">識別子（英数字）</param>
/// <param name="Name">病院名</param>
/// <param name="Kind">種類</param>
/// <param name="Ownership">経営の形</param>
/// <param name="Beds">許可病床数</param>
/// <param name="Region">地域（都市部・地方 など）</param>
/// <param name="IsSample">見本の（架空の）病院か</param>
public sealed record Hospital(string Id, string Name, HospitalKind Kind, Ownership Ownership, int Beds, string Region, bool IsSample = false)
{
    public string BedClass => KindText.BedClass(Beds);
}

/// <summary>
/// 1 つの病院の 1 年度分の決算と診療の実績（金額は円、人数は延べ人数）。
/// 総務省の「経営比較分析表」と同じ考え方の指標を出すのに必要な項目。
/// </summary>
public sealed record HospitalYear
{
    public required string HospitalId { get; init; }

    /// <summary>年度（4 月始まり。2025 なら 2025/4〜2026/3）</summary>
    public required int FiscalYear { get; init; }

    // ---- 医業収益
    public long InpatientRevenue { get; init; }
    public long OutpatientRevenue { get; init; }
    /// <summary>その他の医業収益（室料差額・健診など）</summary>
    public long OtherMedicalRevenue { get; init; }
    /// <summary>医業収益のうち、他会計（自治体の一般会計）からの負担金。修正医業収支比率で除く</summary>
    public long TransferInMedicalRevenue { get; init; }

    // ---- 医業費用
    public long SalaryExpense { get; init; }
    /// <summary>材料費（薬品費・診療材料費など）</summary>
    public long MaterialExpense { get; init; }
    /// <summary>経費（委託費・光熱水費・賃借料・修繕費など）</summary>
    public long OverheadExpense { get; init; }
    public long DepreciationExpense { get; init; }
    /// <summary>その他の医業費用（研究研修費・資産減耗費など）</summary>
    public long OtherMedicalExpense { get; init; }

    // ---- 医業外・特別
    /// <summary>医業外収益（補助金・負担金・受取利息など）</summary>
    public long NonMedicalRevenue { get; init; }
    /// <summary>医業外費用（支払利息など）</summary>
    public long NonMedicalExpense { get; init; }
    public long ExtraordinaryGain { get; init; }
    public long ExtraordinaryLoss { get; init; }

    // ---- 診療の実績
    /// <summary>年延入院患者数（毎日 24 時の在院患者数 + その日の退院患者数 の 1 年分）</summary>
    public long InpatientDays { get; init; }
    /// <summary>年延外来患者数</summary>
    public long OutpatientVisits { get; init; }
    /// <summary>外来の診療日数</summary>
    public int OutpatientDays { get; init; } = 243;
    /// <summary>新入院患者数</summary>
    public long Admissions { get; init; }
    /// <summary>退院患者数</summary>
    public long Discharges { get; init; }
    /// <summary>その年度の稼働の対象になった病床数（なければ許可病床数を使う）</summary>
    public int? OperatingBeds { get; init; }
    /// <summary>職員数（常勤換算）</summary>
    public double Staff { get; init; }
    /// <summary>医師数（常勤換算）</summary>
    public double Doctors { get; init; }

    // ---- 貸借対照表
    public long CurrentAssets { get; init; }
    public long CurrentLiabilities { get; init; }
    /// <summary>有形固定資産のうち償却するものの取得価額</summary>
    public long DepreciableAssetsCost { get; init; }
    /// <summary>有形固定資産の減価償却累計額</summary>
    public long AccumulatedDepreciation { get; init; }
    /// <summary>器械備品の取得価額</summary>
    public long EquipmentCost { get; init; }
    /// <summary>器械備品の減価償却累計額</summary>
    public long EquipmentAccumulatedDepreciation { get; init; }
    /// <summary>企業債・長期借入金の残高</summary>
    public long LongTermDebt { get; init; }
    /// <summary>累積欠損金（当年度未処理欠損金。なければ 0）</summary>
    public long AccumulatedDeficit { get; init; }

    // ---- 合計
    public long MedicalRevenue => InpatientRevenue + OutpatientRevenue + OtherMedicalRevenue;
    public long MedicalExpense => SalaryExpense + MaterialExpense + OverheadExpense + DepreciationExpense + OtherMedicalExpense;
    public long MedicalProfit => MedicalRevenue - MedicalExpense;
    public long OrdinaryRevenue => MedicalRevenue + NonMedicalRevenue;
    public long OrdinaryExpense => MedicalExpense + NonMedicalExpense;
    public long OrdinaryProfit => OrdinaryRevenue - OrdinaryExpense;
    public long NetProfit => OrdinaryProfit + ExtraordinaryGain - ExtraordinaryLoss;

    /// <summary>年延病床数（病床数 × その年度の日数）</summary>
    public long BedDays(int beds) => (long)(OperatingBeds ?? beds) * DaysInYear;

    public int DaysInYear => DateTime.IsLeapYear(FiscalYear + 1) ? 366 : 365;

    /// <summary>入院のある病院か</summary>
    public bool HasInpatient => InpatientDays > 0;
}
