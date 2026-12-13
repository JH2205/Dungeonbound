using System.Collections;
using System.Linq;
using FPSGame;
using UnityEngine;
using UnityEngine.InputSystem;

public partial class AdvancedDungeonTestRunner
{
    static void FinishBossForValidation(BossHealth health)
    {
        // 보상·이동문 검사는 발악이 이미 지난 상태에서 시작한다.
        var actor = health.GetComponent<BossBrain>();
        const System.Reflection.BindingFlags fields = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        typeof(BossBrain).GetField("finaleSpent", fields).SetValue(actor, true);
        typeof(BossBrain).GetField("finaleInvulnerable", fields).SetValue(actor, false);
        health.TakeDamage(100000);
    }

    IEnumerator TestBossLastStands()
    {
        BossPattern[] patterns =
        {
            BossPattern.MimicLastStand, BossPattern.EnforcerLastStand, BossPattern.MarksmanLastStand,
            BossPattern.BombardierLastStand, BossPattern.AnglerLastStand, BossPattern.TwinLastStand,
            BossPattern.GhostLastStand, BossPattern.WyvernLastStand, BossPattern.ColossusLastStand, BossPattern.RexLastStand
        };
        float[] minimumDuration = { 6.8f, 4.4f, 5.2f, 7.5f, 7.5f, 3.8f, 5.7f, 10.5f, 10.4f, 8.7f };
        for (int depth = 1; depth <= patterns.Length; depth++)
        {
            Game.DepthOverride = depth;
            yield return PrepareBossArena(101);
            var encounter = Game.generator.Boss;
            encounter.BeginIntro();
            if (depth is 9 or 10) yield return CheckLargeBossArrival(encounter);
            else encounter.CompleteIntro();
            Check(encounter.State == BossEncounterState.Fighting, $"Depth {depth} enters real boss combat");
            Game.ui.Notify("");
            Game.player.maxHealth = Game.player.currentHealth = 2500;
            var actor = encounter.Actor;
            var health = encounter.Health;
            if (depth == 10)
            {
                CheckRexBodyShots(encounter);
                CheckRexFrenzyThreshold(actor);
            }

            if (encounter.SecondaryActor != null)
            {
                actor = encounter.SecondaryActor;
                encounter.Health.TakeDamage(100000);
                Check(encounter.Health.Dead && actor.TwinEnraged && !actor.FinalStandInvulnerable,
                    "The surviving twin enrages immediately when its partner falls");
                health = actor.health;
            }

            health.TakeDamage(100000);
            Check(!health.Dead && health.Current <= health.Maximum * .11f,
                $"{encounter.BossName} cannot skip the last stand with one large hit");
            float deadline = Time.time + 16;
            while (actor.CurrentPattern != patterns[depth - 1] && Time.time < deadline) yield return null;
            Check(actor.CurrentPattern == patterns[depth - 1], $"{encounter.BossName} runs its own final pattern");
            float beganAt = Time.time;
            yield return null;
            if (depth == 2)
            {
                var shield = actor.transform.Find("Gatekeeper Shield");
                Check(shield != null && shield.gameObject.activeInHierarchy && shield.GetComponent<Collider>() == null
                    && !actor.weapon.gameObject.activeSelf
                    && shield.GetComponentsInChildren<MeshFilter>().Any(part => part.sharedMesh.name == "Forged Kite Shield"),
                    "The gatekeeper raises a forged shield with a pointed profile and a metal face");
                var point = actor.transform.position + actor.transform.forward * 8;
                Move(point, Quaternion.LookRotation(-actor.transform.forward).eulerAngles.y);
                Game.player.playerCamera.rotation = Quaternion.LookRotation(shield.position - Game.player.playerCamera.position);
                Capture("gatekeeper-shield", 1280, 720);
            }
            bool immune = depth is 1 or 4 or 5 or 7 or 8 or 9;
            var hud = GameObject.Find("Boss HUD")?.transform;
            var caption = hud?.Find("Boss Name").GetComponent<TMPro.TMP_Text>();
            var immunity = hud?.Find("Boss Immunity").GetComponent<TMPro.TMP_Text>();
            Check(caption != null && caption.text == encounter.BossName && immunity != null
                && immunity.text == "무적" && immunity.gameObject.activeInHierarchy == immune && GameObject.Find("Notification") == null,
                $"{encounter.BossName} shows the immunity label only when invulnerable, with no phase banner");
            float before = health.Current;
            health.TakeDamage(25);
            Check(immune ? !health.CanReceiveDamage && health.Current == before : health.Current < before,
                $"{encounter.BossName} {(immune ? "blocks shots during its survival interval" : "remains damageable during its boosted attack")}");

            if (depth == 6)
            {
                int shots = actor.ShotsFired;
                int attacks = actor.AttacksCompleted;
                deadline = Time.time + 13;
                while (actor.AttacksCompleted == attacks && Time.time < deadline) yield return null;
                Check(actor.TwinEnraged && actor.AttacksCompleted > attacks && actor.ShotsFired > shots,
                    "The ivory twin performs the empowered combo and stays enraged");
            }
            else
            {
                bool danger = false, fallingMeteor = false;
                bool badgeClearedDuringAttack = false;
                deadline = Time.time + 21;
                while (actor.FinalStandActive && Time.time < deadline)
                {
                    danger |= encounter.Pool.ActiveZones > 0 || encounter.Pool.ActiveShots > 0;
                    badgeClearedDuringAttack |= !actor.FinalStandInvulnerable && !immunity.gameObject.activeInHierarchy;
                    if (depth == 9 && !fallingMeteor)
                    {
                        fallingMeteor = encounter.Pool.GetComponentsInChildren<Transform>()
                            .Any(part => part.name == "Pooled Boss Grenade" && part.localScale.x > 1 && part.position.y is > 4 and < 14);
                        if (fallingMeteor) Capture("colossus-last-stand", 1280, 720);
                    }
                    yield return null;
                }
                Check(danger && !actor.FinalStandActive && health.CanReceiveDamage,
                    $"{encounter.BossName} telegraphs danger and becomes punishable afterwards");
                if (depth is 8 or 9) Check(badgeClearedDuringAttack,
                    $"{encounter.BossName} clears the immunity label before its follow-up finishes");
                if (depth == 9) Check(fallingMeteor, "The colossus casts visible falling meteors from the attack pool");
                if (depth == 10) Check(actor.RexFrenzy, "The tyrannosaur stays in its fire frenzy afterwards");
            }

            float duration = Time.time - beganAt;
            Check(duration >= minimumDuration[depth - 1], $"{encounter.BossName} final sequence lasts {duration:F2}s");
            yield return null;
            Check(caption != null && caption.text == encounter.BossName && !immunity.gameObject.activeInHierarchy
                && GameObject.Find("Notification") == null,
                $"{encounter.BossName} shows no status after its final attack");
            health.TakeDamage(100000);
            yield return null; yield return null;
            Check(encounter.State == BossEncounterState.Victory && encounter.Pool.ActiveShots == 0 && encounter.Pool.ActiveZones == 0,
                "Victory still clears every active attack after the final phase");
            Game.ReturnToHub();
        }

        yield return PrepareBossArena(101);
        var skipped = Game.generator.Boss;
        skipped.BeginIntro();
        Keys(Key.Space);
        float skipDeadline = Time.time + 1.25f;
        while (skipped.State == BossEncounterState.Intro && Time.time < skipDeadline) yield return null;
        Keys();
        Check(skipped.State == BossEncounterState.Fighting && !Game.CinematicActive && skipped.SpawnCount == 1
            && !skipped.stageGate.activeSelf && skipped.transform.Find("Boss Arrival Dust") == null && skipped.Health.CanReceiveDamage,
            "Skipping the breach cuts directly to a playable boss fight and clears the barricade");
        Game.ReturnToHub();
    }

