using System.Collections;
using UnityEngine;
using UnityEngine.AI;

namespace FPSGame
{
    public partial class BossBrain
    {
        const float MimicArmor = .60f;
        const float MimicRadius = 1.17f;
        const float MimicCastHeight = 1.53f;
        static readonly Vector3 MimicMouth = new Vector3(0, 1.92f, 1.4f);
        readonly Vector3[] mimicCorners = new Vector3[16];
        NavMeshPath mimicPath;

        IEnumerator MimicAttack()
        {
            bool enraged = PhaseTwo;
            int attack = Pool.NextAttack();
            CurrentPattern = BossPattern.None;
            int pattern = RegularAttackIndex % (enraged ? 7 : 6);
            switch (pattern)
            {
                case 0:
                    yield return MimicAdvance(11, enraged ? 17 : 14, 11);
                    yield return MimicCharge(attack, enraged, false);
                    if (enraged)
                    {
                        yield return new WaitForSeconds(.23f);
                        // 두 번째 돌진은 방향을 새로 잡고, 같은 연계에서 피해는 한 번만 준다.
                        yield return MimicCharge(attack, true, true);
                    }
                    break;
                case 1:
                    yield return MimicShards(attack, enraged);
                    break;
                case 2:
                    yield return MimicAdvance(4.5f, enraged ? 19 : 16, 12.5f);
                    if (DistanceToPlayer <= 10)
                        yield return MimicBite(attack, enraged);
                    else
                        yield return MimicLeap(attack, enraged);
                    break;
                case 3:
                    yield return MimicTraps(attack, enraged);
                    break;
                case 4:
                    yield return MimicAdvance(12, 10, 11);
                    yield return MimicLeap(attack, enraged);
                    break;
                case 5 when enraged:
                    yield return MimicAdvance(12, 15, 11);
                    Warn("금고 충격파");
                    SetChestOpening(.72f);
                    Vector3 center = Ground(transform.position);
                    Face(Player.transform.position);
                    Pool.Danger(center, 3.4f, .76f, 0, attack);
                    Encounter.Game.Sound.PlayAt(DungeonSound.BossCharge, center, .67f, 69, .74f);
                    yield return new WaitForSeconds(.76f);
                    Pool.Danger(center, 26, 1.40f, 19, attack, true);
                    yield return new WaitForSeconds(1.46f);
                    break;
                default:
                    yield return MimicTreasureBurst(attack, enraged);
                    break;
            }

            yield return MimicRecovery(enraged);
        }

        IEnumerator MimicRecovery(bool enraged)
        {
            SetChestOpening(1);
            CounterOpen = true;
            customArmor = 1;
            Encounter.Game.Sound.PlayAt(DungeonSound.Armor, transform.position, .68f, 61, .76f);
            yield return new WaitForSeconds(Mathf.Max(.90f, (enraged ? 1.02f : 1.40f) * recoveryScale));
            CounterOpen = false;
            customArmor = MimicArmor;
            SetChestOpening(.08f);
        }

        IEnumerator MimicTreasureBurst(int attack, bool enraged)
        {
            CurrentPattern = BossPattern.MimicTreasureBurst;
            Warn("미믹 보물 파편 폭발");
            SetChestOpening(1);
            Vector3 origin = transform.TransformPoint(MimicMouth);
            Vector3 target = Ground(Player.transform.position);
            Vector3 side = Vector3.Cross(Vector3.up, AttackAxis(Ground(transform.position), target));
            Vector3 left = ArenaClamp(target - side * 5, 32);
            Vector3 right = ArenaClamp(target + side * 5, 32);
            Face(target);
            Pool.SetDamageBudget(attack, 23);
            Pool.Lob(origin, left, 1.12f, 2.8f, 12, attack);
            Pool.Lob(origin, right, 1.12f, 2.8f, 12, attack);
            yield return new WaitForSeconds(1.14f);
            foreach (Vector3 point in new[] { left, right })
            {
                Vector3 axis = AttackAxis(point, target);
                for (int i = -1; i <= 1; i++)
                {
                    Pool.Shoot(point + Vector3.up * .82f, Quaternion.AngleAxis(i * 16, Vector3.up) * axis,
                        enraged ? 19 : 16, 8, attack);
                    ShotsFired++;
                }
            }
            yield return new WaitForSeconds(.52f);
        }

