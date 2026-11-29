using System.Collections.Generic;
using System.Linq;
using BIMRadar.Warnings.Rwis.Pure;
using Xunit;

namespace BIMRadar.Warnings.Tests
{
    // Synthetic data only (invented models, users, ids).
    public class MigrationTests
    {
        [Theory]
        [InlineData("SOLVED - AICon", "SOLVED - BIMRadar")]
        [InlineData("SOLVED - AICon (DELETED)", "SOLVED - BIMRadar (DELETED)")]
        [InlineData("SOLVED - outside AICon", "SOLVED - outside BIMRadar")]
        [InlineData("SOLVED - BIMRadar", "SOLVED - BIMRadar")]
        [InlineData("OPEN", "OPEN")]
        [InlineData("RE-OPENED", "RE-OPENED")]
        [InlineData("", "")]
        public void MapStatus_MapsOldTextsAndKeepsOthers(string input, string expected)
        {
            Assert.Equal(expected, RwisNames.MapStatus(input));
        }

        [Theory]
        [InlineData("AICon", "BIMRadar")]
        [InlineData("  aicon ", "BIMRadar")]
        [InlineData("AICON", "BIMRadar")]
        [InlineData("Outside AICon (manual or other change)", "Outside BIMRadar (manual or other change)")]
        [InlineData("BIMRadar - anna", "BIMRadar - anna")]
        [InlineData("AICon - anna", "AICon - anna")]
        [InlineData("Ben", "Ben")]
        [InlineData("", "")]
        public void MapSolvedBy_MapsOnlyTheExactOldTexts(string input, string expected)
        {
            Assert.Equal(expected, RwisNames.MapSolvedBy(input));
        }

        [Fact]
        public void MapSolvedBy_NullGivesEmpty()
        {
            Assert.Equal("", RwisNames.MapSolvedBy(null));
        }

        [Fact]
        public void MapStatus_NullGivesEmpty()
        {
            Assert.Equal("", RwisNames.MapStatus(null));
        }

        [Fact]
        public void IsSolvedByTool_CoversBothBIMRadarStatuses()
        {
            Assert.True(RwisNames.IsSolvedByTool("SOLVED - BIMRadar"));
            Assert.True(RwisNames.IsSolvedByTool("SOLVED - BIMRadar (DELETED)"));
            Assert.False(RwisNames.IsSolvedByTool("SOLVED - outside BIMRadar"));
            Assert.False(RwisNames.IsSolvedByTool("OPEN"));
        }

        [Fact]
        public void FindColumn_UsesNewNameThenOldName()
        {
            string[] oldHeader = { "Rank", "Can_AICon_Fix", "What_AICon_Changed", "AICon_Proposed_Fix" };
            Assert.Equal(1, RwisNames.FindColumn(oldHeader, "Can_BIMRadar_Fix"));
            Assert.Equal(2, RwisNames.FindColumn(oldHeader, "What_BIMRadar_Changed"));
            Assert.Equal(3, RwisNames.FindColumn(oldHeader, "BIMRadar_Proposed_Fix"));
            Assert.Equal(0, RwisNames.FindColumn(oldHeader, "Rank"));
            Assert.Equal(-1, RwisNames.FindColumn(oldHeader, "Changed_By"));

            string[] newHeader = { "Can_BIMRadar_Fix", "Can_AICon_Fix" };
            Assert.Equal(0, RwisNames.FindColumn(newHeader, "Can_BIMRadar_Fix"));   // the new name wins
        }

        [Fact]
        public void MapColumns_OldChangeLogHeaderGetsEmptyChangedBy()
        {
            string[] oldLog = { "Date_Time", "Warning_ID", "Severity", "Warning_Type", "Element_IDs", "What_AICon_Changed", "Deleted_Element_IDs", "Run", "Model" };
            string[] want = { "Date_Time", "Changed_By", "Warning_ID", "Severity", "Warning_Type", "Element_IDs", "What_BIMRadar_Changed", "Deleted_Element_IDs", "Run", "Model" };
            Assert.Equal(new[] { 0, -1, 1, 2, 3, 4, 5, 6, 7, 8 }, RwisNames.MapColumns(oldLog, want));
            Assert.Equal(Enumerable.Range(0, want.Length).ToArray(), RwisNames.MapColumns(want, want));
        }

