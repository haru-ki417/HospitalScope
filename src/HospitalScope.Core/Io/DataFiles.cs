using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using HospitalScope.Core.Data;

namespace HospitalScope.Core.Io;

/// <summary>
/// CSV での読み書き。1 行 = 1 つの病院の 1 年度。列の名前は日本語（並びは自由、ない列は 0）。
/// </summary>
public static class HospitalCsv
{
    public static readonly byte[] Utf8Bom = [0xEF, 0xBB, 0xBF];

    private sealed record Field(string Header, Func<HospitalYear, double> Get);

    private static readonly Field[] Fields =
    [
        new("年度", y => y.FiscalYear),
        new("入院収益", y => y.InpatientRevenue),
        new("外来収益", y => y.OutpatientRevenue),
        new("その他医業収益", y => y.OtherMedicalRevenue),
        new("うち他会計負担金", y => y.TransferInMedicalRevenue),
        new("職員給与費", y => y.SalaryExpense),
        new("材料費", y => y.MaterialExpense),
        new("経費", y => y.OverheadExpense),
        new("減価償却費", y => y.DepreciationExpense),
        new("その他医業費用", y => y.OtherMedicalExpense),
        new("医業外収益", y => y.NonMedicalRevenue),
        new("医業外費用", y => y.NonMedicalExpense),
        new("特別利益", y => y.ExtraordinaryGain),
        new("特別損失", y => y.ExtraordinaryLoss),
        new("年延入院患者数", y => y.InpatientDays),
        new("年延外来患者数", y => y.OutpatientVisits),
        new("外来診療日数", y => y.OutpatientDays),
        new("新入院患者数", y => y.Admissions),
        new("退院患者数", y => y.Discharges),
        new("稼働病床数", y => y.OperatingBeds ?? 0),
        new("職員数", y => y.Staff),
        new("医師数", y => y.Doctors),
        new("流動資産", y => y.CurrentAssets),
        new("流動負債", y => y.CurrentLiabilities),
        new("償却資産取得価額", y => y.DepreciableAssetsCost),
        new("減価償却累計額", y => y.AccumulatedDepreciation),
        new("器械備品取得価額", y => y.EquipmentCost),
        new("器械備品減価償却累計額", y => y.EquipmentAccumulatedDepreciation),
        new("企業債・長期借入金残高", y => y.LongTermDebt),
        new("累積欠損金", y => y.AccumulatedDeficit),
    ];

    private static readonly string[] HospitalHeaders = ["病院ID", "病院名", "種類", "経営", "許可病床数", "地域"];

    public static IReadOnlyList<string> Headers => [.. HospitalHeaders, .. Fields.Select(f => f.Header)];

    public static byte[] Export(Dataset data, IEnumerable<string>? hospitalIds = null)
    {
        var ids = hospitalIds?.ToHashSet();
        var sb = new StringBuilder();
        sb.AppendLine(string.Join(",", Headers.Select(Escape)));
        foreach (var y in data.Years.Where(y => ids is null || ids.Contains(y.HospitalId)).OrderBy(y => y.HospitalId, StringComparer.Ordinal).ThenBy(y => y.FiscalYear))
        {
            var h = data.Get(y.HospitalId);
            var cells = new List<string> { Text(h.Id), Text(h.Name), h.Kind.Label(), h.Ownership.Label(), h.Beds.ToString(CultureInfo.InvariantCulture), Text(h.Region) };
            cells.AddRange(Fields.Select(f => f.Get(y).ToString("0.##", CultureInfo.InvariantCulture)));
            sb.AppendLine(string.Join(",", cells));
        }
        return [.. Utf8Bom, .. Encoding.UTF8.GetBytes(sb.ToString())];
    }

    /// <summary>空の入力用の CSV（見出しと、書き方の例 1 行）</summary>
    public static byte[] Template()
    {
        var sb = new StringBuilder();
        sb.AppendLine(string.Join(",", Headers.Select(Escape)));
        sb.AppendLine("my-hospital,（病院名）,一般病院,公立,200,地方," + string.Join(",", Fields.Select(f => f.Header == "年度" ? "2025" : f.Header == "外来診療日数" ? "243" : "0")));
        return [.. Utf8Bom, .. Encoding.UTF8.GetBytes(sb.ToString())];
    }

    public sealed record ImportResult(int Hospitals, int Years, IReadOnlyList<string> Problems);

