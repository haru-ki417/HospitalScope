using HospitalScope.Core.Data;

namespace HospitalScope.Core.Samples;

/// <summary>
/// 見本のデータ。病院はすべて架空で、数字は公立・民間病院の一般的な水準を参考に作ったもの（実在の病院のデータではない）。
/// それぞれの病院に「経営の物語」を持たせて、分析の練習になるようにしている。毎回同じ中身になる。
/// </summary>
public static class SampleData
{
    public const int FirstYear = 2021;
    public const int LastYear = 2025;

    /// <summary>病院ごとの設定（5 年度分の推移）</summary>
    private sealed record Plan(
        Hospital Hospital,
        double[] Occupancy,          // 病床利用率
        double InUnit,               // 入院単価（初年度）
        double InUnitGrowth,         // 入院単価の年の伸び
        double OutPerBedDay,         // 1 日の外来患者数 ÷ 病床数
        double OutUnit,              // 外来単価（初年度）
        double[] SalaryRatio,        // 給与費 ÷ 医業収益
        double MaterialRatio,
        double OverheadRatio,
        double DepreciationRatio,
        double[] NonMedicalRatio,    // 医業外収益 ÷ 医業収益（補助金・負担金）
        double TransferRatio,        // 医業収益のうち他会計負担金
        double Alos,                 // 平均在院日数
        double StaffPerBed,
        double AgingStart,           // 有形固定資産減価償却率（初年度）
        double AgingStep,
        double EquipmentAging,
        double DebtRatio,
        double DeficitStartRatio,    // 累積欠損金 ÷ 医業収益（初年度）
        int Seed,
        string Story);