    IEnumerator CheckLargeBossArrival(BossEncounter encounter)
    {
        bool rex = encounter.kind == BossKind.Tyrannosaur;
        var gate = rex ? encounter.stageGate : null;
        var initialPieces = rex ? gate.transform.Cast<Transform>().Select(piece => piece.localPosition).ToArray() : null;
        if (rex) Check(gate.activeInHierarchy && initialPieces.Length == 16, "The final arena starts with an intact stone barricade");
        while (encounter.State == BossEncounterState.Intro && encounter.IntroElapsed < (rex ? 2.10f : 1.86f)) yield return null;
        var upper = encounter.Actor.transform.Find("Upper Body");
        var mask = upper != null ? upper.Find("Stone Mask") : null;
        var eyes = mask != null ? mask.Cast<Transform>().Where(part => part.name == "Forge Eye").ToArray() : null;
        Check(encounter.Actor != null && !encounter.Health.CanReceiveDamage && Game.CinematicActive
            && (rex ? Vector3.Distance(encounter.Actor.transform.position, encounter.stageSpawn.position) < 4
                : Vector3.Distance(encounter.Actor.transform.position, encounter.fightStart.position) < .05f
                    && upper.localPosition.y < 3 && eyes.Length == 2 && eyes.All(eye => !eye.gameObject.activeSelf)),
            $"{encounter.BossName} appears at the start of its entrance movement without starting combat");
        Capture(rex ? "rex-barricade" : "colossus-seated", 1280, 720);

        while (encounter.State == BossEncounterState.Intro && encounter.IntroElapsed < (rex ? 2.70f : 2.88f)) yield return null;
        var dust = encounter.transform.Find("Boss Arrival Dust")?.GetComponent<ParticleSystem>();
        Check(dust != null && dust.particleCount > 0 && encounter.Pool.ActiveZones == 0
            && (rex ? gate.transform.Cast<Transform>().Where((piece, index) => Vector3.Distance(piece.localPosition, initialPieces[index]) > 1).Count() >= 12
                : upper.localPosition.y > 3 && eyes.All(eye => eye.gameObject.activeSelf)),
            $"{encounter.BossName} plays its entrance effect with dust and no attack hitbox");
        Capture(rex ? "rex-breach" : "colossus-awakening", 1280, 720);

        while (encounter.State == BossEncounterState.Intro) yield return null;
        yield return null;
        Check(!Game.CinematicActive && encounter.SpawnCount == 1 && encounter.Health.CanReceiveDamage
            && Vector3.Distance(encounter.Actor.transform.position, encounter.fightStart.position) < .05f
            && (rex || Mathf.Approximately(upper.localPosition.y, 5.4f)),
            $"{encounter.BossName} restores player control at the fight position");
        Check((!rex || !gate.activeSelf) && encounter.transform.Find("Boss Arrival Dust") == null,
            $"{encounter.BossName} clears all its temporary entrance effects");
    }

