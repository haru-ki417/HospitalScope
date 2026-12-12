using System.Globalization;
using System.Net;
using System.Text;
using HospitalScope.Core.Analysis;
using HospitalScope.Core.Data;
using HospitalScope.Core.Samples;

namespace HospitalScope.Web.State;

/// <summary>経営分析のレポート（HTML 1 つ。印刷して PDF にできる）</summary>
public static class Reports
{
    private static string H(string s) => WebUtility.HtmlEncode(s);

    public static string Hospital(AppState s)
    {
        var h = s.Hospital;
        var y = s.Current!;
        var years = s.History;
        var be = BreakEven.Of(y, s.VariableOverheadShare);
        var sb = new StringBuilder();
        sb.Append("<!DOCTYPE html><html lang=\"ja\"><head><meta charset=\"utf-8\"><meta name=\"viewport\" content=\"width=device-width,initial-scale=1\">");
        sb.Append(CultureInfo.InvariantCulture, $"<title>{H(h.Name)} {y.FiscalYear} 年度 経営分析</title>");
        sb.Append("""
<style>
@page { size: A4; margin: 15mm 13mm; }
body { font: 10.5pt/1.6 "BIZ UDPGothic","Hiragino Sans","Yu Gothic",sans-serif; color: #1d2126; margin: 0 auto; max-width: 860px; padding: 24px; }
h1 { font-size: 17pt; margin: 0 0 2px; } h2 { font-size: 12.5pt; margin: 20px 0 6px; border-bottom: 2px solid #0f8b8d; padding-bottom: 3px; }
.meta { color: #646a72; font-size: 9.5pt; } table { width: 100%; border-collapse: collapse; } td, th { padding: 3px 7px; border-bottom: 1px solid #e3e0d7; text-align: left; }
th { font-size: 9pt; color: #646a72; } .num { text-align: right; font-variant-numeric: tabular-nums; white-space: nowrap; } .neg { color: #c2362f; } .pos { color: #18794e; }
.kpis { display: grid; grid-template-columns: repeat(4, 1fr); gap: 8px; } .kpi { border: 1px solid #e3e0d7; border-radius: 8px; padding: 8px 10px; } .kpi b { display: block; font-size: 15pt; }
.f { padding: 4px 0; border-bottom: 1px dashed #e3e0d7; } .foot { margin-top: 24px; font-size: 8.5pt; color: #646a72; border-top: 1px solid #e3e0d7; padding-top: 6px; }
h2, table, .kpis { break-inside: avoid; } tr { break-inside: avoid; }
</style></head><body>
""");
        sb.Append(CultureInfo.InvariantCulture, $"<h1>{H(h.Name)} 経営分析（{y.FiscalYear} 年度）</h1><div class=\"meta\">{H(h.Kind.Label())}・{(h.Beds > 0 ? $"{h.Beds} 床" : "無床")}・{H(h.Ownership.Label())}{(h.IsSample ? "・架空の病院（見本）" : "")}　／　比べる相手: {H(s.Scope.Label())}</div>");

        sb.Append("<h2>主な指標</h2><div class=\"kpis\">");
        foreach (var d in new[] { Indicators.OrdinaryBalance, Indicators.MedicalBalance, y.HasInpatient ? Indicators.BedOccupancy : Indicators.DailyOutpatients, Indicators.SalaryRatio })
        {
            var st = s.Peer(d);
            string cls = d.MeetsThreshold(st.Value) == false ? "neg" : "";
            sb.Append(CultureInfo.InvariantCulture, $"<div class=\"kpi\">{H(d.Name)}<b class=\"{cls}\">{d.Format(st.Value)}</b>{(st.HasPeers ? $"中央値 {d.Format(st.Median)}・{st.Rank}/{st.Count} 位" : "")}</div>");
        }
        sb.Append("</div>");

        sb.Append("<h2>分かったこと</h2>");
        foreach (var f in Diagnosis.Run(s.Data, h, y.FiscalYear, s.Scope))
            sb.Append(CultureInfo.InvariantCulture, $"<div class=\"f\"><b>{(f.Severity >= Severity.Warning ? "▲ " : "・")}{H(f.Title)}</b> {H(f.Detail)}</div>");

        sb.Append("<h2>指標の一覧</h2><table><tr><th>指標</th><th class=\"num\">値</th><th class=\"num\">中央値</th><th class=\"num\">順位</th><th>式</th></tr>");
        foreach (var d in Indicators.All)
        {
            var st = s.Peer(d);
            if (double.IsNaN(st.Value)) continue;
            sb.Append(CultureInfo.InvariantCulture, $"<tr><td>{H(d.Name)}</td><td class=\"num\">{d.Format(st.Value)}</td><td class=\"num\">{(st.HasPeers ? d.Format(st.Median) : "—")}</td><td class=\"num\">{(st.HasPeers ? $"{st.Rank}/{st.Count}" : "—")}</td><td style=\"font-size:8.5pt;color:#646a72\">{H(d.Formula)}</td></tr>");
        }
        sb.Append("</table>");

        sb.Append("<h2>損益の推移（円）</h2><table><tr><th></th>");
        foreach (var x in years) sb.Append(CultureInfo.InvariantCulture, $"<th class=\"num\">{x.FiscalYear}</th>");
        sb.Append("</tr>");
        void Row(string label, Func<HospitalYear, long> f)
        {
            sb.Append(CultureInfo.InvariantCulture, $"<tr><td>{H(label)}</td>");
            foreach (var x in years) { long v = f(x); sb.Append(CultureInfo.InvariantCulture, $"<td class=\"num{(v < 0 ? " neg" : "")}\">{Diagnosis.Money(v)}</td>"); }
            sb.Append("</tr>");
        }
        Row("医業収益", x => x.MedicalRevenue);
        Row("　入院収益", x => x.InpatientRevenue);
        Row("　外来収益", x => x.OutpatientRevenue);
        Row("医業費用", x => x.MedicalExpense);
        Row("　職員給与費", x => x.SalaryExpense);
        Row("　材料費", x => x.MaterialExpense);
        Row("医業損益", x => x.MedicalProfit);
        Row("経常損益", x => x.OrdinaryProfit);
        sb.Append("</table>");

        sb.Append(CultureInfo.InvariantCulture, $"<h2>損益分岐点</h2><p>変動費 {Diagnosis.Money(be.VariableCost)}（材料費と経費の {s.VariableOverheadShare:P0}）、固定費 {Diagnosis.Money(be.FixedCost)}、限界利益率 {be.MarginalRate:P1}。損益分岐点の医業収益は {Diagnosis.Money((long)be.BreakEvenRevenue)}、安全余裕率は {be.SafetyMargin:0.0}%。");
        if (y.HasInpatient) sb.Append(CultureInfo.InvariantCulture, $" 損益分岐点の病床利用率は {BreakEven.BreakEvenOccupancy(h, y, s.VariableOverheadShare):0.0}%。");
        sb.Append("</p>");
        if (SampleData.StoryOf(h.Id) is { } story) sb.Append(CultureInfo.InvariantCulture, $"<p class=\"meta\">見本の設定: {H(story)}</p>");
        sb.Append(CultureInfo.InvariantCulture, $"<div class=\"foot\">作成: HospitalScope ／ {DateTime.Now:yyyy年M月d日 HH:mm} ／ 指標の考え方は総務省「経営比較分析表」（病院事業）に合わせています。</div></body></html>");
        return sb.ToString();
    }
}
