using System.Collections;
using UnityEngine;

namespace FPSGame
{
    public partial class BossBrain
    {
        readonly RaycastHit[] expansionCast = new RaycastHit[16];
        public bool RexFrenzy { get; private set; }

        internal void EnrageRex()
        {
            if (RexFrenzy) return;
            RexFrenzy = phaseTwoAnnounced = true;
            TintFossil();
            rimLight.color = RageGlow;
            rimLight.intensity = 5.4f;
            Encounter.Game.Sound.PlayAt(DungeonSound.BossPhase, transform.position, .80f, 76);
        }

        IEnumerator FightExpansion()
        {
            customArmor = Encounter.kind == BossKind.Mimic ? MimicArmor : Encounter.kind == BossKind.Tyrannosaur ? .83f : 1;
            yield return new WaitForSeconds(.58f);
            while (!health.Dead && Encounter.State == BossEncounterState.Fighting)
            {
                if (PhaseTwo && !phaseTwoAnnounced)
                {
                    phaseTwoAnnounced = true;
                    rimLight.intensity = 5.4f;
                    Encounter.Game.Sound.PlayAt(DungeonSound.BossPhase, transform.position, .80f, 76);
                    if (Encounter.kind == BossKind.Anglerfish) yield return RaiseFlood();
                }
                if (FinalStandDue) { yield return LastStand(); continue; }
                if (SignatureDue) yield return FightSignature();
                else switch (Encounter.kind)
                {
                    case BossKind.Mimic: yield return MimicAttack(); break;
                    case BossKind.Anglerfish: yield return AnglerAttack(); break;
                    case BossKind.Ghost: yield return GhostAttack(); break;
                    case BossKind.Tyrannosaur: yield return RexAttack(); break;
                }
                AttacksCompleted++;
                yield return new WaitForSeconds((PhaseTwo ? .38f : .67f) * recoveryScale);
            }
        }

        IEnumerator TrackExpansionAim(float seconds, Vector3 muzzleOffset, Color tint)
        {
            sightMaterial.color = Color.white;
            sight.startColor = sight.endColor = tint;
            sight.widthMultiplier = .075f;
            sight.enabled = true;
            for (float elapsed = 0; elapsed < seconds; elapsed += Time.deltaTime)
            {
                lockedAim = Player.AimPoint;
                Face(lockedAim);
                sight.SetPosition(0, transform.TransformPoint(muzzleOffset));
                sight.SetPosition(1, lockedAim);
                yield return null;
            }
            sight.enabled = false;
        }

        IEnumerator FightAsTwin()
        {
            yield return new WaitForSeconds(.58f);
            while (!health.Dead && Encounter.State == BossEncounterState.Fighting)
            {
                while (!Encounter.MayAttackAsTwin(whiteTwin) && !health.Dead)
                {
                    if (twinRelayReady) yield return null;
                    else if (whiteTwin) yield return TwinReposition(18, 8.6f, .47f);
                    else yield return TwinReposition(8.5f, 7f, .47f);
                }
                if (health.Dead) yield break;
                bool alone = TwinEnraged;
                bool ranged = alone && (RegularAttackIndex & 1) != 0 ? !whiteTwin : whiteTwin;
                SetTwinWeapon(ranged);
                CurrentPattern = BossPattern.None;
                if (alone && !finaleSpent)
                {
                    finaleSpent = true;
                    CurrentPattern = BossPattern.TwinLastStand;
                    for (int swing = 0; swing < 3; swing++)
                    {
                        SetTwinWeapon(ranged);
                        if (ranged) yield return TwinVolley(true);
                        else yield return TwinBlade(true);
                        ranged = !ranged;
                    }
                }
                else if (!alone && whiteTwin && SignatureDue) yield return FightSignature();
                else if (!alone && (RegularAttackIndex & 1) != 0)
                {
                    if (ranged) yield return TwinBoltTrap();
                    else yield return TwinScissorCut();
                }
                else if (ranged) yield return TwinVolley(alone);
                else yield return TwinBlade(alone);
                AttacksCompleted++;
                yield return new WaitForSeconds((alone ? .28f : .42f) * recoveryScale);
                // 다른 쪽이 사격 예고를 시작할 때까지 이번 공격 구간을 닫는다.
                Encounter.FinishTwinAttack(whiteTwin);
                yield return null;
            }
        }