    void CheckRexBodyShots(BossEncounter encounter)
    {
        Game.weapons.EquipImmediately(0);
        var weapon = Game.weapons.GetCurrentWeapon();
        var colliders = encounter.Actor.GetComponentsInChildren<CapsuleCollider>();
        foreach (var sample in new[] { ("Rex Main Torso", -1), ("Rex Chest", 1), ("Rex Belly", 1), ("Rex Tail Base", -1) })
        {
            var collider = colliders.Single(part => part.name == sample.Item1);
            Vector3 target = collider.bounds.center;
            Vector3 side = encounter.Actor.transform.right * sample.Item2;
            Vector3 foot = target + side * 11;
            foot.y = encounter.fightStart.position.y + .06f;
            Move(foot, Quaternion.LookRotation(-side).eulerAngles.y);
            weapon.ResetAmmo();
            var camera = Game.player.playerCamera;
            camera.rotation = Quaternion.LookRotation(target - camera.position);
            float health = encounter.Health.Current;
            Check(weapon.Fire() && encounter.Health.Current < health, $"A real side shot damages the tyrannosaur at {sample.Item1}");
        }
        Move(encounter.playerStart.position, encounter.facing.eulerAngles.y);
    }

    void CheckRexFrenzyThreshold(BossBrain actor)
    {
        var health = actor.health;
        var skin = actor.GetComponentsInChildren<Renderer>().First(part => part.sharedMaterials.Any(material => material.name == "Green"));
        int materialIndex = System.Array.FindIndex(skin.sharedMaterials, material => material.name == "Green");
        int baseColor = Shader.PropertyToID("baseColorFactor");
        var properties = new MaterialPropertyBlock();

        health.TakeDamage((health.Current - health.Maximum * .501f) / .83f);
        Check(!actor.RexFrenzy && !actor.PhaseTwo, "The tyrannosaur stays calm just above half health");
        skin.GetPropertyBlock(properties, materialIndex);
        Color calm = properties.GetColor(baseColor);

        health.TakeDamage((health.Current - health.Maximum * .499f) / .83f);
        skin.GetPropertyBlock(properties, materialIndex);
        Color enraged = properties.GetColor(baseColor);
        Check(actor.RexFrenzy && actor.PhaseTwo && enraged.r > calm.r && enraged.g < calm.g
            && !actor.FinalStandDue && !actor.FinalStandActive,
            "Crossing half health instantly turns the tyrannosaur red and enrages it without triggering its final sequence");
    }

