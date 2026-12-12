using System.Text;
using HospitalScope.Core.Analysis;
using HospitalScope.Core.Data;
using HospitalScope.Core.Io;
using HospitalScope.Core.Samples;

namespace HospitalScope.Tests;

public class AnalysisTests
{
    private static readonly Hospital H = new("t", "テスト病院", HospitalKind.General, Ownership.Public, 100, "");

    /// <summary>手で計算できる切りのよい数字の年度</summary>
    private static HospitalYear Y(int fy = 2025) => new()
    {
        HospitalId = "t",
        FiscalYear = fy,
        InpatientRevenue = 1_000_000_000,   // 10 億
        OutpatientRevenue = 400_000_000,
        OtherMedicalRevenue = 100_000_000,
        TransferInMedicalRevenue = 50_000_000,
        SalaryExpense = 900_000_000,
        MaterialExpense = 300_000_000,
        OverheadExpense = 200_000_000,
        DepreciationExpense = 100_000_000,
        OtherMedicalExpense = 0,
        NonMedicalRevenue = 150_000_000,
        NonMedicalExpense = 20_000_000,
        InpatientDays = 29_200,             // 100 床 × 365 日 × 80%
        OutpatientVisits = 50_000,
        OutpatientDays = 250,
        Admissions = 2_400,
        Discharges = 2_440,
        Staff = 150,
        CurrentAssets = 600_000_000,
        CurrentLiabilities = 300_000_000,
        DepreciableAssetsCost = 3_000_000_000,
        AccumulatedDepreciation = 1_800_000_000,
        EquipmentCost = 500_000_000,
        EquipmentAccumulatedDepreciation = 400_000_000,
        LongTermDebt = 750_000_000,
        AccumulatedDeficit = 300_000_000,
    };

    [Theory]
    [InlineData("ordinary", 1_650.0 / 1_520.0 * 100)]
    [InlineData("medical", 1_500.0 / 1_500.0 * 100)]
    [InlineData("adjusted", 1_450.0 / 1_500.0 * 100)]
    [InlineData("deficit", 20.0)]
    [InlineData("occupancy", 80.0)]
    [InlineData("inUnit", 1_000_000_000.0 / 29_200)]
    [InlineData("outUnit", 8_000.0)]
    [InlineData("alos", 29_200 / 2_420.0)]
    [InlineData("dailyIn", 29_200 / 365.0)]
    [InlineData("dailyOut", 200.0)]
    [InlineData("salary", 60.0)]
    [InlineData("material", 20.0)]
    [InlineData("depRatio", 100.0 / 1_500 * 100)]
    [InlineData("aging", 60.0)]
    [InlineData("eqAging", 80.0)]
    [InlineData("current", 200.0)]
    [InlineData("debt", 50.0)]
    [InlineData("perStaff", 10_000_000.0)]
    public void 指標は定義の式どおりに計算する(string id, double expected)
    {
        Assert.Equal(expected, Indicators.Compute(Indicators.Get(id), H, Y()), 6);
    }

    [Fact]
    public void 入院のない診療所では_入院の指標は計算しない()
    {
        var clinic = Y() with { InpatientDays = 0, InpatientRevenue = 0 };
        Assert.True(double.IsNaN(Indicators.Compute(Indicators.BedOccupancy, H, clinic)));
        Assert.True(double.IsNaN(Indicators.Compute(Indicators.AverageLengthOfStay, H, clinic)));
        Assert.False(double.IsNaN(Indicators.Compute(Indicators.OutpatientUnitRevenue, H, clinic)));
    }

    [Fact]
    public void 目安の線は_大きいほど良い指標と小さいほど良い指標で向きが違う()
    {
        Assert.True(Indicators.OrdinaryBalance.MeetsThreshold(100.0));
        Assert.False(Indicators.OrdinaryBalance.MeetsThreshold(99.9));
        Assert.True(Indicators.DeficitRatio.MeetsThreshold(0));
        Assert.False(Indicators.DeficitRatio.MeetsThreshold(5));
        Assert.Null(Indicators.SalaryRatio.MeetsThreshold(55));
    }

