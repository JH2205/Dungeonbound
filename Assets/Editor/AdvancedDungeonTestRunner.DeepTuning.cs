using System;
using System.Collections;
using System.Linq;
using FPSGame;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

public partial class AdvancedDungeonTestRunner
{
    IEnumerator TestEliteDoorClearance()
    {
        const int depth = 9;
        int seed = Enumerable.Range(1, 4000).Select(i => i * 2).First(candidate =>
        {
            var layout = DungeonLayout.Create(candidate, depth);
            var room = layout.nodes.Single(node => node.template == RoomTemplate.Treasury);
            return room.cell.x != layout.nodes[room.neighbors[0]].cell.x;
        });
        Game.DepthOverride = depth;
        Game.SeedOverride = seed;
        Game.BeginExpedition();
        yield return WaitGenerated();
        var treasury = Game.rooms.Single(room => room.EliteReward);
        string door = treasury.roomIndex + " -> " + treasury.connections[0];
        Check(Game.generator.NavigationVerified, $"Seed {seed} generates the elite treasury with the {door} side door");
        var covers = treasury.GetComponentsInChildren<BoxCollider>().Where(collider =>
        {
            Vector3 offset = collider.bounds.center - treasury.transform.position;
            return Mathf.Abs(Mathf.Abs(offset.x) - 3.9f) < .1f && Mathf.Abs(offset.z) < .1f;
        }).ToArray();
        Check(covers.Length == 2, "Both elite cover boxes are present beside the clear approach");
        var positions = covers.Select(cover => cover.transform.position).ToArray();
        bool reproduced = false;
        try
        {
            for (int i = 0; i < covers.Length; i++)
                covers[i].transform.position += Vector3.right * Mathf.Sign(positions[i].x - treasury.transform.position.x) * 1.1f;
            Physics.SyncTransforms();
            Game.generator.ValidateDoorApproaches();
        }
        catch (InvalidOperationException failure)
        {
            reproduced = failure.Message.Contains(door);
        }
        finally
        {
            for (int i = 0; i < covers.Length; i++) covers[i].transform.position = positions[i];
            Physics.SyncTransforms();
        }
        Check(reproduced, "The previous cover placement blocks the east-west elite treasury door");
        Game.generator.ValidateDoorApproaches();
        Check(true, "The revised cover leaves the same side door clear");
        Game.ReturnToHub();
    }

    IEnumerator TestWeaponAndStaminaTuning()
    {
        Game.AddGold(2000);
        for (int i = 1; i <= 3; i++) Game.BuyWeapon(i);
        Game.weapons.EquipImmediately(0);
        foreach (string name in new[] { "MachineGun", "Shotgun", "Sniper", "Pistol" })
        {
            mouse.MakeCurrent();
            InputSystem.QueueStateEvent(mouse, new MouseState { scroll = Vector2.down * 120 });
            yield return null;
            Mouse(false);
            float limit = Time.realtimeSinceStartup + 1.5f;
            while (Game.weapons.GetCurrentWeapon()?.name != name && Time.realtimeSinceStartup < limit) yield return null;
            Check(Game.weapons.GetCurrentWeapon()?.name == name, "Scrolling down equips " + name);
        }

        Game.DepthOverride = 1;
        Game.SeedOverride = 101;
        Game.BeginExpedition();
        yield return WaitGenerated();
        yield return Enter(0);
        Freeze();
        Game.weapons.EquipImmediately(3);
        var sniper = Game.weapons.GetCurrentWeapon();
        sniper.ResetAmmo();
        Check(Mathf.Approximately(sniper.fireRate, .95f) && sniper.Fire() && !sniper.Fire(),
            "The sniper starts a 0.95-second fire cooldown");
        yield return new WaitForSeconds(1.01f);
        Check(sniper.Fire(), "The sniper can fire again before the previous 1.5-second interval");

        Move(Game.dungeonSpawn.position, Game.dungeonSpawn.eulerAngles.y);
        yield return new WaitForSecondsRealtime(.16f);
        Keys(Key.LeftAlt);
        yield return new WaitForSecondsRealtime(.13f);
        Keys();
        Check(Game.player.IsDodging && Mathf.Abs(Game.player.CurrentStamina - 98) < .5f,
            "A real slide spends 22 of the new 120 stamina");
        Game.player.ResetForExpedition(Game.player.transform.position, Game.player.transform.eulerAngles.y, false);
        sniper.currentClip = 1;
        const int initialReserve = 5;
        sniper.currentReserve = initialReserve;
        sniper.Reload();
        Check(sniper.IsReloading(), "The pickup test begins while reloading an incomplete magazine");
        var supply = Game.generator.Supply(Game.player.transform.position + Vector3.up * .70f, Game.generator.World.transform);
        yield return new WaitForSecondsRealtime(.14f);
        int expected = Mathf.Min(sniper.maxReserveAmmo, initialReserve + Mathf.RoundToInt(sniper.maxReserveAmmo * .2f));
        Check(supply == null && sniper.currentClip == sniper.magazineSize
            && !sniper.IsReloading() && sniper.currentReserve == expected,
            "Collecting a supply fills the equipped magazine immediately, finishes the reload and preserves the reserve grant");
        sniper.currentClip = 1;
        var healthPickup = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/HealthPickup.prefab");
        var health = UnityEngine.Object.Instantiate(healthPickup, Game.player.transform.position + Vector3.up * .7f, Quaternion.identity);
        yield return new WaitForSecondsRealtime(.16f);
        Check(health == null && sniper.currentClip == sniper.magazineSize && sniper.currentReserve == expected,
            "The health pickup also tops up the active magazine without changing reserve ammunition");
        Game.ReturnToHub();
    }