    private static readonly Plan[] Plans =
    [
        new(new("minato", "みなと市民病院", HospitalKind.General, Ownership.Public, 400, "都市部", true),
            [0.71, 0.74, 0.78, 0.81, 0.83], 62_000, 0.025, 2.0, 15_500,
            [0.62, 0.61, 0.59, 0.58, 0.57], 0.24, 0.17, 0.075, [0.16, 0.14, 0.07, 0.06, 0.055], 0.035, 11.8, 1.55, 0.58, 0.012, 0.74, 0.85, 0.55, 101,
            "経営強化の計画で病床利用率を上げ、医業収支が年々良くなっている公立病院。補助金が減っても黒字に近づいた。"),
        new(new("aoba", "あおば総合病院", HospitalKind.General, Ownership.Private, 320, "都市部", true),
            [0.86, 0.85, 0.87, 0.88, 0.88], 64_000, 0.02, 1.7, 14_800,
            [0.505, 0.505, 0.51, 0.51, 0.515], 0.23, 0.14, 0.06, [0.03, 0.03, 0.015, 0.012, 0.01], 0, 12.2, 1.35, 0.49, 0.01, 0.66, 0.45, 0, 202,
            "高い病床利用率と効率のよい人員で、安定して黒字の民間病院。"),
        new(new("yamanami", "やまなみ町立病院", HospitalKind.General, Ownership.Public, 120, "地方", true),
            [0.62, 0.60, 0.58, 0.56, 0.55], 41_000, 0.015, 2.4, 11_500,
            [0.70, 0.72, 0.74, 0.76, 0.77], 0.16, 0.19, 0.07, [0.22, 0.20, 0.15, 0.14, 0.14], 0.08, 16.5, 1.45, 0.69, 0.013, 0.86, 1.1, 1.2, 303,
            "人口が減る地域の小さな町立病院。病床利用率が下がり続け、給与費の割合が高い。累積欠損金が大きい。"),
        new(new("sakuradai", "さくら台中央病院", HospitalKind.General, Ownership.Private, 240, "郊外", true),
            [0.82, 0.81, 0.80, 0.80, 0.79], 52_000, 0.018, 1.6, 13_200,
            [0.53, 0.55, 0.57, 0.59, 0.61], 0.20, 0.16, 0.055, [0.04, 0.035, 0.015, 0.01, 0.01], 0, 13.5, 1.4, 0.55, 0.012, 0.71, 0.6, 0, 404,
            "賃上げと人手不足の採用費で給与費の割合が年々上がり、黒字が細ってきた民間病院。"),
        new(new("hikari", "ひかり医療センター", HospitalKind.General, Ownership.Public, 520, "都市部", true),
            [0.80, 0.82, 0.84, 0.85, 0.86], 78_000, 0.03, 1.9, 21_000,
            [0.50, 0.50, 0.49, 0.49, 0.49], 0.31, 0.15, 0.09, [0.12, 0.10, 0.05, 0.045, 0.04], 0.025, 10.8, 1.75, 0.44, 0.011, 0.62, 0.9, 0.1, 505,
            "高度な急性期医療を担う大きな公立病院。単価が高く、抗がん剤などで材料費の割合も高い。新しい建物で減価償却費が重い。"),
        new(new("kawasemi", "かわせみ記念病院", HospitalKind.General, Ownership.Private, 180, "郊外", true),
            [0.90, 0.91, 0.92, 0.92, 0.91], 38_000, 0.012, 0.9, 9_800,
            [0.61, 0.615, 0.62, 0.63, 0.635], 0.11, 0.17, 0.05, [0.02, 0.02, 0.01, 0.01, 0.01], 0, 34.0, 1.3, 0.61, 0.012, 0.74, 0.5, 0, 606,
            "回復期のリハビリが中心の病院。在院日数が長く単価は低めだが、病床はいつもほぼ満床。"),
        new(new("komorebi", "こもれび療養病院", HospitalKind.LongTermCare, Ownership.Private, 150, "地方", true),
            [0.93, 0.94, 0.93, 0.94, 0.95], 24_500, 0.01, 0.25, 8_200,
            [0.62, 0.625, 0.63, 0.635, 0.64], 0.08, 0.18, 0.045, [0.015, 0.015, 0.01, 0.01, 0.01], 0, 185, 0.95, 0.67, 0.012, 0.8, 0.55, 0, 707,
            "長く入院する患者さんを受け入れる療養病院。単価は低く、人件費の割合が高い。"),
        new(new("tsubasa", "つばさ地域医療センター", HospitalKind.General, Ownership.Public, 220, "地方", true),
            [0.68, 0.70, 0.69, 0.71, 0.72], 47_000, 0.02, 2.1, 12_800,
            [0.64, 0.65, 0.66, 0.66, 0.67], 0.19, 0.18, 0.08, [0.18, 0.15, 0.10, 0.10, 0.095], 0.05, 13.8, 1.5, 0.66, 0.014, 0.82, 1.0, 0.7, 808,
            "地域の救急を支える公立病院。負担金に頼る経営で、建物の老朽化が進み、建て替えの判断が迫る。"),
    ];

    /// <summary>病院ごとの物語（説明に使う）</summary>
    public static string? StoryOf(string hospitalId) => Plans.FirstOrDefault(p => p.Hospital.Id == hospitalId)?.Story;

