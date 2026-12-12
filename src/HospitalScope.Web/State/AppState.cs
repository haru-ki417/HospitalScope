using HospitalScope.Core.Analysis;
using HospitalScope.Core.Data;
using HospitalScope.Core.Io;
using HospitalScope.Core.Samples;

namespace HospitalScope.Web.State;

public enum Page
{
    Overview,
    Indicators,
    Trends,
    Compare,
    BreakEven,
    WhatIf,
    Data,
}

/// <summary>読み込んだデータと、選んでいる病院・年度。自分のデータを足したら、ブラウザーに保存する。</summary>
public sealed class AppState(BrowserIo io)
{
    private const string StorageKey = "hospitalscope-data-v1";

    public Dataset Data { get; private set; } = SampleData.Create();

    /// <summary>見本だけのデータか（自分のデータを足していない）</summary>
    public bool IsSampleOnly { get; private set; } = true;

    public string HospitalId { get; private set; } = "minato";
    public int Year { get; private set; } = SampleData.LastYear;
    public PeerScope Scope { get; set; } = PeerScope.SameKind;

    /// <summary>経費のうち、患者数に比例すると見る割合（損益分岐点・もしもに使う）</summary>
    public double VariableOverheadShare { get; set; } = 0.2;

    public Page Page { get; private set; } = Page.Overview;

    public string? Toast { get; private set; }
    public bool ToastIsError { get; private set; }

    public event Action? Changed;

    public Hospital Hospital => Data.Get(HospitalId);
    public HospitalYear? Current => Data.YearOf(HospitalId, Year);
    public IReadOnlyList<HospitalYear> History => Data.YearsOf(HospitalId);
    public IReadOnlyList<int> YearsOfHospital => [.. History.Select(y => y.FiscalYear)];

    public double V(IndicatorDef d, HospitalYear y) => Indicators.Compute(d, Hospital, y);
    public PeerStat Peer(IndicatorDef d) => Peers.Stat(Data, Hospital, Scope, d, Year);

    public void Notify() => Changed?.Invoke();

    public void Go(Page p)
    {
        Page = p;
        Notify();
    }

    public void Select(string hospitalId, int? year = null)
    {
        if (!Data.Contains(hospitalId)) return;
        HospitalId = hospitalId;
        var years = YearsOfHospital;
        Year = year is { } y && years.Contains(y) ? y : years.Contains(Year) ? Year : years.LastOrDefault();
        Notify();
    }

    public void SelectYear(int year)
    {
        if (YearsOfHospital.Contains(year)) Year = year;
        Notify();
    }

    public void ShowToast(string message, bool error = false)
    {
        Toast = message;
        ToastIsError = error;
        Notify();
        var mine = message;
        _ = Task.Delay(error ? 7000 : 4500).ContinueWith(_ => { if (Toast == mine) { Toast = null; Notify(); } }, TaskScheduler.Default);
    }

    public void CloseToast()
    {
        Toast = null;
        Notify();
    }

    // ---------------------------------------------------------------- 保存

    public async Task RestoreAsync()
    {
        try
        {
            var json = await io.LoadAsync(StorageKey);
            if (json is not null)
            {
                Data = DatasetFile.Load(json);
                IsSampleOnly = false;
                if (!Data.Contains(HospitalId)) Select(Data.Hospitals.FirstOrDefault()?.Id ?? "");
            }
        }
        catch (Exception ex) when (ex is InvalidDataException or Microsoft.JSInterop.JSException or InvalidOperationException)
        {
            Data = SampleData.Create();
            ShowToast("ブラウザーに保存していたデータを読めなかったので、見本を開きました。", true);
        }
        Notify();
    }

    /// <summary>データを変えたあとに呼ぶ（ブラウザーに保存する）</summary>
    public async Task CommitAsync()
    {
        IsSampleOnly = false;
        try { await io.SaveAsync(StorageKey, DatasetFile.Save(Data)); }
        catch (Microsoft.JSInterop.JSException) { ShowToast("ブラウザーに保存できませんでした。CSV に書き出してください。", true); }
        Notify();
    }

    public async Task ResetToSampleAsync()
    {
        Data = SampleData.Create();
        IsSampleOnly = true;
        await io.RemoveAsync(StorageKey);
        Select("minato", SampleData.LastYear);
    }

    public async Task ReplaceAsync(Dataset data)
    {
        Data = data;
        await CommitAsync();
        Select(Data.Hospitals.FirstOrDefault()?.Id ?? HospitalId);
    }
}
