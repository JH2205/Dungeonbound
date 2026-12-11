using UnityEngine;

namespace FPSGame
{
    public enum ExpeditionReward { None, Gold, Supply, Damage, FastReload, DodgeRound, SniperWeakPoint }

    public static class ExpeditionRewards
    {
        public static ExpeditionReward[] Choose(int seed, bool ownsSniper)
        {
            var random = new System.Random(seed ^ 0x3A5A41);
            ExpeditionReward[] tactics = ownsSniper
                ? new[] { ExpeditionReward.FastReload, ExpeditionReward.DodgeRound, ExpeditionReward.SniperWeakPoint }
                : new[] { ExpeditionReward.FastReload, ExpeditionReward.DodgeRound };
            int first = random.Next(tactics.Length);
            int second = (first + 1 + random.Next(tactics.Length - 1)) % tactics.Length;
            var fallback = new[] { ExpeditionReward.Gold, ExpeditionReward.Supply, ExpeditionReward.Damage };
            return new[] { tactics[first], tactics[second], fallback[random.Next(fallback.Length)] };
        }

        public static string Title(ExpeditionReward reward) => reward switch
        {
            ExpeditionReward.Gold => "금화 주머니",
            ExpeditionReward.Supply => "탐험 보급품",
            ExpeditionReward.Damage => "불안정한 유물",
            ExpeditionReward.FastReload => "속전 장전기",
            ExpeditionReward.DodgeRound => "회피의 탄환",
            ExpeditionReward.SniperWeakPoint => "정밀 조준경",
            _ => ""
        };

        public static string Description(ExpeditionReward reward, int depth) => reward switch
        {
            ExpeditionReward.Gold => ExpeditionBalance.ChestGold(depth) + "골드 획득 · 보스 포탈에서 정산",
            ExpeditionReward.Supply => "체력과 탄약을 즉시 모두 회복",
            ExpeditionReward.Damage => "이번 탐험 동안 공격력 +25%",
            ExpeditionReward.FastReload => "모든 무기의 장전 시간 30% 단축",
            ExpeditionReward.DodgeRound => "회피 후 2.5초 안에 발사한 첫 사격의 피해 +45%",
            ExpeditionReward.SniperWeakPoint => "저격총으로 머리 부근을 맞히면 피해 +60%",
            _ => ""
        };
    }

    public readonly struct ExpeditionResult
    {
        public readonly int Depth, Gold;
        public readonly float Seconds;
        public readonly string Boss;

        public ExpeditionResult(int depth, int gold, float seconds, string boss)
        {
            Depth = depth;
            Gold = gold;
            Seconds = seconds;
            Boss = boss;
        }

        public string ClearTime
        {
            get
            {
                int seconds = Mathf.Max(0, Mathf.FloorToInt(Seconds));
                return $"{seconds / 60:D2}:{seconds % 60:D2}";
            }
        }
    }
}
