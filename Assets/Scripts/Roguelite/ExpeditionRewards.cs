using UnityEngine;

namespace FPSGame
{
    public enum ExpeditionReward { None, Gold, Supply, Damage, FastReload, DodgeRound, SniperWeakPoint, Magazine, StaminaOnKill, GuardCharm }

    public static class ExpeditionRewards
    {
        public static ExpeditionReward[] Choose(int seed, bool ownsSniper)
        {
            var random = new System.Random(seed ^ 0x3A5A41);
            ExpeditionReward[] tactics = ownsSniper
                ? new[] { ExpeditionReward.FastReload, ExpeditionReward.DodgeRound, ExpeditionReward.SniperWeakPoint }
                : new[] { ExpeditionReward.FastReload, ExpeditionReward.DodgeRound };
            int first = random.Next(tactics.Length);
            var survival = random.Next(2) == 0 ? ExpeditionReward.StaminaOnKill : ExpeditionReward.GuardCharm;
            var fallback = new[] { ExpeditionReward.Gold, ExpeditionReward.Supply, ExpeditionReward.Damage, ExpeditionReward.Magazine };
            return new[] { tactics[first], survival, fallback[random.Next(fallback.Length)] };
        }

        public static bool IsSurvivalRelic(ExpeditionReward reward) => reward is ExpeditionReward.StaminaOnKill or ExpeditionReward.GuardCharm;
        public static bool IsWeaponRelic(ExpeditionReward reward) => reward is ExpeditionReward.Damage or ExpeditionReward.FastReload
            or ExpeditionReward.DodgeRound or ExpeditionReward.SniperWeakPoint;

        public static string Title(ExpeditionReward reward) => reward switch
        {
            ExpeditionReward.Gold => "금화",
            ExpeditionReward.Supply => "보급품",
            ExpeditionReward.Damage => "고압 탄약",
            ExpeditionReward.FastReload => "장전 보조기",
            ExpeditionReward.DodgeRound => "회피 사격",
            ExpeditionReward.SniperWeakPoint => "저격 조준경",
            ExpeditionReward.Magazine => "탄약 확장 키트",
            ExpeditionReward.StaminaOnKill => "전투 호흡",
            ExpeditionReward.GuardCharm => "수호 부적",
            _ => ""
        };

        public static string Description(ExpeditionReward reward, int depth) => reward switch
        {
            ExpeditionReward.Gold => ExpeditionBalance.ChestGold(depth) + "골드 획득 · 이동문에서 정산",
            ExpeditionReward.Supply => "체력과 탄약을 즉시 모두 회복",
            ExpeditionReward.Damage => "이번 탐험 동안 공격력 +25%",
            ExpeditionReward.FastReload => "모든 무기의 장전 시간 30% 단축",
            ExpeditionReward.DodgeRound => "회피 후 2.5초 안에 발사한 첫 사격의 피해 +45%",
            ExpeditionReward.SniperWeakPoint => "저격총으로 머리 부근을 맞히면 피해 +60%",
            ExpeditionReward.Magazine => $"이번 탐험 동안 탄창당 +{RogueliteGame.AmmoRoundsPerLevel}발 · 추가분 즉시 지급",
            ExpeditionReward.StaminaOnKill => "일반 적을 쓰러뜨릴 때 스태미너 12 회복",
            ExpeditionReward.GuardCharm => "받는 피해 12% 감소",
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
