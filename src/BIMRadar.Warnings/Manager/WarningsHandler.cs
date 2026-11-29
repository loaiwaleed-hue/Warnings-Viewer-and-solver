using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using BIMRadar.Warnings.Rwis;
using BIMRadar.Warnings.Rwis.Pure;

namespace BIMRadar.Warnings.Manager
{
    /// <summary>
    /// All Revit work of the Warnings window. The form fills the request fields and raises the ExternalEvent; Execute runs in a valid
    /// Revit API context, catches every exception (shown in the window status line) and hands the result back to the form.
    /// </summary>
    internal sealed class WarningsHandler : IExternalEventHandler
    {
        public const string ActRefresh = "Refresh";
        public const string ActOpen = "Open";                 // open the type's EXISTING WRN view (creates nothing)
        public const string ActCreate = "Create";             // "Create 3D view" for the selected types
        public const string ActCreateAll = "CreateAll";       // "Create 3D views for all" (the filtered list)
        public const string ActExcel = "Excel";               // "Export Excel report" (report-only run)
        public const string ActHtml = "Html";                 // "Export HTML report"
        public const string ActSolve = "Solve";
        public const string ActSolveAll = "SolveAll";

        public WarningsForm Form;

        // ---- request, set by the form just before Raise ----
        public string Request = ActRefresh;
        public string Key;                       // warning type (warning text) for Open / Solve
        public List<string> Keys;                // warning types for Create
        public bool UnpinToFix;
        public bool SkipConfirmation;
        public string SeverityChoice = "All";    // for Solve all: the same filter as the list
        public string Contains = "";
        public string ReportFolder;              // T9: folder chosen in the window for an export; null = the remembered folder of the model

        private bool OpenFailed;                 // the HTML report was written but could not be opened (reported as an error)

        // T9: the report folder of this run (every run that writes the report uses the same folder as the exports of the model)
        private string FolderFor(UIApplication app)
        {
            if (!string.IsNullOrEmpty(ReportFolder)) return ReportFolder;
            try { return RwisReportFolders.ForModel(app.ActiveUIDocument.Document.Title); }
            catch (Exception) { return RwisReportFolders.DefaultFolder(); }
        }

        public string GetName()
        {
            return "BIMRadar Warnings Manager";
        }

        public void Execute(UIApplication app)
        {
            WarningsForm f = Form;
            if (f == null || f.IsDisposed) return;
            string req = Request, key = Key;
            string status = "", title = null;
            bool error = false;
            OpenFailed = false;
            List<RwisGroupInfo> groups = null;
            try
            {
                UIDocument uidoc = app.ActiveUIDocument;
                if (uidoc == null)
                {
                    f.Finish("Open a Revit project first.", true, null, null, null);
                    return;
                }
                Document doc = uidoc.Document;
                title = doc.Title;
                if (req != ActRefresh && f.ListDocTitle != title)
                {
                    status = "The list shows another model (" + f.ListDocTitle + "). Click Refresh first.";
                    error = true;
                }
                else if (req == ActRefresh)
                {
                    groups = RwisEngine.Scan(app);
                    status = groups.Count + " warning type(s), " + groups.Sum(g => g.Count) + " warning(s) in " + title + ".";
                }
                else if (req == ActOpen)
                {
                    status = OpenExisting(uidoc, doc, key);
                }
                else if (req == ActCreate || req == ActCreateAll || req == ActExcel || req == ActHtml)
                {
                    try
                    {
                        if (req == ActCreate) status = CreateViews(app, doc, Keys);
                        else if (req == ActCreateAll) status = CreateAllViews(app);
                        else if (req == ActExcel) status = ExportExcel(app);
                        else status = ExportHtml(app, doc);
                    }
                    catch (Exception ex4)
                    {
                        status = (req == ActHtml ? "HTML report failed: " : req == ActExcel ? "Excel report failed: " : "Creating the 3D view(s) failed: ") + ex4.Message;
                        error = true;
                    }
                }
                else if (req == ActSolve || req == ActSolveAll)
                {
                    try
                    {
                        status = req == ActSolve ? SolveType(app, uidoc, doc, key) : SolveAll(app);
                    }
                    catch (Exception ex)
                    {
                        status = "Solve failed: " + ex.Message + " (the run was rolled back)";
                        error = true;
                    }
                    try
                    {
                        groups = RwisEngine.Scan(app);   // the list follows the model after every solve
                    }
                    catch (Exception ex2)
                    {
                        status += "  |  The list could not be refreshed: " + ex2.Message;
                        error = true;
                    }
                }
            }
            catch (Exception ex3)
            {
                status = "Error: " + ex3.Message;
                error = true;
            }
            if (OpenFailed) error = true;
            try
            {
                f.Finish(status, error, groups, title, key);
            }
            catch (Exception)
            {
                // never crash Revit
            }
        }

