using System.Collections;
using UnityEngine;

namespace FPSGame
{
    public enum BossPattern
    {
        None, AdvanceFire, Fan, Charge, Slam, CrushCombo,
        Snipe, Burst, Crossfire, DoubleSnipe,
        Mortars, Grenades, Shockwave, LaneBarrage, TwinShockwave, SkyVolley, DivingSweep, EmberRain, FoundrySlam, FoundrySweep, FoundryWave,
        FlameTrail, CrossFlames, FoundryFlares, FoundryPincer,
        RexFlameBreath, WyvernFireBreath, PlayerPounce, BreakerFissures, FlankSuppressors, MarchingBarrage, FoundryFissures,
        MimicTreasureBurst, AnglerBackwash, TwinScissorCut, TwinBoltTrap, GhostEncirclement,
        MimicCoinTraps, ShieldPress, RicochetShot, AlternatingBarrage, AnglerSuction, TwinRelay,
        GhostSoulBind, WyvernWingGust, FoundryOverload, RexFireHunt,
        MimicLastStand, EnforcerLastStand, MarksmanLastStand, BombardierLastStand, AnglerLastStand,
        TwinLastStand, GhostLastStand, WyvernLastStand, ColossusLastStand, RexLastStand
    }

    public partial class BossBrain
    {
        static readonly BossPattern[] enforcer = { BossPattern.AdvanceFire, BossPattern.Fan, BossPattern.Charge, BossPattern.Slam, BossPattern.BreakerFissures };
        static readonly BossPattern[] marksman = { BossPattern.Snipe, BossPattern.Burst, BossPattern.Crossfire, BossPattern.Fan, BossPattern.FlankSuppressors };
        static readonly BossPattern[] bombardier = { BossPattern.Mortars, BossPattern.Grenades, BossPattern.Shockwave, BossPattern.LaneBarrage, BossPattern.MarchingBarrage };

        BossPattern SignaturePattern() => Encounter.kind == BossKind.Enforcer ? BossPattern.CrushCombo
            : Encounter.kind == BossKind.Marksman ? BossPattern.DoubleSnipe : BossPattern.TwinShockwave;

        BossPattern SelectPattern()
        {
            if (AttacksCompleted == 0)
                return Encounter.kind == BossKind.Enforcer ? BossPattern.AdvanceFire
                    : Encounter.kind == BossKind.Marksman ? BossPattern.Crossfire : BossPattern.Mortars;

            var choices = Encounter.kind == BossKind.Enforcer ? enforcer : Encounter.kind == BossKind.Marksman ? marksman : bombardier;
            if (RegularAttackIndex == 2 && CurrentPattern != choices[4]) return choices[4];
            bool clearShot = HasShot();
            float distance = DistanceToPlayer;
            float bestScore = float.NegativeInfinity;
            BossPattern best = BossPattern.None, fallback = BossPattern.None;
            for (int i = 0; i < choices.Length + (PhaseTwo ? 1 : 0); i++)
            {
                BossPattern candidate = i < choices.Length ? choices[i] : SignaturePattern();
                if (candidate == CurrentPattern) continue;
                float score = (float)random.NextDouble() * 2.4f;
                switch (candidate)
                {
                    case BossPattern.Slam: if (distance > 10) continue; score += 2; break;
                    case BossPattern.Charge: if (distance < 7 || distance > 26) continue; score += 1; break;
                    case BossPattern.AdvanceFire: if (distance > 15) score += 1.6f; break;
                    case BossPattern.Snipe: score += clearShot && distance > 18 ? 1.5f : -2; break;
                    case BossPattern.Crossfire: if (!clearShot || distance < 17) score += 1.8f; break;
                    case BossPattern.LaneBarrage: if (PlanarVelocity.sqrMagnitude > 12) score += 1.3f; break;
                    case BossPattern.Shockwave: if (distance > 29) score -= .8f; break;
                }
                if (candidate == previousPattern) { fallback = candidate; continue; }
                if (score > bestScore) { bestScore = score; best = candidate; }
            }
            return best != BossPattern.None ? best : fallback;
        }

