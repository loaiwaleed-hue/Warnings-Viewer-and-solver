using System;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using BIMRadar.Warnings.Rwis;

namespace BIMRadar.Warnings
{
    /// <summary>Static entry points called by both the pyRevit buttons and the standalone add-in (one button: Open).</summary>
    public static class Launcher
    {
        private const string DialogTitle = "BIMRadar · Warnings Manager";

        /// <summary>"Review and Solve Warnings" button: opens the Warnings window (3D views, solving and the Excel / HTML reports are buttons inside it).</summary>
        public static void Open(UIApplication uiapp)
        {
            Guard("Review and Solve Warnings", delegate
            {
                Manager.WarningsWindow.Open(uiapp);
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
    }
}