    IEnumerator TestMimicEntranceWalk()
    {
        Game.DepthOverride = 1;
        yield return PrepareBossArena(101);
        var encounter = Game.generator.Boss;
        encounter.BeginIntro();
        float deadline = Time.time + 8;
        while (encounter.Actor == null && Time.time < deadline) yield return null;
        var actor = encounter.Actor;
        var transforms = actor.GetComponentsInChildren<Transform>();
        var left = transforms.Single(t => t.name == "Mimic Left Ankle");
        var right = transforms.Single(t => t.name == "Mimic Right Ankle");
        var skins = actor.GetComponentsInChildren<SkinnedMeshRenderer>();
        Check(skins.Any(skin => skin.bones.Contains(left)) && skins.Any(skin => skin.bones.Contains(right)),
            "Both original leg meshes are bound to separate ankle joints");

        Vector3 leftRest = actor.transform.InverseTransformPoint(left.position);
        Vector3 rightRest = actor.transform.InverseTransformPoint(right.position);
        Quaternion leftRestRotation = left.localRotation;
        Quaternion rightRestRotation = right.localRotation;
        var previousActor = actor.transform.position;
        var previousLeft = left.position;
        var previousRight = right.position;
        int leftPlants = 0;
        int rightPlants = 0;
        bool leftSteps = false;
        bool rightSteps = false;
        while (encounter.State == BossEncounterState.Intro && Time.time < deadline)
        {
            float leftLift = actor.transform.InverseTransformPoint(left.position).y - leftRest.y;
            float rightLift = actor.transform.InverseTransformPoint(right.position).y - rightRest.y;
            float movement = Vector3.ProjectOnPlane(actor.transform.position - previousActor, Vector3.up).magnitude;
            if (movement >= .10f)
            {
                if (leftLift < .10f && Vector3.ProjectOnPlane(left.position - previousLeft, Vector3.up).magnitude < movement * .25f)
                    leftPlants++;
                if (rightLift < .10f && Vector3.ProjectOnPlane(right.position - previousRight, Vector3.up).magnitude < movement * .25f)
                    rightPlants++;
                previousActor = actor.transform.position;
                previousLeft = left.position;
                previousRight = right.position;
            }
            if (!leftSteps && encounter.IntroElapsed > 3.25f && leftLift > .31f && rightLift < .10f)
            {
                leftSteps = true;
                Capture("mimic-left-step");
            }
            if (!rightSteps && encounter.IntroElapsed > 3.25f && rightLift > .31f && leftLift < .10f)
            {
                rightSteps = true;
                Capture("mimic-right-step");
            }
            yield return null;
        }
        Check(leftSteps && rightSteps && leftPlants >= 5 && rightPlants >= 5,
            $"Each foot lifts while the other can hold its place against the moving body (left {leftPlants}, right {rightPlants})");
        Check(encounter.State == BossEncounterState.Fighting && Vector3.Distance(actor.transform.position, encounter.fightStart.position) < .06f
            && Quaternion.Angle(leftRestRotation, left.localRotation) < 1 && Quaternion.Angle(rightRestRotation, right.localRotation) < 1,
            "The full cinematic ends with both feet planted at the combat mark");
        Game.ReturnToHub();

        yield return PrepareBossArena(101);
        encounter = Game.generator.Boss;
        encounter.BeginIntro();
        encounter.CompleteIntro();
        actor = encounter.Actor;
        left = actor.GetComponentsInChildren<Transform>().Single(t => t.name == "Mimic Left Ankle");
        right = actor.GetComponentsInChildren<Transform>().Single(t => t.name == "Mimic Right Ankle");
        Check(encounter.State == BossEncounterState.Fighting && Vector3.Distance(actor.transform.position, encounter.fightStart.position) < .06f
            && Vector3.Distance(actor.transform.InverseTransformPoint(left.position), leftRest) < .03f
            && Vector3.Distance(actor.transform.InverseTransformPoint(right.position), rightRest) < .03f,
            "Skipping the cinematic enters combat in the same planted pose");
        Game.ReturnToHub();
    }