        [Fact]
        public void FindChangeLog_PrefersNewSheetAndFallsBackToOld()
        {
            var oldRows = new List<string[]> { new[] { "Date_Time" }, new[] { "2099-01-01 10:00" } };
            var newRows = new List<string[]> { new[] { "Date_Time" }, new[] { "2099-02-02 10:00" } };
            var onlyOld = new Dictionary<string, List<string[]>> { { "AICon_Change_Log", oldRows } };
            var both = new Dictionary<string, List<string[]>> { { "AICon_Change_Log", oldRows }, { "BIMRadar_Change_Log", newRows } };
            Assert.Same(oldRows, RwisNames.FindChangeLog(onlyOld));
            Assert.Same(newRows, RwisNames.FindChangeLog(both));
            Assert.Null(RwisNames.FindChangeLog(new Dictionary<string, List<string[]>>()));
            Assert.Null(RwisNames.FindChangeLog(null));
        }

        [Fact]
        public void User_RevitNameThenWindowsNameThenUnknown()
        {
            Assert.Equal("anna", RwisNames.ResolveUser(" anna ", "winuser"));
            Assert.Equal("winuser", RwisNames.ResolveUser("", "winuser"));
            Assert.Equal("winuser", RwisNames.ResolveUser(null, "winuser"));
            Assert.Equal("unknown", RwisNames.ResolveUser("", ""));
            Assert.Equal("BIMRadar - anna", RwisNames.SolvedBy("anna"));
        }

        [Fact]
        public void HealthReportFileName_FollowsTheExcelName()
        {
            Assert.Equal("Model A_RWIS_Health_Report.html", RwisNames.HealthReportFileName("Model A_RWIS_Warnings_Report.xlsx"));
            Assert.Equal("Model A_RWIS_Health_Report_20990101_101010.html", RwisNames.HealthReportFileName("Model A_RWIS_Warnings_Report_20990101_101010.xlsx"));
            Assert.Equal("other_RWIS_Health_Report.html", RwisNames.HealthReportFileName("other.xlsx"));
        }

        [Fact]
        public void Health_ScoreAndVerdictThresholds()
        {
            Assert.Equal(100, RwisHealth.Score(0, 0, 0, 0));
            Assert.Equal(95.4, RwisHealth.Score(1, 2, 3, 4));
            Assert.Equal(0, RwisHealth.Score(100, 0, 0, 0));
            Assert.Equal("Good", RwisHealth.Verdict(100));
            Assert.Equal("Good", RwisHealth.Verdict(85));
            Assert.Equal("Needs attention", RwisHealth.Verdict(84.9));
            Assert.Equal("Needs attention", RwisHealth.Verdict(60));
            Assert.Equal("Poor", RwisHealth.Verdict(59.9));
            Assert.Equal("good", RwisHealth.VerdictClass(90));
            Assert.Equal("warn", RwisHealth.VerdictClass(70));
            Assert.Equal("bad", RwisHealth.VerdictClass(10));
        }

        private static string[] Row(params string[] cells) { return cells; }

        // A report as the AICon routine / the previous build wrote it.
        private static Dictionary<string, List<string[]>> OldWorkbook()
        {
            var wb = new Dictionary<string, List<string[]>>();
            wb["All_Warnings"] = new List<string[]>
            {
                Row("Warning_ID", "Severity", "Status", "Can_AICon_Fix", "Solved_By", "What_AICon_Changed", "Warning_Type", "Warning_Text", "Last_Seen", "Model"),
                Row("WRN-20990101-0001", "HIGH", "SOLVED - AICon", "Yes", "AICon", "Joined 2 walls", "Overlap", "Walls overlap", "2099-01-01 10:00", "Model A"),
                Row("WRN-20990101-0002", "LOW", "SOLVED - AICon (DELETED)", "Yes", "AICon", "Deleted 123456", "Duplicate", "Identical instances", "2099-01-01 10:00", "Model A"),
                Row("WRN-20990101-0003", "LOW", "SOLVED - outside AICon", "No", "Outside AICon (manual or other change)", "", "Other", "Something", "2099-01-01 10:00", "Model A"),
                Row("WRN-20990101-0004", "CRITICAL", "OPEN", "No - manual", "", "", "Overlap", "Walls overlap", "2099-01-01 10:00", "Model A"),
                Row("WRN-20990101-0005", "CRITICAL", "OPEN", "No - manual", "", "", "Overlap", "Other model row", "2099-01-01 10:00", "Model B")
            };
            wb["AICon_Change_Log"] = new List<string[]>
            {
                Row("Date_Time", "Warning_ID", "Severity", "Warning_Type", "Element_IDs", "What_AICon_Changed", "Deleted_Element_IDs", "Run", "Model"),
                Row("2099-01-01 10:00", "WRN-20990101-0001", "HIGH", "Overlap", "11 12", "Joined 2 walls", "", "Solve", "Model A"),
                Row("2099-01-01 10:00", "WRN-20990101-0002", "LOW", "Duplicate", "13", "Deleted 123456", "123456", "Solve", "Model A")
            };
            wb["Snapshot_Log"] = new List<string[]>
            {
                Row("Run_Date_Time", "Action", "Model", "Warnings_In_Model", "New_This_Run", "Seen_Before", "Solved_By_AICon_This_Run", "Solved_Outside_AICon_Since_Last_Run", "Open_After_Run", "Open_CRITICAL", "Open_HIGH", "Open_MEDIUM", "Open_LOW", "Health_Score"),
                Row("2099-01-01 10:00", "Review", "Model A", "5", "5", "0", "2", "1", "1", "1", "0", "0", "0", "96.7")
            };
            return wb;
        }