        IEnumerator TwinBlade(bool alone)
        {
            for (int i = 0; i < 4 && DistanceToPlayer > 8; i++)
                yield return TwinReposition(5.1f, alone ? 13.8f : 12.3f, .55f);
            Warn("쌍둥이 칼날");
            Vector3 start = Ground(transform.position);
            Vector3 axis = AttackAxis(start);
            Face(start + axis);
            SetExpansionClip("2H_Melee_Idle", true);
            float distance = Mathf.Clamp(DistanceToPlayer - 1.7f, 1.5f, alone ? 11 : 8.4f);
            float dashDistance = TwinDashClearance(start, axis, distance);
            Vector3 end = start + axis * dashDistance;
            int attack = Pool.NextAttack();
            float warning = alone ? .73f : .81f;
            float windup = alone ? .50f : .53f;
            Pool.Strip((start + end) * .5f, axis, Vector3.Distance(start, end) * .5f + 1.8f, alone ? 1.65f : 1.4f,
                warning, alone ? 27 : 20, attack);
            yield return new WaitForSeconds(windup);
            SetExpansionClip("1H_Melee_Attack_Slice_Horizontal", false, alone ? 1.48f : 1.25f);
            yield return TwinDash(axis, dashDistance, warning - windup);
            if (alone) Pool.Sector(Ground(transform.position), AttackAxis(Ground(transform.position)), .2f, 6.3f, 58, .56f, 25, attack);
            yield return new WaitForSeconds(alone ? .60f : .25f);
            SetExpansionClip(RogueIdle, true);
        }

        IEnumerator TwinVolley(bool alone)
        {
            yield return TwinReposition(18.5f, 9.5f, .63f);
            Warn("쌍둥이 석궁");
            SetExpansionClip("1H_Ranged_Aiming", true);
            Vector3 aim = Player.AimPoint;
            sight.startColor = sight.endColor = whiteTwin ? Ivory : Crimson;
            sight.enabled = true;
            float aimTime = alone ? .73f : .91f;
            for (float t = 0; t < aimTime; t += Time.deltaTime)
            {
                if (t < aimTime - .34f) aim = Player.AimPoint;
                Face(aim);
                sight.SetPosition(0, TwinBoltOrigin);
                sight.SetPosition(1, aim);
                yield return null;
            }
            sight.enabled = false;
            SetExpansionClip("1H_Ranged_Shoot", false, 1.18f);
            int attack = Pool.NextAttack();
            Pool.SetDamageBudget(attack, alone ? 27 : 15);
            Vector3 origin = TwinBoltOrigin;
            Vector3 bolt = (aim - origin).normalized;
            int count = alone ? 5 : 3;
            for (int i = 0; i < count; i++)
            {
                float yaw = (i - (count - 1) * .5f) * 5.1f;
                Pool.Shoot(origin, Quaternion.Euler(0, yaw, 0) * bolt, alone ? 39 : 31, alone ? 17 : 13, attack);
                ShotsFired++;
            }
            Encounter.Game.Sound.PlayAt(DungeonSound.BossAim, origin, .66f, 70, 1.16f, 67);
            yield return new WaitForSeconds(alone ? .31f : .46f);
            SetExpansionClip(RogueIdle, true);
        }

        Vector3 TwinBoltOrigin => crossbow.position + transform.forward * .78f;

        IEnumerator TwinScissorCut()
        {
            CurrentPattern = BossPattern.TwinScissorCut;
            for (int i = 0; i < 3 && DistanceToPlayer > 6.5f; i++)
                yield return TwinReposition(5.2f, 13, .48f);
            Warn("붉은 쌍둥이 엇갈린 칼날");
            Vector3 center = Ground(transform.position);
            Vector3 axis = AttackAxis(center);
            int attack = Pool.NextAttack();
            for (int i = 0; i < 2; i++)
            {
                Vector3 slash = Quaternion.AngleAxis(i == 0 ? -36 : 37, Vector3.up) * axis;
                Face(center + slash);
                SetExpansionClip("2H_Melee_Idle", true);
                Pool.Sector(center, slash, .2f, 7.8f, 39, .70f, 19, attack);
                yield return new WaitForSeconds(.42f);
                SetExpansionClip("1H_Melee_Attack_Slice_Horizontal", false, 1.36f);
                yield return new WaitForSeconds(.32f);
            }
        }

