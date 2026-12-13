using System;
using System.Collections;
using System.Linq;
using FPSGame;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using Object = UnityEngine.Object;

public partial class AdvancedDungeonTestRunner
{
    IEnumerator TestExpeditionMagazine()
    {
        var weapons = Game.weapons;
        var pistol = weapons.weapons[0];
        var automatic = weapons.weapons[2];
        while (Game.UpgradeLevel(2) < 5) Check(Game.BuyUpgrade(2), "The shop advances the permanent ammo upgrade");
        Check(weapons.ammoText.text == "40 / 160", "The fully upgraded pistol keeps four full spare magazines");
        int seed = Enumerable.Range(101, 100).First(value => ExpeditionRewards.Choose(value, false).Contains(ExpeditionReward.Magazine));
        yield return OpenTreasure(seed);
        automatic.currentClip = 3;
        automatic.currentReserve = 11;
        int choice = Array.IndexOf(Game.TreasureChoices, ExpeditionReward.Magazine);
        Game.ui.ActionButtons[choice].onClick.Invoke();
        Check(pistol.magazineSize == 42 && pistol.maxReserveAmmo == 168 && weapons.ammoText.text == "42 / 168"
            && automatic.currentClip == 5 && automatic.currentReserve == 17
            && !Game.ClaimTreasure(choice),
            "The dungeon chest raises the pistol from 40 / 160 to 42 / 168 and loads each new ammo slot once");
        Capture("weapon-expedition-magazine");

        automatic.currentClip = 0;
        var crate = Game.generator.Supply(Game.player.transform.position + Vector3.up * .55f, Game.generator.World.transform);
        float deadline = Time.realtimeSinceStartup + 2;
        while (crate != null && Time.realtimeSinceStartup < deadline) yield return null;
        Check(crate == null && pistol.currentClip == pistol.magazineSize && automatic.currentClip == automatic.magazineSize,
            "A supply crate fills the upgraded magazines of equipped and stowed weapons");

        yield return ReachBossArena();
        var boss = Game.generator.Boss;
        boss.BeginIntro();
        boss.CompleteIntro();
        FinishBossForValidation(boss.Health);
        deadline = Time.realtimeSinceStartup + 5;
        while (!Game.CanChooseExit && Time.realtimeSinceStartup < deadline) yield return null;
        pistol.currentClip = 4;
        pistol.currentReserve = 10;
        Game.ContinueExpedition();
        yield return WaitGenerated();
        Check(Game.Depth == 2 && pistol.magazineSize == 42 && pistol.maxReserveAmmo == 168
            && pistol.currentClip == 4 && pistol.currentReserve == 10,
            "The dungeon magazine and its remaining ammo carry into the next depth");
        Game.ReturnToHub();
        Check(pistol.currentClip == 40 && pistol.currentReserve == 160 && ProgressionSave.Load().ammoLevel == 5,
            "Returning to the hub keeps the purchased ammo upgrade and removes the dungeon bonus");
    }

    IEnumerator TestExpeditionRewards()
    {
        Game.AddGold(RogueliteGame.WeaponPrices[3]);
        Check(Game.BuyWeapon(3), "The reward playtest unlocks the sniper rifle through the normal shop");
        var unarmedChoices = ExpeditionRewards.Choose(189, false);
        Check(!unarmedChoices.Contains(ExpeditionReward.SniperWeakPoint) && unarmedChoices.Distinct().Count() == 3,
            "A player without a sniper rifle always gets three distinct usable reward choices");
        var seeds = Enumerable.Range(101, 30);
        Check(seeds.Select(seed => string.Join(",", ExpeditionRewards.Choose(seed, true))).Distinct().Count() > 4,
            "Different expedition seeds present different combinations of useful rewards");

        foreach (var wanted in new[] { ExpeditionReward.FastReload, ExpeditionReward.DodgeRound, ExpeditionReward.SniperWeakPoint })
        {
            int seed = seeds.First(value => ExpeditionRewards.Choose(value, true).Contains(wanted));
            yield return OpenTreasure(seed);
            var offered = Game.TreasureChoices.ToArray();
            if (wanted == ExpeditionReward.FastReload)
            {
                Game.ui.CancelPanel();
                Keys(Key.E);
                yield return new WaitForSecondsRealtime(.14f);
                Keys();
                Check(Game.ui.OpenPanel == "treasure" && offered.SequenceEqual(Game.TreasureChoices),
                    "Closing and reopening the treasure chest keeps the same offers");
                Capture("expedition-rewards");
            }
            int index = Array.IndexOf(Game.TreasureChoices, wanted);
            Check(index >= 0 && Game.ui.ActionButtons[index].interactable, wanted + " is offered on a real treasure button");
            Game.ui.ActionButtons[index].onClick.Invoke();
            Check(Game.ActiveRelic == wanted && !Game.OverlayOpen && !Game.ClaimTreasure(index), wanted + " can be selected once from the actual chest");

            if (wanted == ExpeditionReward.FastReload)
            {
                Game.weapons.EquipImmediately(0);
                var weapon = Game.weapons.GetCurrentWeapon();
                weapon.currentClip = 1;
                float start = Time.time;
                weapon.Reload();
                while (weapon.IsReloading() && Time.time < start + weapon.reloadTime) yield return null;
                Check(weapon.currentClip == weapon.magazineSize && Time.time - start < weapon.reloadTime * .88f,
                    "Fast reload completes and fills the real magazine earlier");
            }
            else yield return TestRewardDamage(wanted);

            Game.ReturnToHub();
            Check(Game.ActiveRelic == ExpeditionReward.None && !Game.DodgeRoundReady && Game.ReloadDurationMultiplier == 1,
                wanted + " expires when the expedition ends");
        }
        Game.ui.ShowResetConfirmation();
        Game.ui.ActionButtons[0].onClick.Invoke();
    }