    IEnumerator TestMimicCombat()
    {
        Game.DepthOverride = 1;
        yield return PrepareBossArena(101);
        var encounter = Game.generator.Boss;
        encounter.BeginIntro();
        encounter.CompleteIntro();
        var actor = encounter.Actor;
        Game.player.maxHealth = 1000;
        Move(encounter.Local(new Vector3(0, .06f, -9)));
        Vector3 start = actor.transform.position;

        yield return WaitForBossAction(actor, "미믹 돌진");
        Check(Vector3.Distance(start, actor.transform.position) > 10, "The Mimic actively hops toward the player before its first attack");
        float deadline = Time.time + 3;
        while (!actor.CounterOpen && Time.time < deadline) yield return null;
        Check(actor.CounterOpen && Vector3.Distance(start, actor.transform.position) > 22,
            "The Mimic moves through its charge path and exposes the jaw after landing");
        Check(Game.player.currentHealth < 1000, "Staying on the marked charge line deals damage");

        Move(encounter.Local(new Vector3(0, .06f, -25)));
        yield return WaitForBossAction(actor, "미믹 파편탄");
        deadline = Time.time + 2;
        while (actor.ShotsFired < 5 && Time.time < deadline) yield return null;
        Check(actor.ShotsFired == 5, "The Mimic fires a five-projectile shard fan between its melee patterns");
        Move(encounter.Local(new Vector3(0, .06f, -14)));
        yield return WaitForBossAction(actor, "미믹 물어뜯기");
        deadline = Time.time + 2;
        while (!actor.CounterOpen && Time.time < deadline) yield return null;
        Check(actor.CounterOpen && Game.player.currentHealth < 1000, "Standing in front of the telegraphed bite deals damage");

        Move(encounter.Local(new Vector3(0, .06f, -24)));
        yield return WaitForBossAction(actor, "미믹 금고 함정");
        yield return new WaitForSeconds(.10f);
        Check(encounter.Pool.ActiveZones == 3, "The Mimic marks three floor traps before they detonate");
        Move(encounter.Local(new Vector3(0, .06f, -33)));
        deadline = Time.time + 3;
        while (!actor.CounterOpen && Time.time < deadline) yield return null;
        Check(actor.CounterOpen && Game.player.currentHealth >= 1000, "Moving out of the marked trap area avoids all three blasts");

        Move(encounter.Local(new Vector3(0, .06f, -24)));
        yield return WaitForBossAction(actor, "미믹 도약");
        start = actor.transform.position;
        Move(encounter.Local(new Vector3(18, .06f, -24)));
        deadline = Time.time + 3;
        float peak = start.y;
        while (!actor.CounterOpen && Time.time < deadline)
        {
            peak = Mathf.Max(peak, actor.transform.position.y);
            yield return null;
        }
        Check(actor.CounterOpen && peak - start.y > 1.8f && Vector3.Distance(start, actor.transform.position) > 4
            && Game.player.currentHealth >= 1000, "The Mimic leaps to its marked landing and a player outside the circle avoids damage");

        float health = actor.health.Current;
        actor.health.TakeDamage(actor.health.Maximum * .42f);
        Check(actor.PhaseTwo && !actor.health.Dead && actor.health.Current < health - actor.health.Maximum * .5f,
            "The open jaw rewards counterattacks and starts phase two at half health");
        yield return WaitForBossAction(actor, "금고 충격파");
        yield return WaitForBossAction(actor, "미믹 보물 파편 폭발");
        yield return WaitForBossAction(actor, "미믹 돌진");
        Move(actor.transform.position + encounter.facing * new Vector3(-21, .06f, 5));
        yield return WaitForBossAction(actor, "미믹 재돌진");
        var secondDirection = actor.transform.forward;
        var directionToPlayer = Vector3.ProjectOnPlane(Game.player.transform.position - actor.transform.position, Vector3.up);
        Check(Vector3.Angle(secondDirection, directionToPlayer) < 20, "The second charge faces the player's new position");
        FinishBossForValidation(actor.health);
        deadline = Time.time + 7;
        while (!Game.CanChooseExit && Time.time < deadline) yield return null;
        Check(Game.CanChooseExit && encounter.room.Cleared, "Defeating the revised Mimic opens the normal exit");
        Game.ReturnToHub();
    }

    IEnumerator WaitForBossAction(BossBrain actor, string action)
    {
        float deadline = Time.time + 8;
        while (actor.ActionName != action && Time.time < deadline) yield return null;
        Check(actor.ActionName == action, "The boss telegraphs " + action);
    }

    IEnumerator TestAnglerCombat()
    {
        Game.DepthOverride = 5;
        yield return PrepareBossArena(101);
        var encounter = Game.generator.Boss;
        encounter.BeginIntro();
        float lowest = float.PositiveInfinity;
        bool passedSluice = false;
        bool captured = false;
        while (encounter.State == BossEncounterState.Intro)
        {
            if (encounter.Actor != null)
            {
                Vector3 relative = Quaternion.Inverse(encounter.facing) * (encounter.Actor.transform.position - encounter.transform.position);
                lowest = Mathf.Min(lowest, relative.y);
                if (relative.z < 38 && encounter.IntroElapsed < 4.35f)
                    passedSluice |= encounter.Actor.GetComponentsInChildren<LineRenderer>()
                        .Any(line => line.name.StartsWith("Angler Wake") && line.enabled);
                if (passedSluice && !captured && encounter.IntroElapsed > 3.15f)
                {
                    Capture("angler-sluice");
                    captured = true;
                }
            }
            yield return null;
        }
        var actor = encounter.Actor;
        Check(encounter.State == BossEncounterState.Fighting && lowest >= -.01f && passedSluice
            && Vector3.Distance(actor.transform.position, encounter.fightStart.position) < .07f
            && actor.GetComponentsInChildren<LineRenderer>().Where(line => line.name.StartsWith("Angler Wake")).All(line => !line.enabled),
            "The Angler swims through the sluice above the floor, leaves a wake and reaches its combat mark");

        Game.player.maxHealth = 1000;
        Move(encounter.Local(new Vector3(-6, .06f, -16)));
        yield return WaitForBossAction(actor, "유인등 물줄기");
        Move(encounter.Local(new Vector3(6, .06f, -29)));
        yield return new WaitForSeconds(1.31f);
        Check(Game.player.currentHealth < 1000, "The water jet tracks the player's new side during wind-up and reaches the far end of the arena");

        Move(encounter.Local(new Vector3(3, .06f, -12)));
        yield return WaitForBossAction(actor, "아귀 급류 돌진");
        float distance = Vector3.Distance(actor.transform.position, Game.player.transform.position);
        yield return new WaitForSeconds(1.65f);
        Check(Vector3.Distance(actor.transform.position, Game.player.transform.position) < distance - 6
            && Game.player.currentHealth < 1000, "The rushing water runs toward the locked player position and hits a player who stays there");

        Vector3 first = encounter.Local(new Vector3(0, .06f, -26));
        Vector3 second = encounter.Local(new Vector3(12, .06f, -24));
        Move(first);
        yield return WaitForBossAction(actor, "아귀 수압탄");
        yield return new WaitForSeconds(.62f);
        Check(AnglerBurstMarks(encounter).Any(mark => Vector3.Distance(first, mark) < .45f), "The first water burst marks the player's feet");
        Move(second);
        yield return new WaitForSeconds(.46f);
        Check(AnglerBurstMarks(encounter).Any(mark => Vector3.Distance(second, mark) < .45f), "The next water burst reacquires the player's new position");

        yield return WaitForBossAction(actor, "유인등 산개탄");
        yield return new WaitForSeconds(1);
        Check(actor.ShotsFired == 5, "The first phase also includes a five-shot spread");
        actor.health.TakeDamage(actor.health.Maximum * .61f);
        yield return WaitForBossAction(actor, "아귀 범람 파동");
        Move(encounter.Local(new Vector3(-17, .98f, -20)));
        yield return new WaitForSeconds(2.58f);
        Check(actor.PhaseTwo && Mathf.Abs(Game.player.currentHealth - 1000) < .1f,
            "The raised refuge stays safe from the phase-two flood wave");
        Game.ReturnToHub();
    }