        IEnumerator TwinBoltTrap()
        {
            CurrentPattern = BossPattern.TwinBoltTrap;
            yield return TwinReposition(14, 9.2f, .48f);
            Warn("흰 쌍둥이 반박자 석궁");
            SetExpansionClip("1H_Ranged_Aiming", true);
            Vector3 target = Ground(Player.transform.position);
            Vector3 axis = AttackAxis(Ground(transform.position), target);
            Vector3 side = Vector3.Cross(Vector3.up, axis);
            Face(target);
            int attack = Pool.NextAttack();
            Pool.SetDamageBudget(attack, 19);
            Vector3 left = ArenaClamp(target - side * 5.4f, 32);
            Vector3 right = ArenaClamp(target + side * 5.4f, 32);
            Pool.Strip((left + right) * .5f, side, 5.5f, .65f, 1.07f, 0, attack);
            Pool.Lob(TwinBoltOrigin, left, .78f, 1.65f, 11, attack);
            Pool.Lob(TwinBoltOrigin, right, 1.05f, 1.65f, 11, attack);
            yield return new WaitForSeconds(1.06f);
            SetExpansionClip("1H_Ranged_Shoot", false, 1.18f);
            Pool.Shoot(left + Vector3.up * 1.02f, side, 27, 12, attack);
            Pool.Shoot(right + Vector3.up * 1.02f, -side, 27, 12, attack);
            ShotsFired += 2;
            yield return new WaitForSeconds(.32f);
            SetExpansionClip(RogueIdle, true);
        }

        IEnumerator GhostAttack()
        {
            CurrentPattern = BossPattern.None;
            int pattern = RegularAttackIndex % (PhaseTwo ? 5 : 4);
            switch (pattern)
            {
                case 0: yield return GhostEchoes(); break;
                case 1: yield return GhostSoulVolley(); break;
                case 2: yield return GhostCrossing(); break;
                case 3 when PhaseTwo: yield return GhostHunt(); break;
                default: yield return GhostEncirclement(); break;
            }
            ShowGhostDecoys(false);
            customArmor = 1;
            CounterOpen = true;
            SetExpansionClip(GhostIdle, true);
            yield return GhostRecovery();
        }

        IEnumerator GhostRecovery()
        {
            yield return new WaitForSeconds(Mathf.Max(.96f, 1.45f * recoveryScale));
            CounterOpen = false;
        }

        IEnumerator GhostEchoes()
        {
            int attack = Pool.NextAttack();
            Warn("묘역의 잔영");
            Vector3 relative = ArenaPlayerPoint();
            int side = AttacksCompleted % 2 == 0 ? 1 : -1;
            Vector3 real = Encounter.Local(new Vector3(Mathf.Clamp(relative.x + side * 13, -27, 27), 0,
                Mathf.Clamp(relative.z + (relative.z > 15 ? -15 : 15), -27, 27)));
            customArmor = .46f;
            foreach (var renderer in ghostRenderers) renderer.enabled = false;
            yield return new WaitForSeconds(.30f);
            transform.position = real;
            Face(Player.transform.position);
            foreach (var renderer in ghostRenderers) renderer.enabled = true;
            for (int i = 0; i < ghostDecoys.Length; i++)
            {
                var decoy = ghostDecoys[i].transform;
                float angle = i == 0 ? -70 : 88;
                Vector3 player = Ground(Player.transform.position);
                decoy.position = ArenaClamp(player + Quaternion.Euler(0, angle, 0) * (real - player), 31);
                decoy.rotation = Quaternion.LookRotation((player - decoy.position).normalized);
            }
            ShowGhostDecoys(true);
            Vector3 aim = AttackAxis(real);
            Pool.Strip(real + aim * 16, aim, 16, 2.05f, 1.2f, 21, attack);
            if (PhaseTwo)
            {
                Vector3 landing = real + aim * 12;
                landing = ArenaClamp(landing);
                Pool.Danger(landing, 5.1f, 1.54f, 22, attack);
            }
            SetExpansionClip("Headbutt", false, .84f);
            yield return new WaitForSeconds(PhaseTwo ? 1.6f : 1.27f);
        }

