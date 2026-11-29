using System;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using BIMRadar.Warnings.Rwis;
using BIMRadar.Warnings.Rwis.Pure;

namespace BIMRadar.Warnings
{
    /// <summary>Static entry points called by both the pyRevit buttons and the standalone add-in (two buttons: Open and SolveView).</summary>
    public static class Launcher
    {
        private const string DialogTitle = "BIMRadar · Warnings Manager";

        /// <summary>T10: fix options set in the Warnings window (this Revit session), used by Fix Warnings in Current View.</summary>
        public static bool UnpinToFix;
        public static bool SkipConfirmation;

        /// <summary>"Review Warnings" button: opens the Warnings window (3D views, solving and the Excel / HTML reports are buttons inside it).</summary>
        public static void Open(UIApplication uiapp)
        {
            Guard("Review Warnings", delegate
            {
                Manager.WarningsWindow.Open(uiapp);
            });
        }

        /// <summary>"Fix Warnings in Current View" button: v7 action 2, solves the warning type of the active WRN 3D view.</summary>
        public static void SolveView(UIApplication uiapp)
        {
            Guard("Fix Warnings in Current View", delegate
            {
                UIDocument uidoc = uiapp.ActiveUIDocument;
                if (uidoc == null)
                {
                    TaskDialog.Show(DialogTitle, "Open a Revit project first.");
                    return;
                }
                // the check v7 action 2 uses: the view carries the "RWIS|" marker of a WRN review view
                if (!RwisEngine.IsWrnView(uidoc.Document.ActiveView))
                {
                    TaskDialog.Show(DialogTitle, "The active view is not a WRN review view.\n\nOpen 'Review Warnings', select a warning type, click 'Create 3D view' for a warning type, open its 'WRN ..' 3D view, then run 'Fix Warnings in Current View' again.");
                    return;
                }
                var o = new RwisOptions();
                o.Action = 2;
                o.UnpinToFix = UnpinToFix;
                o.SkipConfirmation = SkipConfirmation;
                o.ReportFolder = RwisReportFolders.ForModel(uidoc.Document.Title);   // T10: same report folder as the window's exports
                ShowSummary("Fix Warnings in Current View", RwisEngine.Run(uiapp, o));
            });
        }

        // ---- helpers ----

        private static void Guard(string feature, Action body)
        {
            try
            {
                body();
            }
            catch (Exception ex)
            {
                try
                {
                    var td = new TaskDialog(DialogTitle);
                    td.MainInstruction = feature + " failed";
                    td.MainContent = ex.Message;
                    td.ExpandedContent = ex.ToString();
                    td.Show();
                }
                catch (Exception)
                {
                    // never crash Revit
                }
            }
        }

        /// <summary>Shows the v7 summary: the scalar lines as content, the per-type lines under "Show details".</summary>
        private static void ShowSummary(string feature, string text)
        {
            string main = text, details = "";
            int cut = text.IndexOf(RwisEngine.TypesMarker + "\n", StringComparison.Ordinal);
            if (cut < 0) cut = text.IndexOf(RwisEngine.TypesMarker + "\r\n", StringComparison.Ordinal);
            if (cut >= 0)
            {
                main = text.Substring(0, cut).TrimEnd();
                details = text.Substring(cut);
            }
            var td = new TaskDialog(DialogTitle);
            td.MainInstruction = feature;
            td.MainContent = main;
            if (details.Length > 0) td.ExpandedContent = details;
            td.CommonButtons = TaskDialogCommonButtons.Close;
            td.Show();
        }
    }
}
