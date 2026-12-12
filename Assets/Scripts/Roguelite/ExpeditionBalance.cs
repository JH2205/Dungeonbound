using UnityEngine;

namespace FPSGame
{
    public static class ExpeditionBalance
    {
        // 깊이가 올라갈수록 강해지되, 후반에는 증가 폭을 줄인다.
        static float Pressure(int depth) => 3 * Mathf.Log(1 + (Mathf.Max(1, depth) - 1) / 3f);
        static int GoldTier(int depth) => Mathf.FloorToInt(Pressure(depth) * 2);

        public static float EnemyHealth(int depth)
        {
            float earlyPressure = Pressure(Mathf.Min(depth, 8));
            float laterPressure = Pressure(depth) - earlyPressure;
            return 1 + earlyPressure * .24f + laterPressure * .18f;
        }

        public static float EnemyDamage(int depth) => 1 + Pressure(depth) * .17f;
        static float BossDepthProgress(int depth) => Mathf.InverseLerp(1, DungeonLayout.MaxDepth, depth);

        public static float BossHealth(int depth)
        {
            float progress = BossDepthProgress(depth);
            return 1 + Pressure(depth) * .245f + .13f * progress * progress;
        }

        public static float BossDamage(int depth)
        {
            float progress = BossDepthProgress(depth);
            return 1 + Pressure(depth) * .155f + .075f * progress * progress;
        }

        public static float BossRecovery(int depth) => Mathf.Lerp(.82f, .64f, BossDepthProgress(depth));

        public static int KillGold(int depth, bool heavy) => (heavy ? 3 : 2) + GoldTier(depth) / 7;

        public static int RoomGold(int depth, RoomTemplate template)
        {
            bool large = template is RoomTemplate.WideHall or RoomTemplate.Gallery or RoomTemplate.DesertBasin
                or RoomTemplate.DesertRidge or RoomTemplate.JungleBridge or RoomTemplate.AshBastion;
            return (large ? 18 : 14) + GoldTier(depth) * 2;
        }

        public static int BossGold(int depth) => 105 + GoldTier(depth) * 7 + DeepClearBonus(depth);

        // 보스 보너스도 다른 탐험 골드와 같이 포탈에서 정산한다.
        static int DeepClearBonus(int depth) => depth < 6 ? 0 : 90 + Mathf.Min(depth - 6, 8) * 20;

        public static int ChestGold(int depth) => 25 + GoldTier(depth) * 3;

        public static int UpgradePrice(int index, int level) => (index == 1 ? 170 : 130) + level * (55 + 20 * level);
    }
}