    [Fact]
    public void 損益分岐点_固定費を限界利益率で割る()
    {
        // 変動費 = 材料費 3 億 + 経費 2 億 × 20% = 3.4 億、固定費 = 15 億 − 3.4 億 = 11.6 億
        var be = BreakEven.Of(Y(), 0.2);
        Assert.Equal(340_000_000, be.VariableCost);
        Assert.Equal(1_160_000_000, be.FixedCost);
        Assert.Equal(1 - 340.0 / 1500, be.MarginalRate, 9);
        Assert.Equal(1_160_000_000 / (1 - 340.0 / 1500), be.BreakEvenRevenue, 3);
        // 医業収支がちょうど 0 なので、損益分岐点 = 今の収益、安全余裕率 0
        Assert.Equal(1_500_000_000, be.BreakEvenRevenue, 0);
        Assert.Equal(0, be.SafetyMargin, 6);
        // 損益分岐点の病床利用率は、今と同じ 80%
        Assert.Equal(80, BreakEven.BreakEvenOccupancy(H, Y(), 0.2), 6);
    }

    [Fact]
    public void もしも_変化なしなら同じ_病床利用率を上げると入院収益と変動費が増える()
    {
        var y = Y();
        var same = WhatIf.Apply(H, y, Scenario.None).After;
        Assert.Equal((double)y.MedicalProfit, same.MedicalProfit, 2_000.0);

        var up = WhatIf.Apply(H, y, new Scenario { OccupancyPoints = 5 }).After;
        Assert.Equal(85.0, Indicators.Compute(Indicators.BedOccupancy, H, up), 0.05);
        Assert.Equal(y.InpatientRevenue * 85.0 / 80, up.InpatientRevenue, 2_000.0);
        Assert.True(up.MaterialExpense > y.MaterialExpense);
        Assert.Equal(y.SalaryExpense, up.SalaryExpense);
        // 収益の増分から、量に比例する変動費（材料費 + 経費の 20%）の増分を引いた分だけ、利益が増える
        double dRev = up.MedicalRevenue - y.MedicalRevenue;
        double dVariable = (y.MaterialExpense + y.OverheadExpense * 0.2) * dRev / (y.InpatientRevenue + y.OutpatientRevenue);
        Assert.Equal(dRev - dVariable, up.MedicalProfit - y.MedicalProfit, 5_000.0);
    }

    [Fact]
    public void もしも_単価を上げても材料費は増えない_給与費は割合で増える()
    {
        var y = Y();
        var r = WhatIf.Apply(H, y, new Scenario { InpatientUnitPercent = 10, SalaryPercent = 3 }).After;
        Assert.Equal((double)y.MaterialExpense, r.MaterialExpense, 1_000.0);
        Assert.Equal(y.InpatientRevenue * 1.1, r.InpatientRevenue, 2_000.0);
        Assert.Equal(927_000_000, r.SalaryExpense);
    }

    [Fact]
    public void 感度分析は影響の大きい順に並ぶ()
    {
        var s = WhatIf.Sensitivity(H, Y());
        Assert.Equal(7, s.Count);
        for (int i = 1; i < s.Count; i++) Assert.True(Math.Abs(s[i - 1].Up - s[i - 1].Down) >= Math.Abs(s[i].Up - s[i].Down));
        var salary = s.First(x => x.Lever.StartsWith("給与費", StringComparison.Ordinal));
        Assert.Equal(-45_000_000, salary.Up);
        Assert.Equal(45_000_000, salary.Down);
    }

    [Fact]
    public void 分位数はExcelのQUARTILE_INCと同じ()
    {
        double[] v = [1, 2, 3, 4, 5, 6, 7, 8];
        Assert.Equal(2.75, Peers.Quantile(v, 0.25), 9);
        Assert.Equal(4.5, Peers.Quantile(v, 0.5), 9);
        Assert.Equal(6.25, Peers.Quantile(v, 0.75), 9);
    }

    [Fact]
    public void 比較_良いほうからの順位と百分位()
    {
        var data = SampleData.Create();
        var aoba = data.Get("aoba");
        var st = Peers.Stat(data, aoba, PeerScope.SameKind, Indicators.OrdinaryBalance, 2025);
        Assert.Equal(7, st.Count); // 一般病院は 7 つ
        Assert.InRange(st.Rank, 1, 7);
        Assert.InRange(st.Percentile, 0, 100);
        // 給与費の割合は小さいほど良い: 最も低い病院が 1 位
        var all = Peers.Values(data, Peers.Select(data, aoba, PeerScope.SameKind), Indicators.SalaryRatio, 2025);
        var best = all.MinBy(v => v.Value).Hospital;
        Assert.Equal(1, Peers.Stat(data, best, PeerScope.SameKind, Indicators.SalaryRatio, 2025).Rank);
    }

