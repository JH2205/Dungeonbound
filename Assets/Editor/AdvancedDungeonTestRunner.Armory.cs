using System.Collections;
using System.Linq;
using FPSGame;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public partial class AdvancedDungeonTestRunner
{
    IEnumerator TestArmoryPresentation()
    {
        Game.ui.ShowShop();
        GameObject.Find("Weapon Modification Tab").GetComponent<Button>().onClick.Invoke();
        Check(Game.ui.OpenPanel == "modWeapon" && GameObject.Find("Weapon Workbench") != null,
            "The modification tab opens one workbench with a weapon rail and comparison cards");
        GameObject.Find("Workbench Weapon 2").GetComponent<Button>().onClick.Invoke();
        Check(Game.ui.ActionButtons.All(button => !button.interactable) && GameObject.Find("Buy Locked Weapon") != null,
            "A locked weapon can be previewed and links to the shop without accepting modification purchases");
        yield return null;
        Capture("armory-locked-weapon", 1280, 720);
        GameObject.Find("Buy Locked Weapon").GetComponent<Button>().onClick.Invoke();
        Check(Game.ui.OpenPanel == "shop" && !Game.ui.ActionButtons[1].interactable,
            "The link returns to weapon purchases and shows insufficient funds");
        Game.AddGold(RogueliteGame.WeaponPrices[2] - Game.Progress.gold);
        yield return null;
        Check(Game.ui.ActionButtons[1].interactable, "The purchase row updates when the player has enough gold");
        Game.ui.ActionButtons[1].onClick.Invoke();
        Check(Game.OwnsWeapon(2) && Game.Progress.gold == 0, "Purchasing a weapon still uses the listed price");
        GameObject.Find("Weapon Modification Tab").GetComponent<Button>().onClick.Invoke();
        var firstCard = GameObject.Find("Weapon Ability 1");
        var secondCard = GameObject.Find("Weapon Ability 2");
        var firstText = firstCard.GetComponentsInChildren<TMP_Text>();
        var secondText = secondCard.GetComponentsInChildren<TMP_Text>();
        Check(firstText.Any(label => label.text == "확장 탄창") && firstText.Any(label => label.text.Contains("재장전 시간 +15%"))
            && secondText.Any(label => label.text == "신속 탄창") && !Game.ui.ActionButtons[0].interactable,
            "Both abilities and the magazine trade-off are visible together for the equipped machine gun");

        int price = WeaponModifications.Price(WeaponModification.LargeMagazine);
        Game.AddGold(price * 2);
        yield return null;
        int magazine = Game.weapons.weapons[2].magazineSize;
        Game.ui.ActionButtons[0].onClick.Invoke();
        Check(Game.ActiveModification(2) == WeaponModification.LargeMagazine && Game.Progress.gold == price
            && Game.weapons.weapons[2].magazineSize == Mathf.RoundToInt(magazine * 1.30f),
            "Buying a displayed ability equips it and applies its actual capacity bonus");
        Game.ui.ActionButtons[1].onClick.Invoke();
        Game.ui.ActionButtons[0].onClick.Invoke();
        Check(Game.Progress.gold == 0 && Game.ActiveModification(2) == WeaponModification.LargeMagazine
            && ProgressionSave.Load().equippedModifications[1] == (int)WeaponModification.LargeMagazine,
            "Owned upgrades can be switched without paying again and the chosen upgrade persists");
        Check(GameObject.Find("Menu Notice").GetComponent<TMP_Text>().text.Contains("확장 탄창 장착")
            && GameObject.Find("Health Gauge") == null, "The workbench shows purchase feedback in its footer and hides the combat HUD");
        yield return null;
        Capture("armory-workbench", 1600, 900);
        Capture("armory-workbench-4x3", 1024, 768);
        Game.ui.ActionButtons[2].onClick.Invoke();
        Check(Game.weapons.weapons[2].magazineSize == magazine && Game.Progress.gold == 0, "The standard equipment action restores capacity for free");
        Keys(Key.Escape);
        yield return new WaitForSecondsRealtime(.14f);
        Keys();
        Check(Game.ui.OpenPanel == "" && !Game.OverlayOpen, "Escape closes the workbench in one step");
        Game.ui.ShowShop();
        yield return null;
        Capture("armory-shop", 1280, 720);
        Game.CloseOverlay();
    }
}
