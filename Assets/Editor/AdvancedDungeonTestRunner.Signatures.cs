using System.Collections;
using System.Linq;
using FPSGame;
using UnityEngine;
using UnityEngine.InputSystem;

public partial class AdvancedDungeonTestRunner
{
    IEnumerator TestGhostReflections()
    {
        Game.DepthOverride = 7;
        yield return PrepareBossArena(101);
        var arena = Game.generator.Boss;
        arena.BeginIntro(); arena.CompleteIntro();
        Game.player.maxHealth = Game.player.currentHealth = 1600;
        var reflections = arena.GetComponentsInChildren<Transform>(true).Where(t => t.name == "Crypt Reflection")
            .Select(t => t.GetComponentInChildren<Animation>(true)).ToArray();
        Check(reflections.Length == 2, "The ghost arena reuses two reflection models");
        yield return WaitForRaidAction(arena.Actor, "묘역의 잔영");
        float deadline = Time.time + 3;
        while (reflections.Any(reflection => !reflection.isActiveAndEnabled) && Time.time < deadline) yield return null;
        yield return VerifyFloatingReflections(reflections, "the first appearance");

        yield return WaitForRaidPattern(arena.Actor, BossPattern.GhostSoulBind, arena.Pool, 3);
        yield return VerifyFloatingReflections(reflections, "reuse during Soul Bind");
        FinishBossForValidation(arena.Health);
        yield return new WaitForSeconds(.18f);
        var original = arena.Actor.GetComponentInChildren<Animation>();
        Check(arena.State == BossEncounterState.Victory && reflections.All(reflection => !reflection.isActiveAndEnabled)
            && original.Cast<AnimationState>().Any(state => state.name.Contains("Death") && original.IsPlaying(state.name)),
            "Victory hides the reflections and plays the death clip on the ghost actor");
    }

    IEnumerator VerifyFloatingReflections(Animation[] reflections, string appearance)
    {
        var playing = new System.Collections.Generic.HashSet<string>();
        bool floating = true;
        float end = Time.time + .26f;
        while (Time.time < end)
        {
            floating &= reflections.All(reflection => reflection.isActiveAndEnabled
                && reflection.Cast<AnimationState>().Any(state => state.name.Contains("Flying_Idle") && reflection.IsPlaying(state.name)));
            foreach (var reflection in reflections)
                foreach (AnimationState state in reflection)
                    if (reflection.IsPlaying(state.name)) playing.Add(state.name);
            yield return null;
        }
        Check(floating && playing.Count == 1 && playing.All(clip => clip.Contains("Flying_Idle")),
            "Both reflections hover throughout " + appearance + " (playing: " + string.Join(", ", playing) + ")");
    }

    IEnumerator TestBossSignatures()
    {
        var signatures = new[]
        {
            BossPattern.MimicCoinTraps, BossPattern.ShieldPress, BossPattern.RicochetShot, BossPattern.AlternatingBarrage,
            BossPattern.AnglerSuction, BossPattern.TwinRelay, BossPattern.GhostSoulBind, BossPattern.WyvernWingGust,
            BossPattern.FoundryOverload, BossPattern.RexFireHunt
        };
        float previousHealth = 0;
        for (int depth = 1; depth <= signatures.Length; depth++)
        {
            if (depth > 1)
                Check(ExpeditionBalance.BossHealth(depth) > ExpeditionBalance.BossHealth(depth - 1)
                    && ExpeditionBalance.BossDamage(depth) > ExpeditionBalance.BossDamage(depth - 1)
                    && ExpeditionBalance.BossRecovery(depth) < ExpeditionBalance.BossRecovery(depth - 1),
                    "Boss health and damage grow while recovery shrinks at depth " + depth);

            Game.DepthOverride = depth;
            yield return PrepareBossArena(101);
            var arena = Game.generator.Boss;
            arena.BeginIntro(); arena.CompleteIntro();
            Game.player.maxHealth = Game.player.currentHealth = 2000;
            float arenaHealth = arena.Health.Maximum + (arena.SecondaryActor != null ? arena.SecondaryActor.health.Maximum : 0);
            Check(arenaHealth > previousHealth, "Total boss health in the actual arena increases at depth " + depth);
            previousHealth = arenaHealth;
            var actor = depth == 6 ? arena.SecondaryActor : arena.Actor;
            float before = Game.player.currentHealth;
            arena.Pool.Hurt(20, arena.Pool.NextAttack());
            Check(Mathf.Abs(before - Game.player.currentHealth - 20 * ExpeditionBalance.BossDamage(depth)) < .02f,
                "A real damage event applies the boss damage multiplier at depth " + depth);
            if (depth == 10)
                Check(Mathf.Abs(arena.Health.Maximum - 2750 * ExpeditionBalance.BossHealth(depth)) < .02f,
                    "The final boss uses the increased maximum health in the actual arena");

            BossPattern expected = signatures[depth - 1];
            float deadline = Time.time + 20;
            while (actor.CurrentPattern != expected && Time.time < deadline) yield return null;
            Check(actor.CurrentPattern == expected && actor.AttacksCompleted == 2,
                "Depth " + depth + " performs " + expected + " after at most two opening attacks");
            yield return TestSignatureEffect(arena, actor, expected);
            Game.ReturnToHub();
        }
    }