    IEnumerator TestDeepBossPatterns()
    {
        Game.DepthOverride = 7;
        yield return PrepareBossArena(101);
        var boss = Game.generator.Boss;
        boss.BeginIntro(); boss.CompleteIntro();
        Game.player.maxHealth = Game.player.currentHealth = 1000;
        yield return WaitForRaidAction(boss.Actor, "망령 영혼탄");
        yield return WaitForRaidAction(boss.Actor, "망령 교차 저주");
        yield return new WaitForSeconds(.17f);
        Check(boss.Actor.ShotsFired >= 5 && boss.Pool.ActiveZones == 2, "The wraith uses a real five-shot fan and two staggered curse lines");
        boss.Health.TakeDamage(boss.Health.Maximum * .65f);
        yield return WaitForRaidAction(boss.Actor, "망령 연속 추적");
        Check(boss.Actor.PhaseTwo, "The wraith unlocks repeated pursuit when weakened");
        Game.ReturnToHub();

        Game.DepthOverride = 8;
        yield return PrepareBossArena(101);
        boss = Game.generator.Boss;
        boss.BeginIntro(); boss.CompleteIntro();
        Game.player.maxHealth = Game.player.currentHealth = 1000;
        yield return WaitForRaidPattern(boss.Actor, BossPattern.FlameTrail, boss.Pool, 1);
        boss.Health.TakeDamage(boss.Health.Maximum * .65f);
        yield return WaitForRaidPattern(boss.Actor, BossPattern.CrossFlames, boss.Pool, 2);
        Check(boss.Actor.PhaseTwo, "The wyvern gains a staggered second flame lane in phase two");
        Game.ReturnToHub();

        Game.DepthOverride = 9;
        yield return PrepareBossArena(101);
        boss = Game.generator.Boss;
        boss.BeginIntro(); boss.CompleteIntro();
        Game.player.maxHealth = Game.player.currentHealth = 1000;
        Vector3 spawn = boss.Actor.transform.position;
        yield return WaitForRaidPattern(boss.Actor, BossPattern.FoundryFlares, boss.Pool, 3);
        Check(Vector3.Distance(boss.Actor.transform.position, spawn) > 3, "The colossus leaves its dais and attacks from its new position");
        boss.Health.TakeDamage(boss.Health.Maximum * .65f);
        yield return WaitForRaidPattern(boss.Actor, BossPattern.FoundryPincer, boss.Pool, 2);
        Check(boss.Actor.PhaseTwo, "The colossus uses two offset arm sectors in phase two");
        Game.ReturnToHub();

        Game.DepthOverride = 10;
        yield return PrepareBossArena(101);
        boss = Game.generator.Boss;
        boss.BeginIntro(); boss.CompleteIntro();
        Game.player.maxHealth = Game.player.currentHealth = 1000;
        yield return WaitForRaidAction(boss.Actor, "화석 야수 발구르기 준비");
        var animation = boss.Actor.GetComponentInChildren<Animation>();
        var jump = animation.Cast<AnimationState>().Single(clip => clip.name.EndsWith("TRex_Jump"));
        float deadline = Time.time + 4;
        bool observedJump = false;
        while (!boss.Actor.ActionName.Contains("착지 충격파") && Time.time < deadline)
        {
            if (animation.IsPlaying(jump.name) && jump.time > .36f)
            {
                observedJump = true;
                Check(boss.Pool.ActiveZones < 2, "No damaging shockwave is emitted during the authored leap");
                break;
            }
            yield return null;
        }
        yield return WaitForRaidAction(boss.Actor, "화석 야수 착지 충격파");
        Check(observedJump && jump.time >= .65f, "The shockwave starts at the original animation's landing pose");
        yield return WaitForRaidAction(boss.Actor, "화석 야수 부채꼴 깨물기");
        Vector3 pose = boss.Actor.transform.forward;
        Vector3 toPlayer = Vector3.ProjectOnPlane(Game.player.transform.position - boss.Actor.transform.position, Vector3.up);
        yield return new WaitForSeconds(.86f);
        Check(Vector3.Angle(pose, toPlayer) < 8 && Vector3.Angle(pose, boss.Actor.transform.forward) < 1,
            "The Rex faces and keeps the same frontal bite direction as its telegraph");
        yield return WaitForRaidAction(boss.Actor, "화석 야수 꼬리 휩쓸기");
        Game.ReturnToHub();
    }

    IEnumerator WaitForRaidAction(BossBrain actor, string action)
    {
        float limit = Time.time + 48;
        while (actor.ActionName != action && Time.time < limit) yield return null;
        Check(actor.ActionName == action, "The boss telegraphs " + action);
    }

    IEnumerator WaitForRaidPattern(BossBrain actor, BossPattern pattern, BossAttackPool pool, int zones)
    {
        float limit = Time.time + 48;
        while ((actor.CurrentPattern != pattern || pool.ActiveZones < zones) && Time.time < limit) yield return null;
        Check(actor.CurrentPattern == pattern && pool.ActiveZones >= zones, "The actual scene runs " + pattern + " with " + zones + " danger zones");
    }
}