    /// <summary>CSV を読んで、データに足す（同じ病院・年度は置きかえる）</summary>
    public static ImportResult Import(Dataset data, string csv)
    {
        var rows = ReadCsv(csv);
        var problems = new List<string>();
        if (rows.Count < 2) return new ImportResult(0, 0, ["CSV に行がありません。"]);
        var header = rows[0].Select(h => h.Trim()).ToList();
        int Col(string name) => header.IndexOf(name);
        if (Col("病院ID") < 0 || Col("年度") < 0) return new ImportResult(0, 0, ["「病院ID」と「年度」の列が必要です。ひな形の CSV を使ってください。"]);
        var hospitals = new HashSet<string>();
        int years = 0;
        for (int r = 1; r < rows.Count; r++)
        {
            var row = rows[r];
            if (row.All(string.IsNullOrWhiteSpace)) continue;
            string Cell(string name) { int c = Col(name); return c >= 0 && c < row.Count ? row[c].Trim() : ""; }
            double Num(string name)
            {
                var t = Cell(name).Replace(",", "", StringComparison.Ordinal).Normalize(NormalizationForm.FormKC);
                if (t.Length == 0) return 0;
                return double.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out double v) ? v : throw new InvalidDataException($"{r + 1} 行目「{name}」: 数として読めません（{Cell(name)}）。");
            }
            try
            {
                string id = Cell("病院ID");
                if (id.Length == 0 || id.Length > 40) throw new InvalidDataException($"{r + 1} 行目: 病院ID がありません（40 文字まで）。");
                string name = Cell("病院名");
                var kind = Cell("種類") switch { "療養病院" => HospitalKind.LongTermCare, "精神科病院" => HospitalKind.Psychiatric, "診療所" => HospitalKind.Clinic, _ => HospitalKind.General };
                var own = Cell("経営") == "民間" ? Ownership.Private : Ownership.Public;
                int beds = (int)Num("許可病床数");
                if (beds < 0 || beds > 3000) throw new InvalidDataException($"{r + 1} 行目: 許可病床数は 0〜3000 にしてください。");
                if (!data.Contains(id) || name.Length > 0)
                    data.Upsert(new Hospital(id, name.Length > 0 ? name : id, kind, own, beds, Cell("地域")));
                long L(string n) => (long)Math.Round(Num(n));
                int operating = (int)Num("稼働病床数");
                var y = new HospitalYear
                {
                    HospitalId = id,
                    FiscalYear = (int)Num("年度"),
                    InpatientRevenue = L("入院収益"),
                    OutpatientRevenue = L("外来収益"),
                    OtherMedicalRevenue = L("その他医業収益"),
                    TransferInMedicalRevenue = L("うち他会計負担金"),
                    SalaryExpense = L("職員給与費"),
                    MaterialExpense = L("材料費"),
                    OverheadExpense = L("経費"),
                    DepreciationExpense = L("減価償却費"),
                    OtherMedicalExpense = L("その他医業費用"),
                    NonMedicalRevenue = L("医業外収益"),
                    NonMedicalExpense = L("医業外費用"),
                    ExtraordinaryGain = L("特別利益"),
                    ExtraordinaryLoss = L("特別損失"),
                    InpatientDays = L("年延入院患者数"),
                    OutpatientVisits = L("年延外来患者数"),
                    OutpatientDays = Col("外来診療日数") >= 0 && Cell("外来診療日数").Length > 0 ? (int)Num("外来診療日数") : 243,
                    Admissions = L("新入院患者数"),
                    Discharges = L("退院患者数"),
                    OperatingBeds = operating > 0 ? operating : null,
                    Staff = Num("職員数"),
                    Doctors = Num("医師数"),
                    CurrentAssets = L("流動資産"),
                    CurrentLiabilities = L("流動負債"),
                    DepreciableAssetsCost = L("償却資産取得価額"),
                    AccumulatedDepreciation = L("減価償却累計額"),
                    EquipmentCost = L("器械備品取得価額"),
                    EquipmentAccumulatedDepreciation = L("器械備品減価償却累計額"),
                    LongTermDebt = L("企業債・長期借入金残高"),
                    AccumulatedDeficit = L("累積欠損金"),
                };
                data.Upsert(y);
                hospitals.Add(id);
                years++;
            }
            catch (InvalidDataException ex)
            {
                problems.Add(ex.Message.StartsWith($"{r + 1} 行目", StringComparison.Ordinal) ? ex.Message : $"{r + 1} 行目: {ex.Message}");
            }
        }
        return new ImportResult(hospitals.Count, years, problems);
    }

    private static string Escape(string s) => s.IndexOfAny([',', '"', '\n', '\r']) >= 0 ? "\"" + s.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"" : s;

    /// <summary>Excel で式として動かないよう、=・+・-・@ で始まる文字の前に ' を付ける</summary>
    public static string Text(string s) => Escape(s.Length > 0 && "=+-@\t\r".Contains(s[0], StringComparison.Ordinal) ? "'" + s : s);

    public static List<List<string>> ReadCsv(string text)
    {
        var rows = new List<List<string>>();
        var row = new List<string>();
        var cell = new StringBuilder();
        bool quoted = false;
        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            if (quoted)
            {
                if (c == '"') { if (i + 1 < text.Length && text[i + 1] == '"') { cell.Append('"'); i++; } else quoted = false; }
                else cell.Append(c);
                continue;
            }
            switch (c)
            {
                case '"': quoted = true; break;
                case ',': row.Add(cell.ToString()); cell.Clear(); break;
                case '\r': break;
                case '\n': row.Add(cell.ToString()); cell.Clear(); rows.Add(row); row = []; break;
                case '﻿' when i == 0: break;
                default: cell.Append(c); break;
            }
        }
        if (cell.Length > 0 || row.Count > 0) { row.Add(cell.ToString()); rows.Add(row); }
        return rows;
    }
}