        [Fact]
        public void FromWorkbook_OldReportKeepsHistoryAndMapsStatuses()
        {
            RwisReportData d = RwisReportData.FromWorkbook(OldWorkbook(), "Model A", "anna", "2099-01-02 09:00");
            Assert.Equal(4, d.Warnings.Count);   // the Model B row is not part of this model
            Assert.Equal("SOLVED - BIMRadar", d.Warnings[0].Status);
            Assert.Equal("SOLVED - BIMRadar (DELETED)", d.Warnings[1].Status);
            Assert.Equal("SOLVED - outside BIMRadar", d.Warnings[2].Status);
            Assert.Equal("BIMRadar", d.Warnings[0].SolvedBy);        // T9: old Solved_By "AICon" is migrated
            Assert.Equal("Outside BIMRadar (manual or other change)", d.Warnings[2].SolvedBy);
            Assert.Equal("Joined 2 walls", d.Warnings[0].Changed);   // read through the old column name
            Assert.Equal("Yes", d.Warnings[0].CanFix);
            Assert.Equal(1, d.Snapshots.Count);
            Assert.Equal(2, d.Snapshots[0].SolvedByTool);
            Assert.Equal(1, d.Snapshots[0].SolvedOutside);
            Assert.Equal(2, d.Changes.Count);
            Assert.Equal("123456", d.Changes[1].DeletedIds);
            Assert.All(d.Changes, c => Assert.Equal("BIMRadar", c.User));   // no Changed_By: the (migrated) Solved_By text is used
        }

        [Fact]
        public void FromWorkbook_ChangedByColumnWinsAndBIMRadarPrefixIsDropped()
        {
            var wb = OldWorkbook();
            wb.Remove("AICon_Change_Log");
            wb["BIMRadar_Change_Log"] = new List<string[]>
            {
                Row("Date_Time", "Changed_By", "Warning_ID", "Severity", "Warning_Type", "Element_IDs", "What_BIMRadar_Changed", "Deleted_Element_IDs", "Run", "Model"),
                Row("2099-01-02 10:00", "anna", "WRN-20990101-0001", "HIGH", "Overlap", "11", "Joined", "", "Solve", "Model A"),
                Row("2099-01-02 10:05", "", "WRN-20990101-0002", "LOW", "Duplicate", "13", "Deleted 1", "1", "Solve", "Model A")
            };
            wb["All_Warnings"][2][4] = "BIMRadar - ben";   // Solved_By of the second warning
            RwisReportData d = RwisReportData.FromWorkbook(wb, "Model A", "anna", "x");
            Assert.Equal("anna", d.Changes[0].User);
            Assert.Equal("ben", d.Changes[1].User);
        }

        [Fact]
        public void FromWorkbook_ReopenedInLatestRunIsCounted()
        {
            var wb = OldWorkbook();
            wb["All_Warnings"][4][2] = "RE-OPENED";
            wb["All_Warnings"][4][5] = "Joined | " + RwisNames.CameBackText + "2099-01-01 10:00";
            RwisReportData d = RwisReportData.FromWorkbook(wb, "Model A", "anna", "x");
            Assert.Equal(1, d.ReopenedLatest);
        }