    static Vector3[] AnglerBurstMarks(BossEncounter encounter) => encounter.Pool.GetComponentsInChildren<LineRenderer>()
        .Where(line => line.enabled && line.positionCount == 64)
        .Select(line => (line.GetPosition(0) + line.GetPosition(32)) * .5f).ToArray();

    IEnumerator TestTwinArenaMovement()
    {
        Game.DepthOverride = 6;
        yield return PrepareBossArena(101);
        var arena = Game.generator.Boss;
        Check(arena.kind == BossKind.Twins && !arena.GetComponentsInChildren<Transform>(true).Any(t => t.name == "Twin Emblem"),
            "The twins' arena has no permanent red or white floor stripe");
        arena.BeginIntro();
        arena.CompleteIntro();
        yield return null;

        var red = arena.Actor;
        var white = arena.SecondaryActor;
        var surface = Game.generator.BossSurface;
        Vector3 redStart = arena.Local(new Vector3(10, .05f, -4));
        Vector3 whiteStart = arena.Local(new Vector3(26, .05f, 22));
        Vector3 playerStart = arena.Local(new Vector3(10, .06f, -14));
        Check(red.agent != null && white.agent != null && red.agent.isOnNavMesh && white.agent.isOnNavMesh
            && red.agent.agentTypeID == surface.agentTypeID
            && white.agent.agentTypeID == surface.agentTypeID && red.agent.Warp(redStart) && white.agent.Warp(whiteStart),
            "Both twins attach to the boss-room NavMesh after their entrance");
        Move(playerStart, arena.facing.eulerAngles.y);
        Game.player.maxHealth = Game.player.currentHealth = 2000;

        var obstacles = arena.GetComponentsInChildren<BoxCollider>();
        var crate = obstacles.First(c => Vector3.Distance(c.transform.position, arena.Local(new Vector3(10, 0, -8))) < .1f);
        var pillar = obstacles.First(c => c.name == "Pillar" && Vector3.Distance(c.transform.position, arena.Local(new Vector3(26, 4, 18))) < .1f);
        Check(crate.Raycast(new Ray(redStart + Vector3.up * .65f, playerStart - redStart), out _, 10)
            && pillar.Raycast(new Ray(whiteStart + Vector3.up * .65f, playerStart - whiteStart), out _, 39),
            "The crate and pillar block the two direct approaches used by the regression test");

        float redClearance = float.PositiveInfinity, whiteClearance = float.PositiveInfinity;
        bool warning = false;
        float deadline = Time.time + 10;
        while ((red.AttacksCompleted < 1 || white.ShotsFired < 1) && Time.time < deadline)
        {
            Vector3 redBody = red.transform.position + Vector3.up * .65f;
            Vector3 whiteBody = white.transform.position + Vector3.up * .65f;
            redClearance = Mathf.Min(redClearance, Vector3.Distance(redBody, crate.ClosestPoint(redBody)));
            whiteClearance = Mathf.Min(whiteClearance, Vector3.Distance(whiteBody, pillar.ClosestPoint(whiteBody)));
            warning |= arena.Pool.ActiveZones > 0;
            yield return null;
        }
        Check(red.AttacksCompleted > 0 && white.ShotsFired > 0 && warning,
            "The twins can complete their opening attacks and still telegraph danger after navigating cover");
        Check(Vector3.Distance(redStart, red.transform.position) > 3.5f && redClearance >= red.agent.radius - .08f
            && Vector3.Distance(whiteStart, white.transform.position) > 6 && whiteClearance >= white.agent.radius - .08f,
            $"Both twins get past their cover with room for their bodies (minimum clearance {redClearance:F2} m and {whiteClearance:F2} m)");

        FinishBossForValidation(white.health);
        yield return null;
        Check(arena.State == BossEncounterState.Fighting && !white.agent.enabled && red.agent.isOnNavMesh,
            "A fallen twin stops occupying the remaining twin's path");

        deadline = Time.time + 7;
        while (red.AttacksCompleted < 2 && Time.time < deadline) yield return null;
        Check(red.AttacksCompleted == 2, "The red twin completes a crossbow attack after its partner falls");
        Vector3 dashStart = arena.Local(new Vector3(0, .05f, -7));
        Vector3 dashTarget = arena.Local(new Vector3(0, .06f, -14));
        Check(red.agent.Warp(dashStart), "The red twin can start its next attack in an open lane");
        Move(dashTarget, arena.facing.eulerAngles.y);
        deadline = Time.time + 5;
        while (red.AttacksCompleted < 3 && Time.time < deadline) yield return null;
        Check(red.AttacksCompleted >= 3 && Vector3.Distance(red.transform.position, dashTarget) < 3,
            "The red twin still moves forward during its blade dash");

        FinishBossForValidation(red.health);
        deadline = Time.time + 7;
        while (!Game.CanChooseExit && Time.time < deadline) yield return null;
        Check(Game.CanChooseExit && arena.Pool.ActiveZones == 0 && !red.agent.enabled
            && !arena.GetComponentsInChildren<LineRenderer>(true).Any(line => line.enabled && line.gameObject.activeInHierarchy)
            && !arena.GetComponentsInChildren<Transform>(true).Any(t => t.name == "Twin Emblem"),
            "Victory opens the portal and leaves no floor warning or decorative stripe behind");
    }