        IEnumerator Attack(BossPattern pattern)
        {
            previousPattern = CurrentPattern;
            CurrentPattern = pattern;
            counterReason = null;
            switch (pattern)
            {
                case BossPattern.AdvanceFire: yield return AdvanceFire(); break;
                case BossPattern.Fan: yield return Fan(); break;
                case BossPattern.Charge: yield return Charge(); break;
                case BossPattern.Slam: yield return Slam(); break;
                case BossPattern.CrushCombo: yield return CrushCombo(); break;
                case BossPattern.Snipe: yield return Snipe(false); break;
                case BossPattern.DoubleSnipe: yield return Snipe(true); break;
                case BossPattern.Burst: yield return Burst(); break;
                case BossPattern.Crossfire: yield return Crossfire(); break;
                case BossPattern.Mortars: yield return Mortars(); break;
                case BossPattern.Grenades: yield return Grenades(); break;
                case BossPattern.Shockwave: yield return Shockwave(false); break;
                case BossPattern.TwinShockwave: yield return Shockwave(true); break;
                case BossPattern.LaneBarrage: yield return LaneBarrage(); break;
                case BossPattern.BreakerFissures: yield return BreakerFissures(); break;
                case BossPattern.FlankSuppressors: yield return SuppressorCrossfire(); break;
                case BossPattern.MarchingBarrage: yield return MarchingBarrage(); break;
            }
            aimingWeapon = false;
            AttacksCompleted++;
        }

        Vector3 PlanarVelocity => playerBody == null ? Vector3.zero : Vector3.ProjectOnPlane(playerBody.linearVelocity, Vector3.up);

        void Spread(int count, float damage, int attack, float width, float speed, float bias = 0)
        {
            for (int i = 0; i < count; i++)
                Fire(lockedAim, damage, attack, bias + Mathf.Lerp(-width, width, i / (float)(count - 1)), speed);
        }

        IEnumerator AdvanceFire()
        {
            MoveAroundPlayer(6.5f, 0, 12);
            yield return Aim(.90f, "전진 사격 · 옆으로 이동");
            int attack = Pool.NextAttack();
            Pool.SetDamageBudget(attack, 20);
            ActionName = "전진 사격";
            Spread(3, 6, attack, 9, 36);
            yield return new WaitForSeconds(.36f);
            Spread(3, 6, attack, 12, 36);
            StopMoving();
        }

        IEnumerator Fan()
        {
            yield return Aim(.95f, "산개 사격 · 탄 사이로 피하기");
            bool heavy = Encounter.kind == BossKind.Enforcer;
            int attack = Pool.NextAttack();
            Pool.SetDamageBudget(attack, heavy ? 27 : 20);
            float width = (heavy ? 21 : 29) + (PhaseTwo ? 5 : 0);
            ActionName = "산개 사격";
            Spread(heavy ? 5 : 7, heavy ? 6 : 9, attack, width, 30, -3);
            if (!heavy) yield break;
            yield return new WaitForSeconds(.31f);
            Spread(5, 6, attack, width, 32, 4);
        }

        IEnumerator Snipe(bool twice)
        {
            yield return Aim(1.08f, "저격 · 붉은 조준선에서 벗어나기");
            ActionName = "저격";
            Fire(lockedAim, twice ? 17 : 24, Pool.NextAttack(), 0, 65);
            if (!twice)
            {
                if (!HasShot()) counterReason = "저격을 엄폐로 회피 · 사수 이동 중";
                yield break;
            }
            yield return new WaitForSeconds(.24f);
            MoveAroundPlayer(21, 39, 10);
            yield return Aim(.82f, "연속 저격 · 두 번째 조준선 피하기");
            StopMoving();
            Fire(lockedAim, 19, Pool.NextAttack(), 0, 65);
            if (!HasShot()) counterReason = "저격을 엄폐로 회피 · 사수 이동 중";
        }

        IEnumerator Burst()
        {
            yield return Aim(.85f, "점사 · 이동하거나 엄폐");
            int id = Pool.NextAttack();
            Pool.SetDamageBudget(id, PhaseTwo ? 24 : 21);
            ActionName = "점사";
            int count = PhaseTwo ? 4 : 3;
            for (int i = 0; i < count; i++)
            {
                Fire(lockedAim, 8, id, (i - 1) * 2.5f, 39);
                if (i < count - 1) yield return new WaitForSeconds(.29f);
            }
        }

        IEnumerator Crossfire()
        {
            float side = random.Next(2) == 0 ? -1 : 1;
            MoveAroundPlayer(22, side * 50, 10.5f);
            yield return Aim(.87f, "측면 사격 · 조준선 피하기");
            int id = Pool.NextAttack();
            Pool.SetDamageBudget(id, 21);
            Spread(3, 7, id, 6, 44);
            yield return new WaitForSeconds(.20f);
            MoveAroundPlayer(21, side * 33, 10.5f);
            yield return Aim(.67f, "측면 사격 · 새 조준선 피하기");
            StopMoving();
            Fire(lockedAim, 10, id, 0, 47);
        }