        IEnumerator MimicAdvance(float stopDistance, float travelLimit, float speed)
        {
            Vector3 start = Ground(transform.position);
            Vector3 target = ArenaClamp(Player.transform.position, 33);
            float remaining = Mathf.Min(travelLimit, Vector3.Distance(start, target) - stopDistance);
            if (remaining < .4f) yield break;

            var filter = new NavMeshQueryFilter
            {
                agentTypeID = Encounter.generator.BossSurface.agentTypeID,
                areaMask = NavMesh.AllAreas
            };
            mimicPath ??= new NavMeshPath();
            int corners = 0;
            if (NavMesh.SamplePosition(start, out var origin, 2.5f, filter)
                && NavMesh.SamplePosition(target, out var destination, 5, filter)
                && NavMesh.CalculatePath(origin.position, destination.position, filter, mimicPath))
                corners = mimicPath.GetCornersNonAlloc(mimicCorners);
            if (corners < 2)
            {
                mimicCorners[1] = target;
                corners = 2;
            }

            // 바닥보다 높은 곳을 검사해서 바닥에 걸리지 않고 상자와 기둥은 피한다.
            for (int i = 1; i < corners && remaining > .3f; i++)
            {
                Vector3 here = Ground(transform.position);
                Vector3 offset = ArenaClamp(mimicCorners[i], 34) - here;
                float wanted = Mathf.Min(remaining, offset.magnitude);
                if (wanted < .25f) continue;
                Vector3 axis = offset.normalized;
                float distance = FreeTravel(here, axis, wanted, MimicRadius, MimicCastHeight);
                if (distance < .20f) break;

                Vector3 end = here + axis * distance;
                Face(end);
                float duration = distance / speed;
                int hops = Mathf.Max(1, Mathf.RoundToInt(distance / 3.65f));
                Encounter.Game.Sound.PlayAt(DungeonSound.StepHeavy, here, .58f, 55, .79f);
                for (float elapsed = 0; elapsed < duration; elapsed += Time.deltaTime)
                {
                    float progress = elapsed / duration;
                    float lift = Mathf.Abs(Mathf.Sin(progress * hops * Mathf.PI));
                    transform.position = Vector3.Lerp(here, end, progress) + Vector3.up * (.04f + .58f * lift);
                    SetChestOpening(.10f + .20f * lift);
                    yield return null;
                }
                transform.position = end + Vector3.up * .04f;
                remaining -= distance;
                if (distance < wanted - .25f) break;
            }
        }

        IEnumerator MimicCharge(int attack, bool enraged, bool second)
        {
            Vector3 start = Ground(transform.position);
            Vector3 end = MimicLanding(start, AttackAxis(start), Mathf.Clamp(DistanceToPlayer + 1.3f, 6, enraged ? 20 : 17));
            float travel = Vector3.Distance(start, end);
            if (travel < 2.7f)
            {
                yield return MimicBite(attack, enraged);
                yield break;
            }

            Vector3 axis = (end - start) / travel;
            Face(end);
            Warn(second ? "미믹 재돌진" : "미믹 돌진");
            float lead = second ? .61f : .73f;
            const float movement = .48f;
            Pool.Strip((start + end) * .5f, axis, travel * .5f + 1.15f, enraged ? 2.45f : 2.18f,
                lead + movement, enraged ? 22 : 20, attack);
            SetChestOpening(.41f);
            Encounter.Game.Sound.PlayAt(DungeonSound.BossCharge, start, .74f, 69);
            yield return new WaitForSeconds(lead);
            SetChestOpening(.16f);
            yield return MoveExpansion(end + Vector3.up * .04f, movement, .62f);
            yield return new WaitForSeconds(.09f);
        }