        IEnumerator GhostSoulVolley()
        {
            Warn("망령 영혼탄");
            customArmor = .72f;
            int attack = Pool.NextAttack();
            var source = new Vector3(0, 2.75f, 1.7f);
            yield return TrackExpansionAim(.56f, source, Encounter.AccentColor);
            yield return new WaitForSeconds(.34f);
            SetExpansionClip("Headbutt", false, 1.15f);
            Vector3 origin = transform.TransformPoint(source);
            Vector3 direction = (lockedAim - origin).normalized;
            for (int i = -2; i <= 2; i++)
            {
                Pool.Shoot(origin, Quaternion.AngleAxis(i * 9, Vector3.up) * direction, 27, 17, attack);
                ShotsFired++;
            }
            Encounter.Game.Sound.PlayAt(DungeonSound.BossLob, origin, .62f, 66, .76f);
            yield return new WaitForSeconds(.54f);
        }

        IEnumerator GhostCrossing()
        {
            Warn("망령 교차 저주");
            Vector3 target = ArenaClamp(Player.transform.position, 37);
            Vector3 direction = AttackAxis(Ground(transform.position), target);
            Face(target);
            SetExpansionClip("Headbutt", false, .84f);
            int attack = Pool.NextAttack();
            Pool.Strip(target, Quaternion.AngleAxis(43, Vector3.up) * direction, 12, 1.8f, 1.04f, 19, attack);
            Pool.Strip(target, Quaternion.AngleAxis(-43, Vector3.up) * direction, 12, 1.8f, 1.49f, 19, attack);
            yield return new WaitForSeconds(1.57f);
        }

        IEnumerator GhostHunt()
        {
            Warn("망령 연속 추적");
            int attack = Pool.NextAttack();
            for (int i = 0; i < 2; i++)
            {
                Vector3 target = ArenaClamp(Player.transform.position, 37);
                Vector3 origin = Ground(transform.position);
                Vector3 normal = AttackAxis(origin, target);
                Vector3 flank = Vector3.Cross(Vector3.up, normal) * (i == 0 ? 1 : -1);
                Vector3 destination = ArenaClamp(target + flank * 9 - normal * 3, 35);
                Pool.Danger(target, 4.4f, .88f, 22, attack);
                Face(destination);
                SetExpansionClip("Headbutt", false, 1.15f);
                yield return MoveExpansion(destination, .77f, .62f);
                Face(Player.transform.position);
                yield return new WaitForSeconds(.19f);
            }
        }

        IEnumerator GhostEncirclement()
        {
            CurrentPattern = BossPattern.GhostEncirclement;
            Warn("망령 잔영 포위");
            Vector3 target = ArenaClamp(Player.transform.position, 31);
            Vector3 axis = AttackAxis(Ground(transform.position), target);
            int attack = Pool.NextAttack();
            Pool.SetDamageBudget(attack, 24);
            for (int i = 0; i < ghostDecoys.Length; i++)
            {
                Vector3 direction = Quaternion.AngleAxis(i == 0 ? -102 : 99, Vector3.up) * axis;
                var decoy = ghostDecoys[i].transform;
                decoy.position = ArenaClamp(target + direction * 12, 34);
                Vector3 toward = AttackAxis(decoy.position, target);
                decoy.rotation = Quaternion.LookRotation(toward);
                Pool.Strip((decoy.position + target) * .5f, toward,
                    Vector3.Distance(decoy.position, target) * .5f, .84f, i == 0 ? 1.02f : 1.28f, 0, attack);
            }
            ShowGhostDecoys(true);
            yield return new WaitForSeconds(1.03f);
            foreach (var decoy in ghostDecoys)
            {
                Vector3 start = decoy.transform.position + Vector3.up * 1.18f;
                Vector3 direction = AttackAxis(decoy.transform.position, target);
                for (int i = -1; i <= 1; i++)
                {
                    Pool.Shoot(start, Quaternion.AngleAxis(i * 10, Vector3.up) * direction, 23, 13, attack);
                    ShotsFired++;
                }
                yield return new WaitForSeconds(.25f);
            }
            yield return new WaitForSeconds(.36f);
        }

