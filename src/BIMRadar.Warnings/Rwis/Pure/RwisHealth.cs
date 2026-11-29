using System;

namespace BIMRadar.Warnings.Rwis.Pure
{
    /// <summary>Health score of the RWIS report (same formula as the workbook) and its verdict. No Revit types.</summary>
    internal static class RwisHealth
    {
        /// <summary>100 - (3.3 x open CRITICAL + 0.4 x open HIGH + 0.1 x open MEDIUM + 0.05 x open LOW), at least 0, one decimal (v7).</summary>
        public static double Score(int critical, int high, int medium, int low)
        {
            return Math.Max(0, Math.Round(100 - (3.3 * critical + 0.4 * high + 0.1 * medium + 0.05 * low), 1));
        }

        /// <summary>85 and more: Good; 60 up to 85: Needs attention; below 60: Poor.</summary>
        public static string Verdict(double score)
        {
            return score >= 85 ? "Good" : score >= 60 ? "Needs attention" : "Poor";
        }

        /// <summary>CSS class of the verdict: good / warn / bad.</summary>
        public static string VerdictClass(double score)
        {
            return score >= 85 ? "good" : score >= 60 ? "warn" : "bad";
        }
    }
}
