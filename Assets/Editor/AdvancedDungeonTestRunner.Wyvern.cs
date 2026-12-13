using System.Collections;
using FPSGame;
using UnityEngine;

public partial class AdvancedDungeonTestRunner
{
    IEnumerator TestWyvernBoss()
    {
        yield return PrepareBoss(BossKind.Wyvern, 773);
        var encounter = Game.generator.Boss;
        encounter.BeginIntro();
        Check(encounter.State == BossEncounterState.Intro && encounter.SpawnCount == 0, "The wyvern is created during its actual entrance");
        yield return new WaitForSecondsRealtime(1.5f);
        var wyvern = encounter.Actor;
        Check(wyvern != null && wyvern.agent == null && !encounter.Health.Vulnerable
            && wyvern.GetComponentInChildren<Animation>()["Flying_Idle"] != null,
            "The wyvern uses its original wing clips and no ground navigation agent");
        Vector3 hidden = wyvern.transform.position;
        yield return new WaitForSecondsRealtime(2.5f);
        Check(wyvern.transform.position.y > hidden.y + 1 && Vector3.Distance(wyvern.transform.position, hidden) > 13,
            "The revealed wyvern flies through the gate and climbs before the camera returns");
        Capture("wyvern-entrance");
        yield return new WaitForSecondsRealtime(1.4f);
        Check(encounter.Actor == wyvern && encounter.State == BossEncounterState.Fighting && encounter.Health.Vulnerable
            && !Game.CinematicActive, "The same airborne actor is hittable when the natural cinematic ends");

        Game.weapons.EquipImmediately(0);
        var weapon = Game.weapons.GetCurrentWeapon();
        weapon.ResetAmmo();
        var camera = Game.player.playerCamera;
        var hitbox = wyvern.GetComponent<CapsuleCollider>();
        camera.rotation = Quaternion.LookRotation(wyvern.transform.TransformPoint(hitbox.center) - camera.position);
        Physics.SyncTransforms();
        float before = encounter.Health.Current;
        Check(weapon.Fire() && encounter.Health.Current < before, "A real player shot hits the wyvern's airborne body");
        Capture("wyvern-flight");

        float limit = Time.realtimeSinceStartup + 5;
        while (wyvern.ShotsFired < 3 && Time.realtimeSinceStartup < limit) yield return null;
        Check(wyvern.ShotsFired >= 3 && wyvern.FirstWarningTime >= .4f, "The airborne volley warns before spawning real projectiles");
        limit = Time.realtimeSinceStartup + 6;
        while ((!wyvern.ActionName.StartsWith("급강하 ·") || encounter.Pool.ActiveZones == 0) && Time.realtimeSinceStartup < limit) yield return null;
        Check(wyvern.CurrentPattern == BossPattern.DivingSweep && encounter.Pool.ActiveZones > 0,
            "A floor lane previews the wyvern's crossing sweep");
        var move = Game.player.transform.position - encounter.facing * Vector3.forward * 7;
        Move(move, encounter.facing.eulerAngles.y);
        yield return null;
        float safeHealth = Game.player.currentHealth;
        yield return WaitForRaidAction(wyvern, "비룡 내려찍기 예고");
        Check(Mathf.Approximately(safeHealth, Game.player.currentHealth), "Moving off the airborne sweep lane prevents damage");
        var escape = Game.player.transform.position + encounter.facing * Vector3.right * 8;
        Game.player.ResetForExpedition(escape, encounter.facing.eulerAngles.y, false);

        limit = Time.realtimeSinceStartup + 6;
        while (!wyvern.CounterOpen && Time.realtimeSinceStartup < limit) yield return null;
        Check(wyvern.CounterOpen && wyvern.transform.position.y < hidden.y + .5f && Game.player.currentHealth == safeHealth,
            "The player can escape the dive lane and the wyvern descends into a counter window");
        before = encounter.Health.Current;
        encounter.Health.TakeDamage(20);
        Check(Mathf.Abs(before - encounter.Health.Current - 27) < .04f, "A landed wyvern takes the indicated 35 percent bonus damage");
        camera.rotation = Quaternion.LookRotation(wyvern.transform.position - camera.position);
        Capture("wyvern-counter-window");
        encounter.Health.TakeDamage(encounter.Health.Maximum * .45f);

        limit = Time.realtimeSinceStartup + 8;
        while ((wyvern.CurrentPattern != BossPattern.EmberRain || encounter.Pool.ActiveZones == 0) && Time.realtimeSinceStartup < limit)
            yield return null;
        Check(wyvern.PhaseTwo && wyvern.CurrentPattern == BossPattern.EmberRain && encounter.Pool.ActiveZones > 0
            && wyvern.transform.position.y > hidden.y + 1, "Second phase retakes flight and marks explosive landing zones");
        camera.rotation = Quaternion.LookRotation(wyvern.transform.position - camera.position);
        Capture("wyvern-second-phase");
        float startHeight = wyvern.transform.position.y;
        FinishBossForValidation(encounter.Health);
        yield return new WaitForSecondsRealtime(.51f);
        Check(encounter.State == BossEncounterState.Victory && wyvern.transform.position.y < startHeight - 1
            && encounter.Pool.ActiveZones == 0, "Defeating the wyvern drops it toward the ground and cancels incoming attacks");
        var portal = Game.returnPortal.GetComponent<ReturnPortalVisual>();
        limit = Time.realtimeSinceStartup + 4;
        while (!portal.IsReady && Time.realtimeSinceStartup < limit) yield return null;
        Check(portal.IsReady && !wyvern.gameObject.activeSelf, "The wyvern victory opens the normal return portal");
        Game.ReturnToHub();
    }
}
