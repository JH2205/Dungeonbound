using System;
using System.Collections;
using System.Linq;
using FPSGame;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

public partial class AdvancedDungeonTestRunner
{
    IEnumerator PrepareBossArena(int seed)
    {
        Game.ReturnToHub(false); Game.SeedOverride = seed; Game.BeginExpedition(); yield return WaitGenerated(); yield return WaitForSpawns(Game.rooms[0]); Freeze();
        var graph = Game.generator.Layout.nodes.Select(n => n.neighbors).ToArray(); Kill();
        foreach (int next in DungeonLayout.Route(graph, 0, Game.rooms.Length - 2).Skip(1)) { yield return Enter(next); Kill(); }
        yield return new WaitForSecondsRealtime(.2f);
    }

    IEnumerator PrepareBoss(BossKind kind, int seed = 101)
    {
        yield return PrepareBossArena(seed);
        Game.generator.Boss.kind = kind;
    }
    IEnumerator TestBossEdition()
    {
        int goldBeforeLock = Game.Progress.gold;
        var locked = new System.IO.FileStream(ProgressionSave.FilePath, System.IO.FileMode.Open, System.IO.FileAccess.Read, System.IO.FileShare.Read);
        var release = new System.Threading.Thread(() => { System.Threading.Thread.Sleep(40); locked.Dispose(); }); release.Start();
        Game.AddGold(1); release.Join();
        Check(ProgressionSave.Load().gold == goldBeforeLock + 1, "Saving retries an actual short-lived Windows file lock and preserves the new balance");
        Check(JsonUtility.FromJson<ProgressionData>(System.IO.File.ReadAllText(ProgressionSave.FilePath + ".bak")).gold == goldBeforeLock, "Atomic save retry retains the previous balance as its backup");
        for (int seed = 1; seed <= 400; seed++)
        {
            var layout = DungeonLayout.Create(seed); var boss = layout.nodes.Last(); var c = boss.worldCenter;
            foreach (var node in layout.nodes.Take(layout.nodes.Length - 1))
            {
                Vector2 normal = (Vector2)node.cell * DungeonLayout.CellSize;
                if (Mathf.Abs(c.x-normal.x) < 40+node.Size.x/2+7.9f && Mathf.Abs(c.y-normal.y) < 40+node.Size.y/2+7.9f) throw new Exception("Boss arena overlaps at seed " + seed);
            }
            if (layout.bossKind != DungeonLayout.Create(seed).bossKind) throw new Exception("Nondeterministic boss selection");
        }
        Check(true, "400 seeds keep the 80m arena outside every normal room and select a repeatable boss");
        Check(Enumerable.Range(1,400).Select(s => DungeonLayout.Create(s).bossKind).Distinct().Count() == 3, "All three boss types are selected across seeded expeditions");
        yield return PrepareBoss(BossKind.Enforcer);
        var encounter = Game.generator.Boss;
        Check(encounter.Actor == null && encounter.SpawnCount == 0 && encounter.stageGate.activeSelf && encounter.innerSeal.activeSelf, "No boss is preplaced before the entrance cinematic");
        Check(Game.generator.BossSurface.agentTypeID == 1981401 && Game.generator.BossSurface.navMeshData != null, "Large bosses use a separately baked four-metre-high NavMesh agent type");
        Check(encounter.CanEnter && Game.rooms.Last().AliveCount == 0 && !Game.rooms.Last().Cleared, "An empty boss room cannot auto-clear and becomes available from the cleared route");
        var pedestal = Object.FindObjectsByType<RogueInteractable>(FindObjectsSortMode.None).Single(i => i.kind == InteractionKind.BossGate);
        Move(pedestal.transform.position - encounter.facing * Vector3.forward * 3.5f + Vector3.up * (-.94f), encounter.facing.eulerAngles.y);
        yield return new WaitForSecondsRealtime(.2f);
        Check(pedestal.transform == encounter.pedestal && encounter.sealCrest != null && encounter.revealLights.Length == 2,
            "The entry shrine, guiding approach and stage lighting are present in the generated dungeon");
        Check(Vector3.Distance(encounter.fightStart.position, encounter.playerStart.position) < 36,
            "The player and boss start close enough to engage without crossing the full arena");
        Capture("boss-antechamber");
        float hp = Game.player.currentHealth, stamina = Game.player.CurrentStamina;
        var cam = Game.player.playerCamera.GetComponent<Camera>(); Vector3 local = cam.transform.localPosition; Quaternion rotation = cam.transform.localRotation; float fov = cam.fieldOfView;
        var renderer = Game.weapons.GetCurrentWeapon().GetComponentsInChildren<Renderer>().First(r => r.enabled);
        Keys(Key.E); yield return new WaitForSecondsRealtime(.3f); Keys();
        Check(Game.CinematicActive && Time.timeScale == 1 && !Game.CanShoot && !renderer.enabled, "Cinematic input lock runs independently of pause and hides the first-person gun");
        Check(Game.Sound.Soundscape == DungeonSoundscape.Boss, "The boss entrance switches to the combat background track");
        Game.player.TakeDamage(100); Keys(Key.W, Key.LeftShift, Key.LeftAlt); Mouse(true); yield return new WaitForSecondsRealtime(.2f); Keys(); Mouse(false);
        Check(Game.player.currentHealth == hp && Mathf.Abs(Game.player.CurrentStamina - stamina) < .01f, "Cinematic blocks incoming damage, running and dodge stamina costs");
        Game.ui.ShowPause(); float elapsed = encounter.IntroElapsed; yield return new WaitForSecondsRealtime(.4f);
        Check(encounter.IntroElapsed == elapsed && Game.CinematicActive, "ESC pause freezes the entrance without releasing its input lock");
        Game.CloseOverlay(); yield return new WaitForSecondsRealtime(.5f);
        Check(encounter.Actor != null && encounter.SpawnCount == 1 && !encounter.Health.Vulnerable, "The boss is instantiated once behind the opaque gate during the cue");
        Check(encounter.NameReveal == 0, "The boss name stays hidden while the character is concealed by the stage gate");
        if (encounter.IntroElapsed < 1.27f) Capture("boss-threshold");
        encounter.Health.TakeDamage(100); Check(encounter.Health.Current == encounter.Health.Maximum, "Boss cannot be damaged during entrance");
        yield return new WaitForSecondsRealtime(2.05f);
        Check(Vector3.Distance(encounter.Actor.transform.position, encounter.stageSpawn.position) > 8, "The boss actually walks out of the opened gate during the entrance");
        Check(encounter.NameReveal > .9f && encounter.revealLights.All(l => l.intensity > 5), "The stage lighting and boss title rise with the reveal");
        Capture("boss-enforcer-intro");
        float limit = Time.realtimeSinceStartup + 6;
        while (Game.CinematicActive && Time.realtimeSinceStartup < limit) yield return null;
        Check(encounter.State == BossEncounterState.Fighting && encounter.SpawnCount == 1 && !Game.CinematicActive && encounter.Health.Vulnerable, "Natural cinematic completion starts one vulnerable boss and releases player control");
        Check(Vector3.Distance(cam.transform.localPosition,local) < .03f && Quaternion.Angle(cam.transform.localRotation,rotation) < .5f && Mathf.Abs(cam.fieldOfView-fov)<.1f && renderer.enabled, "Camera position, orientation, FOV and the original gun rendering return after the cinematic");
        Check(Vector3.Dot(cam.transform.forward, encounter.facing * Vector3.forward) > .99f, "Restored gameplay view faces the boss rather than the sealed entrance");
        yield return null; Capture("boss-enforcer-fight");
        Game.player.maxHealth = 10000; Game.player.currentHealth = 10000;
        float damageBefore = encounter.Health.Current;
        foreach (var weapon in Game.weapons.weapons)
        {
            Game.Progress.ownedWeapons[Array.IndexOf(Game.weapons.weapons, weapon)] = true;
            Game.weapons.EquipImmediately(Array.IndexOf(Game.weapons.weapons, weapon));
            // 카메라 정면에 보스를 배치해 네 무기의 실제 레이캐스트 피격 확인
            encounter.Actor.StopFight(); encounter.Actor.agent.Warp(Game.player.transform.position + Game.player.transform.forward * 8);
            weapon.spreadAngle = 0; weapon.ResetAmmo(); yield return new WaitForSecondsRealtime(.2f); float individual = encounter.Health.Current; weapon.Fire(); yield return null;
            Check(encounter.Health.Current < individual, "Actual gun slot " + Array.IndexOf(Game.weapons.weapons, weapon) + " damages the boss");
        }
        Check(encounter.Health.Current < damageBefore - 100, "All four existing guns damage the boss through the shared damage contract");
        encounter.Health.TakeDamage(encounter.Health.Maximum * .65f);
        Check(encounter.Actor.PhaseTwo && Object.FindObjectsByType<PickupItem>(FindObjectsSortMode.None).Count(p => p.transform.IsChildOf(encounter.transform)) == 2, "Boss enters phase two and each 70/35-percent supply threshold fires once");
        int balance = Game.Progress.gold;
        encounter.Health.TakeDamage(100000); yield return null; yield return null;
        Check(encounter.State == BossEncounterState.Victory && Game.Progress.gold == balance + 200 && Game.rooms.Last().Cleared, "Boss defeat pays exactly 200 gold as the victory animation starts");
        yield return null; Check(Game.Progress.gold == balance + 200 && encounter.Pool.ActiveShots == 0 && encounter.Pool.ActiveZones == 0, "Victory cannot pay twice and clears pooled hazards");
        Game.player.maxHealth = 100;

        foreach (BossKind kind in new[] { BossKind.Enforcer, BossKind.Marksman, BossKind.Bombardier })
        {
            yield return PrepareBoss(kind, 773);
            encounter = Game.generator.Boss; encounter.BeginIntro();
            Keys(Key.Space); yield return new WaitForSecondsRealtime(.5f); Keys(); yield return null;
            Check(encounter.State == BossEncounterState.Fighting && encounter.SpawnCount == 1, kind + " supports an early held-Space skip without duplicate spawning");
            Check(encounter.Actor.GetComponent<EnemyAI>() == null && encounter.Actor.agent.agentTypeID == 1981401, kind + " runs a separate boss brain and correct navigation type");
            Check(encounter.Actor.AudioReady, kind + " initializes spatial gun audio even though the ordinary weapon controller is disabled");
            Game.player.maxHealth = 10000; Game.player.currentHealth = 10000;
            int peakShots = 0, peakZones = 0; bool danger = false, reposition = false; Vector3 start = encounter.Actor.transform.position;
            var patterns = new System.Collections.Generic.HashSet<BossPattern>();
            limit = Time.realtimeSinceStartup + 38;
            while (encounter.Actor.AttacksCompleted < 3 && Time.realtimeSinceStartup < limit)
            {
                peakShots = Mathf.Max(peakShots,encounter.Pool.ActiveShots); peakZones = Mathf.Max(peakZones,encounter.Pool.ActiveZones);
                danger |= peakShots > 0 || peakZones > 0;
                reposition |= Vector3.Distance(start, encounter.Actor.transform.position)>1;
                if (encounter.Actor.CurrentPattern != BossPattern.None) patterns.Add(encounter.Actor.CurrentPattern);
                if (encounter.Pool.ActiveZones > 0 || encounter.Actor.ActionName.Contains("저격")) CaptureOnce(kind.ToString(), encounter.Actor.AttacksCompleted);
                yield return null;
            }
            Check(encounter.Actor.FirstWarningTime >= .4f && encounter.Actor.FirstWarningTime < 1.45f, kind + " quickly starts a telegraph after a distinct grace period");
            Check(encounter.Actor.AttacksCompleted >= 3 && danger && reposition && patterns.Count >= 3, kind + " cycles distinct telegraphed attacks while physically repositioning");
            Check(peakShots <= 40 && peakZones <= 3 && encounter.transform.GetComponentsInChildren<LineRenderer>(true).Length <= 5, kind + " keeps attacks within fixed pool and danger-zone limits");
            Capture("boss-" + kind.ToString().ToLowerInvariant() + "-combat");
            var signature = kind == BossKind.Enforcer ? BossPattern.CrushCombo : kind == BossKind.Marksman ? BossPattern.DoubleSnipe : BossPattern.TwinShockwave;
            encounter.Health.TakeDamage(encounter.Health.Maximum * .55f);
            limit = Time.realtimeSinceStartup + 10;
            while (encounter.Actor.CurrentPattern != signature && Time.realtimeSinceStartup < limit) yield return null;
            Check(encounter.Actor.CurrentPattern == signature, kind + " performs its unique second-phase attack as soon as the previous attack is over");
            int completed = encounter.Actor.AttacksCompleted;
            Vector3 signatureStart = encounter.Actor.transform.position;
            while (encounter.Actor.AttacksCompleted == completed && Time.realtimeSinceStartup < limit) yield return null;
            Check(encounter.Actor.AttacksCompleted > completed, kind + " completes its second-phase sequence");
            if (kind == BossKind.Enforcer)
                Check(Vector3.Distance(signatureStart, encounter.Actor.transform.position) > 3, "The Enforcer travels along its previewed charge path during the combo");
            Game.player.maxHealth = 100; Game.ReturnToHub(false); yield return null;
            Check(!Game.CinematicActive && encounter.Actor == null && encounter.Pool.ActiveShots == 0 && encounter.Pool.ActiveZones == 0, kind + " cleans up actors and hazards on return to hub");
        }

        yield return PrepareBoss(BossKind.Marksman);
        encounter = Game.generator.Boss; encounter.BeginIntro(); yield return new WaitForSecondsRealtime(1.8f);
        var actor = encounter.Actor; encounter.CompleteIntro();
        Check(encounter.Actor == actor && encounter.SpawnCount == 1, "Skipping after the spawn cue preserves the same boss instance");
        encounter.Actor.StopFight(); encounter.Pool.Clear();
        float budgetBefore = Game.player.currentHealth; int budgetId = encounter.Pool.NextAttack(); encounter.Pool.SetDamageBudget(budgetId, 30);
        for (int i = 0; i < 10; i++) encounter.Pool.Hurt(6,budgetId);
        Check(Game.player.currentHealth == budgetBefore - 30, "A fan attack can hit multiple pellets but never exceeds its shared damage budget");
        Game.player.RestoreHealth(1000);
        var playerAim = Game.player.AimPoint; float projectileBefore = Game.player.currentHealth;
        encounter.Pool.Shoot(playerAim + encounter.facing * Vector3.forward * 5, encounter.facing * Vector3.back, 65, 9, encounter.Pool.NextAttack());
        yield return new WaitForSecondsRealtime(.2f);
        Check(Game.player.currentHealth == projectileBefore - 9, "A fast pooled boss projectile hits the actual player capsule through a swept collision test");
        Game.player.RestoreHealth(1000);
        // 실제 충격파 판정: 지상 피격, 같은 공격 재피격 방지, 점프 회피
        var ground = Game.player.transform.position; ground.y = encounter.transform.position.y;
        float before = Game.player.currentHealth; int attack = encounter.Pool.NextAttack();
        encounter.Pool.Strip(ground, encounter.facing * Vector3.forward, 10, 1.9f, .30f, 22, attack);
        yield return new WaitForSecondsRealtime(.41f);
        Check(Game.player.currentHealth == before - 22, "A player inside a marked barrage strip takes damage when the warning ends");
        var outside = ground + encounter.facing * Vector3.right * 3.1f + Vector3.up * .06f;
        Move(outside, encounter.facing.eulerAngles.y);
        yield return new WaitForSecondsRealtime(.18f);
        before = Game.player.currentHealth;
        encounter.Pool.Strip(ground, encounter.facing * Vector3.forward, 10, 1.9f, .30f, 22, encounter.Pool.NextAttack());
        yield return new WaitForSecondsRealtime(.41f);
        Check(Game.player.currentHealth == before, "Moving sideways outside the marked barrage strip avoids damage");
        Move(encounter.playerStart.position);
        yield return new WaitForSecondsRealtime(.18f);
        before = Game.player.currentHealth; attack = encounter.Pool.NextAttack();
        encounter.Pool.Danger(ground, 3, .4f, 18, attack, true); yield return new WaitForSecondsRealtime(.5f);
        Check(Game.player.currentHealth == before-18, "A grounded player is hit once by a passing shockwave");
        Move(encounter.playerStart.position); yield return new WaitForSecondsRealtime(.15f); Keys(Key.Space); yield return new WaitForSecondsRealtime(.18f); Keys();
        before = Game.player.currentHealth; encounter.Pool.Danger(ground, 3, .25f, 18, encounter.Pool.NextAttack(), true); yield return new WaitForSecondsRealtime(.3f);
        Check(Game.player.currentHealth == before, "Real Rigidbody jumping clears the low shockwave collision band");
        balance = Game.Progress.gold; encounter.Health.TakeDamage(100000); Game.player.TakeDamage(100000); yield return null; yield return null;
        Check(encounter.State == BossEncounterState.Failed && Game.State == ExpeditionState.Dead && Game.Progress.gold == balance && !Game.returnPortal.activeSelf, "Same-frame player and boss death resolves as failure without a victory payout");
        Game.ReturnToHub(false);
        yield return PrepareBoss(BossKind.Bombardier);
        encounter = Game.generator.Boss; encounter.BeginIntro(); yield return new WaitForSecondsRealtime(1);
        Game.ReturnToHub(false); yield return null;
        Check(!Game.CinematicActive && Game.State == ExpeditionState.Hub && encounter.Actor == null && Time.timeScale == 1 && Game.weapons.GetCurrentWeapon().GetComponentsInChildren<Renderer>().Any(r => r.enabled), "Returning to hub during a cinematic restores camera, gun, time and control");
        Game.ui.ShowResetConfirmation(); Game.ui.ActionButtons[0].onClick.Invoke();
        yield return TestBossRotationAtDepthOne();
    }

