using System;
using System.Collections.Generic;

namespace BIMRadar.Warnings.Rwis.Pure
{
    /// <summary>
    /// User-facing names of the RWIS report (BIMRadar) and the mapping from the names used by the AICon routine and by the earlier
    /// builds of this add-in, so an existing report loads without losing history. No Revit types.
    /// </summary>
    internal static class RwisNames
    {
        public const string ChangeLogSheet = "BIMRadar_Change_Log";
        public const string OldChangeLogSheet = "AICon_Change_Log";

        public const string StatusSolved = "SOLVED - BIMRadar";
        public const string StatusSolvedDeleted = "SOLVED - BIMRadar (DELETED)";
        public const string StatusSolvedOutside = "SOLVED - outside BIMRadar";

        public const string OldStatusSolved = "SOLVED - AICon";
        public const string OldStatusSolvedDeleted = "SOLVED - AICon (DELETED)";
        public const string OldStatusSolvedOutside = "SOLVED - outside AICon";

        public const string OldSolvedByTool = "AICon";
        public const string OldSolvedByOutside = "Outside AICon (manual or other change)";
        public const string SolvedByTool = "BIMRadar";

        public const string SolvedByPrefix = "BIMRadar - ";
        public const string SolvedByOutside = "Outside BIMRadar (manual or other change)";

        /// <summary>
        /// File name of the HTML health report for the Excel report file name (same folder, same name base):
        /// "X_RWIS_Warnings_Report.xlsx" -> "X_RWIS_Health_Report.html"; a copy "X_RWIS_Warnings_Report_20990101_101010.xlsx" keeps its suffix.
        /// </summary>
        public static string HealthReportFileName(string xlsxFileName)
        {
            string n = xlsxFileName ?? "";
            if (n.EndsWith(".xlsx", StringComparison.OrdinalIgnoreCase)) n = n.Substring(0, n.Length - 5);
            const string warnings = "_RWIS_Warnings_Report";
            int i = n.LastIndexOf(warnings, StringComparison.Ordinal);
            n = i >= 0 ? n.Substring(0, i) + "_RWIS_Health_Report" + n.Substring(i + warnings.Length) : n + "_RWIS_Health_Report";
            return n + ".html";
        }

        /// <summary>Marker the engine puts in the change text when a solved warning comes back.</summary>
        public const string CameBackText = "warning came back on ";

        /// <summary>The user of a run: the Revit user name, or the Windows user when Revit gives none.</summary>
        public static string ResolveUser(string revitUserName, string windowsUserName)
        {
            string u = (revitUserName ?? "").Trim();
            if (u.Length > 0) return u;
            u = (windowsUserName ?? "").Trim();
            return u.Length > 0 ? u : "unknown";
        }

        /// <summary>Solved_By text for a warning fixed by the tool: "BIMRadar - &lt;user&gt;".</summary>
        public static string SolvedBy(string user)
        {
            return SolvedByPrefix + user;
        }

        /// <summary>Old status text -> new status text. Every other text is returned unchanged.</summary>
        public static string MapStatus(string status)
        {
            string s = (status ?? "").Trim();
            if (s == OldStatusSolvedDeleted) return StatusSolvedDeleted;
            if (s == OldStatusSolved) return StatusSolved;
            if (s == OldStatusSolvedOutside) return StatusSolvedOutside;
            return status ?? "";
        }

        /// <summary>
        /// Old Solved_By text -> new text: exactly "AICon" (case-insensitive, trimmed) -> "BIMRadar"; "Outside AICon (manual or other change)" -> "Outside BIMRadar (...)".
        /// Every other text (e.g. "BIMRadar - anna") is returned unchanged.
        /// </summary>
        public static string MapSolvedBy(string solvedBy)
        {
            string s = (solvedBy ?? "").Trim();
            if (string.Equals(s, OldSolvedByTool, StringComparison.OrdinalIgnoreCase)) return SolvedByTool;
            if (string.Equals(s, OldSolvedByOutside, StringComparison.OrdinalIgnoreCase)) return SolvedByOutside;
            return solvedBy ?? "";
        }

        /// <summary>True for "SOLVED - BIMRadar" and "SOLVED - BIMRadar (DELETED)".</summary>
        public static bool IsSolvedByTool(string status)
        {
            return (status ?? "").StartsWith(StatusSolved, StringComparison.Ordinal);
        }

        /// <summary>Old column name for a new column name, or null when the column was not renamed.</summary>
        public static string OldColumnName(string name)
        {
            switch (name)
            {
                case "Can_BIMRadar_Fix": return "Can_AICon_Fix";
                case "What_BIMRadar_Changed": return "What_AICon_Changed";
                case "BIMRadar_Proposed_Fix": return "AICon_Proposed_Fix";
                default: return null;
            }
        }

        /// <summary>Index of the column in the header row: by the new name, else by the old name; -1 when neither is there (e.g. Changed_By in an old report).</summary>
        public static int FindColumn(string[] header, string name)
        {
            if (header == null) return -1;
            int i = Array.IndexOf(header, name);
            if (i >= 0) return i;
            string old = OldColumnName(name);
            return old != null ? Array.IndexOf(header, old) : -1;
        }

        /// <summary>For every wanted column the index in the header row (-1 = missing).</summary>
        public static int[] MapColumns(string[] header, string[] wanted)
        {
            var map = new int[wanted.Length];
            for (int q = 0; q < wanted.Length; q++) map[q] = FindColumn(header, wanted[q]);
            return map;
        }

        /// <summary>The change log rows of a loaded workbook: sheet BIMRadar_Change_Log, else the old AICon_Change_Log; null when there is none.</summary>
        public static List<string[]> FindChangeLog(Dictionary<string, List<string[]>> wb)
        {
            if (wb == null) return null;
            if (wb.ContainsKey(ChangeLogSheet) && wb[ChangeLogSheet].Count > 1) return wb[ChangeLogSheet];
            if (wb.ContainsKey(OldChangeLogSheet) && wb[OldChangeLogSheet].Count > 1) return wb[OldChangeLogSheet];
            return null;
        }
    }
}
