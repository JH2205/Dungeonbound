using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using FPSGame;
using UnityEditor;
using UnityEngine;

// 실제 사용자 저장 파일 대신 별도 폴더에서 이름 변경과 진행 이관 확인
public static class DungeonboundRenameValidation
{
    [Serializable]
    class Report { public string project = "Dungeonbound", version = "1.4", date = "2026-11-18"; public string[] checks; }
    public static void Run()
    {
        var checks = new List<string>();
        void Check(bool condition, string title) { if (!condition) throw new Exception(title); checks.Add(title); }
        Check(PlayerSettings.productName == "Dungeonbound", "Product name has no version suffix");
        Check(PlayerSettings.bundleVersion == "1.4", "Game version remains 1.4");
        Check(EditorBuildSettings.scenes.Any(s => s.enabled && s.path == "Assets/Scenes/HubDungeon.unity"), "HubDungeon remains the enabled game scene");
        var root = Path.GetFullPath("Validation/rename-fixtures/" + Guid.NewGuid().ToString("N"));
        string Old(string folder, string product) => Path.Combine(root, folder, product, "progression-v1.json");
        void Save(string path, int gold) { Directory.CreateDirectory(Path.GetDirectoryName(path)); File.WriteAllText(path, JsonUtility.ToJson(new ProgressionData { gold = gold })); }
        var import = typeof(ProgressionSave).GetMethod("ImportLegacyProgress", BindingFlags.Static | BindingFlags.NonPublic);
        Check(import != null, "Legacy import is available");
        string latest = Old("priority", "FirstPersonShooter v1.4"), older = Old("priority", "FirstPersonShooter v1.3"), current = Old("priority", "Dungeonbound");
        Save(latest, 410); Save(latest + ".bak", 400); Save(older, 300);
        import.Invoke(null, new object[] { current, Path.Combine(root, "priority") });
        Check(File.ReadAllText(current) == File.ReadAllText(latest) && File.ReadAllText(current + ".bak") == File.ReadAllText(latest + ".bak"), "v1.4 progress and backup take priority over v1.3");
        Save(latest, 999); import.Invoke(null, new object[] { current, Path.Combine(root, "priority") });
        Check(JsonUtility.FromJson<ProgressionData>(File.ReadAllText(current)).gold == 410, "Existing Dungeonbound progress is never overwritten");
        Save(Old("fallback", "FirstPersonShooter v1.3"), 130);
        string fallback = Old("fallback", "Dungeonbound"); import.Invoke(null, new object[] { fallback, Path.Combine(root, "fallback") });
        Check(JsonUtility.FromJson<ProgressionData>(File.ReadAllText(fallback)).gold == 130, "v1.3 is imported when v1.4 is absent");
        Save(Old("backup", "FirstPersonShooter v1.4") + ".bak", 140);
        string backup = Old("backup", "Dungeonbound"); import.Invoke(null, new object[] { backup, Path.Combine(root, "backup") });
        try
        {
            ProgressionSave.PathOverride = backup;
            Check(ProgressionSave.Load().gold == 140, "A backup-only v1.4 save remains loadable after import");
        }
        finally { ProgressionSave.PathOverride = null; }
        Directory.CreateDirectory("Validation");
        File.WriteAllText("Validation/rename-results.json", JsonUtility.ToJson(new Report { checks = checks.ToArray() }, true));
        Debug.Log("DUNGEONBOUND_RENAME_OK: " + checks.Count + " checks");
    }
}
