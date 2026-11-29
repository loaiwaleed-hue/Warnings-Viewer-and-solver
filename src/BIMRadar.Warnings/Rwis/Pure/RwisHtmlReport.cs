using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace BIMRadar.Warnings.Rwis.Pure
{
    /// <summary>
    /// The self-contained HTML health report (no external scripts, fonts or images; inline CSS and SVG). Pure code, no Revit types.
    /// Every text that comes from the model or the workbook is HTML-escaped.
    /// </summary>
    internal static class RwisHtmlReport
    {
        private static readonly CultureInfo IC = CultureInfo.InvariantCulture;

        public const string FirstRunText = "First run &ndash; progress appears from the next run.";

        /// <summary>HTML-escapes &amp; &lt; &gt; " and '.</summary>
        public static string Esc(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            var sb = new StringBuilder(s.Length + 8);
            foreach (char ch in s)
            {
                switch (ch)
                {
                    case '&': sb.Append("&amp;"); break;
                    case '<': sb.Append("&lt;"); break;
                    case '>': sb.Append("&gt;"); break;
                    case '"': sb.Append("&quot;"); break;
                    case '\'': sb.Append("&#39;"); break;
                    default:
                        if (ch < 32 && ch != '\t' && ch != '\n' && ch != '\r') break;   // control characters are not valid in HTML
                        sb.Append(ch);
                        break;
                }
            }
            return sb.ToString();
        }

        private static string Num(double v)
        {
            return Math.Abs(v - Math.Round(v)) < 1e-9 ? ((long)Math.Round(v)).ToString(IC) : v.ToString("0.0", IC);
        }

        /// <summary>
        /// Change cell of the progress table: arrow up / down, the signed difference, class "good" (green) or "bad" (red) depending on whether
        /// the change is an improvement, class "same" when nothing changed.
        /// </summary>
        public static string DeltaCell(double previous, double current, bool lowerIsBetter)
        {
            double diff = Math.Round(current - previous, 1);
            if (Math.Abs(diff) < 1e-9) return "<span class=\"d same\">&#9644; no change</span>";
            bool improved = (diff < 0) == lowerIsBetter;
            string arrow = diff > 0 ? "&#9650;" : "&#9660;";
            string sign = diff > 0 ? "+" : "-";
            return "<span class=\"d " + (improved ? "good" : "bad") + "\">" + arrow + " " + sign + Num(Math.Abs(diff)) + "</span>";
        }

        /// <summary>The warning types to fix first: open warnings grouped by type and severity, most severe first, then the highest count.</summary>
        public static List<TopType> TopTypes(RwisReportData d, int take)
        {
            return d.OpenWarnings
                .GroupBy(w => w.Type + "\u0001" + w.Severity + "\u0001" + w.Text)
                .Select(g => new TopType { Type = g.First().Type, Severity = g.First().Severity, Text = g.First().Text, Count = g.Count(), Fix = g.Select(x => x.RecommendedFix).FirstOrDefault(x => !string.IsNullOrEmpty(x)) ?? "" })
                .OrderByDescending(t => RwisSeverity.Rank(t.Severity)).ThenByDescending(t => t.Count).ThenBy(t => t.Text, StringComparer.Ordinal)
                .Take(take).ToList();
        }

        internal sealed class TopType
        {
            public string Type = "", Severity = "", Text = "", Fix = "";
            public int Count;
        }

        /// <summary>User -> number of changes (change log, newest users' names as written), most changes first.</summary>
        public static List<KeyValuePair<string, int>> UserCounts(RwisReportData d)
        {
            return d.Changes.GroupBy(c => c.User).Select(g => new KeyValuePair<string, int>(g.Key, g.Count()))
                .OrderByDescending(kv => kv.Value).ThenBy(kv => kv.Key, StringComparer.Ordinal).ToList();
        }

        public static string Build(RwisReportData d)
        {
            var sb = new StringBuilder(64 * 1024);
            sb.Append("<!DOCTYPE html>\n<html lang=\"en\"><head><meta charset=\"utf-8\">");
            sb.Append("<meta name=\"viewport\" content=\"width=device-width, initial-scale=1\">");
            sb.Append("<title>BIMRadar Warnings Manager - ").Append(Esc(d.Model)).Append("</title>");
            sb.Append("<style>").Append(Css).Append("</style></head><body><div class=\"page\">\n");

            // header
            sb.Append("<header><div class=\"brand\">BIMRadar Warnings Manager</div>");
            sb.Append("<h1>Warnings health report</h1>");
            sb.Append("<div class=\"meta\"><span>Model: <b>").Append(Esc(d.Model)).Append("</b></span><span>Date: ").Append(Esc(d.Generated)).Append("</span><span>User: ").Append(Esc(d.User)).Append("</span></div></header>\n");

            Conclusion(sb, d);
            Progress(sb, d);
            WhoSolvedWhat(sb, d);
            OpenTables(sb, d);

            sb.Append("<footer>Generated by BIMRadar Warnings Manager. Same data as the Excel report (RWIS_Summary, All_Warnings, Snapshot_Log, BIMRadar_Change_Log).</footer>");
            sb.Append("</div></body></html>\n");
            return sb.ToString();
        }

        private static void Conclusion(StringBuilder sb, RwisReportData d)
        {
            double health = d.Health;
            int open = d.OpenWarnings.Count();
            sb.Append("<section class=\"conclusion\"><h2>Conclusion</h2><div class=\"score-row\">");
            sb.Append("<div class=\"score ").Append(RwisHealth.VerdictClass(health)).Append("\"><div class=\"num\">").Append(Num(health)).Append("</div><div class=\"lbl\">Health score (100 = clean)</div></div>");
            sb.Append("<div class=\"verdict\"><div class=\"v ").Append(RwisHealth.VerdictClass(health)).Append("\">").Append(Esc(RwisHealth.Verdict(health))).Append("</div>");
            sb.Append("<div class=\"sub\">").Append(open).Append(open == 1 ? " warning is open." : " warnings are open.").Append(" Good = 85 or more, needs attention = 60 to 85, poor = below 60.</div></div>");
            sb.Append("</div>");

            sb.Append("<div class=\"chips\">");
            foreach (string sv in RwisSeverity.Order)
                sb.Append("<span class=\"chip sev-").Append(sv.ToLowerInvariant()).Append("\"><b>").Append(d.CountOpen(sv)).Append("</b> ").Append(sv).Append("</span>");
            sb.Append("</div>");

            sb.Append("<h3>Fix these first</h3>");
            List<TopType> top = TopTypes(d, 5);
            if (top.Count == 0)
            {
                sb.Append("<p class=\"muted\">No open warnings.</p>");
            }
            else
            {
                sb.Append("<table><thead><tr><th>#</th><th>Severity</th><th>Warning</th><th class=\"r\">Open</th><th>Recommended fix</th></tr></thead><tbody>");
                int n = 0;
                foreach (TopType t in top)
                {
                    n++;
                    sb.Append("<tr><td>").Append(n).Append("</td><td>").Append(SevBadge(t.Severity)).Append("</td><td>").Append(Esc(t.Text));
                    if (t.Type.Length > 0) sb.Append("<div class=\"muted\">").Append(Esc(t.Type)).Append("</div>");
                    sb.Append("</td><td class=\"r\">").Append(t.Count).Append("</td><td>").Append(Esc(t.Fix)).Append("</td></tr>");
                }
                sb.Append("</tbody></table>");
            }
            sb.Append("</section>\n");
        }

        private static string SevBadge(string sev)
        {
            return "<span class=\"badge sev-" + Esc((sev ?? "").ToLowerInvariant()) + "\">" + Esc(sev) + "</span>";
        }

        private static void Progress(StringBuilder sb, RwisReportData d)
        {
            sb.Append("<section><h2>Progress since the last run</h2>");
            int n = d.Snapshots.Count;
            if (n < 2)
            {
                sb.Append("<p class=\"muted\">").Append(FirstRunText).Append("</p></section>\n");
                return;
            }
            RwisReportSnapshot prev = d.Snapshots[n - 2], cur = d.Snapshots[n - 1];
            sb.Append("<p class=\"muted\">Last run ").Append(Esc(cur.Date)).Append(" compared with the run before (").Append(Esc(prev.Date)).Append(").</p>");
            sb.Append("<table class=\"delta\"><thead><tr><th>Measure</th><th class=\"r\">Before</th><th class=\"r\">Now</th><th>Change</th></tr></thead><tbody>");
            DeltaRow(sb, "Warnings in the model", prev.Total, cur.Total, true);
            DeltaRow(sb, "Open warnings", prev.Open, cur.Open, true);
            DeltaRow(sb, "Open CRITICAL", prev.Critical, cur.Critical, true);
            DeltaRow(sb, "Open HIGH", prev.High, cur.High, true);
            DeltaRow(sb, "Health score", prev.Health, cur.Health, false);
            sb.Append("</tbody></table>");

            sb.Append("<div class=\"chips\">");
            sb.Append("<span class=\"chip\"><b>").Append(cur.New).Append("</b> new in the latest run</span>");
            sb.Append("<span class=\"chip\"><b>").Append(cur.SolvedByTool).Append("</b> solved by BIMRadar</span>");
            sb.Append("<span class=\"chip\"><b>").Append(cur.SolvedOutside).Append("</b> solved outside BIMRadar</span>");
            sb.Append("<span class=\"chip\"><b>").Append(d.ReopenedLatest).Append("</b> re-opened</span>");
            sb.Append("</div>");

            sb.Append("<div class=\"charts\">");
            sb.Append(LineChart("Open warnings per run", d.Snapshots.Select(s => (double)s.Open).ToList(), d.Snapshots.Select(s => s.Date).ToList(), "#2563eb", false));
            sb.Append(LineChart("Health score per run", d.Snapshots.Select(s => s.Health).ToList(), d.Snapshots.Select(s => s.Date).ToList(), "#15803d", true));
            sb.Append("</div></section>\n");
        }

        private static void DeltaRow(StringBuilder sb, string label, double before, double now, bool lowerIsBetter)
        {
            sb.Append("<tr><td>").Append(Esc(label)).Append("</td><td class=\"r\">").Append(Num(before)).Append("</td><td class=\"r\">").Append(Num(now)).Append("</td><td>")
              .Append(DeltaCell(before, now, lowerIsBetter)).Append("</td></tr>");
        }

        /// <summary>Inline SVG line chart (one series, one y-axis). The health chart uses the fixed range 0-100.</summary>
        public static string LineChart(string title, IList<double> values, IList<string> labels, string color, bool fixed100)
        {
            const double W = 480, H = 190, L = 42, R = 16, T = 14, B = 34;
            int n = values.Count;
            double max = fixed100 ? 100 : Math.Max(1, values.Max());
            if (!fixed100) max = Math.Ceiling(max * 1.1);
            double pw = W - L - R, ph = H - T - B;
            Func<int, double> X = i => n <= 1 ? L + pw / 2 : L + pw * i / (n - 1);
            Func<double, double> Y = v => T + ph - ph * Math.Max(0, Math.Min(max, v)) / max;

            var sb = new StringBuilder();
            sb.Append("<figure class=\"chart\"><figcaption>").Append(Esc(title)).Append("</figcaption>");
            sb.Append("<svg viewBox=\"0 0 ").Append(Num(W)).Append(' ').Append(Num(H)).Append("\" role=\"img\" aria-label=\"").Append(Esc(title)).Append("\" xmlns=\"http://www.w3.org/2000/svg\">");
            foreach (double g in new double[] { 0, max / 2, max })
            {
                double y = Y(g);
                sb.Append("<line x1=\"").Append(Num(L)).Append("\" x2=\"").Append(Num(W - R)).Append("\" y1=\"").Append(y.ToString("0.#", IC)).Append("\" y2=\"").Append(y.ToString("0.#", IC)).Append("\" stroke=\"#e2e8f0\" stroke-width=\"1\"/>");
                sb.Append("<text x=\"").Append(Num(L - 6)).Append("\" y=\"").Append((y + 4).ToString("0.#", IC)).Append("\" text-anchor=\"end\" font-size=\"11\" fill=\"#475569\">").Append(Num(g)).Append("</text>");
            }
            var pts = new List<string>();
            for (int i = 0; i < n; i++) pts.Add(X(i).ToString("0.#", IC) + "," + Y(values[i]).ToString("0.#", IC));
            if (n > 1) sb.Append("<polyline fill=\"none\" stroke=\"").Append(color).Append("\" stroke-width=\"2\" stroke-linejoin=\"round\" points=\"").Append(string.Join(" ", pts.ToArray())).Append("\"/>");
            for (int i = 0; i < n; i++)
            {
                sb.Append("<circle cx=\"").Append(X(i).ToString("0.#", IC)).Append("\" cy=\"").Append(Y(values[i]).ToString("0.#", IC)).Append("\" r=\"4\" fill=\"").Append(color).Append("\" stroke=\"#ffffff\" stroke-width=\"2\"><title>")
                  .Append(Esc(labels[i])).Append(": ").Append(Num(values[i])).Append("</title></circle>");
            }
            // end label (the latest value) and the first / last run date
            sb.Append("<text x=\"").Append(X(n - 1).ToString("0.#", IC)).Append("\" y=\"").Append((Y(values[n - 1]) - 9).ToString("0.#", IC)).Append("\" text-anchor=\"end\" font-size=\"12\" font-weight=\"600\" fill=\"#0f172a\">").Append(Num(values[n - 1])).Append("</text>");
            sb.Append("<text x=\"").Append(Num(L)).Append("\" y=\"").Append(Num(H - 10)).Append("\" font-size=\"11\" fill=\"#475569\">").Append(Esc(labels[0])).Append("</text>");
            if (n > 1) sb.Append("<text x=\"").Append(Num(W - R)).Append("\" y=\"").Append(Num(H - 10)).Append("\" text-anchor=\"end\" font-size=\"11\" fill=\"#475569\">").Append(Esc(labels[n - 1])).Append("</text>");
            sb.Append("</svg></figure>");
            return sb.ToString();
        }

        private static void WhoSolvedWhat(StringBuilder sb, RwisReportData d)
        {
            sb.Append("<section><h2>Who solved what</h2>");
            List<KeyValuePair<string, int>> users = UserCounts(d);
            int outside = d.Warnings.Count(w => w.Status == RwisNames.StatusSolvedOutside);
            if (users.Count == 0 && outside == 0)
            {
                sb.Append("<p class=\"muted\">No changes recorded yet.</p></section>\n");
                return;
            }
            sb.Append("<table><thead><tr><th>User</th><th class=\"r\">Changes made by BIMRadar</th></tr></thead><tbody>");
            foreach (KeyValuePair<string, int> kv in users)
                sb.Append("<tr><td>").Append(Esc(kv.Key)).Append("</td><td class=\"r\">").Append(kv.Value).Append("</td></tr>");
            sb.Append("<tr class=\"muted-row\"><td>Outside BIMRadar (manual or other change)</td><td class=\"r\">").Append(outside).Append("</td></tr>");
            sb.Append("</tbody></table>");

            if (d.Changes.Count > 0)
            {
                sb.Append("<h3>Latest changes</h3><table><thead><tr><th>Date</th><th>User</th><th>Warning</th><th>What changed</th><th>Deleted element IDs</th></tr></thead><tbody>");
                foreach (RwisReportChange c in d.Changes.OrderByDescending(x => x.Date, StringComparer.Ordinal).Take(20))
                {
                    sb.Append("<tr").Append(c.DeletedIds.Length > 0 ? " class=\"deleted\"" : "").Append("><td class=\"nowrap\">").Append(Esc(c.Date)).Append("</td><td>").Append(Esc(c.User)).Append("</td><td>")
                      .Append(Esc(c.WarningId)).Append("<div class=\"muted\">").Append(Esc(c.Type)).Append("</div></td><td>").Append(Esc(c.What)).Append("</td><td>").Append(Esc(c.DeletedIds)).Append("</td></tr>");
                }
                sb.Append("</tbody></table>");
            }
            sb.Append("</section>\n");
        }

        private static void OpenTables(StringBuilder sb, RwisReportData d)
        {
            sb.Append("<section><h2>Open warnings</h2>");
            List<RwisReportWarning> open = d.OpenWarnings.ToList();
            if (open.Count == 0) sb.Append("<p class=\"muted\">No open warnings.</p>");
            foreach (string sv in RwisSeverity.Order)
            {
                List<RwisReportWarning> rows = open.Where(w => w.Severity == sv).OrderByDescending(w => w.Criticality).ThenBy(w => w.Text, StringComparer.Ordinal).ThenBy(w => w.Id, StringComparer.Ordinal).ToList();
                if (rows.Count == 0) continue;
                sb.Append("<details class=\"sev-block\"").Append(sv == "CRITICAL" || sv == "HIGH" ? " open" : "").Append("><summary>").Append(SevBadge(sv)).Append(" <b>").Append(rows.Count).Append("</b> open</summary>");
                sb.Append("<table><thead><tr><th>ID</th><th>Warning</th><th>Element</th><th>Level</th><th>Status</th><th>Tool can fix</th></tr></thead><tbody>");
                foreach (RwisReportWarning w in rows)
                    sb.Append("<tr><td class=\"nowrap\">").Append(Esc(w.Id)).Append("</td><td>").Append(Esc(w.Text)).Append("<div class=\"muted\">").Append(Esc(w.Type)).Append("</div></td><td>").Append(Esc(w.ElementId))
                      .Append("</td><td>").Append(Esc(w.Level)).Append("</td><td>").Append(Esc(w.Status)).Append("</td><td>").Append(Esc(w.CanFix)).Append("</td></tr>");
                sb.Append("</tbody></table></details>");
            }
            sb.Append("</section>\n");
        }

        private const string Css =
            "*{box-sizing:border-box}body{margin:0;background:#f1f5f9;color:#0f172a;font:14px/1.45 'Segoe UI',Arial,sans-serif}" +
            ".page{max-width:1080px;margin:0 auto;padding:24px 20px 40px}" +
            "header{border-bottom:3px solid #dc2626;padding-bottom:12px;margin-bottom:18px}.brand{font-size:12px;letter-spacing:.08em;text-transform:uppercase;color:#dc2626;font-weight:700}" +
            "h1{margin:2px 0 6px;font-size:26px}h2{font-size:18px;margin:0 0 10px}h3{font-size:15px;margin:16px 0 6px}.meta span{margin-right:18px;color:#475569}" +
            "section{background:#fff;border:1px solid #e2e8f0;border-radius:8px;padding:16px 18px;margin-bottom:16px}" +
            "table{border-collapse:collapse;width:100%;margin:6px 0}th,td{text-align:left;vertical-align:top;padding:5px 8px;border-bottom:1px solid #e2e8f0}th{background:#f8fafc;font-size:12px;color:#475569}" +
            ".r{text-align:right}.nowrap{white-space:nowrap}.muted{color:#64748b;font-size:12px}.muted-row td{color:#64748b}" +
            ".score-row{display:flex;gap:20px;align-items:center;margin-bottom:10px}.score{border-radius:10px;padding:10px 20px;text-align:center;min-width:170px;border:2px solid}" +
            ".score .num{font-size:40px;font-weight:700;line-height:1}.score .lbl{font-size:11px}" +
            ".score.good,.v.good{border-color:#15803d;color:#15803d}.score.warn,.v.warn{border-color:#b45309;color:#b45309}.score.bad,.v.bad{border-color:#b91c1c;color:#b91c1c}" +
            ".v{font-size:22px;font-weight:700}.sub{color:#475569}" +
            ".chips{margin:8px 0}.chip{display:inline-block;border:1px solid #cbd5e1;border-radius:14px;padding:2px 10px;margin:0 6px 6px 0;background:#f8fafc}" +
            ".badge{display:inline-block;border-radius:4px;padding:1px 8px;font-size:12px;font-weight:600;color:#fff}" +
            ".sev-critical.badge{background:#b91c1c}.sev-high.badge{background:#c2410c}.sev-medium.badge{background:#a16207}.sev-low.badge{background:#15803d}" +
            ".chip.sev-critical{border-color:#b91c1c}.chip.sev-high{border-color:#c2410c}.chip.sev-medium{border-color:#a16207}.chip.sev-low{border-color:#15803d}" +
            ".d{font-weight:700}.d.good{color:#15803d}.d.bad{color:#b91c1c}.d.same{color:#64748b;font-weight:400}" +
            ".delta{max-width:560px}.charts{display:flex;flex-wrap:wrap;gap:16px}.chart{margin:0;flex:1 1 400px}.chart figcaption{font-weight:600;margin-bottom:2px}.chart svg{width:100%;height:auto}" +
            "tr.deleted td{background:#fee2e2}details.sev-block{margin:8px 0}details summary{cursor:pointer;padding:4px 0}" +
            "footer{color:#64748b;font-size:12px;margin-top:10px}" +
            "@media print{body{background:#fff}.page{max-width:none;padding:0}section{border:0;padding:0;break-inside:auto}tr{break-inside:avoid}.score,.badge,tr.deleted td{-webkit-print-color-adjust:exact;print-color-adjust:exact}}";
    }
}