        IEnumerator RexAttack()
        {
            CurrentPattern = BossPattern.None;
            bool enraged = RexFrenzy;
            int attack = Pool.NextAttack();
            Vector3 start = Ground(transform.position);
            Vector3 axis = AttackAxis(start);
            int pattern = RegularAttackIndex % (enraged ? 6 : 5);
            switch (pattern)
            {
                case 0:
                    Face(start + axis);
                    yield return RexCharge(start, axis, attack);
                    break;
                case 1: yield return RexStomp(start, attack, enraged); break;
                case 2: yield return RexFlames(attack, enraged); break;
                case 3 when enraged:
                    Face(start + axis);
                    Warn("낙석");
                    SetExpansionClip("TRex_Attack", false, 1);
                    Vector3 target = Ground(Player.transform.position);
                    Vector3 across = Vector3.Cross(Vector3.up, axis);
                    for (int i = -2; i <= 2; i++)
                    {
                        Vector3 landing = ArenaClamp(target + across * (i * 4.8f) + axis * (i % 2 * 3.1f), 45);
                        Pool.Lob(mouth.position + Vector3.up * 3, landing, 1.11f + Mathf.Abs(i) * .17f, 3.8f, 25, attack);
                    }
                    yield return new WaitForSeconds(1.49f);
                    break;
                case 3:
                case 4 when enraged:
                    yield return RexBite(start, axis, attack, enraged);
                    break;
                default:
                    yield return RexTailSweep(start, axis, attack, enraged);
                    break;
            }
            SetExpansionClip(RexIdle, true);
            yield return new WaitForSeconds((RexFrenzy ? .60f : .82f) * recoveryScale);
        }

        IEnumerator RexStomp(Vector3 center, int attack, bool enraged)
        {
            Warn("발구르기 준비");
            float reach = enraged ? 8 : 6.7f;
            const float speed = .84f;
            // 원본 점프 클립에서 양발이 바닥으로 돌아오는 시점은 0.667초다.
            const float footContact = .67f / speed;
            Pool.Danger(center, reach, .48f + footContact, 0, attack);
            yield return new WaitForSeconds(.48f);
            SetExpansionClip("TRex_Jump", false, speed);
            yield return new WaitForSeconds(footContact);
            Warn("착지 충격파");
            Pool.Danger(center, reach, .045f, 29, attack);
            Pool.Danger(center, enraged ? 40 : 32, 1.42f, 23, attack, true);
            yield return new WaitForSeconds(1.48f);
        }

        IEnumerator RexBite(Vector3 start, Vector3 axis, int attack, bool enraged)
        {
            Vector3 offset = ArenaClamp(start + axis * Mathf.Clamp(DistanceToPlayer - 8, 0, 16), 39) - start;
            Vector3 step = offset.normalized;
            float advance = FreeTravel(start, step, offset.magnitude, 2.7f, 3.55f);
            if (advance > .45f)
            {
                yield return TurnRex(step, .34f);
                SetExpansionClip("TRex_Walk", true, 1.15f);
                yield return MoveExpansion(start + step * advance + Vector3.up * .04f, .76f, 0);
            }
            int bites = enraged ? 2 : 1;
            for (int i = 0; i < bites; i++)
            {
                Vector3 center = Ground(transform.position);
                Vector3 aim = AttackAxis(center);
                yield return TurnRex(aim, .29f);
                Warn(i == 0 ? "부채꼴 깨물기" : "재조준 깨물기");
                Pool.Sector(center, aim, .15f, 15.2f, 55, .88f, 28, attack);
                yield return new WaitForSeconds(.51f);
                SetExpansionClip("TRex_Attack", false, 1.14f);
                yield return new WaitForSeconds(.53f);
                SetExpansionClip(RexIdle, true);
            }
        }

        IEnumerator RexTailSweep(Vector3 center, Vector3 axis, int attack, bool enraged)
        {
            Warn("꼬리 휩쓸기 준비");
            Vector3 rear = Quaternion.AngleAxis(31, Vector3.up) * axis;
            yield return TurnRex(-rear, .67f);
            Warn("꼬리 휩쓸기");
            Pool.Sector(center, rear, 3.1f, 17.5f, 70, .98f, enraged ? 29 : 25, attack);
            yield return new WaitForSeconds(.62f);
            SetExpansionClip("TRex_Attack", false, .84f);
            yield return TurnRex(Quaternion.AngleAxis(-60, Vector3.up) * -rear, .39f);
            yield return new WaitForSeconds(.26f);
        }

        IEnumerator TurnRex(Vector3 direction, float duration)
        {
            Quaternion before = transform.rotation;
            Quaternion after = Quaternion.LookRotation(direction);
            for (float time = 0; time < duration; time += Time.deltaTime)
            {
                transform.rotation = Quaternion.Slerp(before, after, Mathf.SmoothStep(0, 1, time / duration));
                yield return null;
            }
            transform.rotation = after;
        }