        [Fact]
        public void FromWorkbook_NullAndMissingSheetsGiveEmptyData()
        {
            RwisReportData d = RwisReportData.FromWorkbook(null, "M", "u", "t");
            Assert.Empty(d.Warnings);
            Assert.Equal(100, d.Health);
            d = RwisReportData.FromWorkbook(new Dictionary<string, List<string[]>>(), "M", "u", "t");
            Assert.Empty(d.Snapshots);
        }
    }

    public class HtmlReportTests
    {
        private static RwisReportWarning W(string id, string sev, string text, string status = "OPEN", double crit = 1, string fix = "Fix it")
        {
            var w = new RwisReportWarning();
            w.Id = id; w.Severity = sev; w.Text = text; w.Status = status; w.Criticality = crit; w.RecommendedFix = fix; w.Type = "Type " + text;
            return w;
        }

        private static RwisReportSnapshot S(string date, int total, int open, int c, int h, double health)
        {
            var s = new RwisReportSnapshot();
            s.Date = date; s.Total = total; s.Open = open; s.Critical = c; s.High = h; s.Health = health;
            return s;
        }

        private static RwisReportData Sample()
        {
            var d = new RwisReportData();
            d.Model = "Model A"; d.User = "anna"; d.Generated = "2099-01-02 09:00";
            d.Warnings.Add(W("WRN-1", "CRITICAL", "Walls overlap", "OPEN", 9));
            d.Warnings.Add(W("WRN-2", "HIGH", "Duplicate marks", "OPEN", 5));
            d.Warnings.Add(W("WRN-3", "LOW", "Slightly off axis", "SOLVED - BIMRadar", 1));
            return d;
        }

        [Fact]
        public void Esc_EscapesHtmlCharacters()
        {
            Assert.Equal("&lt;script&gt;alert(&quot;x&quot;)&lt;/script&gt; &amp; &#39;", RwisHtmlReport.Esc("<script>alert(\"x\")</script> & '"));
            Assert.Equal("", RwisHtmlReport.Esc(null));
        }

        [Fact]
        public void Build_EscapesEveryTextFromTheModel()
        {
            RwisReportData d = Sample();
            d.Model = "<b>Model</b> & \"co\"";
            d.User = "<img src=x onerror=alert(1)>";
            d.Warnings[0].Text = "<script>bad()</script>";
            d.Warnings[0].RecommendedFix = "<i>fix</i>";
            d.Warnings[0].Level = "<u>L1</u>";
            var c = new RwisReportChange(); c.Date = "2099-01-01 10:00"; c.User = "<evil>"; c.What = "<what>"; c.WarningId = "<id>";
            d.Changes.Add(c);
            string html = RwisHtmlReport.Build(d);
            Assert.DoesNotContain("<script", html);
            Assert.DoesNotContain("<img", html);
            Assert.DoesNotContain("<evil>", html);
            Assert.DoesNotContain("<what>", html);
            Assert.DoesNotContain("<i>fix</i>", html);
            Assert.Contains("&lt;script&gt;bad()&lt;/script&gt;", html);
            Assert.Contains("&lt;b&gt;Model&lt;/b&gt; &amp; &quot;co&quot;", html);
        }

        [Fact]
        public void Build_IsSelfContained()
        {
            RwisReportData d = Sample();
            d.Snapshots.Add(S("2099-01-01 10:00", 3, 3, 1, 1, 90));
            d.Snapshots.Add(S("2099-01-02 10:00", 3, 2, 1, 1, 91));
            string html = RwisHtmlReport.Build(d);
            Assert.StartsWith("<!DOCTYPE html>", html);
            Assert.DoesNotContain("<script", html);
            Assert.DoesNotContain("<link", html);
            Assert.DoesNotContain("src=", html);
            Assert.DoesNotContain("@import", html);
            Assert.DoesNotContain("url(", html);
            Assert.Contains("@media print", html);
            Assert.Contains("BIMRadar Warnings Manager", html);
            Assert.Contains("Model A", html);
            Assert.Contains("2099-01-02 09:00", html);
            Assert.Contains("anna", html);
        }

