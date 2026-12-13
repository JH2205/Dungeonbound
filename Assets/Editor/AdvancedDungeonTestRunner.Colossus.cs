using System.Collections;
using System.Linq;
using FPSGame;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public partial class AdvancedDungeonTestRunner
{
    IEnumerator TestColossusBoss()
    {
        yield return PrepareBoss(BossKind.Colossus, 773);
        var arena = Game.generator.Boss;
        var pillars = arena.GetComponentsInChildren<FoundryPillar>();
        Check(arena.room.roomSize == Vector2.one * 104 && arena.room.displayName.Contains("제련소")
            && pillars.Length == 6 && arena.transform.Find("Arena Ceiling") == null && Game.generator.NavigationVerified,
            "The colossus selects the navigable roofless foundry with a 104-metre floor and six cover pillars");
        arena.BeginIntro();
        Check(arena.Actor == null && arena.State == BossEncounterState.Intro, "The central colossus is summoned by the entrance");
        yield return new WaitForSecondsRealtime(1.4f);
        Check(arena.Actor != null && arena.Actor.agent == null && arena.Actor.transform.position == arena.fightStart.position
            && arena.Actor.transform.Find("Upper Body").localPosition.y < 3,
            "The giant initially sits at the center and needs no navigation agent");
        yield return new WaitForSecondsRealtime(2.95f);
        Capture("colossus-awakening");
        yield return new WaitForSecondsRealtime(1.1f);
        var actor = arena.Actor;
        Vector3 anchor = arena.fightStart.position;
        float modelTop = actor.GetComponentsInChildren<Renderer>().Where(r => r.enabled && r is MeshRenderer)
            .Max(renderer => renderer.bounds.max.y);
        Check(arena.State == BossEncounterState.Fighting && actor.transform.position == anchor && modelTop - anchor.y > 13.5f,
            "A giant more than 13.5 metres tall awakens at the exact arena centre");

        Game.weapons.EquipImmediately(0);
        var weapon = Game.weapons.GetCurrentWeapon();
        var armor = actor.GetComponentsInChildren<ColossusHitZone>().First(zone => zone.name == "Torso Armor");
        float armoredDamage = ShootColossusZone(weapon, armor);
        Check(Mathf.Abs(armoredDamage - weapon.damage * .4f) < .03f,
            "Real player shots deal 40 percent of their damage against armored stone");

        var camera = Game.player.playerCamera;
        float deadline = Time.realtimeSinceStartup + 9;
        while (!actor.CounterOpen && Time.realtimeSinceStartup < deadline) yield return null;
        Check(actor.CurrentPattern == BossPattern.FoundrySlam && actor.CounterOpen,
            "The first downward swing opens an arm fissure for a timed counter");
        var limb = actor.GetComponentsInChildren<ColossusHitZone>().Single(zone => zone.IsExposed);
        Vector3 radial = Vector3.ProjectOnPlane(limb.transform.position - anchor, Vector3.up).normalized;
        Move(limb.transform.position + radial * 8 + Vector3.up * (anchor.y + .06f - limb.transform.position.y),
            Quaternion.LookRotation(-radial).eulerAngles.y);
        yield return new WaitForSecondsRealtime(.11f);
        float weakDamage = ShootColossusZone(weapon, limb);
        Check(limb.name.Contains("Arm") && Mathf.Abs(weakDamage - weapon.damage * 1.8f) < .03f,
            "Circling the grounded arm and firing at its exposed fissure deals 180 percent damage");
        Capture("colossus-arm-fissure");
        Move(arena.Local(new Vector3(0, .06f, -26)), arena.facing.eulerAngles.y);
        arena.Health.TakeDamage(arena.Health.Maximum * .50f);

        deadline = Time.realtimeSinceStartup + 11;
        while (!pillars.Any(pillar => pillar.Collapsed) && Time.realtimeSinceStartup < deadline) yield return null;
        Check(actor.PhaseTwo && pillars.Count(pillar => pillar.Collapsed) == 2
            && pillars.Where(pillar => pillar.Collapsed).All(pillar => pillar.GetComponentsInChildren<Collider>().All(collider => !collider.enabled)),
            "Phase two removes the actual collision of two cover pillars and leaves the others intact");
        while ((!actor.ActionName.StartsWith("부채꼴 휩쓸기") || arena.Pool.ActiveZones == 0)
            && Time.realtimeSinceStartup < deadline) yield return null;
        Check(actor.CurrentPattern == BossPattern.FoundrySweep && arena.Pool.ActiveZones > 0, "The arm sweep previews its sector before resolving");
        yield return null;
        var hud = GameObject.Find("Roguelite HUD");
        var bossHud = hud.transform.Find("Boss HUD");
        var title = bossHud.GetComponentsInChildren<TextMeshProUGUI>().Single();
        Check(title.text == arena.BossName
            && Mathf.Approximately(bossHud.GetComponentInChildren<Slider>().value, arena.Health.Current / arena.Health.Maximum)
            && hud.GetComponentsInChildren<TextMeshProUGUI>().All(label => !label.text.Contains("휩쓸기")
                && !label.text.Contains("기둥이 무너집니다") && !label.text.Contains("공격 예고를 보고")),
            "The live danger zone remains visible with just the boss name and health on the HUD");
        camera.rotation = Quaternion.LookRotation(anchor + Vector3.up * 6 - camera.position);
        Capture("colossus-foundry-sweep");
        Move(arena.Local(new Vector3(0, .06f, -48)), arena.facing.eulerAngles.y);
        float safeHealth = Game.player.currentHealth;
        deadline = Time.realtimeSinceStartup + 5;
        while ((!actor.CounterOpen || actor.CurrentPattern != BossPattern.FoundrySweep)
            && Time.realtimeSinceStartup < deadline) yield return null;
        Check(actor.CounterOpen && Game.player.currentHealth == safeHealth
            && actor.GetComponentsInChildren<ColossusHitZone>().Single(zone => zone.IsExposed).name == "Chest Fissure",
            "Moving beyond the swept sector avoids damage and the chest fissure opens next");
        Move(arena.Local(new Vector3(0, .06f, -46)), arena.facing.eulerAngles.y);
        yield return new WaitForSecondsRealtime(.16f);
        float beforeWave = Game.player.currentHealth;
        deadline = Time.realtimeSinceStartup + 10;
        while (!actor.ActionName.StartsWith("두 번째 충격파") && Time.realtimeSinceStartup < deadline) yield return null;
        Check(actor.CurrentPattern == BossPattern.FoundryWave && actor.ActionName.StartsWith("두 번째 충격파")
            && Vector3.Distance(actor.transform.position, anchor) > 1, "The giant advances between patterns and sends two shockwaves from its new position");
        deadline = Time.realtimeSinceStartup + 2;
        while (Game.player.currentHealth == beforeWave && Time.realtimeSinceStartup < deadline) yield return null;
        float afterFirstWave = Game.player.currentHealth;
        Check(afterFirstWave < beforeWave, "The floor shockwave reaches a grounded player even on the outer walkway");
        Keys(Key.Space); yield return new WaitForSecondsRealtime(.98f); Keys();
        Check(Game.player.currentHealth == afterFirstWave, "A timed Rigidbody jump clears the second shockwave at the foundry edge");

        string bossName = arena.BossName;
        FinishBossForValidation(arena.Health);
        var portal = Game.returnPortal.GetComponent<ReturnPortalVisual>();
        deadline = Time.realtimeSinceStartup + 4;
        while (!portal.IsReady && Time.realtimeSinceStartup < deadline) yield return null;
        Check(arena.State == BossEncounterState.Victory && !actor.gameObject.activeSelf && portal.IsReady
            && arena.Pool.ActiveZones == 0, "Victory ends the giant's attacks and opens the foundry's portal");
        var exit = Game.returnPortal.transform;
        Move(exit.position - exit.forward * 3 + Vector3.up * .06f, exit.eulerAngles.y);
        yield return new WaitForSecondsRealtime(.15f);
        Keys(Key.E); yield return new WaitForSecondsRealtime(.16f); Keys(); yield return null;
        Check(Game.ui.OpenPanel == "result" && Game.LastExpeditionResult?.Boss == bossName,
            "The foundry portal offers the normal choices after victory");
        Game.ui.ActionButtons[1].onClick.Invoke();
        Check(Game.State == ExpeditionState.Hub && Game.Depth == 1, "Returning from the foundry sets the next run to depth one");
    }

    float ShootColossusZone(WeaponController weapon, ColossusHitZone zone)
    {
        weapon.ResetAmmo();
        var camera = Game.player.playerCamera;
        camera.rotation = Quaternion.LookRotation(zone.transform.position - camera.position);
        Physics.SyncTransforms();
        float health = Game.generator.Boss.Health.Current;
        Check(weapon.Fire(), "The equipped weapon fires at " + zone.name);
        return health - Game.generator.Boss.Health.Current;
    }
}
