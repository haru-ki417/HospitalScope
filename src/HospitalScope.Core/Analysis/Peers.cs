using HospitalScope.Core.Data;

namespace HospitalScope.Core.Analysis;

/// <summary>比べる相手の選び方</summary>
public enum PeerScope
{
    /// <summary>読み込んだすべての病院</summary>
    All,
    /// <summary>同じ種類（一般・療養…）の病院</summary>
    SameKind,
    /// <summary>同じ種類で、病床の規模も同じくらい（半分〜2 倍）の病院</summary>
    SameKindAndSize,
    /// <summary>同じ種類・同じ経営の形（公立・民間）</summary>
    SameKindAndOwnership,
}

public static class PeerScopeText
{
    public static string Label(this PeerScope s) => s switch
    {
        PeerScope.All => "すべての病院",
        PeerScope.SameKind => "同じ種類",
        PeerScope.SameKindAndSize => "同じ種類・同じくらいの規模",
        PeerScope.SameKindAndOwnership => "同じ種類・同じ経営の形",
        _ => s.ToString(),
    };
}

/// <summary>ある指標の、比べる相手の中での分布と位置</summary>
/// <param name="Value">この病院の値</param>
/// <param name="Count">比べた病院の数（この病院を含む）</param>
/// <param name="Median">中央値</param>
/// <param name="Mean">平均</param>
/// <param name="Q1">第 1 四分位</param>
/// <param name="Q3">第 3 四分位</param>
/// <param name="Rank">良いほうからの順位（1 が最も良い。良し悪しの言えない指標は大きいほうから）</param>
/// <param name="Percentile">良さの百分位（100 が最も良い）</param>
public sealed record PeerStat(double Value, int Count, double Median, double Mean, double Q1, double Q3, int Rank, double Percentile)
{
    public bool HasPeers => Count >= 2;
}

/// <summary>同じような病院と比べる</summary>
public static class Peers
{
    public static IReadOnlyList<Hospital> Select(Dataset data, Hospital target, PeerScope scope) => [.. data.Hospitals.Where(h => scope switch
    {
        PeerScope.SameKind => h.Kind == target.Kind,
        PeerScope.SameKindAndSize => h.Kind == target.Kind && h.Beds >= target.Beds / 2.0 && h.Beds <= target.Beds * 2.0,
        PeerScope.SameKindAndOwnership => h.Kind == target.Kind && h.Ownership == target.Ownership,
        _ => true,
    })];

    /// <summary>その年度の、比べる相手の値（計算できない病院は除く）</summary>
    public static IReadOnlyList<(Hospital Hospital, double Value)> Values(Dataset data, IReadOnlyList<Hospital> peers, IndicatorDef def, int fiscalYear) =>
        [.. peers.Select(h => (h, y: data.YearOf(h.Id, fiscalYear)))
            .Where(p => p.y is not null)
            .Select(p => (p.h, Indicators.Compute(def, p.h, p.y!)))
            .Where(p => !double.IsNaN(p.Item2))];

    public static PeerStat Stat(Dataset data, Hospital target, PeerScope scope, IndicatorDef def, int fiscalYear)
    {
        var y = data.YearOf(target.Id, fiscalYear);
        double value = y is null ? double.NaN : Indicators.Compute(def, target, y);
        var values = Values(data, Select(data, target, scope), def, fiscalYear).Select(v => v.Value).ToList();
        if (values.Count == 0 || double.IsNaN(value)) return new PeerStat(value, values.Count, double.NaN, double.NaN, double.NaN, double.NaN, 0, double.NaN);
        var sorted = values.Order().ToList();
        bool lowerBetter = def.Direction == Direction.LowerIsBetter;
        int better = values.Count(v => lowerBetter ? v < value : v > value);
        int worse = values.Count(v => lowerBetter ? v > value : v < value);
        double pct = values.Count == 1 ? 50 : (worse + 0.5 * (values.Count - better - worse - 1)) / (values.Count - 1) * 100;
        return new PeerStat(value, values.Count, Quantile(sorted, 0.5), values.Average(), Quantile(sorted, 0.25), Quantile(sorted, 0.75), better + 1, pct);
    }

    /// <summary>分位数（線形補間。Excel の QUARTILE.INC と同じ）</summary>
    public static double Quantile(IReadOnlyList<double> sorted, double q)
    {
        if (sorted.Count == 0) return double.NaN;
        double pos = (sorted.Count - 1) * q;
        int lo = (int)Math.Floor(pos), hi = (int)Math.Ceiling(pos);
        return sorted[lo] + (sorted[hi] - sorted[lo]) * (pos - lo);
    }
}