        IEnumerator Charge()
        {
            Warn("돌진 · 바닥에 표시된 경로에서 벗어나기");
            Encounter.Game.Sound.PlayAt(DungeonSound.BossCharge, transform.position, .76f, 85, 1, 63);
            sight.widthMultiplier = 2.7f;
            sight.alignment = LineAlignment.TransformZ;
            sight.startColor = sight.endColor = new Color(1, .59f, .29f, .62f);
            sight.transform.rotation = Quaternion.Euler(90, 0, 0);
            sight.enabled = true;
            Vector3 from = Ground(transform.position), destination = from;
            bool hitsObstacle = false;
            for (float t = 0; t < .99f; t += Time.deltaTime)
            {
                if (t < .63f)
                {
                    Vector3 offset = Ground(Player.transform.position) - from;
                    Vector3 proposed = from + offset.normalized * Mathf.Clamp(offset.magnitude + 2, 6, PhaseTwo ? 27 : 24);
                    hitsObstacle = agent.Raycast(proposed, out var wall);
                    destination = hitsObstacle ? Ground(wall.position) : proposed;
                }
                Face(destination);
                sight.transform.rotation = Quaternion.Euler(90, 0, 0);
                sight.SetPosition(0, from + Vector3.up * .08f);
                sight.SetPosition(1, destination + Vector3.up * .08f);
                yield return null;
            }
            sight.alignment = LineAlignment.View;
            sight.startColor = sight.endColor = Color.white;
            sight.enabled = false;
            ActionName = "돌진";
            Vector3 direction = (destination - from).normalized;
            float remaining = Vector3.Distance(from, destination);
            int id = Pool.NextAttack();
            while (remaining > .05f && agent.isOnNavMesh)
            {
                float step = Mathf.Min(remaining, 20 * Time.deltaTime);
                Vector3 start = Ground(transform.position);
                agent.Move(direction * step);
                Vector3 player = Ground(Player.transform.position);
                float along = Mathf.Clamp(Vector3.Dot(player - start, direction), 0, step);
                if (Player.transform.position.y - Encounter.transform.position.y < 1.25f
                    && Vector3.Distance(player, start + direction * along) < 2.15f)
                    Pool.Hurt(24, id);
                remaining -= step;
                yield return null;
            }
            if (hitsObstacle && !Pool.DamagedPlayer(id) && Vector3.Distance(Ground(transform.position), destination) < 2)
            {
                Encounter.Game.Sound.PlayAt(DungeonSound.BossBlast, transform.position, .63f, 69, .78f, 85);
                counterReason = "돌진 충돌 · 경직";
            }
        }

        IEnumerator Slam()
        {
            Warn("내려치기 · 원 밖으로 회피");
            Pool.Danger(Ground(transform.position), PhaseTwo ? 7 : 5.8f, .97f, 22, Pool.NextAttack());
            yield return new WaitForSeconds(1.03f);
        }

        IEnumerator CrushCombo()
        {
            yield return Charge();
            if (counterReason != null) yield break;
            yield return new WaitForSeconds(.15f);
            yield return Slam();
        }

        IEnumerator Mortars()
        {
            Warn("추적 포격 · 바닥 표시에서 벗어나기");
            int id = Pool.NextAttack();
            for (int i = 0; i < 3; i++)
            {
                Vector3 predicted = Player.transform.position + Vector3.ClampMagnitude(PlanarVelocity * .43f, 3.25f);
                Pool.Danger(Ground(predicted, clamp: true), PhaseTwo ? 3.6f : 3.1f, 1.28f, 23, id);
                if (i < 2) yield return new WaitForSeconds(.33f);
            }
            yield return new WaitForSeconds(1.34f);
            if (!Pool.DamagedPlayer(id)) counterReason = "포격 회피 · 포격수 장전 중";
        }

        IEnumerator Grenades()
        {
            Warn("양측 유탄 · 밝은 원 사이로 이동");
            int id = Pool.NextAttack();
            Vector3 target = Ground(Player.transform.position);
            var side = Vector3.Cross(Vector3.up, (target - Ground(transform.position)).normalized);
            if (side.sqrMagnitude < .01f) side = Encounter.facing * Vector3.right;
            float radius = PhaseTwo ? 4 : 3.45f;
            ShotEffects(true);
            Pool.Lob(Muzzle, Ground(target - side * 4.6f, clamp: true), 1.28f, radius, 21, id);
            yield return new WaitForSeconds(.28f);
            ShotEffects(true);
            Pool.Lob(Muzzle, Ground(target + side * 4.6f, clamp: true), 1.28f, radius, 21, id);
            yield return new WaitForSeconds(1.34f);
        }