        [Fact]
        public void DeltaCell_ArrowsAndColours()
        {
            string down = RwisHtmlReport.DeltaCell(10, 7, true);        // fewer open warnings: good, arrow down
            Assert.Contains("&#9660;", down); Assert.Contains("good", down); Assert.Contains("-3", down);
            string up = RwisHtmlReport.DeltaCell(80, 85.5, false);      // health up: good, arrow up
            Assert.Contains("&#9650;", up); Assert.Contains("good", up); Assert.Contains("+5.5", up);
            string worse = RwisHtmlReport.DeltaCell(5, 8, true);        // more open warnings: bad, arrow up
            Assert.Contains("&#9650;", worse); Assert.Contains("bad", worse);
            string worseHealth = RwisHtmlReport.DeltaCell(90, 80, false);
            Assert.Contains("&#9660;", worseHealth); Assert.Contains("bad", worseHealth);
            string same = RwisHtmlReport.DeltaCell(4, 4, true);
            Assert.Contains("same", same); Assert.DoesNotContain("&#9650;", same); Assert.DoesNotContain("&#9660;", same);
        }

        [Fact]
        public void Build_FirstRunSaysProgressComesLater()
        {
            RwisReportData d = Sample();
            d.Snapshots.Add(S("2099-01-01 10:00", 3, 2, 1, 1, 90));
            string html = RwisHtmlReport.Build(d);
            Assert.Contains("First run", html);
            Assert.Contains("progress appears from the next run", html);
            Assert.DoesNotContain("<svg", html);
            Assert.DoesNotContain("class=\"delta\"", html);
        }

        [Fact]
        public void Build_TwoSnapshotsShowDeltaTableAndTwoCharts()
        {
            RwisReportData d = Sample();
            d.Snapshots.Add(S("2099-01-01 10:00", 5, 5, 2, 1, 80));
            d.Snapshots.Add(S("2099-01-02 10:00", 3, 2, 1, 1, 90));
            string html = RwisHtmlReport.Build(d);
            Assert.DoesNotContain("First run", html);
            Assert.Contains("class=\"delta\"", html);
            Assert.Equal(2, CountOf(html, "<svg"));
            Assert.Contains("&#9660;", html);
            Assert.Contains("&#9650;", html);
        }

        [Theory]
        [InlineData(100, "Good")]
        [InlineData(85, "Good")]
        [InlineData(84.9, "Needs attention")]
        [InlineData(60, "Needs attention")]
        [InlineData(59.9, "Poor")]
        public void Build_ShowsTheVerdictOfTheHealthScore(double health, string verdict)
        {
            RwisReportData d = Sample();
            d.Snapshots.Add(S("2099-01-01 10:00", 3, 2, 1, 1, health));
            string html = RwisHtmlReport.Build(d);
            Assert.Contains(">" + verdict + "<", html);
        }

        [Fact]
        public void TopTypes_BySeverityThenCountAndAtMostFive()
        {
            var d = new RwisReportData();
            for (int i = 0; i < 3; i++) d.Warnings.Add(W("a" + i, "HIGH", "High many"));
            d.Warnings.Add(W("b", "HIGH", "High one"));
            d.Warnings.Add(W("c", "CRITICAL", "Critical one"));
            for (int i = 0; i < 9; i++) d.Warnings.Add(W("l" + i, "LOW", "Low lots"));
            for (int k = 0; k < 4; k++) d.Warnings.Add(W("m" + k, "MEDIUM", "Medium " + k));
            d.Warnings.Add(W("s", "CRITICAL", "Solved critical", "SOLVED - BIMRadar"));
            var top = RwisHtmlReport.TopTypes(d, 5);
            Assert.Equal(5, top.Count);
            Assert.Equal("Critical one", top[0].Text);
            Assert.Equal("High many", top[1].Text);
            Assert.Equal(3, top[1].Count);
            Assert.Equal("High one", top[2].Text);
            Assert.Equal("MEDIUM", top[3].Severity);
            Assert.Equal("Fix it", top[0].Fix);
            Assert.DoesNotContain(top, t => t.Text == "Solved critical");
        }

        [Fact]
        public void UserCounts_CountsChangesPerUser()
        {
            var d = new RwisReportData();
            foreach (string u in new[] { "anna", "ben", "anna", "anna", "ben", "cy" })
            {
                var c = new RwisReportChange(); c.User = u; c.Date = "2099-01-01 10:00"; d.Changes.Add(c);
            }
            var counts = RwisHtmlReport.UserCounts(d);
            Assert.Equal("anna", counts[0].Key); Assert.Equal(3, counts[0].Value);
            Assert.Equal("ben", counts[1].Key); Assert.Equal(2, counts[1].Value);
            Assert.Equal("cy", counts[2].Key); Assert.Equal(1, counts[2].Value);
        }