    IEnumerator TestSignatureEffect(BossEncounter arena, BossBrain actor, BossPattern pattern)
    {
        switch (pattern)
        {
            case BossPattern.MimicCoinTraps:
            {
                var coin = arena.GetComponentsInChildren<LineRenderer>().First(line => line.enabled && line.positionCount == 4);
                Vector3 center = (coin.GetPosition(0) + coin.GetPosition(2)) * .5f;
                yield return new WaitForSeconds(.18f);
                Check(coin.enabled && coin.positionCount == 4, "A gold trap stays dormant away from the player");
                Move(center - Vector3.up * .035f);
                float before = Game.player.currentHealth;
                yield return new WaitForSeconds(.79f);
                Check(coin.positionCount == 64 && Game.player.currentHealth < before,
                    "Stepping on the gold trap primes a blast that deals damage if the player stays");
                break;
            }
            case BossPattern.ShieldPress:
            {
                Vector3 center = actor.transform.position;
                Vector3 axis = actor.transform.forward;
                float before = actor.health.Current;
                Move(center + axis * 3);
                actor.health.TakeDamage(100);
                float blocked = before - actor.health.Current;
                before = actor.health.Current;
                Move(center - axis * 3);
                actor.health.TakeDamage(100);
                Check(Mathf.Abs(blocked - 22) < .01f && Mathf.Abs(before - actor.health.Current - 100) < .01f,
                    "The raised shield absorbs 78 percent from the front and leaves the rear exposed");
                break;
            }
            case BossPattern.RicochetShot:
            {
                var ray = actor.GetComponentsInChildren<LineRenderer>().Single();
                float deadline = Time.time + 1.1f;
                while ((!ray.enabled || ray.positionCount != 3) && Time.time < deadline) yield return null;
                Check(ray.enabled && ray.positionCount == 3 && Vector3.Angle(ray.GetPosition(1) - ray.GetPosition(0),
                    ray.GetPosition(2) - ray.GetPosition(1)) > 20, "The marksman draws a two-segment ricochet off the arena wall");
                int shots = actor.ShotsFired;
                yield return new WaitForSeconds(1.10f);
                Check(actor.ShotsFired == shots + 1 && ray.positionCount == 2, "The marksman fires and restores its regular sight");
                break;
            }
            case BossPattern.AlternatingBarrage:
            {
                Vector3[] LaneCenters() => arena.GetComponentsInChildren<LineRenderer>()
                    .Where(line => line.enabled && line.positionCount == 4)
                    .Select(line => (line.GetPosition(0) + line.GetPosition(2)) * .5f).ToArray();
                var first = LaneCenters();
                yield return new WaitForSeconds(1.20f);
                var second = LaneCenters();
                Check(first.Length == 2 && second.Length == 2
                    && Vector3.Distance(first[0] + first[1], second[0] + second[1]) > 11,
                    "The second barrage changes which side contains the safe lane");
                break;
            }
            case BossPattern.AnglerSuction:
            {
                Vector3 mouth = actor.transform.position;
                Vector3 inCurrent = mouth + actor.transform.forward * 13;
                inCurrent.y = arena.transform.position.y + .06f;
                Move(inCurrent);
                yield return new WaitForSeconds(1.39f);
                Check(Vector3.Dot(Game.player.transform.position - inCurrent, -actor.transform.forward) > .4f,
                    "The angler's current pulls a grounded player toward its bite");
                break;
            }
            case BossPattern.TwinRelay:
            {
                int before = actor.ShotsFired;
                yield return new WaitForSeconds(.24f);
                Check(arena.Pool.ActiveZones > 0 && actor.GetComponentsInChildren<LineRenderer>().Any(line => line.enabled),
                    "The twins telegraph the blade lane and crossbow at the same time");
                yield return new WaitForSeconds(.73f);
                Check(actor.ShotsFired == before + 3, "The ivory twin fires the supporting crossbow volley");
                break;
            }
            case BossPattern.GhostSoulBind:
                actor.health.TakeDamage(130);
                yield return new WaitForSeconds(.13f);
                Check(actor.CounterOpen && arena.Pool.ActiveZones == 0, "Hitting the real ghost interrupts all three bind lanes");
                break;
            case BossPattern.WyvernWingGust:
            {
                float before = Game.player.currentHealth;
                Keys(Key.LeftCtrl);
                yield return new WaitForSeconds(1.67f);
                Check(Game.player.IsCrouching && Game.player.currentHealth == before, "Crouching avoids the high wing gust");
                Keys();
                break;
            }
            case BossPattern.FoundryOverload:
            {
                var chest = actor.GetComponentsInChildren<ColossusHitZone>().Single(zone => zone.IsExposed);
                chest.TakeDamage(150);
                yield return new WaitForSeconds(.64f);
                Check(actor.CounterOpen && arena.Pool.ActiveZones == 0, "Shooting the exposed furnace cancels its sweeping walls");
                break;
            }
            case BossPattern.RexFireHunt:
            {
                yield return new WaitForSeconds(1.14f);
                Check(actor.GetComponentsInChildren<ParticleSystem>().Any(flames => flames.isEmitting),
                    "The Tyrannosaur lights the arena with visible fire before charging");
                yield return WaitForRaidAction(actor, "돌진");
                break;
            }
        }
    }
}