    IEnumerator TestTenBossExpedition()
    {
        var orderedBosses = new[]
        {
            BossKind.Mimic, BossKind.Enforcer, BossKind.Marksman, BossKind.Bombardier, BossKind.Anglerfish,
            BossKind.Twins, BossKind.Ghost, BossKind.Wyvern, BossKind.Colossus, BossKind.Tyrannosaur
        };
        Check(orderedBosses.Length == DungeonLayout.MaxDepth && orderedBosses.Distinct().Count() == DungeonLayout.BossKindCount,
            "The ten fixed depths each have a different boss");
        for (int seed = 1; seed <= 50; seed++)
        {
            for (int depth = 1; depth <= DungeonLayout.MaxDepth; depth++)
            {
                var layout = DungeonLayout.Create(seed * 31 + depth, depth);
                if (layout.bossKind != (int)orderedBosses[depth - 1] ||
                    layout.nodes.Last().fossil != (depth == DungeonLayout.MaxDepth))
                    throw new System.Exception("Unexpected fixed boss at seed " + seed + ", depth " + depth);
            }
        }
        Check(true, "50 maps at each depth select the same fixed boss for that depth");

        foreach (var entry in new[]
        {
            (BossKind.Mimic, 1), (BossKind.Anglerfish, 5), (BossKind.Twins, 6),
            (BossKind.Ghost, 7), (BossKind.Tyrannosaur, 10)
        })
        {
            Game.DepthOverride = entry.Item2;
            // An incompatible configured boss must not replace the final boss.
            yield return PrepareBossArena(101, entry.Item2 == DungeonLayout.MaxDepth ? BossKind.Mimic : null);
            var encounter = Game.generator.Boss;
            Check(encounter.kind == entry.Item1 && encounter.Actor == null && encounter.CanEnter,
                entry.Item1 + " spawns when the player opens the boss seal");
            encounter.BeginIntro();
            yield return new WaitForSeconds(4.28f);
            Check(encounter.SpawnCount == 1 && encounter.Actor != null && encounter.State == BossEncounterState.Intro,
                entry.Item1 + " is visible during its entrance and cannot attack");
            if (entry.Item2 == DungeonLayout.MaxDepth)
                Check(PlayingTrack(DungeonSound.FinalBossLoop) != null, "The depth-ten entrance plays the dedicated final boss music");
            if (System.Environment.GetEnvironmentVariable("DUNGEON_TEN_BOSSES_ONLY") == "1")
                Capture("entrance-" + entry.Item1);
            encounter.CompleteIntro();
            yield return null;
            var actor = encounter.Actor;
            Game.player.maxHealth = Game.player.currentHealth = 1000;
            float minimumModelSize = entry.Item1 == BossKind.Tyrannosaur ? 10 : 1.6f;
            Check(actor.GetComponentsInChildren<Renderer>().Any(r => r.enabled && r is not LineRenderer
                  && r.bounds.size.magnitude >= minimumModelSize && Vector3.Distance(r.bounds.center, actor.transform.position) < 12)
                  && actor.GetComponentsInChildren<Collider>().Any(c => c.enabled),
                entry.Item1 + " has a rendered and damageable model");
            if (entry.Item1 == BossKind.Mimic)
            {
                var lid = actor.GetComponentsInChildren<Transform>().Single(t => t.name == "Mimic Lid");
                var closed = lid.localRotation;
                float openingDeadline = Time.time + 7;
                while (!actor.CounterOpen && Time.time < openingDeadline) yield return null;
                Check(actor.CounterOpen && Quaternion.Angle(closed, lid.localRotation) > 35,
                    "The Quaternius Mimic opens its own upper jaw during the vulnerable recovery");
                if (System.Environment.GetEnvironmentVariable("DUNGEON_TEN_BOSSES_ONLY") == "1") Capture("mimic-open");
            }
            else
            {
                var animation = actor.GetComponentInChildren<Animation>();
                Check(animation != null && animation.GetClipCount() >= 4 && animation.isPlaying,
                    entry.Item1 + " plays its imported animation");
            }
            float timeout = Time.time + 9;
            while (actor.AttacksCompleted == 0 && Time.time < timeout) yield return null;
            Check(actor.FirstWarningTime >= .48f && actor.AttacksCompleted > 0,
                entry.Item1 + " telegraphs its first attack before it completes");
            if (entry.Item1 == BossKind.Tyrannosaur)
            {
                Check(encounter.GetComponentsInChildren<FoundryPillar>().Any(pillar => pillar.Collapsed),
                    "The first charge breaks the pillar between the Tyrannosaur and the player");
                actor.health.TakeDamage(actor.health.Maximum * .67f);
                timeout = Time.time + 13;
                while (encounter.Pool.ActiveZones < 5 && Time.time < timeout) yield return null;
                Check(actor.PhaseTwo && encounter.Pool.ActiveZones >= 5, "The final boss telegraphs all five rock impacts in its second phase");
            }

            if (entry.Item1 == BossKind.Twins)
            {
                Check(Resources.Load<Texture2D>("BossVisuals/RogueCrimson") != null
                    && Resources.Load<Texture2D>("BossVisuals/RogueIvory") != null, "Both recolored twin textures import as textures");
                var ivory = encounter.SecondaryActor;
                Check(ivory != null && ivory != actor && actor.ShotsFired == 0 && ivory.AttacksCompleted == 0,
                    "The crimson twin opens with a melee attack while the ivory twin repositions");
                timeout = Time.time + 5;
                while (ivory.ShotsFired == 0 && Time.time < timeout) yield return null;
                Check(ivory.ShotsFired > 0 && actor.ShotsFired == 0, "The ivory twin follows with a crossbow volley");
                int before = Game.RunGold;
                FinishBossForValidation(actor.health);
                yield return null;
                Check(encounter.State == BossEncounterState.Fighting && !encounter.room.Cleared && Game.RunGold == before,
                    "Defeating one twin does not clear the room or pay the reward");
                timeout = Time.time + 9;
                while (ivory.AttacksCompleted < 2 && Time.time < timeout) yield return null;
                Check(ivory.AttacksCompleted >= 2 && ivory.GetComponentsInChildren<Transform>().Any(t => t.name == "Knife"),
                    "The surviving ivory twin takes up the crimson twin's knife");
                FinishBossForValidation(ivory.health);
            }
            else FinishBossForValidation(actor.health);

            timeout = Time.time + 7;
            while (!Game.CanChooseExit && Time.time < timeout) yield return null;
            Check(Game.CanChooseExit && encounter.room.Cleared, entry.Item1 + " pays for a single arena and opens its portal");
            if (entry.Item2 == DungeonLayout.MaxDepth)
            {
                var portal = encounter.returnPortal.GetComponent<RogueInteractable>();
                Move(portal.transform.position - portal.transform.forward * 3 + Vector3.up * .06f, portal.transform.eulerAngles.y);
                yield return new WaitForSecondsRealtime(.15f);
                Keys(Key.E); yield return new WaitForSecondsRealtime(.15f); Keys(); yield return null;
                Check(Game.ui.OpenPanel == "result" && Game.ui.ActionButtons[0].gameObject.activeInHierarchy
                      && !Game.ui.ActionButtons[1].gameObject.activeSelf, "Final portal offers only settlement");
                Game.ContinueExpedition();
                Check(Game.Depth == DungeonLayout.MaxDepth && !Game.Generating, "Depth eleven cannot be started");
                int sum = Game.Progress.gold + Game.RunGold;
                Game.ui.ActionButtons[0].onClick.Invoke();
                Check(Game.State == ExpeditionState.Hub && Game.Depth == 1 && Game.Progress.gold == sum && Game.RunGold == 0,
                    "Final settlement banks the accrued gold and resets the next run to depth one");
            }
        }
    }
}