        [Fact]
        public void Build_ListsOnlyTheLatest20Changes()
        {
            RwisReportData d = Sample();
            for (int i = 0; i < 25; i++)
            {
                var c = new RwisReportChange(); c.Date = "2099-01-01 10:" + i.ToString("00"); c.User = "anna"; c.WarningId = "CHG-" + i.ToString("00"); c.What = "w"; d.Changes.Add(c);
            }
            string html = RwisHtmlReport.Build(d);
            Assert.Contains("CHG-24", html);
            Assert.Contains("CHG-05", html);
            Assert.DoesNotContain("CHG-04", html);
            Assert.DoesNotContain("CHG-00", html);
        }

        [Fact]
        public void Build_OpenTablesPerSeverityAndNoSolvedRows()
        {
            RwisReportData d = Sample();
            string html = RwisHtmlReport.Build(d);
            Assert.Equal(2, CountOf(html, "<details"));   // CRITICAL and HIGH have open warnings, LOW is solved
            Assert.Contains("WRN-1", html);
            Assert.Contains("WRN-2", html);
            Assert.DoesNotContain("WRN-3", html);
        }

        [Fact]
        public void LineChart_DrawsOnePointPerRunWithTitles()
        {
            string svg = RwisHtmlReport.LineChart("Open <x>", new List<double> { 5, 3, 0 }, new List<string> { "d1", "d2", "d3" }, "#2563eb", false);
            Assert.Equal(3, CountOf(svg, "<circle"));
            Assert.Contains("<polyline", svg);
            Assert.Contains("Open &lt;x&gt;", svg);
            Assert.Contains("d2: 3", svg);
        }

        private static int CountOf(string text, string part)
        {
            int n = 0, i = 0;
            while ((i = text.IndexOf(part, i, System.StringComparison.Ordinal)) >= 0) { n++; i += part.Length; }
            return n;
        }
    }

    public class ReportFolderTests
    {
        [Fact]
        public void Resolve_BlankGivesDesktopDefault()
        {
            Assert.EndsWith("RWIS Reports", RwisReportFolders.Resolve(null));
            Assert.EndsWith("RWIS Reports", RwisReportFolders.Resolve("  "));
            Assert.Equal("X:\\reports", RwisReportFolders.Resolve(" X:\\reports "));
        }

        [Fact]
        public void Parse_ToleratesCorruptLines()
        {
            var d = RwisReportFolders.Parse("Model A\tD:\\one\r\nno tab here\n\tD:\\nokey\nModel B\t\nmodel a\tD:\\two\n");
            Assert.Equal(1, d.Count);
            Assert.Equal("D:\\two", d["Model A"]);   // last line wins, keys ignore case
            Assert.Empty(RwisReportFolders.Parse(null));
            Assert.Empty(RwisReportFolders.Parse("\0\0garbage"));
        }

        [Fact]
        public void SetAndGet_RoundTripPerModel()
        {
            string dir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "bimradar_t9_" + System.Guid.NewGuid().ToString("N"));
            string file = System.IO.Path.Combine(dir, "report_folders.txt");
            try
            {
                Assert.Null(RwisReportFolders.Get(file, "Model A"));   // missing file
                Assert.True(RwisReportFolders.Set(file, "Model A", "D:\\a"));
                Assert.True(RwisReportFolders.Set(file, "Model B", "D:\\b"));
                Assert.True(RwisReportFolders.Set(file, "Model A", "D:\\a2"));
                Assert.Equal("D:\\a2", RwisReportFolders.Get(file, "Model A"));
                Assert.Equal("D:\\b", RwisReportFolders.Get(file, "Model B"));
                Assert.Null(RwisReportFolders.Get(file, "Model C"));
                System.IO.File.WriteAllText(file, "\u0001\u0002 not a settings file");
                Assert.Null(RwisReportFolders.Get(file, "Model A"));   // corrupt file = nothing remembered
                Assert.True(RwisReportFolders.Set(file, "Model A", "D:\\again"));   // and it is repaired on the next save
                Assert.Equal("D:\\again", RwisReportFolders.Get(file, "Model A"));
            }
            finally
            {
                try { System.IO.Directory.Delete(dir, true); } catch (System.Exception) { }
            }
        }

        [Fact]
        public void Set_RejectsEmptyKeyOrFolder()
        {
            string file = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "bimradar_t9_never_" + System.Guid.NewGuid().ToString("N"), "f.txt");
            Assert.False(RwisReportFolders.Set(file, "", "D:\\a"));
            Assert.False(RwisReportFolders.Set(file, "Model", " "));
        }
    }
}
