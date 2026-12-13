using System.Collections;
using System.Linq;
using FPSGame;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public partial class AdvancedDungeonTestRunner
{
    IEnumerator TestExpeditionPolish()
    {
        float music = RogueOptions.Music, effects = RogueOptions.Effects, sensitivity = RogueOptions.Sensitivity, motion = RogueOptions.Motion;
        Game.ui.ShowPause();
        GameObject.Find("Open Settings").GetComponent<Button>().onClick.Invoke();
        var musicSlider = GameObject.Find("Music Volume").GetComponent<Slider>();
        var effectsSlider = GameObject.Find("Effects Volume").GetComponent<Slider>();
        musicSlider.value = 0;
        effectsSlider.value = .30f;
        GameObject.Find("Mouse Sensitivity").GetComponent<Slider>().value = .75f;
        GameObject.Find("Camera Motion").GetComponent<Slider>().value = 0;
        yield return new WaitForSecondsRealtime(.9f);
        Check(RogueOptions.Music == 0 && Mathf.Approximately(RogueOptions.Effects, .30f)
            && RogueOptions.Sensitivity == .75f && RogueOptions.Motion == 0 && PlayingTrack(DungeonSound.HubLoop) == null,
            "The pause sliders apply separate audio, sensitivity and camera options");
        Capture("expedition-settings", 1024, 768);
        musicSlider.value = music;
        effectsSlider.value = effects;
        GameObject.Find("Mouse Sensitivity").GetComponent<Slider>().value = sensitivity;
        GameObject.Find("Camera Motion").GetComponent<Slider>().value = motion;
        Game.ui.CancelPanel();
        Check(Game.ui.OpenPanel == "pause", "Closing settings returns to pause and keeps the game paused");
        Game.ui.CancelPanel();

        Game.SeedOverride = 101;
        Game.DepthOverride = 1;
        Game.BeginExpedition();
        yield return WaitGenerated(); yield return null;
        var signs = Game.rooms[Game.generator.RouteFork].GetComponentsInChildren<TextMeshPro>();
        var map = GameObject.Find("Dungeon Map").transform;
        Check(signs.Count(sign => sign.name is "Resupply Route Sign" or "Treasure Route Sign") == 2
            && map.GetComponentsInChildren<TMP_Text>().Length == 0
            && map.Find("Map Plot/Map Geometry/Map Resupply Icon") != null
            && map.Find("Map Plot/Map Geometry/Map Treasure Icon") != null,
            "The physical fork and the text-free minimap distinguish the two reward routes");
        Game.player.TakeDamage(2, Game.player.transform.position + Game.player.transform.right * 5);
        var direction = (RectTransform)GameObject.Find("Damage Direction").transform;
        Check(direction.anchoredPosition.x > 120 && direction.GetComponent<CanvasGroup>().alpha > .9f,
            "A hit from the right shows the right-side warning");

        var camera = Game.player.playerCamera;
        var probe = Object.Instantiate(Game.generator.palette.rifleman, Game.player.transform.position + camera.forward * 5,
            Quaternion.identity).GetComponent<EnemyAI>();
        probe.ConfigureDungeon(1000);
        probe.enabled = false;
        Physics.SyncTransforms();
        var weapon = Game.weapons.weapons[0];
        Game.weapons.EquipImmediately(0);
        var capsule = probe.GetComponent<CapsuleCollider>();
        float before = probe.CurrentHealth;
        Vector3 edge = capsule.bounds.center + camera.right * (capsule.bounds.extents.x + .105f);
        camera.rotation = Quaternion.LookRotation(edge - camera.position);
        weapon.ResetAmmo();
        Check(weapon.Fire() && Mathf.Abs(before - probe.CurrentHealth - weapon.damage) < .02f,
            "A normal body hit registers just outside the visible enemy collider");
        before = probe.CurrentHealth;
        Vector3 misses = capsule.bounds.center + camera.right * (capsule.bounds.extents.x + .34f);
        Vector3 nearDirection = camera.forward;
        camera.rotation = Quaternion.LookRotation(misses - camera.position);
        weapon.ResetAmmo();
        Check(weapon.Fire() && Mathf.Approximately(before, probe.CurrentHealth), "A wider miss remains a miss");
        camera.rotation = Quaternion.LookRotation(nearDirection);

        var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
        wall.transform.position = Vector3.Lerp(camera.position, capsule.bounds.center, .55f);
        wall.transform.localScale = new Vector3(2, 3, 2);
        Physics.SyncTransforms();
        before = probe.CurrentHealth;
        weapon.ResetAmmo();
        Check(weapon.Fire() && Mathf.Approximately(before, probe.CurrentHealth), "Aim tolerance cannot deal damage through cover");
        Object.Destroy(wall);
        Object.Destroy(probe.gameObject);

        yield return ReachBossArena();
        var supply = Game.rooms[Game.generator.SupplyRoute];
        Check(supply.GetComponentsInChildren<PickupItem>().Any(item => item.name == "Route Supply" || item.type == PickupItem.PickupType.BossSupply),
            "Taking the supply route provides supplies from an existing room");
        yield return OpenCurrentTreasure();
        Game.ui.ActionButtons[0].onClick.Invoke();
        var firstRelic = Game.WeaponRelic;
        Check(ExpeditionRewards.IsWeaponRelic(firstRelic), "The first chest equips its chosen weapon relic");

        var encounter = Game.generator.Boss;
        encounter.BeginIntro(); encounter.CompleteIntro();
        FinishBossForValidation(encounter.Health);
        float deadline = Time.realtimeSinceStartup + 6;
        while (!Game.CanChooseExit && Time.realtimeSinceStartup < deadline) yield return null;
        Check(Game.CanChooseExit, "The cleared boss lets the player carry a relic to the next depth");
        Game.ContinueExpedition(); yield return WaitGenerated(); yield return Enter(0);
        yield return ClearTestRoom(Game.rooms[0]);
        yield return OpenCurrentTreasure();
        Game.ui.ActionButtons[1].onClick.Invoke();
        Check(Game.WeaponRelic == firstRelic && ExpeditionRewards.IsSurvivalRelic(Game.SurvivalRelic),
            "A survival choice from the next chest coexists with the previous weapon relic");
        Game.ReturnToHub();
        Check(Game.WeaponRelic == ExpeditionReward.None && Game.SurvivalRelic == ExpeditionReward.None,
            "Both temporary relic slots clear at the end of a run");
    }

    IEnumerator TestArmoryPresentation()
    {
        Check(GameObject.Find("Expedition Gold") == null, "The upper-left expedition gold counter is hidden in the hub");
        Game.ui.SetPrompt("[ E ]  무기고 이용");
        var prompt = GameObject.Find("Interaction Prompt").GetComponentInChildren<TMP_Text>();
        Check(prompt.text.Contains("무기고") && prompt.fontSize >= 28, "The centered interaction prompt uses larger text in the hub");
        Capture("hub-interaction-prompt", 1215, 620);
        Game.ui.SetPrompt("");
        Game.ui.ShowShop();
        GameObject.Find("Weapon Modification Tab").GetComponent<Button>().onClick.Invoke();
        Check(Game.ui.OpenPanel == "modWeapon" && GameObject.Find("Weapon Workbench") != null,
            "The modification tab opens one workbench with a weapon rail and comparison cards");
        Check(GameObject.Find("Workbench Weapon 0").GetComponentInChildren<TMP_Text>().text == "권총"
            && Game.ui.ActionButtons[0].interactable && Game.ui.ActionButtons[1].interactable,
            "Both starting pistol choices appear and are affordable on a fresh save");
        yield return null;
        Capture("armory-pistol", 1024, 768);
        int pistolCost = WeaponModifications.Price(WeaponModification.LightTrigger) + WeaponModifications.Price(WeaponModification.HeavyRounds);
        Game.AddGold(pistolCost - Game.Progress.gold);
        yield return null;
        Game.ui.ActionButtons[0].onClick.Invoke();
        Game.ui.ActionButtons[1].onClick.Invoke();
        Game.ui.ActionButtons[0].onClick.Invoke();
        var saved = ProgressionSave.Load();
        Check(Game.Progress.gold == 0 && Game.ActiveModification(0) == WeaponModification.LightTrigger
            && Game.OwnsModification(0, WeaponModification.HeavyRounds)
            && saved.equippedModifications[0] == (int)WeaponModification.LightTrigger,
            "Pistol purchases persist and a purchased modification can be equipped again for free");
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
            && ProgressionSave.Load().equippedModifications[2] == (int)WeaponModification.LargeMagazine,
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
        Check(GameObject.Find("Menu Notice").GetComponent<TMP_Text>().text.Length == 0,
            "A previous workbench notice does not carry into the shop footer");
        var weaponName = Game.ui.ActionButtons[1].GetComponentsInChildren<TMP_Text>()
            .Single(label => label.text == RogueliteGame.WeaponNames[2]);
        Check(weaponName.fontSize >= 30 && MenuTextFits(weaponName), "The shop weapon name stays legible in its larger row");
        Game.ui.ShowUpgrades();
        yield return null;
        Capture("permanent-upgrades", 1024, 768);
        var upgradeLabel = Game.ui.ActionButtons[2].GetComponentInChildren<TMP_Text>();
        Check(upgradeLabel.fontSize >= 24 && MenuTextFits(upgradeLabel), "The larger permanent-upgrade rows fit both price and effect");
        Game.CloseOverlay();
    }

    IEnumerator TestPistolModificationsInCombat()
    {
        var pistol = Game.weapons.weapons[0];
        const System.Reflection.BindingFlags fields = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        var nextShot = typeof(WeaponController).GetField("nextTimeToFire", fields);
        foreach (var (mod, interval, damage) in new[]
        {
            (WeaponModification.LightTrigger, .80f, 1f),
            (WeaponModification.HeavyRounds, 1.15f, 1.30f)
        })
        {
            Check(Game.EquipModification(0, mod), "An owned pistol modification equips at the hub");
            Game.weapons.EquipImmediately(0);
            Game.DepthOverride = 1;
            Game.SeedOverride = 101;
            Game.BeginExpedition();
            yield return WaitGenerated();
            yield return null;

            var camera = Game.player.playerCamera;
            var onFloor = Game.player.transform.position + camera.forward * 4;
            var target = Object.Instantiate(Game.generator.palette.rifleman, onFloor, Quaternion.identity).GetComponent<EnemyAI>();
            target.ConfigureDungeon(1000);
            target.enabled = false;
            var capsule = target.GetComponent<CapsuleCollider>();
            camera.rotation = Quaternion.LookRotation(capsule.transform.TransformPoint(capsule.center) - camera.position);
            Physics.SyncTransforms();
            pistol.ResetAmmo();
            float before = target.CurrentHealth;
            Check(Game.weapons.GetCurrentWeapon() == pistol && pistol.Fire() && !pistol.Fire(),
                "The equipped pistol fires one round and starts a cooldown");
            Check(Mathf.Abs((float)nextShot.GetValue(pistol) - Time.time - pistol.fireRate * interval) < .003f
                && Mathf.Abs(before - target.CurrentHealth - pistol.damage * damage) < .03f,
                $"{mod} changes the real shot interval and body damage by the card's advertised amount");
            Check(!Game.EquipModification(0, WeaponModification.Standard), "Pistol modifications can only be swapped in the hub");
            Object.Destroy(target.gameObject);
            bool carriesGold = mod == WeaponModification.HeavyRounds;
            if (carriesGold) Game.AddGold(1234);
            Game.ReturnToHub();
            yield return null;
            var notice = GameObject.Find("Notification").GetComponent<TMP_Text>();
            Check((carriesGold ? notice.text.Contains(1234.ToString("N0")) : notice.text == "거점으로 돌아왔습니다.")
                && notice.textInfo.lineCount == 1 && MenuTextFits(notice),
                "The return message fits on one line with or without unbanked gold");
            Capture(carriesGold ? "return-notice-gold" : "return-notice-zero", 1024, 768);
        }
        Game.ui.Notify("경계 초소로 돌아왔습니다. 보유 골드와 장비는 유지되며 진입문에서 해금한 깊이를 다시 선택할 수 있습니다.");
        var longNotice = GameObject.Find("Notification").GetComponent<TMP_Text>();
        var lines = longNotice.text.Split('\n');
        Check(lines.Length == 2 && lines.All(line => line.Length > 10) && MenuTextFits(longNotice),
            "A longer Korean notice divides at a word boundary and fits inside the padded plate");
        Game.ui.Notify("");
    }

    static bool MenuTextFits(TMP_Text label)
    {
        label.ForceMeshUpdate();
        Vector2 rendered = label.GetRenderedValues(true);
        return rendered.x <= label.rectTransform.rect.width && rendered.y <= label.rectTransform.rect.height;
    }
}