        // Selecting a row: show the type's WRN view when it exists. Reads only: no transaction, no view is created.
        private string OpenExisting(UIDocument uidoc, Document doc, string key)
        {
            if (string.IsNullOrEmpty(key)) return "Select a warning type first.";
            View3D v = RwisEngine.FindWrnView(doc, key);
            if (v == null) return "No view yet - click Create 3D view";
            try
            {
                if (!doc.ActiveView.Id.Equals(v.Id)) uidoc.ActiveView = v;
            }
            catch (Exception)
            {
                try { uidoc.RequestViewChange(v); } catch (Exception) { }
            }
            return "Opened view: " + v.Name;
        }

        // v7 action 1 for the selected types: the WRN 3D view of each is created / re-used, coloured (delete = magenta). No report, no other view is touched.
        private string CreateViews(UIApplication app, Document doc, List<string> keys)
        {
            if (keys == null || keys.Count == 0) return "Select a warning type first.";
            var o = new RwisOptions();
            o.Action = 1;
            o.GroupKeys = new List<string>(keys);
            o.SkipReport = true;
            o.ReportFolder = FolderFor(app);
            string text = RwisEngine.Run(app, o);
            string note = NoteOf(text);
            int have = 0;
            foreach (string k in keys) if (RwisEngine.FindWrnView(doc, k) != null) have++;
            string head = have == 0 ? "No WRN 3D view was created (no 3D view type in this project?)." : have == 1 && keys.Count == 1 ? "3D view ready: " + RwisEngine.FindWrnView(doc, keys[0]).Name : have + " 3D view(s) created or updated.";
            return head + (note.Length > 0 ? "  |  " + note : "");
        }

        // The old "Review Warnings" button (v7 action 1) for the filtered list.
        private string CreateAllViews(UIApplication app)
        {
            var o = new RwisOptions();
            o.Action = 1;
            o.Severities = RwisSeverity.Parse(SeverityChoice);
            o.Contains = Contains ?? "";
            o.SkipReport = true;
            o.ReportFolder = FolderFor(app);
            string text = RwisEngine.Run(app, o);
            string note = NoteOf(text);
            string types = ValueOf(text, "Number of warning types:");
            return "3D views created or updated for " + (types.Length > 0 ? types : "0") + " warning type(s)." + (note.Length > 0 ? "  |  " + note : "");
        }

        // The old "Warnings Report" button: collect, classify and update the Excel report only (no views, no model change).
        private string RunReportOnly(UIApplication app, out string text)
        {
            var o = new RwisOptions();
            o.ReportFolder = FolderFor(app);
            o.Action = 1;
            o.Skip3DViews = true;
            o.ReportOnly = true;
            text = RwisEngine.Run(app, o);
            return RwisSummary.Condense(text, RwisEngine.TypesMarker);
        }

        private string ExportExcel(UIApplication app)
        {
            string text;
            string summary = RunReportOnly(app, out text);
            string xlsx = ValueOf(text, "Report:");
            if (xlsx.Length == 0 || xlsx == "not saved")
            {
                string note = ValueOf(text, "Report note:");
                throw new InvalidOperationException("The Excel report could not be written" + (note.Length > 0 ? ": " + note : ".") + "\nFolder: " + FolderFor(app));
            }
            return "Excel report: " + xlsx + "  |  " + summary;
        }