        IEnumerator RexCharge(Vector3 start, Vector3 axis, int attack)
        {
            Warn("돌진");
            bool enraged = RexFrenzy;
            float distance = Mathf.Clamp(DistanceToPlayer + 6, 14, enraged ? 39 : 33);
            Vector3 end = start + axis * distance;
            Vector3 local = Quaternion.Inverse(Encounter.facing) * (end - Encounter.transform.position);
            if (Mathf.Max(Mathf.Abs(local.x), Mathf.Abs(local.z)) > 41)
            {
                float low = 0, high = distance;
                for (int i = 0; i < 8; i++)
                {
                    float middle = (low + high) * .5f;
                    Vector3 candidate = start + axis * middle;
                    if (Vector3.Distance(candidate, ArenaClamp(candidate, 41)) <= .02f) low = middle;
                    else high = middle;
                }
                end = start + axis * low;
            }
            FoundryPillar struck = null;
            float length = Vector3.Distance(start, end);
            foreach (var pillar in Encounter.foundryPillars)
            {
                if (pillar.Collapsed) continue;
                Vector3 offset = Ground(pillar.transform.position) - start;
                float along = Vector3.Dot(offset, axis);
                if (along < 1 || along >= length || Vector3.ProjectOnPlane(offset, axis).magnitude > 3.8f) continue;
                struck = pillar;
                length = along;
            }
            end = start + axis * Mathf.Max(0, length - (struck == null ? 0 : 2.6f));
            float windup = enraged ? .72f : .76f;
            float dashDuration = enraged ? .57f : .71f;
            Pool.Strip((start + end) * .5f, axis, Vector3.Distance(start, end) * .5f + 3.3f, 4.25f, windup + dashDuration,
                enraged ? 36 : 32, attack);
            Encounter.Game.Sound.PlayAt(DungeonSound.BossCharge, start, .85f, 92, .67f, 87);
            SetExpansionClip("TRex_Attack", false, .75f);
            yield return new WaitForSeconds(windup);
            SetExpansionClip("TRex_Run", true, enraged ? 1.34f : 1.16f);
            yield return MoveExpansion(end, dashDuration, 0);
            if (struck == null) yield break;
            struck.Collapse(Encounter.Game.Sound);
            customArmor = 1;
            CounterOpen = true;
            SetExpansionClip(RexIdle, true, .65f);
            Pool.Flash(end + Vector3.up * 1.5f, 3.7f);
            yield return new WaitForSeconds(Mathf.Max(1.15f, 1.92f * recoveryScale));
            CounterOpen = false;
            customArmor = .83f;
        }

        Vector3 ArenaClamp(Vector3 world, float edge = 34)
        {
            Vector3 local = Quaternion.Inverse(Encounter.facing) * (world - Encounter.transform.position);
            return Encounter.Local(new Vector3(Mathf.Clamp(local.x, -edge, edge), 0, Mathf.Clamp(local.z, -edge, edge)));
        }

        Vector3 AttackAxis(Vector3 origin) => AttackAxis(origin, Player.transform.position);

        Vector3 AttackAxis(Vector3 origin, Vector3 target)
        {
            Vector3 direction = Ground(target) - origin;
            return direction.sqrMagnitude < .01f ? transform.forward : direction.normalized;
        }

        float FreeTravel(Vector3 start, Vector3 axis, float distance, float radius, float height)
        {
            if (axis.sqrMagnitude < .01f) return 0;
            int count = Physics.SphereCastNonAlloc(start + Vector3.up * height, radius, axis, expansionCast,
                distance + .20f, 1, QueryTriggerInteraction.Ignore);
            float allowed = distance;
            for (int i = 0; i < count; i++)
            {
                var hit = expansionCast[i];
                if (hit.collider.transform.IsChildOf(transform) || DamageTargets.Find(hit.collider) != null) continue;
                allowed = Mathf.Min(allowed, Mathf.Max(0, hit.distance - .16f));
            }
            return allowed;
        }

        IEnumerator MoveExpansion(Vector3 end, float duration, float arc)
        {
            Vector3 start = transform.position;
            for (float elapsed = 0; elapsed < duration; elapsed += Time.deltaTime)
            {
                float progress = Mathf.Clamp01(elapsed / duration);
                transform.position = Vector3.Lerp(start, end, progress) + Vector3.up * (arc * Mathf.Sin(Mathf.PI * progress));
                yield return null;
            }
            transform.position = end;
        }
    }
}