    public static Dataset Create()
    {
        var data = new Dataset();
        foreach (var p in Plans)
        {
            data.Upsert(p.Hospital);
            var rnd = new Random(p.Seed);
            double J(double scale = 0.01) => 1 + (rnd.NextDouble() * 2 - 1) * scale; // 少しの揺らぎ
            long deficit = 0;
            for (int i = 0; i < 5; i++)
            {
                int fy = FirstYear + i;
                int days = DateTime.IsLeapYear(fy + 1) ? 366 : 365;
                int beds = p.Hospital.Beds;
                long inDays = (long)Math.Round(beds * days * p.Occupancy[i] * J(0.004));
                double inUnit = p.InUnit * Math.Pow(1 + p.InUnitGrowth, i) * J(0.006);
                long inRev = (long)Math.Round(inDays * inUnit / 1000) * 1000;
                int outDays = 243 - (i % 2);
                long visits = (long)Math.Round(beds * p.OutPerBedDay * outDays * J(0.02) * (1 - 0.01 * i));
                double outUnit = p.OutUnit * Math.Pow(1.022, i) * J(0.008);
                long outRev = (long)Math.Round(visits * outUnit / 1000) * 1000;
                long otherRev = (long)Math.Round((inRev + outRev) * 0.035 * J(0.05) / 1000) * 1000;
                long medRev = inRev + outRev + otherRev;
                long transfer = (long)Math.Round(medRev * p.TransferRatio / 1000) * 1000;

                long R(double ratio, double jitter = 0.01) => (long)Math.Round(medRev * ratio * J(jitter) / 1000) * 1000;
                long salary = R(p.SalaryRatio[i], 0.005);
                long material = R(p.MaterialRatio);
                long overhead = R(p.OverheadRatio * (1 + 0.012 * i)); // 光熱水費・委託費の値上がり
                long depreciation = R(p.DepreciationRatio);
                long otherExp = R(0.012, 0.05);
                long nonMedRev = R(p.NonMedicalRatio[i], 0.02);
                long nonMedExp = R(0.008 + p.DebtRatio * 0.006, 0.03);

                long medExp = salary + material + overhead + depreciation + otherExp;
                long net = medRev + nonMedRev - medExp - nonMedExp;
                if (i == 0) deficit = (long)Math.Round(medRev * p.DeficitStartRatio / 1000) * 1000;
                else deficit = Math.Max(0, deficit - net);

                long depCost = (long)Math.Round(medRev * (p.DepreciationRatio * 22) / 1000) * 1000;
                double aging = Math.Min(0.92, p.AgingStart + p.AgingStep * i);
                long eqCost = (long)Math.Round(medRev * 0.32 / 1000) * 1000;
                double eqAging = Math.Min(0.95, p.EquipmentAging + 0.008 * i);
                long admissions = (long)Math.Round(inDays / p.Alos);
                double staff = Math.Round(beds * p.StaffPerBed * J(0.01) * (1 + 0.006 * i), 1);

                data.Upsert(new HospitalYear
                {
                    HospitalId = p.Hospital.Id,
                    FiscalYear = fy,
                    InpatientRevenue = inRev,
                    OutpatientRevenue = outRev,
                    OtherMedicalRevenue = otherRev,
                    TransferInMedicalRevenue = transfer,
                    SalaryExpense = salary,
                    MaterialExpense = material,
                    OverheadExpense = overhead,
                    DepreciationExpense = depreciation,
                    OtherMedicalExpense = otherExp,
                    NonMedicalRevenue = nonMedRev,
                    NonMedicalExpense = nonMedExp,
                    ExtraordinaryGain = 0,
                    ExtraordinaryLoss = i == 3 && p.Hospital.Id == "tsubasa" ? R(0.01) : 0,
                    InpatientDays = inDays,
                    OutpatientVisits = visits,
                    OutpatientDays = outDays,
                    Admissions = admissions,
                    Discharges = (long)Math.Round(admissions * J(0.005)),
                    Staff = staff,
                    Doctors = Math.Round(staff * (p.Hospital.Kind == HospitalKind.LongTermCare ? 0.07 : 0.13), 1),
                    CurrentAssets = R(0.32 + (net > 0 ? 0.02 * i : -0.015 * i), 0.03),
                    CurrentLiabilities = R(0.2, 0.03),
                    DepreciableAssetsCost = depCost,
                    AccumulatedDepreciation = (long)Math.Round(depCost * aging),
                    EquipmentCost = eqCost,
                    EquipmentAccumulatedDepreciation = (long)Math.Round(eqCost * eqAging),
                    LongTermDebt = R(Math.Max(0, p.DebtRatio - 0.04 * i), 0.01),
                    AccumulatedDeficit = deficit,
                });
            }
        }
        return data;
    }
}