/// <summary>
/// LedgerScope の「財務データ（scope.financials）」を読み、診療所の 1 年度分にする。
/// 患者数などの診療の実績は帳簿にないので、あとで入れてもらう。
/// </summary>
public static class LedgerImport
{
    public sealed record Result(Hospital Hospital, HospitalYear Year, IReadOnlyList<string> Notes);

    public static Result Read(string json, string? hospitalId = null)
    {
        FinancialsDto? dto;
        try { dto = JsonSerializer.Deserialize(json, HospitalJson.Default.FinancialsDto); }
        catch (JsonException ex) { throw new InvalidDataException("財務データのファイルとして読めませんでした。", ex); }
        if (dto is null || dto.Format != "scope.financials" || dto.Accounts is null) throw new InvalidDataException("LedgerScope の財務データ（scope.financials）ではありません。");
        if (dto.Industry != "clinic") throw new InvalidDataException("診療所（医業の科目）の帳簿の財務データだけを読み込めます。LedgerScope で「診療所」の帳簿を使ってください。");

        long Sum(Func<FinancialAccountDto, bool> f) => dto.Accounts.Where(f).Sum(a => a.IsContra ? -a.Amount : a.Amount);
        bool G(FinancialAccountDto a, string g) => a.Group == g;
        bool N(FinancialAccountDto a, params string[] names) => names.Contains(a.Name);

        long inpatient = Sum(a => N(a, "入院診療収益"));
        long contraRevenue = dto.Accounts.Where(a => G(a, "Sales") && a.IsContra).Sum(a => a.Amount);
        long outpatient = Sum(a => N(a, "外来診療収益")) - contraRevenue;
        long otherMedical = Sum(a => G(a, "Sales") && !a.IsContra && !N(a, "入院診療収益", "外来診療収益"));
        long salary = Sum(a => N(a, "給料", "法定福利費", "福利厚生費", "賞与", "役員報酬"));
        long material = Sum(a => G(a, "CostOfSales"));
        long depreciation = Sum(a => N(a, "減価償却費"));
        long otherMedicalExp = Sum(a => N(a, "研究研修費", "貸倒引当金繰入", "貸倒損失"));
        long sga = Sum(a => G(a, "SellingAndAdmin"));
        long overhead = sga - salary - depreciation - otherMedicalExp;

        var fixedAssets = dto.Accounts.Where(a => G(a, "FixedAssets")).ToList();
        long depreciableCost = fixedAssets.Where(a => !a.IsContra && !N(a, "土地", "差入保証金", "長期貸付金")).Sum(a => a.Amount);
        long accumulated = fixedAssets.Where(a => a.IsContra).Sum(a => a.Amount);
        long equipment = fixedAssets.Where(a => !a.IsContra && N(a, "医療用器械備品", "備品")).Sum(a => a.Amount);
        long equipmentAcc = fixedAssets.Where(a => a.IsContra && (a.Name ?? "").Contains("備品", StringComparison.Ordinal)).Sum(a => a.Amount);
        long retained = Sum(a => N(a, "繰越利益剰余金"));

        string id = hospitalId ?? "ledger-" + StableHash(dto.Company ?? "clinic");
        var h = new Hospital(id, dto.Company ?? "（LedgerScope の帳簿）", HospitalKind.Clinic, Ownership.Private, 0, "");
        var y = new HospitalYear
        {
            HospitalId = id,
            FiscalYear = dto.PeriodStart.Month >= 4 ? dto.PeriodStart.Year : dto.PeriodStart.Year - 1,
            InpatientRevenue = inpatient,
            OutpatientRevenue = Math.Max(0, outpatient),
            OtherMedicalRevenue = otherMedical,
            SalaryExpense = salary,
            MaterialExpense = material,
            OverheadExpense = Math.Max(0, overhead),
            DepreciationExpense = depreciation,
            OtherMedicalExpense = otherMedicalExp,
            NonMedicalRevenue = Sum(a => G(a, "NonOperatingIncome")),
            NonMedicalExpense = Sum(a => G(a, "NonOperatingExpenses")),
            ExtraordinaryGain = Sum(a => G(a, "ExtraordinaryGains")),
            ExtraordinaryLoss = Sum(a => G(a, "ExtraordinaryLosses")),
            CurrentAssets = Sum(a => G(a, "CurrentAssets")),
            CurrentLiabilities = Sum(a => G(a, "CurrentLiabilities")),
            DepreciableAssetsCost = depreciableCost,
            AccumulatedDepreciation = Math.Min(accumulated, depreciableCost),
            EquipmentCost = equipment,
            EquipmentAccumulatedDepreciation = Math.Min(equipmentAcc, equipment),
            LongTermDebt = Sum(a => G(a, "LongTermLiabilities")),
            AccumulatedDeficit = retained < 0 ? -retained : 0,
        };
        var notes = new List<string>
        {
            $"「{h.Name}」の {y.FiscalYear} 年度（{dto.PeriodStart:yyyy/MM/dd}〜{dto.PeriodEnd:yyyy/MM/dd}）を読み込みました。",
            "帳簿には患者数がないので、外来の延べ患者数・診療日数・職員数を入れると、単価や生産性の指標も出ます。",
        };
        if (overhead < 0) notes.Add("経費がマイナスになったので 0 にしました（科目の分け方を確かめてください）。");
        return new Result(h, y, notes);
    }