        IEnumerator Shockwave(bool twice)
        {
            Warn(twice ? "이중 충격파 · 두 파동을 점프로 넘기" : "충격파 · 파동이 오면 점프");
            Vector3 from = Ground(transform.position);
            Pool.Danger(from, 3.5f, 1.02f, 0, Pool.NextAttack());
            yield return new WaitForSeconds(1.07f);
            int attack = Pool.NextAttack();
            float duration = twice ? 2.65f : 2.85f;
            Pool.Danger(from, 67, duration, twice ? 16 : 18, attack, true);
            if (twice)
            {
                yield return new WaitForSeconds(.79f);
                Pool.Danger(from, 67, duration, 16, attack, true);
            }
            yield return new WaitForSeconds(duration + .06f);
        }

        IEnumerator LaneBarrage()
        {
            Warn("차단 포격 · 붉은 띠 밖으로 이동");
            Vector3 player = Ground(Player.transform.position);
            Vector3 axis = PlanarVelocity.sqrMagnitude > 9 ? PlanarVelocity.normalized
                : (player - Ground(transform.position)).normalized;
            if (axis.sqrMagnitude < .01f) axis = Encounter.facing * Vector3.forward;
            Vector3 side = Vector3.Cross(Vector3.up, axis);
            int id = Pool.NextAttack();
            Pool.Strip(player, axis, 13, 1.9f, 1.21f, 22, id);
            yield return new WaitForSeconds(.36f);
            Vector3 secondLane = Ground(player + side * (random.Next(2) == 0 ? -6 : 6), clamp: true);
            Pool.Strip(secondLane, axis, 12, 1.75f, 1.15f, 22, id);
            yield return new WaitForSeconds(1.25f);
            if (!Pool.DamagedPlayer(id)) counterReason = "포격 회피 · 포격수 장전 중";
        }

        IEnumerator BreakerFissures()
        {
            StopMoving();
            Vector3 center = Ground(transform.position);
            Vector3 forward = AttackAxis(center);
            Face(center + forward);
            Warn("집행관 쐐기 충격");
            int attack = Pool.NextAttack();
            Pool.Strip(center + forward * 11, forward, 10.5f, 1.6f, 1.14f, 22, attack);
            yield return new WaitForSeconds(.64f);
            foreach (int sign in new[] { -1, 1 })
            {
                Vector3 branch = Quaternion.AngleAxis(sign * (PhaseTwo ? 40 : 33), Vector3.up) * forward;
                Pool.Strip(center + branch * 10, branch, 9.5f, 1.45f, .95f, 22, attack);
            }
            yield return new WaitForSeconds(1.01f);
        }

        IEnumerator SuppressorCrossfire()
        {
            StopMoving();
            Warn("사수 측면 유도 사격");
            Vector3 target = Ground(Player.transform.position);
            Vector3 across = Vector3.Cross(Vector3.up, AttackAxis(Ground(transform.position)));
            Vector3 flank = ArenaClamp(target + across * (PhaseTwo ? 12 : 9), 28);
            int attack = Pool.NextAttack();
            Pool.SetDamageBudget(attack, 23);
            Pool.Lob(Muzzle, flank, .94f, 2.5f, 15, attack);
            yield return Aim(1.10f, "사수 측면 유도 사격");
            Vector3 origin = flank + Vector3.up * .95f;
            Vector3 direction = (lockedAim - origin).normalized;
            Fire(lockedAim, 12, attack, 0, 42);
            Pool.Flash(origin, .8f);
            for (int i = -1; i <= 1; i++)
            {
                Pool.Shoot(origin, Quaternion.AngleAxis(i * 9, Vector3.up) * direction, 29, 9, attack);
                ShotsFired++;
            }
            yield return new WaitForSeconds(.48f);
        }

        IEnumerator MarchingBarrage()
        {
            StopMoving();
            Warn("포격수 연쇄 유탄");
            Vector3 start = Ground(transform.position);
            Vector3 target = Ground(Player.transform.position);
            Vector3 axis = AttackAxis(start, target);
            int attack = Pool.NextAttack();
            for (int i = -1; i <= 1; i++)
            {
                Vector3 impact = ArenaClamp(target + axis * (i * 5.8f), 32);
                Face(impact);
                ShotEffects(true);
                Pool.Lob(Muzzle, impact, .93f, PhaseTwo ? 4.45f : 3.7f, 23, attack);
                yield return new WaitForSeconds(i == 1 ? 1f : .43f);
            }
            if (!Pool.DamagedPlayer(attack)) counterReason = "포격수 재장전";
        }
    }
}
