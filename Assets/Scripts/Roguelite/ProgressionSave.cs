using System;
using System.IO;
using UnityEngine;

namespace FPSGame
{
    [Serializable]
    public class ProgressionData
    {
        internal const int GoldLimit = 10000000;
        internal const int CurrentVersion = 5;
        public int version = CurrentVersion;
        public int gold = 100;
        public bool[] ownedWeapons = { true, false, false, false };
        public int healthLevel, damageLevel, ammoLevel, completedRuns, deaths;
        public int highestClearedDepth;
        public int seenBosses, lastBoss;
        public int ownedModifications;
        public int[] equippedModifications = new int[4];

    }

    // 이번 탐험의 상태와 따로 저장하는 돈, 무기 해금, 영구 강화
    public static class ProgressionSave
    {
        [Serializable]
        class LegacyDepthProgress
        {
            public int nextDepth;
        }

        public static string PathOverride { get; set; }
        public static string FilePath => PathOverride ?? Path.Combine(Application.persistentDataPath, "progression-v1.json");

        public static ProgressionData Load()
        {
            // 이름 변경 후 첫 실행에는 가장 최근 버전의 진행부터 확인
            if (PathOverride == null)
                ImportLegacyProgress(FilePath, Directory.GetParent(Application.persistentDataPath).FullName);
            foreach (var path in new[] { FilePath, FilePath + ".bak" })
            {
                try
                {
                    if (!File.Exists(path)) continue;
                    string json = File.ReadAllText(path);
                    var data = JsonUtility.FromJson<ProgressionData>(json);
                    if (data == null || data.ownedWeapons == null || data.ownedWeapons.Length != 4) continue;
                    data.ownedWeapons[0] = true;
                    data.gold = Mathf.Clamp(data.gold, 0, ProgressionData.GoldLimit);
                    data.healthLevel = Mathf.Clamp(data.healthLevel, 0, 5);
                    data.damageLevel = Mathf.Clamp(data.damageLevel, 0, 5);
                    data.ammoLevel = Mathf.Clamp(data.ammoLevel, 0, 5);
                    data.completedRuns = Mathf.Max(0, data.completedRuns);
                    data.deaths = Mathf.Max(0, data.deaths);
                    if (data.version < 4)
                    {
                        var legacy = JsonUtility.FromJson<LegacyDepthProgress>(json);
                        int cleared = Mathf.Clamp(legacy.nextDepth, 1, DungeonLayout.MaxDepth + 1) - 1;
                        data.highestClearedDepth = Mathf.Max(data.highestClearedDepth, cleared);
                    }
                    data.highestClearedDepth = Mathf.Clamp(data.highestClearedDepth, 0, DungeonLayout.MaxDepth);
                    data.version = ProgressionData.CurrentVersion;
                    if (data.equippedModifications?.Length != data.ownedWeapons.Length)
                    {
                        // 예전 파일은 산탄총부터 저장한다. 권총 칸을 첫 번째로 추가한다.
                        var previous = data.equippedModifications;
                        data.equippedModifications = new int[data.ownedWeapons.Length];
                        if (previous?.Length == 3) Array.Copy(previous, 0, data.equippedModifications, 1, previous.Length);
                    }
                    int validMods = 0;
                    for (int weapon = 0; weapon < data.ownedWeapons.Length; weapon++)
                    {
                        int first = (int)WeaponModifications.Option(weapon, 0);
                        int second = (int)WeaponModifications.Option(weapon, 1);
                        if (data.ownedWeapons[weapon]) validMods |= (1 << first) | (1 << second);
                        int mod = data.equippedModifications[weapon];
                        if ((mod != first && mod != second) || (data.ownedModifications & (1 << mod)) == 0
                            || !data.ownedWeapons[weapon]) data.equippedModifications[weapon] = 0;
                    }
                    data.ownedModifications &= validMods;
                    data.seenBosses &= DungeonLayout.AllBossKinds;
                    data.lastBoss &= DungeonLayout.AllBossKinds;
                    if ((data.lastBoss & (data.lastBoss - 1)) != 0) data.lastBoss = 0;
                    return data;
                }
                catch (Exception) { /* 손상된 본문 대신 백업을 확인 */ }
            }
            return new ProgressionData();
        }

        static void ImportLegacyProgress(string destination, string legacyRoot)
        {
            if (File.Exists(destination) || File.Exists(destination + ".bak")) return;
            foreach (string product in new[] { "FirstPersonShooter v1.4", "FirstPersonShooter v1.3" })
            {
                string legacy = Path.Combine(legacyRoot, product, "progression-v1.json");
                if (!File.Exists(legacy) && !File.Exists(legacy + ".bak")) continue;
                try
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(destination));
                    if (File.Exists(legacy)) File.Copy(legacy, destination);
                    if (File.Exists(legacy + ".bak")) File.Copy(legacy + ".bak", destination + ".bak");
                    return;
                }
                catch (Exception error) { Debug.LogWarning("이전 진행 불러오기: " + error.Message); }
            }
        }

        public static bool Write(ProgressionData data)
        {
            try
            {
                string json = JsonUtility.ToJson(data, true);
                RetryFileOperation(() =>
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
                    string temporary = FilePath + ".tmp";
                    File.WriteAllText(temporary, json);
                    if (File.Exists(FilePath)) File.Replace(temporary, FilePath, FilePath + ".bak");
                    else File.Move(temporary, FilePath);
                });
                return true;
            }
            catch (Exception error)
            {
                Debug.LogError("진행 저장 실패: " + error.Message);
                return false;
            }
        }

        // 새 게임은 백업도 초기 상태로 교체해 이전 강화가 복구되지 않게 함
        public static bool Reset(ProgressionData fresh)
        {
            if (!Write(fresh)) return false;
            try { RetryFileOperation(() => File.WriteAllText(FilePath + ".bak", JsonUtility.ToJson(fresh, true))); return true; }
            catch (Exception error) { Debug.LogError("새 게임 저장 실패: " + error.Message); return false; }
        }
        // Windows의 짧은 파일 잠금은 재시도. 계속 실패하면 기존 파일과 백업을 유지
        static void RetryFileOperation(Action operation)
        {
            for (int attempt = 0; ; attempt++)
            {
                try { operation(); return; }
                catch (IOException) when (attempt < 4) { System.Threading.Thread.Sleep(25 * (attempt + 1)); }
            }
        }
    }
}
