using UnityEngine;

namespace FPSGame
{
    public enum WeaponModification
    {
        Standard, FocusedChoke, DodgeChoke, LargeMagazine, QuickMagazine, PrecisionOptic, QuickOptic,
        LightTrigger, HeavyRounds
    }

    public static class WeaponModifications
    {
        public static WeaponModification Option(int weapon, int option) => (weapon, option) switch
        {
            (0, 0) => WeaponModification.LightTrigger,
            (0, 1) => WeaponModification.HeavyRounds,
            (1, 0) => WeaponModification.FocusedChoke,
            (1, 1) => WeaponModification.DodgeChoke,
            (2, 0) => WeaponModification.LargeMagazine,
            (2, 1) => WeaponModification.QuickMagazine,
            (3, 0) => WeaponModification.PrecisionOptic,
            (3, 1) => WeaponModification.QuickOptic,
            _ => WeaponModification.Standard
        };

        public static int Price(WeaponModification mod) => mod switch
        {
            WeaponModification.LightTrigger => 80,
            WeaponModification.HeavyRounds => 100,
            WeaponModification.FocusedChoke or WeaponModification.DodgeChoke => 140,
            WeaponModification.LargeMagazine or WeaponModification.QuickMagazine => 185,
            WeaponModification.PrecisionOptic or WeaponModification.QuickOptic => 220,
            _ => 0
        };

        public static string Title(WeaponModification mod) => mod switch
        {
            WeaponModification.LightTrigger => "경량 방아쇠",
            WeaponModification.HeavyRounds => "중량 탄두",
            WeaponModification.FocusedChoke => "집탄 초크",
            WeaponModification.DodgeChoke => "회피 초크",
            WeaponModification.LargeMagazine => "확장 탄창",
            WeaponModification.QuickMagazine => "신속 탄창",
            WeaponModification.PrecisionOptic => "정밀 조준경",
            WeaponModification.QuickOptic => "신속 조준경",
            _ => "표준 장비"
        };

        public static string Description(WeaponModification mod) => mod switch
        {
            WeaponModification.FocusedChoke => "산탄 퍼짐 35% 감소",
            WeaponModification.DodgeChoke => "회피 후 2.5초 안에 쏜 첫 산탄 피해 +35%",
            WeaponModification.LargeMagazine => "탄창 용량 +30% · 예비 탄창 수 유지 · 재장전 시간 +15%",
            WeaponModification.QuickMagazine => "재장전 시간 25% 감소",
            WeaponModification.PrecisionOptic => "머리 부근에 맞으면 피해 +35%",
            WeaponModification.QuickOptic => "조준 확대·해제 속도 +55%",
            _ => "기본 무기 성능으로 돌아갑니다."
        };

        internal static float ShotIntervalScale(WeaponModification mod) => mod switch
        {
            WeaponModification.LightTrigger => .80f,
            WeaponModification.HeavyRounds => 1.15f,
            _ => 1
        };

        internal static float ShotDamageScale(WeaponModification mod) => mod == WeaponModification.HeavyRounds ? 1.30f : 1;

        public static float ReloadScale(WeaponModification mod) => mod switch
        {
            WeaponModification.LargeMagazine => 1.15f,
            WeaponModification.QuickMagazine => .75f,
            _ => 1
        };
    }

    public partial class RogueliteGame
    {
        float dodgeChokeUntil;
        int[] baseMagazines;

        public WeaponModification ActiveModification(int weapon) => weapon >= 0 && weapon < Progress.equippedModifications.Length
            ? (WeaponModification)Progress.equippedModifications[weapon] : WeaponModification.Standard;

        public WeaponModification ActiveModification(WeaponController weapon) =>
            ActiveModification(System.Array.IndexOf(weapons.weapons, weapon));

        public bool OwnsModification(int weapon, WeaponModification mod) => mod == WeaponModification.Standard
            || (mod == WeaponModifications.Option(weapon, 0) || mod == WeaponModifications.Option(weapon, 1))
            && (Progress.ownedModifications & (1 << (int)mod)) != 0;

        public bool EquipModification(int weapon, WeaponModification mod)
        {
            if (State != ExpeditionState.Hub || baseMagazines == null || !OwnsWeapon(weapon)) return false;
            if (mod != WeaponModification.Standard && mod != WeaponModifications.Option(weapon, 0)
                && mod != WeaponModifications.Option(weapon, 1)) return false;
            if (ActiveModification(weapon) == mod) return true;

            bool owned = OwnsModification(weapon, mod);
            int price = owned ? 0 : WeaponModifications.Price(mod);
            if (Progress.gold < price) return false;
            int oldGold = Progress.gold, oldOwned = Progress.ownedModifications;
            int oldMod = Progress.equippedModifications[weapon];
            Progress.gold -= price;
            if (mod != WeaponModification.Standard) Progress.ownedModifications |= 1 << (int)mod;
            Progress.equippedModifications[weapon] = (int)mod;
            if (!ProgressionSave.Write(Progress))
            {
                Progress.gold = oldGold;
                Progress.ownedModifications = oldOwned;
                Progress.equippedModifications[weapon] = oldMod;
                ui.Notify("개조를 저장하지 못했습니다.");
                return false;
            }

            ApplyAmmoCapacity(weapon);
            weapons.weapons[weapon].ResetAmmo();
            weapons.EquipImmediately(weapon);
            if (!owned) Sound.Play(DungeonSound.Upgrade, .53f);
            ui.Notify(WeaponModifications.Title(mod) + " 장착");
            return true;
        }

        void ApplyAmmoCapacity(int index, bool loadNewCapacity = false)
        {
            var weapon = weapons.weapons[index];
            int oldMagazine = weapon.magazineSize;
            int oldReserve = weapon.maxReserveAmmo;
            int size = baseMagazines[index] + Progress.ammoLevel * AmmoRoundsPerLevel;
            int equippedSize = ActiveModification(index) == WeaponModification.LargeMagazine
                ? Mathf.RoundToInt(size * 1.30f) : size;
            weapon.magazineSize = equippedSize + expeditionMagazineBonus;
            weapon.maxReserveAmmo = weapon.magazineSize * reserveMagazines[index];
            if (loadNewCapacity)
                weapon.LoadExtraAmmo(weapon.magazineSize - oldMagazine, weapon.maxReserveAmmo - oldReserve);
        }
    }
}
