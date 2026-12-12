using Microsoft.AspNetCore.Components;
using HospitalScope.Core.Analysis;
using HospitalScope.Core.Data;
using HospitalScope.Web.State;

namespace HospitalScope.Web.Components;

/// <summary>状態が変わったら描き直す部品の元</summary>
public abstract class StateComponent : ComponentBase, IDisposable
{
    [Inject] protected AppState S { get; set; } = default!;
    [Inject] protected BrowserIo Io { get; set; } = default!;

    protected Hospital H => S.Hospital;
    protected HospitalYear Y => S.Current!;

    protected override void OnInitialized() => S.Changed += OnChanged;

    private void OnChanged() => InvokeAsync(StateHasChanged);

    protected static string Pct(double v) => double.IsNaN(v) ? "—" : v.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + "%";
    protected static string Oku(long yen) => Diagnosis.Money(yen);
    protected static string Num(double v, string f = "#,0") => double.IsNaN(v) ? "—" : v.ToString(f, System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>良し悪しの色（目安の線と、比べる相手の中央値から）</summary>
    protected static string Tone(IndicatorDef d, PeerStat st)
    {
        if (double.IsNaN(st.Value)) return "";
        if (d.MeetsThreshold(st.Value) is false) return "neg";
        if (d.Direction == Direction.Neutral || !st.HasPeers) return "";
        return st.Percentile >= 66 ? "pos" : st.Percentile <= 33 ? "warn" : "";
    }

    public void Dispose()
    {
        S.Changed -= OnChanged;
        GC.SuppressFinalize(this);
    }
}