    IEnumerator TestBossRotationAtDepthOne()
    {
        var randomState = UnityEngine.Random.state;
        UnityEngine.Random.InitState(2205);
        try
        {
            yield return PrepareBossArena(0);
            var abandoned = Game.generator.Boss;
            abandoned.BeginIntro();
            yield return new WaitForSecondsRealtime(.1f);
            Game.ReturnToHub(false);
            Check(Game.Progress.seenBosses == 0 && ProgressionSave.Load().seenBosses == 0,
                "Leaving the entrance cinematic before combat does not consume a boss in the rotation");

            var bosses = new System.Collections.Generic.List<BossKind>();
            for (int run = 0; run < 4; run++)
            {
                yield return PrepareBossArena(0);
                var encounter = Game.generator.Boss;
                Check(Game.Rank == 1 && Game.Progress.completedRuns == 0 && encounter.CanEnter,
                    "Ordinary expedition " + (run + 1) + " reaches its boss at depth one without needing an earlier victory");
                encounter.BeginIntro();
                encounter.CompleteIntro();
                Check(encounter.State == BossEncounterState.Fighting && encounter.SpawnCount == 1,
                    "Ordinary expedition " + (run + 1) + " starts its chosen boss without a test override");
                bosses.Add(encounter.kind);
                Game.ReturnToHub(false);

                if (run == 0)
                {
                    int expected = 1 << (int)bosses[0];
                    SceneManager.LoadScene("HubDungeon");
                    yield return new WaitForSecondsRealtime(.85f);
                    Pair();
                    Check(Game.Progress.seenBosses == expected && Game.Progress.lastBoss == expected,
                        "Boss rotation survives scene reload even when the player has not won a run");
                }
            }
            Check(bosses.Take(3).Distinct().Count() == DungeonLayout.BossKindCount,
                "The first three actual fights at depth one include all three bosses: " + string.Join(", ", bosses.Take(3)));
            Check(bosses[2] != bosses[3], "A fresh boss rotation begins without repeating the last encounter");
            Game.ui.ShowResetConfirmation(); Game.ui.ActionButtons[0].onClick.Invoke();
            Check(Game.Progress.seenBosses == 0 && ProgressionSave.Load().lastBoss == 0,
                "Starting a new game clears the boss encounter history");
        }
        finally { UnityEngine.Random.state = randomState; }
    }
    readonly System.Collections.Generic.HashSet<string> bossCaptures = new System.Collections.Generic.HashSet<string>();
    void CaptureOnce(string kind, int pattern) { string key = kind + "-pattern-" + pattern; if (bossCaptures.Add(key)) Capture("boss-" + key); }
}
