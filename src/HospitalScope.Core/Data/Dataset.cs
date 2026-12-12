namespace HospitalScope.Core.Data;

/// <summary>分析する病院と、その年度ごとのデータの集まり</summary>
public sealed class Dataset
{
    private readonly List<Hospital> _hospitals = [];
    private readonly List<HospitalYear> _years = [];

    public IReadOnlyList<Hospital> Hospitals => _hospitals;
    public IReadOnlyList<HospitalYear> Years => _years;

    public Hospital Get(string id) => _hospitals.FirstOrDefault(h => h.Id == id) ?? throw new KeyNotFoundException($"病院 {id} はありません。");

    public bool Contains(string id) => _hospitals.Any(h => h.Id == id);

    /// <summary>病院を足す（同じ ID があれば置きかえる）</summary>
    public void Upsert(Hospital h)
    {
        int i = _hospitals.FindIndex(x => x.Id == h.Id);
        if (i >= 0) _hospitals[i] = h; else _hospitals.Add(h);
    }

    /// <summary>年度のデータを足す（同じ病院・年度があれば置きかえる）</summary>
    public void Upsert(HospitalYear y)
    {
        if (!Contains(y.HospitalId)) throw new InvalidOperationException($"病院 {y.HospitalId} がありません。先に病院を足してください。");
        Validate(y);
        int i = _years.FindIndex(x => x.HospitalId == y.HospitalId && x.FiscalYear == y.FiscalYear);
        if (i >= 0) _years[i] = y; else _years.Add(y);
    }

    public void Remove(string hospitalId)
    {
        _hospitals.RemoveAll(h => h.Id == hospitalId);
        _years.RemoveAll(y => y.HospitalId == hospitalId);
    }

    public void Clear()
    {
        _hospitals.Clear();
        _years.Clear();
    }

    /// <summary>その病院の年度（古い順）</summary>
    public IReadOnlyList<HospitalYear> YearsOf(string hospitalId) => [.. _years.Where(y => y.HospitalId == hospitalId).OrderBy(y => y.FiscalYear)];

    public HospitalYear? YearOf(string hospitalId, int fiscalYear) => _years.FirstOrDefault(y => y.HospitalId == hospitalId && y.FiscalYear == fiscalYear);

    public IReadOnlyList<int> FiscalYears => [.. _years.Select(y => y.FiscalYear).Distinct().Order()];

    /// <summary>おかしな値（マイナスの金額・病床より多い入院など）を断る</summary>
    public static void Validate(HospitalYear y)
    {
        if (y.FiscalYear < 1990 || y.FiscalYear > 2100) throw new InvalidDataException($"年度 {y.FiscalYear} は範囲の外です。");
        long[] money = [y.InpatientRevenue, y.OutpatientRevenue, y.OtherMedicalRevenue, y.TransferInMedicalRevenue, y.SalaryExpense, y.MaterialExpense, y.OverheadExpense,
            y.DepreciationExpense, y.OtherMedicalExpense, y.NonMedicalRevenue, y.NonMedicalExpense, y.ExtraordinaryGain, y.ExtraordinaryLoss,
            y.InpatientDays, y.OutpatientVisits, y.Admissions, y.Discharges, y.CurrentAssets, y.CurrentLiabilities, y.DepreciableAssetsCost,
            y.AccumulatedDepreciation, y.EquipmentCost, y.EquipmentAccumulatedDepreciation, y.LongTermDebt, y.AccumulatedDeficit];
        if (money.Any(v => v < 0)) throw new InvalidDataException($"{y.FiscalYear} 年度: マイナスの値があります。");
        if (y.TransferInMedicalRevenue > y.MedicalRevenue) throw new InvalidDataException($"{y.FiscalYear} 年度: 他会計負担金が医業収益より大きくなっています。");
        if (y.AccumulatedDepreciation > y.DepreciableAssetsCost) throw new InvalidDataException($"{y.FiscalYear} 年度: 減価償却累計額が取得価額より大きくなっています。");
        if (y.EquipmentAccumulatedDepreciation > y.EquipmentCost) throw new InvalidDataException($"{y.FiscalYear} 年度: 器械備品の減価償却累計額が取得価額より大きくなっています。");
        if (y.OutpatientDays is < 0 or > 366) throw new InvalidDataException($"{y.FiscalYear} 年度: 外来の診療日数は 0〜366 日です。");
        if (y.Staff < 0 || y.Doctors < 0) throw new InvalidDataException($"{y.FiscalYear} 年度: 職員数がマイナスです。");
    }
}
