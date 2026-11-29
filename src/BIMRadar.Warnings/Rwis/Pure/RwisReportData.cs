using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace BIMRadar.Warnings.Rwis.Pure
{
    /// <summary>One warning of the report (a row of All_Warnings).</summary>
    public sealed class RwisReportWarning
    {
        public string Id = "", Severity = "", Status = "", Type = "", Text = "", ElementId = "", Level = "", RecommendedFix = "", CanFix = "", SolvedBy = "", Changed = "", LastSeen = "";
        public double Criticality;
    }

    /// <summary>One row of the snapshot log (one run).</summary>
    public sealed class RwisReportSnapshot
    {
        public string Date = "", Action = "";
        public int Total, New, Seen, SolvedByTool, SolvedOutside, Open, Critical, High, Medium, Low;
        public double Health;
    }

    /// <summary>One row of the change log.</summary>
    public sealed class RwisReportChange
    {
        public string Date = "", User = "", WarningId = "", Severity = "", Type = "", What = "", DeletedIds = "";
    }

    /// <summary>Everything the HTML health report shows. Filled from the same workbook the Excel report is written to; no Revit types.</summary>
    public sealed class RwisReportData
    {
        public string Model = "", User = "", Generated = "";
        public List<RwisReportWarning> Warnings = new List<RwisReportWarning>();
        public List<RwisReportSnapshot> Snapshots = new List<RwisReportSnapshot>();
        public List<RwisReportChange> Changes = new List<RwisReportChange>();

        /// <summary>Warnings of the latest run that came back (status RE-OPENED, came back in the latest run).</summary>
        public int ReopenedLatest;

        /// <summary>Open (not solved) warnings.</summary>
        public IEnumerable<RwisReportWarning> OpenWarnings
        {
            get { return Warnings.Where(w => !(w.Status ?? "").StartsWith("SOLVED", StringComparison.Ordinal)); }
        }

        public int CountOpen(string severity)
        {
            return OpenWarnings.Count(w => w.Severity == severity);
        }

        /// <summary>Health score: the last snapshot, else computed from the open warnings (same formula).</summary>
        public double Health
        {
            get
            {
                if (Snapshots.Count > 0) return Snapshots[Snapshots.Count - 1].Health;
                return RwisHealth.Score(CountOpen("CRITICAL"), CountOpen("HIGH"), CountOpen("MEDIUM"), CountOpen("LOW"));
            }
        }

        /// <summary>Fills the data from the sheets of a loaded report workbook (XlsxIO.ReadXlsx). Old (AICon) and new (BIMRadar) names are both understood.</summary>
        public static RwisReportData FromWorkbook(Dictionary<string, List<string[]>> wb, string model, string user, string generated)
        {
            var d = new RwisReportData();
            d.Model = model ?? "";
            d.User = user ?? "";
            d.Generated = generated ?? "";
            if (wb == null) return d;

            // ---- All_Warnings
            if (wb.ContainsKey("All_Warnings") && wb["All_Warnings"].Count > 1)
            {
                string[] h = wb["All_Warnings"][0];
                int cId = Col(h, "Warning_ID"), cSev = Col(h, "Severity"), cCrit = Col(h, "Criticality_Score"), cStat = Col(h, "Status"), cBy = Col(h, "Solved_By"),
                    cChg = Col(h, "What_BIMRadar_Changed", "What_AICon_Changed"), cType = Col(h, "Warning_Type"), cText = Col(h, "Warning_Text"), cE1 = Col(h, "Element_ID_1"),
                    cL1 = Col(h, "Level_1"), cFix = Col(h, "RWIS_Recommended_Fix"), cCan = Col(h, "Can_BIMRadar_Fix", "Can_AICon_Fix"), cLast = Col(h, "Last_Seen"), cModel = Col(h, "Model");
                foreach (string[] r in wb["All_Warnings"].Skip(1))
                {
                    if (XlsxIO.C(r, cId).Length == 0 && XlsxIO.C(r, cText).Length == 0) continue;
                    string m = XlsxIO.C(r, cModel);
                    if (m.Length > 0 && d.Model.Length > 0 && m != d.Model) continue;
                    var w = new RwisReportWarning();
                    w.Id = XlsxIO.C(r, cId); w.Severity = XlsxIO.C(r, cSev); w.Status = RwisNames.MapStatus(XlsxIO.C(r, cStat)); w.Type = XlsxIO.C(r, cType);
                    w.Text = XlsxIO.C(r, cText); w.ElementId = XlsxIO.C(r, cE1); w.Level = XlsxIO.C(r, cL1); w.RecommendedFix = XlsxIO.C(r, cFix);
                    w.CanFix = XlsxIO.C(r, cCan); w.SolvedBy = RwisNames.MapSolvedBy(XlsxIO.C(r, cBy)); w.Changed = XlsxIO.C(r, cChg); w.LastSeen = XlsxIO.C(r, cLast);
                    w.Criticality = XlsxIO.ToNum(XlsxIO.C(r, cCrit));
                    d.Warnings.Add(w);
                }
            }

            // ---- Snapshot_Log (by header name; the old and the new header texts)
            if (wb.ContainsKey("Snapshot_Log") && wb["Snapshot_Log"].Count > 1)
            {
                string[] h = wb["Snapshot_Log"][0];
                int cDate = Col(h, "Run_Date_Time"), cAct = Col(h, "Action"), cModel = Col(h, "Model"), cTot = Col(h, "Warnings_In_Model"), cNew = Col(h, "New_This_Run"),
                    cSeen = Col(h, "Seen_Before"), cTool = Col(h, "Solved_By_BIMRadar_This_Run", "Solved_By_AICon_This_Run"),
                    cOut = Col(h, "Solved_Outside_BIMRadar_Since_Last_Run", "Solved_Outside_AICon_Since_Last_Run"), cOpen = Col(h, "Open_After_Run"),
                    cC = Col(h, "Open_CRITICAL"), cH = Col(h, "Open_HIGH"), cM = Col(h, "Open_MEDIUM"), cL = Col(h, "Open_LOW"), cHealth = Col(h, "Health_Score");
                foreach (string[] r in wb["Snapshot_Log"].Skip(1))
                {
                    if (XlsxIO.C(r, cDate).Length == 0) continue;
                    string m = XlsxIO.C(r, cModel);
                    if (m.Length > 0 && d.Model.Length > 0 && m != d.Model) continue;
                    var s = new RwisReportSnapshot();
                    s.Date = XlsxIO.C(r, cDate); s.Action = XlsxIO.C(r, cAct);
                    s.Total = Int(XlsxIO.C(r, cTot)); s.New = Int(XlsxIO.C(r, cNew)); s.Seen = Int(XlsxIO.C(r, cSeen));
                    s.SolvedByTool = Int(XlsxIO.C(r, cTool)); s.SolvedOutside = Int(XlsxIO.C(r, cOut)); s.Open = Int(XlsxIO.C(r, cOpen));
                    s.Critical = Int(XlsxIO.C(r, cC)); s.High = Int(XlsxIO.C(r, cH)); s.Medium = Int(XlsxIO.C(r, cM)); s.Low = Int(XlsxIO.C(r, cL));
                    s.Health = XlsxIO.ToNum(XlsxIO.C(r, cHealth));
                    d.Snapshots.Add(s);
                }
            }

            // ---- change log (new or old sheet name)
            List<string[]> log = RwisNames.FindChangeLog(wb);
            if (log != null)
            {
                string[] h = log[0];
                int cDate = Col(h, "Date_Time"), cUser = Col(h, "Changed_By"), cId = Col(h, "Warning_ID"), cSev = Col(h, "Severity"), cType = Col(h, "Warning_Type"),
                    cWhat = Col(h, "What_BIMRadar_Changed", "What_AICon_Changed"), cDel = Col(h, "Deleted_Element_IDs"), cModel = Col(h, "Model");
                var byId = new Dictionary<string, RwisReportWarning>();
                foreach (RwisReportWarning w in d.Warnings) if (w.Id.Length > 0) byId[w.Id] = w;
                foreach (string[] r in log.Skip(1))
                {
                    if (XlsxIO.C(r, cDate).Length == 0) continue;
                    string m = XlsxIO.C(r, cModel);
                    if (m.Length > 0 && d.Model.Length > 0 && m != d.Model) continue;
                    var c = new RwisReportChange();
                    c.Date = XlsxIO.C(r, cDate); c.WarningId = XlsxIO.C(r, cId); c.Severity = XlsxIO.C(r, cSev); c.Type = XlsxIO.C(r, cType);
                    c.What = XlsxIO.C(r, cWhat); c.DeletedIds = XlsxIO.C(r, cDel);
                    c.User = XlsxIO.C(r, cUser).Trim();
                    if (c.User.Length == 0 && byId.ContainsKey(c.WarningId)) c.User = UserOfSolvedBy(byId[c.WarningId].SolvedBy);
                    if (c.User.Length == 0) c.User = "(not recorded)";
                    d.Changes.Add(c);
                }
            }

            // ---- re-opened in the latest run
            if (d.Snapshots.Count > 0)
            {
                string marker = RwisNames.CameBackText + d.Snapshots[d.Snapshots.Count - 1].Date;
                d.ReopenedLatest = d.Warnings.Count(w => w.Status == "RE-OPENED" && w.Changed.IndexOf(marker, StringComparison.Ordinal) >= 0);
            }
            return d;
        }

        /// <summary>"BIMRadar - Anna" -> "Anna"; other texts (e.g. "AICon") are kept; "" stays "".</summary>
        public static string UserOfSolvedBy(string solvedBy)
        {
            string s = (solvedBy ?? "").Trim();
            if (s.StartsWith(RwisNames.SolvedByPrefix, StringComparison.Ordinal)) s = s.Substring(RwisNames.SolvedByPrefix.Length).Trim();
            return s;
        }

        private static int Col(string[] header, params string[] names)
        {
            foreach (string n in names)
            {
                int i = Array.IndexOf(header, n);
                if (i >= 0) return i;
            }
            return -1;
        }

        private static int Int(string s)
        {
            return (int)Math.Round(XlsxIO.ToNum(s));
        }
    }
}
