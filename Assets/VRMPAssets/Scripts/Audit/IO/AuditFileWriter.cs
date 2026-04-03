using System;
using System.IO;
using UnityEngine;
using XRMultiplayer.Audit.Models;

namespace XRMultiplayer.Audit.IO
{
    public static class AuditFileWriter
    {
        public static void SaveToDesktop(AuditSessionReport report)
        {
            try
            {
                // Get desktop path - this should handle OneDrive and localized paths
                string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
                
                // Log the path for debugging
                Debug.Log($"[AUDIT] Desktop path: {desktop}");
                
                string dir = Path.Combine(desktop, "VR_Audit_Reports");
                Directory.CreateDirectory(dir);

                string safeSession = string.IsNullOrWhiteSpace(report.sessionId) ? "NO_SESSION" : report.sessionId;
                string safeTime = Sanitize(report.startedAtIso);

                string fileName = $"audit_{safeSession}_{safeTime}.json";
                string path = Path.Combine(dir, fileName);

                // Use Unity's JsonUtility (always available)
                string json = JsonUtility.ToJson(report, true);

                File.WriteAllText(path, json);
                Debug.Log($"[AUDIT] ✅ Saved report successfully!");
                Debug.Log($"[AUDIT] Full path: {path}");
                Debug.Log($"[AUDIT] File exists: {File.Exists(path)}");
            }
            catch (Exception ex)
            {
                Debug.LogError($"[AUDIT] ❌ Failed to save report: {ex.Message}");
                Debug.LogError($"[AUDIT] Stack trace: {ex.StackTrace}");
            }
        }

        private static string Sanitize(string iso)
        {
            if (string.IsNullOrWhiteSpace(iso))
                return DateTime.UtcNow.ToString("yyyyMMdd_HHmmss");

            return iso.Replace(":", "-").Replace(".", "-");
        }
    }
}