    [Fact]
    public void 見本_物語どおりの傾向になっている()
    {
        var data = SampleData.Create();
        double V(string id, string ind, int fy) => Indicators.Compute(Indicators.Get(ind), data.Get(id), data.YearOf(id, fy)!);
        // みなと市民病院: 医業収支が改善
        Assert.True(V("minato", "medical", 2025) > V("minato", "medical", 2021) + 3);
        // あおば総合病院: ずっと黒字
        for (int fy = 2021; fy <= 2025; fy++) Assert.True(V("aoba", "ordinary", fy) > 100);
        // やまなみ町立病院: 病床利用率が下がり続け、赤字
        Assert.True(V("yamanami", "occupancy", 2025) < V("yamanami", "occupancy", 2021));
        Assert.True(V("yamanami", "ordinary", 2025) < 100);
        // さくら台中央病院: 給与費の割合が上がっている
        Assert.True(V("sakuradai", "salary", 2025) > V("sakuradai", "salary", 2021) + 5);
        // 療養病院は在院日数が長い
        Assert.True(V("komorebi", "alos", 2025) > 100);
        // どの病院も、値はありうる範囲
        foreach (var h in data.Hospitals)
        {
            foreach (var y in data.YearsOf(h.Id))
            {
                Assert.InRange(V(h.Id, "occupancy", y.FiscalYear), 40, 100);
                Assert.InRange(V(h.Id, "ordinary", y.FiscalYear), 70, 130);
                Assert.InRange(V(h.Id, "salary", y.FiscalYear), 40, 85);
            }
        }
        // 毎回同じ
        Assert.Equal(DatasetFile.Save(data), DatasetFile.Save(SampleData.Create()));
    }

    [Fact]
    public void 診断_赤字や病床利用率の低さを見つける()
    {
        var data = SampleData.Create();
        var f = Diagnosis.Run(data, data.Get("yamanami"), 2025);
        Assert.Contains(f, x => x.Title.Contains("赤字", StringComparison.Ordinal) && x.Severity == Severity.Critical);
        Assert.Contains(f, x => x.Title.Contains("病床利用率が低い", StringComparison.Ordinal));
        Assert.Contains(f, x => x.Title.Contains("累積欠損金", StringComparison.Ordinal));
        var good = Diagnosis.Run(data, data.Get("aoba"), 2025);
        Assert.Contains(good, x => x.Severity == Severity.Good);
        Assert.DoesNotContain(good, x => x.Severity == Severity.Critical);
        // 重い順に並ぶ
        Assert.True(f.Zip(f.Skip(1)).All(p => p.First.Severity >= p.Second.Severity));
    }

