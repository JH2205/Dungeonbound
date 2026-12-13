using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace FPSGame
{
    public partial class RogueUI
    {
        const string WeaponWorkbench = "modWeapon";
        static readonly string[] WeaponArt = { "weapon-pistol", "weapon-shotgun", "weapon-smg", "weapon-sniper" };
        static readonly string[] WeaponRoles = { "근거리 산탄 사격", "빠른 연속 사격", "높은 단발 피해 · 우클릭 확대" };
        static readonly Color SelectedInk = new Color32(52, 45, 35, 255);

        struct AbilityCard
        {
            public Image surface, marker;
            public TextMeshProUGUI title, effect, detail, owned, action;
        }

        readonly Button[] weaponSelectors = new Button[RogueliteGame.WeaponNames.Length];
        readonly TextMeshProUGUI[] weaponStates = new TextMeshProUGUI[RogueliteGame.WeaponNames.Length];
        readonly Button[] modificationActions = new Button[3];
        readonly AbilityCard[] abilityCards = new AbilityCard[2];
        readonly RectTransform[] shopRows = new RectTransform[3];
        readonly TextMeshProUGUI[] shopPrices = new TextMeshProUGUI[3];
        RectTransform armoryTabs, workbench, balancePlate;
        Button purchaseTab, modificationTab, buyLockedWeapon;
        TextMeshProUGUI armoryBalance, workbenchTitle, workbenchStatus, standardLabel;
        Image workbenchArt;
        int modificationWeapon;
        int lastMenuGold = -1;

        void BuildArmory()
        {
            armoryTabs = Box(panel, new Vector2(42, -105), new Vector2(970, 49), Vector2.up, Color.clear);
            purchaseTab = BuildArmoryTab("Weapon Purchase Tab", "무기 구매", 0, ShowShop);
            modificationTab = BuildArmoryTab("Weapon Modification Tab", "무기 개조", 148, ShowWorkbench);
            Box(armoryTabs, new Vector2(0, -47), new Vector2(976, 1), Vector2.up, Edge);

            balancePlate = Plate(panel, new Vector2(-42, -36), new Vector2(173, 43), Vector2.one, RowInk, new Color(.51f, .57f, .67f, .64f));
            Art(balancePlate, "minimap_icon_jewel_yellow", new Vector2(13, 0), new Vector2(18, 18), new Vector2(0, .5f), Color.white);
            armoryBalance = Label(balancePlate, "", new Vector2(-13, 0), new Vector2(124, 36), 22, new Vector2(1, .5f), TextAlignmentOptions.Right);
            FitSingleLine(armoryBalance, 16);
            armoryBalance.color = gold;

            workbench = Box(panel, new Vector2(42, -169), new Vector2(976, 402), Vector2.up, Color.clear);
            workbench.name = "Weapon Workbench";
            for (int i = 0; i < weaponSelectors.Length; i++)
            {
                int weapon = i;
                var selector = Plate(workbench, new Vector2(0, -i * 100), new Vector2(220, 87), Vector2.up, RowInk, Edge);
                selector.name = "Workbench Weapon " + weapon;
                weaponSelectors[i] = MenuButton(selector, () => SelectWorkbenchWeapon(weapon));
                Art(selector, WeaponArt[weapon], new Vector2(11, 2), new Vector2(84, 53), new Vector2(0, .5f), Color.white);
                var weaponName = Label(selector, RogueliteGame.WeaponNames[weapon], new Vector2(101, 16), new Vector2(106, 35), 25, new Vector2(0, .5f));
                weaponName.fontStyle = FontStyles.Bold;
                FitSingleLine(weaponName, 22);
                weaponStates[i] = Label(selector, "", new Vector2(101, -16), new Vector2(106, 28), 18, new Vector2(0, .5f));
                FitSingleLine(weaponStates[i], 15);
            }
            for (int i = 0; i < shopRows.Length; i++)
            {
                int weapon = i + 1;
                var root = Box(menuActions[i].transform, Vector2.zero, Vector2.zero, new Vector2(.5f, .5f), Color.clear);
                Stretch(root);
                shopRows[i] = root;
                Art(root, WeaponArt[weapon], new Vector2(24, 0), new Vector2(154, 77), new Vector2(0, .5f), Color.white);
                Label(root, RogueliteGame.WeaponNames[weapon], new Vector2(194, 17), new Vector2(446, 48), 32, new Vector2(0, .5f)).fontStyle = FontStyles.Bold;
                Label(root, WeaponRoles[i], new Vector2(195, -21), new Vector2(445, 31), 22, new Vector2(0, .5f)).color = muted;
                shopPrices[i] = Label(root, "", new Vector2(-26, 0), new Vector2(268, 46), 25, new Vector2(1, .5f), TextAlignmentOptions.Right);
            }

            var preview = Plate(workbench, new Vector2(238, 0), new Vector2(738, 125), Vector2.up, new Color32(24, 36, 46, 255), Edge);
            var grid = Art(preview, "pattern_grid_blueprint", Vector2.zero, Vector2.zero, new Vector2(.5f, .5f), new Color(.45f, .53f, .59f, .12f));
            grid.type = Image.Type.Tiled;
            Stretch(grid.rectTransform, 3);
            workbenchTitle = Label(preview, "", new Vector2(22, -10), new Vector2(270, 43), 36, Vector2.up);
            workbenchTitle.fontStyle = FontStyles.Bold;
            workbenchStatus = Label(preview, "", new Vector2(23, -56), new Vector2(342, 32), 22, Vector2.up);
            workbenchArt = Art(preview, WeaponArt[0], new Vector2(-18, 0), new Vector2(350, 136), new Vector2(1, .5f), Color.white);
            var prompt = Box(preview, new Vector2(22, 9), new Vector2(222, 36), Vector2.zero, RowInk);
            prompt.name = "Buy Locked Weapon";
            buyLockedWeapon = MenuButton(prompt, () => ShowShopForWeapon(modificationWeapon));
            Label(prompt, "구매 목록에서 보기", Vector2.zero, prompt.sizeDelta, 18, new Vector2(.5f, .5f), TextAlignmentOptions.Center).color = gold;

            for (int i = 0; i < 2; i++)
            {
                int index = i;
                var card = Plate(workbench, new Vector2(238 + i * 377, -139), new Vector2(361, 208), Vector2.up, RowInk, Edge);
                card.name = "Weapon Ability " + (i + 1);
                var footer = Box(card, new Vector2(14, 12), new Vector2(333, 42), Vector2.zero, new Color32(44, 57, 69, 255));
                modificationActions[i] = MenuButton(footer, () => Choose(index));
                abilityCards[i] = new AbilityCard
                {
                    surface = card.GetComponent<Image>(),
                    marker = Art(card, "minimap_icon_star_white", new Vector2(-19, -23), new Vector2(16, 16), Vector2.one, EquippedTint),
                    title = Label(card, "", new Vector2(18, -12), new Vector2(265, 39), 29, Vector2.up),
                    effect = Label(card, "", new Vector2(18, -55), new Vector2(325, 38), 27, Vector2.up),
                    detail = Label(card, "", new Vector2(18, -94), new Vector2(327, 52), 20, Vector2.up, TextAlignmentOptions.TopLeft),
                    owned = Label(card, "보유", new Vector2(-18, -17), new Vector2(56, 28), 17, Vector2.one, TextAlignmentOptions.Right),
                    action = Label(footer, "", Vector2.zero, footer.sizeDelta, 22, new Vector2(.5f, .5f), TextAlignmentOptions.Center)
                };
                abilityCards[i].title.fontStyle = FontStyles.Bold;
                FitSingleLine(abilityCards[i].title, 25);
                FitSingleLine(abilityCards[i].effect, 22);
                FitSingleLine(abilityCards[i].action, 18);
                abilityCards[i].effect.color = gold;
                abilityCards[i].detail.color = muted;
                abilityCards[i].owned.color = EquippedTint;
            }

            var standard = Box(workbench, new Vector2(238, -359), new Vector2(738, 43), Vector2.up, RowInk);
            standard.name = "Standard Weapon Equipment";
            modificationActions[2] = MenuButton(standard, () => Choose(2));
            standardLabel = Label(standard, "", new Vector2(16, 0), new Vector2(600, 40), 21, new Vector2(0, .5f));
            Label(standard, "무료", new Vector2(-16, 0), new Vector2(100, 40), 18, new Vector2(1, .5f), TextAlignmentOptions.Right).color = muted;
        }

        Button BuildArmoryTab(string name, string title, float x, UnityEngine.Events.UnityAction click)
        {
            var tab = Box(armoryTabs, new Vector2(x, 0), new Vector2(142, 41), Vector2.up, RowInk);
            tab.name = name;
            Label(tab, title, Vector2.zero, tab.sizeDelta, 22, new Vector2(.5f, .5f), TextAlignmentOptions.Center);
            return MenuButton(tab, click);
        }

        void ShowShopForWeapon(int weapon)
        {
            ShowShop();
            if (EventSystem.current != null && menuActions[weapon - 1].interactable)
                EventSystem.current.SetSelectedGameObject(menuActions[weapon - 1].gameObject);
        }

        void ShowWorkbench()
        {
            int equipped = Array.IndexOf(weapons.weapons, weapons.GetCurrentWeapon());
            modificationWeapon = Game.OwnsWeapon(equipped) ? equipped : 0;
            Show(WeaponWorkbench, "무기 개조", "");
            RefreshPanel();
            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(weaponSelectors[modificationWeapon].gameObject);
        }

        void SelectWorkbenchWeapon(int weapon)
        {
            modificationWeapon = weapon;
            RefreshWorkbench();
        }

        void SetArmoryMode(string mode)
        {
            bool shop = mode == "shop";
            bool modifying = mode == WeaponWorkbench;
            armoryTabs.gameObject.SetActive(shop || modifying);
            workbench.gameObject.SetActive(modifying);
            balancePlate.gameObject.SetActive(shop || modifying || mode == "upgrades");
            bool armory = shop || modifying;
            panelInfo.gameObject.SetActive(!armory);
            purchaseTab.image.color = shop ? SelectedInk : RowInk;
            modificationTab.image.color = modifying ? SelectedInk : RowInk;
            purchaseTab.GetComponentInChildren<TextMeshProUGUI>().color = shop ? gold : muted;
            modificationTab.GetComponentInChildren<TextMeshProUGUI>().color = modifying ? gold : muted;

            for (int i = 0; i < 3; i++)
            {
                var rect = (RectTransform)menuActions[i].transform;
                rect.anchoredPosition = new Vector2(shop ? 42 : 46, shop ? -177 - i * 109 : -189 - i * 97);
                rect.sizeDelta = shop ? new Vector2(976, 93) : new Vector2(728, 82);
                menuActions[i].image.color = RowInk;
                shopRows[i].gameObject.SetActive(shop);
                buttonLabels[i].gameObject.SetActive(!shop);
            }
        }

        void RefreshShop()
        {
            var equipped = weapons.GetCurrentWeapon();
            for (int i = 0; i < 3; i++)
            {
                int weapon = i + 1;
                bool owned = Game.OwnsWeapon(weapon);
                bool active = owned && equipped == weapons.weapons[weapon];
                int price = RogueliteGame.WeaponPrices[weapon];
                bool affordable = Game.Progress.gold >= price;
                shopPrices[i].text = active ? "장착 중" : owned ? "장착" : affordable ? $"{price:N0} 골드 · 구매" : $"{price:N0} 골드 · 부족";
                shopPrices[i].color = active ? EquippedTint : owned || affordable ? gold : muted;
                menuActions[i].interactable = !active && (owned || affordable);
                menuActions[i].image.color = active ? SelectedInk : RowInk;
            }
        }

        void RefreshWorkbench()
        {
            for (int weapon = 0; weapon < weaponSelectors.Length; weapon++)
            {
                bool unlocked = Game.OwnsWeapon(weapon);
                bool selected = weapon == modificationWeapon;
                weaponSelectors[weapon].image.color = selected ? SelectedInk : RowInk;
                weaponStates[weapon].text = unlocked ? WeaponModifications.Title(Game.ActiveModification(weapon)) : "미보유";
                weaponStates[weapon].color = selected && unlocked ? gold : muted;
            }

            bool available = Game.OwnsWeapon(modificationWeapon);
            var current = Game.ActiveModification(modificationWeapon);
            workbenchTitle.text = RogueliteGame.WeaponNames[modificationWeapon];
            workbenchStatus.text = available ? "개조 하나 장착 가능" : "무기 구매 후 개조 가능";
            workbenchStatus.color = muted;
            workbenchArt.sprite = InterfaceSprite(WeaponArt[modificationWeapon]);
            workbenchArt.enabled = workbenchArt.sprite != null;
            workbenchArt.color = available ? Color.white : new Color(.72f, .76f, .81f, .64f);
            buyLockedWeapon.gameObject.SetActive(!available);
            if (!available) workbenchStatus.rectTransform.anchoredPosition = new Vector2(23, -48);
            else workbenchStatus.rectTransform.anchoredPosition = new Vector2(23, -62);

            for (int i = 0; i < 2; i++)
            {
                var mod = WeaponModifications.Option(modificationWeapon, i);
                var card = abilityCards[i];
                var (effect, detail) = ModEffect(mod);
                bool equipped = available && mod == current;
                bool owned = Game.OwnsModification(modificationWeapon, mod);
                int price = WeaponModifications.Price(mod);
                bool canAfford = Game.Progress.gold >= price;
                card.title.text = WeaponModifications.Title(mod);
                card.effect.text = effect;
                card.detail.text = detail;
                card.detail.color = mod is WeaponModification.LargeMagazine or WeaponModification.HeavyRounds
                    ? new Color32(232, 175, 132, 255) : muted;
                card.surface.color = equipped ? SelectedInk : RowInk;
                card.marker.enabled = equipped && card.marker.sprite != null;
                card.owned.gameObject.SetActive(available && owned && !equipped);
                card.action.text = !available ? "잠김" : equipped ? "장착 중" : owned ? "장착"
                    : canAfford ? $"{price:N0} 골드 · 구매 및 장착" : $"{price:N0} 골드 · 부족";
                card.action.color = equipped ? EquippedTint : available && (owned || canAfford) ? gold : muted;
                modificationActions[i].interactable = available && !equipped && (owned || canAfford);
            }

            standardLabel.text = current == WeaponModification.Standard && available ? "표준 장비 사용 중" : "표준 장비로 되돌리기";
            standardLabel.color = available && current == WeaponModification.Standard ? EquippedTint : muted;
            modificationActions[2].interactable = available && current != WeaponModification.Standard;
        }

        static (string effect, string detail) ModEffect(WeaponModification mod) => mod switch
        {
            WeaponModification.LightTrigger => ("사격 간격 -20%", ""),
            WeaponModification.HeavyRounds => ("탄환 피해 +30%", "사격 간격 +15%"),
            WeaponModification.DodgeChoke => ("첫 산탄 피해 +35%", "회피 후 2.5초 안에 발사"),
            WeaponModification.LargeMagazine => ("탄창 용량 +30%", "재장전 시간 +15%\n예비 탄창 수 유지"),
            _ => (WeaponModifications.Description(mod), "")
        };
    }
}