        // Report-only run first (the data is then current), then the HTML is built from the sheets of the workbook that run wrote.
        private string ExportHtml(UIApplication app, Document doc)
        {
            string text;
            string summary = RunReportOnly(app, out text);
            string xlsx = ValueOf(text, "Report:");
            if (xlsx.Length == 0 || xlsx == "not saved" || !System.IO.File.Exists(xlsx))
            {
                string note = ValueOf(text, "Report note:");
                throw new InvalidOperationException("The Excel report could not be written, so no HTML report was made" + (note.Length > 0 ? ": " + note : ".") + "\nFolder: " + FolderFor(app));
            }
            var wb = XlsxIO.ReadXlsx(XlsxIO.UnzipFile(xlsx));
            RwisReportData d = RwisReportData.FromWorkbook(wb, doc.Title, RwisEngine.CurrentUser(doc), DateTime.Now.ToString("yyyy-MM-dd HH:mm"));
            string html = RwisHtmlReport.Build(d);
            string path = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(xlsx), RwisNames.HealthReportFileName(System.IO.Path.GetFileName(xlsx)));
            System.IO.File.WriteAllText(path, html, new System.Text.UTF8Encoding(true));
            string opened = "";
            try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(path) { UseShellExecute = true }); }
            catch (Exception ex) { opened = "  (could not open it: " + ex.Message + ")"; OpenFailed = true; }
            return "Excel report: " + xlsx + "  |  HTML report: " + path + opened + "  |  " + summary;
        }

        // v7 action 2 for one group, all v7 confirmations (Fix this warning type, magenta / green Delete / Keep / Delete all).
        private string SolveType(UIApplication app, UIDocument uidoc, Document doc, string key)
        {
            if (string.IsNullOrEmpty(key)) return "Select a warning type first.";
            // the delete confirmation highlights elements in the ACTIVE view: make it the type's WRN view when it exists (no transaction is open here)
            View3D wv = RwisEngine.FindWrnView(doc, key);
            if (wv != null && !doc.ActiveView.Id.Equals(wv.Id))
            {
                try { uidoc.ActiveView = wv; } catch (Exception) { }
            }
            var o = new RwisOptions();
            o.Action = 2;
            o.GroupKey = key;
            o.UnpinToFix = UnpinToFix;
            o.SkipConfirmation = SkipConfirmation;
            o.ReportFolder = FolderFor(app);
            string text = RwisEngine.Run(app, o);
            return RwisSummary.Condense(text, RwisEngine.TypesMarker);
        }

        // v7 action 4 for the filtered list. The window already asked Yes / No (count + one Ctrl+Z), so the engine's own question is skipped.
        private string SolveAll(UIApplication app)
        {
            var o = new RwisOptions();
            o.Action = 4;
            o.Severities = RwisSeverity.Parse(SeverityChoice);
            o.Contains = Contains ?? "";
            o.UnpinToFix = UnpinToFix;
            o.SkipConfirmation = SkipConfirmation;
            o.SolveAllConfirmed = true;
            o.ReportFolder = FolderFor(app);
            string text = RwisEngine.Run(app, o);
            return RwisSummary.Condense(text, RwisEngine.TypesMarker);
        }

        /// <summary>The text after "prefix" on the first line of the engine summary that starts with it, else "".</summary>
        private static string ValueOf(string text, string prefix)
        {
            if (string.IsNullOrEmpty(text)) return "";
            foreach (string raw in text.Split('\n'))
            {
                string line = raw.Trim();
                if (line.StartsWith(prefix, StringComparison.Ordinal)) return line.Substring(prefix.Length).Trim();
            }
            return "";
        }

        private static string NoteOf(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            foreach (string raw in text.Split('\n'))
            {
                string line = raw.Trim();
                if (line.StartsWith("Note:", StringComparison.Ordinal)) return line;
            }
            return "";
        }
    }
}