    [Fact]
    public void CSVの書き出しと読み込みで同じデータに戻る()
    {
        var data = SampleData.Create();
        var bytes = HospitalCsv.Export(data);
        var csv = Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3);
        var back = new Dataset();
        var r = HospitalCsv.Import(back, csv);
        Assert.Empty(r.Problems);
        Assert.Equal(8, r.Hospitals);
        Assert.Equal(40, r.Years);
        foreach (var y in data.Years)
        {
            var b = back.YearOf(y.HospitalId, y.FiscalYear)!;
            Assert.Equal(y.MedicalRevenue, b.MedicalRevenue);
            Assert.Equal(y.InpatientDays, b.InpatientDays);
            Assert.Equal(y.Staff, b.Staff, 2);
        }
    }

    [Fact]
    public void CSVの読めない行は理由を返し_ほかの行は読む()
    {
        var data = new Dataset();
        string csv = "病院ID,病院名,種類,経営,許可病床数,地域,年度,入院収益\nx,エックス病院,一般病院,民間,100,,2025,1000\ny,ワイ病院,一般病院,民間,100,,2025,abc\nz,ゼット病院,一般病院,民間,100,,2025,-5\n";
        var r = HospitalCsv.Import(data, csv);
        Assert.Equal(1, r.Years);
        Assert.Equal(2, r.Problems.Count);
        Assert.Contains("3 行目", r.Problems[0], StringComparison.Ordinal);
    }

    [Fact]
    public void ひな形のCSVはそのまま読める()
    {
        var bytes = HospitalCsv.Template();
        var r = HospitalCsv.Import(new Dataset(), Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3));
        Assert.Empty(r.Problems);
        Assert.Equal(1, r.Years);
    }

    [Fact]
    public void LedgerScopeの財務データから診療所の年度を作る()
    {
        const string json = """
        {"format":"scope.financials","version":1,"source":"LedgerScope","company":"さくら内科クリニック","industry":"clinic","periodStart":"2026-04-01","periodEnd":"2027-03-31","netIncome":1,
         "accounts":[
          {"code":"1000","name":"現金","category":"Asset","group":"CurrentAssets","isContra":false,"amount":500000},
          {"code":"1530","name":"医療用器械備品","category":"Asset","group":"FixedAssets","isContra":false,"amount":16800000},
          {"code":"1592","name":"医療用器械備品減価償却累計額","category":"Asset","group":"FixedAssets","isContra":true,"amount":7600000},
          {"code":"1560","name":"土地","category":"Asset","group":"FixedAssets","isContra":false,"amount":9000000},
          {"code":"2000","name":"買掛金","category":"Liability","group":"CurrentLiabilities","isContra":false,"amount":1500000},
          {"code":"2500","name":"長期借入金","category":"Liability","group":"LongTermLiabilities","isContra":false,"amount":7200000},
          {"code":"4010","name":"外来診療収益","category":"Revenue","group":"Sales","isContra":false,"amount":60000000},
          {"code":"4030","name":"保健予防活動収益","category":"Revenue","group":"Sales","isContra":false,"amount":2000000},
          {"code":"4050","name":"保険等査定減","category":"Revenue","group":"Sales","isContra":true,"amount":46000},
          {"code":"5000","name":"医薬品費","category":"Expense","group":"CostOfSales","isContra":false,"amount":8000000},
          {"code":"5100","name":"給料","category":"Expense","group":"SellingAndAdmin","isContra":false,"amount":25800000},
          {"code":"5110","name":"法定福利費","category":"Expense","group":"SellingAndAdmin","isContra":false,"amount":3700000},
          {"code":"5170","name":"支払家賃","category":"Expense","group":"SellingAndAdmin","isContra":false,"amount":5760000},
          {"code":"5400","name":"減価償却費","category":"Expense","group":"SellingAndAdmin","isContra":false,"amount":1600000},
          {"code":"5600","name":"支払利息","category":"Expense","group":"NonOperatingExpenses","isContra":false,"amount":135000}
         ]}
        """;
        var r = LedgerImport.Read(json);
        Assert.Equal(HospitalKind.Clinic, r.Hospital.Kind);
        Assert.Equal(2026, r.Year.FiscalYear);
        Assert.Equal(60_000_000 - 46_000, r.Year.OutpatientRevenue);
        Assert.Equal(2_000_000, r.Year.OtherMedicalRevenue);
        Assert.Equal(29_500_000, r.Year.SalaryExpense);
        Assert.Equal(8_000_000, r.Year.MaterialExpense);
        Assert.Equal(5_760_000, r.Year.OverheadExpense);
        Assert.Equal(16_800_000, r.Year.DepreciableAssetsCost); // 土地は償却しない
        Assert.Equal(7_600_000, r.Year.AccumulatedDepreciation);
        Assert.Equal(7_200_000, r.Year.LongTermDebt);
        Assert.Equal(r.Hospital.Id, LedgerImport.Read(json).Hospital.Id); // ID はいつも同じ
        Assert.Throws<InvalidDataException>(() => LedgerImport.Read(json.Replace("\"clinic\"", "\"commerce\"", StringComparison.Ordinal)));
    }

    [Fact]
    public void おかしな値は受け付けない()
    {
        var data = new Dataset();
        data.Upsert(H);
        Assert.Throws<InvalidDataException>(() => data.Upsert(Y() with { SalaryExpense = -1 }));
        Assert.Throws<InvalidDataException>(() => data.Upsert(Y() with { AccumulatedDepreciation = 9_999_999_999 }));
        Assert.Throws<InvalidOperationException>(() => data.Upsert(Y() with { HospitalId = "nobody" }));
        data.Upsert(Y());
        data.Upsert(Y() with { SalaryExpense = 1 });
        Assert.Single(data.Years);
    }

    [Fact]
    public void データの保存と読み込み()
    {
        var data = SampleData.Create();
        var back = DatasetFile.Load(DatasetFile.Save(data));
        Assert.Equal(data.Hospitals.Count, back.Hospitals.Count);
        Assert.Equal(data.Years.Count, back.Years.Count);
        Assert.Throws<InvalidDataException>(() => DatasetFile.Load("{}"));
    }
}