    IEnumerator OpenTreasure(int seed)
    {
        Game.SeedOverride = seed;
        Game.BeginExpedition();
        yield return WaitGenerated();
        yield return Enter(0);
        Freeze();
        Kill();
        yield return OpenCurrentTreasure();
    }

    IEnumerator OpenCurrentTreasure()
    {
        int reward = Array.FindIndex(Game.rooms, room => room.rewardRoom);
        var nodes = Game.generator.Layout.nodes.Select(node => node.neighbors).ToArray();
        foreach (int next in DungeonLayout.Route(nodes, 0, reward).Skip(1))
        {
            yield return Enter(next);
            yield return ClearTestRoom(Game.rooms[next]);
        }
        var chest = RogueInteractable.All.Single(item => item.kind == InteractionKind.Treasure);
        Check(chest.CanUse, "The treasure chest can be used after clearing the route to it");
        Move(chest.transform.position + new Vector3(0, .06f, -3.6f));
        yield return new WaitForSecondsRealtime(.18f);
        Keys(Key.E);
        yield return new WaitForSecondsRealtime(.14f);
        Keys();
        yield return null;
        Check(Game.ui.OpenPanel == "treasure", "The treasure menu opens through the chest with E");
    }

    IEnumerator TestRewardDamage(ExpeditionReward wanted)
    {
        bool dodge = wanted == ExpeditionReward.DodgeRound;
        var arena = Game.generator.Boss;
        Vector3 point = arena.Local(new Vector3(0, .05f, -2));
        Check(NavMesh.SamplePosition(point, out var nav, 1, NavMesh.AllAreas), "The damage probe stands on clear arena ground");
        var probe = Object.Instantiate(Game.generator.palette.rifleman, nav.position, Quaternion.identity).GetComponent<EnemyAI>();
        probe.ConfigureDungeon(1800);
        probe.enabled = false;
        var collider = probe.GetComponent<CapsuleCollider>();
        var health = typeof(EnemyAI).GetField("currentHealth", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        Move(arena.Local(new Vector3(0, .06f, -12)), arena.facing.eulerAngles.y);
        Game.weapons.EquipImmediately(dodge ? 0 : 3);
        var weapon = Game.weapons.GetCurrentWeapon();
        float spread = weapon.spreadAngle;
        weapon.spreadAngle = 0;
        yield return new WaitForSecondsRealtime(.2f);
        if (dodge)
        {
            Keys(Key.C);
            yield return new WaitForSecondsRealtime(.06f);
            Keys();
            Check(Game.player.IsDodging && !Game.DodgeRoundReady, "The enhanced shot waits until the dodge motion ends");
            yield return new WaitForSecondsRealtime(.5f);
            Check(!Game.player.IsDodging && Game.DodgeRoundReady, "Completing a real dodge arms the enhanced round");
        }

        float FireAt(float height, DungeonSound impact)
        {
            weapon.ResetAmmo();
            var camera = Game.player.playerCamera;
            Vector3 target = collider.transform.TransformPoint(collider.center + Vector3.up * (collider.height * height));
            camera.rotation = Quaternion.LookRotation(target - camera.position);
            float before = (float)health.GetValue(probe);
            Check(weapon.Fire(), "The player's equipped weapon fires at the damage probe");
            Check(Game.Sound.GetComponentsInChildren<AudioSource>().Any(source => source.spatialBlend == 1
                && source.clip == Game.Sound.Clip(impact) && Vector3.Distance(source.transform.position, target) < 1),
                "A real hit plays " + impact + " at the enemy, using a positional audio source");
            return before - (float)health.GetValue(probe);
        }

        float enhanced = FireAt(dodge ? 0 : .40f, dodge ? DungeonSound.Hit : DungeonSound.WeakHit);
        float normal = FireAt(0, DungeonSound.Hit);
        float bonus = dodge ? 1.45f : 1.60f;
        Check(Mathf.Abs(normal - weapon.damage) < .03f && Mathf.Abs(enhanced - normal * bonus) < .03f,
            dodge ? "Only the first shot after a dodge deals 45 percent extra damage" : "A real sniper head hit gains 60 percent damage while a body shot stays normal");
        weapon.spreadAngle = spread;
        Object.Destroy(probe.gameObject);
        yield return null;
    }
}