        IEnumerator MimicBite(int attack, bool enraged)
        {
            Vector3 start = Ground(transform.position);
            Vector3 axis = AttackAxis(start);
            Face(start + axis);
            Warn("미믹 물어뜯기");
            SetChestOpening(.91f);
            float windup = enraged ? .65f : .77f;
            Pool.Sector(start, axis, 0, enraged ? 8.1f : 7.5f, enraged ? 52 : 47, windup, enraged ? 23 : 19, attack);
            yield return new WaitForSeconds(windup);
            SetChestOpening(.02f);
            yield return new WaitForSeconds(.17f);
        }

        IEnumerator MimicLeap(int attack, bool enraged)
        {
            Vector3 start = Ground(transform.position);
            Vector3 end = MimicLanding(start, AttackAxis(start), Mathf.Min(DistanceToPlayer, enraged ? 20 : 16));
            Face(end);
            Warn("미믹 도약");
            const float lead = .63f;
            const float movement = .54f;
            Pool.Danger(end, enraged ? 6.1f : 5.3f, lead + movement, enraged ? 25 : 21, attack);
            SetChestOpening(.20f);
            yield return new WaitForSeconds(lead);
            SetChestOpening(.68f);
            yield return MoveExpansion(end + Vector3.up * .04f, movement, enraged ? 2.8f : 2.3f);
            yield return new WaitForSeconds(.12f);
        }

        IEnumerator MimicShards(int attack, bool enraged)
        {
            Warn("미믹 파편탄");
            SetChestOpening(.64f);
            int volleys = enraged ? 2 : 1;
            for (int volley = 0; volley < volleys; volley++)
            {
                yield return TrackExpansionAim(volley == 0 ? .54f : .42f, MimicMouth, Encounter.AccentColor);
                yield return new WaitForSeconds(.28f);
                Vector3 origin = transform.TransformPoint(MimicMouth);
                Vector3 aim = (lockedAim - origin).normalized;
                SetChestOpening(.92f);
                for (int i = -2; i <= 2; i++)
                {
                    float yaw = i * (volley == 0 ? 8 : 11);
                    Pool.Shoot(origin, Quaternion.AngleAxis(yaw, Vector3.up) * aim, 33, enraged ? 18 : 16, attack);
                    ShotsFired++;
                }
                Encounter.Game.Sound.PlayAt(DungeonSound.BossLob, origin, .61f, 63, 1.16f);
                yield return new WaitForSeconds(.23f);
            }
        }

        IEnumerator MimicTraps(int attack, bool enraged)
        {
            Warn("미믹 금고 함정");
            SetChestOpening(.60f);
            Vector3 start = Ground(transform.position);
            Vector3 target = ArenaClamp(Player.transform.position, 36);
            Vector3 direction = AttackAxis(start, target);
            Vector3 cross = Vector3.Cross(Vector3.up, direction);
            Face(target);
            Encounter.Game.Sound.PlayAt(DungeonSound.BossLob, transform.position, .65f, 67, .81f);
            float radius = enraged ? 3.65f : 3.15f;
            Pool.Danger(target, radius, .78f, 18, attack);
            for (int i = -1; i <= 1; i += 2)
            {
                Vector3 outer = ArenaClamp(target + cross * (i * 6.2f) + direction * 2.2f, 38);
                Pool.Danger(outer, radius, i < 0 ? 1.13f : 1.46f, 19, attack);
            }
            yield return new WaitForSeconds(1.54f);
        }

        Vector3 MimicLanding(Vector3 start, Vector3 aim, float distance)
        {
            Vector3 offset = ArenaClamp(start + aim * distance) - start;
            Vector3 axis = offset.normalized;
            return start + axis * FreeTravel(start, axis, offset.magnitude, MimicRadius, MimicCastHeight);
        }
    }
}