    /// <summary>名前から、いつも同じになる短い ID を作る（FNV-1a）</summary>
    private static string StableHash(string s)
    {
        uint hash = 2166136261;
        foreach (char c in s) { hash ^= c; hash *= 16777619; }
        return hash.ToString("x8", CultureInfo.InvariantCulture);
    }
}

public sealed class FinancialsDto
{
    public string? Format { get; set; }
    public int Version { get; set; }
    public string? Company { get; set; }
    public string? Industry { get; set; }
    public DateOnly PeriodStart { get; set; }
    public DateOnly PeriodEnd { get; set; }
    public List<FinancialAccountDto>? Accounts { get; set; }
}

public sealed class FinancialAccountDto
{
    public string? Code { get; set; }
    public string? Name { get; set; }
    public string? Category { get; set; }
    public string? Group { get; set; }
    public bool IsContra { get; set; }
    public long Amount { get; set; }
}

/// <summary>分析のデータ全体を 1 つの JSON にする（ブラウザーへの保存・ファイル）</summary>
public static class DatasetFile
{
    public const string Format = "hospitalscope.dataset";

    public static string Save(Dataset data) => JsonSerializer.Serialize(new DatasetDto
    {
        Format = Format,
        Version = 1,
        Hospitals = [.. data.Hospitals],
        Years = [.. data.Years],
    }, HospitalJson.Default.DatasetDto);

    public static Dataset Load(string json)
    {
        DatasetDto? dto;
        try { dto = JsonSerializer.Deserialize(json, HospitalJson.Default.DatasetDto); }
        catch (JsonException ex) { throw new InvalidDataException("データのファイルとして読めませんでした。", ex); }
        if (dto is null || dto.Format != Format) throw new InvalidDataException("HospitalScope のデータのファイルではありません。");
        var data = new Dataset();
        foreach (var h in dto.Hospitals ?? []) data.Upsert(h);
        foreach (var y in dto.Years ?? []) data.Upsert(y);
        return data;
    }
}

public sealed class DatasetDto
{
    public string? Format { get; set; }
    public int Version { get; set; }
    public List<Hospital>? Hospitals { get; set; }
    public List<HospitalYear>? Years { get; set; }
}

[JsonSourceGenerationOptions(WriteIndented = false, UseStringEnumConverter = true, PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(FinancialsDto))]
[JsonSerializable(typeof(DatasetDto))]
internal sealed partial class HospitalJson : JsonSerializerContext;
