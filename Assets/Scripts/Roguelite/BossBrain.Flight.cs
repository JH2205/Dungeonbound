using System.Collections;
using UnityEngine;

namespace FPSGame
{
    public partial class BossBrain
    {
        const string HoverClip = "Flying_Idle";
        const string GlideClip = "Fast_Flying";
        Transform flightVisual, wyvernHead;
        Animation flightAnimation;
        float perchHeight;
        int flightSide = 1;
        float FlightHeight => Mathf.Max(5.8f, perchHeight + 3.7f);
        internal float WyvernFallDistance => Mathf.Max(0, transform.position.y - Encounter.transform.position.y - perchHeight * .52f);
        Vector3 BreathOrigin => wyvernHead.position + transform.forward * .48f;

        internal static BossBrain SpawnWyvern(BossEncounter encounter)
        {
            var source = Resources.Load<GameObject>("BossVisuals/AshenWyvern");
            var root = new GameObject("Ashen Wyvern Boss");
            root.transform.SetParent(encounter.transform, false);
            root.transform.SetPositionAndRotation(encounter.stageSpawn.position, encounter.facing * Quaternion.Euler(0, 180, 0));
            root.AddComponent<BossHealth>();
            var brain = root.AddComponent<BossBrain>();
            var pivot = new GameObject("Wyvern Flight Visual").transform;
            pivot.SetParent(root.transform, false);
            var model = Instantiate(source, pivot);
            var bones = model.GetComponentsInChildren<Transform>();
            var torso = System.Array.Find(bones, bone => bone.name == "Torso");
            var head = System.Array.Find(bones, bone => bone.name == "Head");
            Vector3 forward = pivot.InverseTransformVector(head.position - torso.position);
            forward.y = 0;
            if (forward.sqrMagnitude > .00001f)
                model.transform.localRotation = Quaternion.FromToRotation(forward, Vector3.forward) * model.transform.localRotation;

            Bounds size = ModelBounds(model);
            model.transform.localScale *= Mathf.Min(8.35f / Mathf.Max(size.size.x, size.size.z), 4.15f / size.size.y);
            model.transform.localPosition -= pivot.InverseTransformPoint(torso.position);
            brain.perchHeight = Mathf.Max(1.2f, root.transform.position.y - ModelBounds(model).min.y + .24f);
            brain.flightVisual = pivot;
            brain.wyvernHead = head;
            brain.flightAnimation = model.GetComponentInChildren<Animation>();
            foreach (AnimationState state in brain.flightAnimation) state.wrapMode = WrapMode.Loop;
            brain.SetFlightAnimation(HoverClip, 1);
            root.transform.position = encounter.stageSpawn.position + Vector3.up * brain.perchHeight;

            var body = root.AddComponent<CapsuleCollider>();
            body.direction = 2;
            body.center = new Vector3(0, -.23f, -.23f);
            body.radius = .76f;
            body.height = 2.7f;
            AddFlightHitbox(head, .60f);
            AddFlightHitbox(System.Array.Find(bones, bone => bone.name == "Wing2.L"), .63f);
            AddFlightHitbox(System.Array.Find(bones, bone => bone.name == "Wing2.R"), .63f);
            return brain;
        }

        static Bounds ModelBounds(GameObject model)
        {
            var renderers = model.GetComponentsInChildren<Renderer>();
            var bounds = renderers[0].bounds;
            foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
            return bounds;
        }

        static void AddFlightHitbox(Transform bone, float radius)
        {
            var size = bone.lossyScale;
            var collider = bone.gameObject.AddComponent<SphereCollider>();
            collider.radius = radius / Mathf.Max(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z));
        }

        void SetFlightAnimation(string clip, float speed)
        {
            if (!flightAnimation.IsPlaying(clip)) flightAnimation.CrossFade(clip, .12f);
            flightAnimation[clip].speed = speed;
        }

        internal void FlyThroughGate(float progress)
        {
            // 문 아래를 통과한 다음 상승해서 날개가 인방을 뚫지 않는다.
            Vector3 doorExit = Encounter.Local(new Vector3(0, perchHeight + .10f, 35.5f));
            Vector3 start = Encounter.stageSpawn.position + Vector3.up * perchHeight;
            Vector3 end = Encounter.fightStart.position + Vector3.up * FlightHeight;
            transform.position = progress < .43f
                ? Vector3.Lerp(start, doorExit, progress / .43f)
                : Vector3.Lerp(doorExit, end, Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.43f, 1, progress)));
            SetFlightAnimation(progress < .8f ? GlideClip : HoverClip, 1.1f);
            flightVisual.localRotation = Quaternion.Euler(-9 * Mathf.Sin(progress * Mathf.PI), 0, 0);
        }

        IEnumerator FlyFight()
        {
            ActionName = "공중 전투 시작";
            yield return new WaitForSeconds(.48f);
            int attacksSinceLanding = 0;
            int secondPhaseAttacks = 0;
            while (!health.Dead && Encounter.State == BossEncounterState.Fighting)
            {
                if (FinalStandDue) { yield return LastStand(); attacksSinceLanding = 0; continue; }
                bool enteringPhase = PhaseTwo && !phaseTwoAnnounced;
                if (!enteringPhase && SignatureDue) yield return FightSignature();
                else if (PhaseTwo)
                {
                    if (!phaseTwoAnnounced)
                    {
                        phaseTwoAnnounced = true;
                        Encounter.Game.Sound.Play(DungeonSound.BossPhase, .8f);
                    }
                    int pattern = secondPhaseAttacks++ % 5;
                    if (pattern == 0) yield return EmberRain();
                    else if (pattern == 1) yield return FlameTrail(true);
                    else if (pattern == 2) yield return SkyVolley();
                    else if (pattern == 3) yield return DivingSweep();
                    else yield return WyvernBreath();
                }
                else
                {
                    int pattern = RegularAttackIndex % 4;
                    if (pattern == 0) yield return SkyVolley();
                    else if (pattern == 1) yield return DivingSweep();
                    else if (pattern == 2) yield return FlameTrail(false);
                    else yield return WyvernBreath();
                }
                AttacksCompleted++;
                if (health.Dead || Encounter.State != BossEncounterState.Fighting) yield break;

                if (++attacksSinceLanding >= 2)
                {
                    yield return LandWyvern();
                    attacksSinceLanding = 0;
                }
                else
                {
                    ActionName = "선회 중";
                    flightSide = -flightSide;
                    Vector3 local = ArenaPlayerPoint();
                    yield return FlyTo(Encounter.Local(new Vector3(14 * flightSide, FlightHeight + .46f,
                        Mathf.Clamp(local.z + 9, -20, 21))), .82f * recoveryScale, 14 * flightSide);
                }
            }
        }

        Vector3 ArenaPlayerPoint() => Quaternion.Inverse(Encounter.facing) * (Player.transform.position - Encounter.transform.position);

        IEnumerator FlyTo(Vector3 destination, float duration, float bank)
        {
            SetFlightAnimation(GlideClip, 1.18f);
            Vector3 start = transform.position;
            for (float time = 0; time < duration; time += Time.deltaTime)
            {
                float progress = Mathf.Clamp01(time / duration);
                transform.position = Vector3.Lerp(start, destination, Mathf.SmoothStep(0, 1, progress));
                flightVisual.localRotation = Quaternion.Euler(0, 0, bank * Mathf.Sin(progress * Mathf.PI));
                Face(Player.transform.position);
                yield return null;
            }
            transform.position = destination;
            flightVisual.localRotation = Quaternion.identity;
            SetFlightAnimation(HoverClip, 1);
        }

        IEnumerator SkyVolley()
        {
            CurrentPattern = BossPattern.SkyVolley;
            Warn("공중 불꽃탄 · 붉은 조준선에서 벗어나기");
            Vector3 aim = Player.AimPoint;
            Vector3 start = transform.position;
            var local = ArenaPlayerPoint();
            Vector3 destination = Encounter.Local(new Vector3(13 * flightSide, FlightHeight + .75f,
                Mathf.Clamp(local.z + 15, -21, 21)));
            Encounter.Game.Sound.PlayAt(DungeonSound.BossAim, transform.position, .72f, 78, .85f, 72);
            SetFlightAnimation(GlideClip, 1.1f);
            sight.enabled = true;
            sight.widthMultiplier = .071f;
            sightMaterial.color = Color.white;
            sight.startColor = new Color(1, .59f, .28f, .92f);
            sight.endColor = new Color(1, .27f, .10f, .25f);
            const float duration = 1.08f;
            for (float time = 0; time < duration; time += Time.deltaTime)
            {
                float progress = Mathf.SmoothStep(0, 1, time / duration);
                transform.position = Vector3.Lerp(start, destination, progress);
                flightVisual.localRotation = Quaternion.Euler(0, 0, 13 * flightSide * Mathf.Sin(progress * Mathf.PI));
                if (time < duration - .34f) aim = Player.AimPoint;
                Face(aim);
                sight.SetPosition(0, BreathOrigin);
                sight.SetPosition(1, Vector3.MoveTowards(aim, BreathOrigin, 2.65f));
                yield return null;
            }
            sight.enabled = false;
            flightVisual.localRotation = Quaternion.identity;
            SetFlightAnimation(HoverClip, 1);
            int shot = Pool.NextAttack();
            Pool.SetDamageBudget(shot, PhaseTwo ? 21 : 17);
            Encounter.Game.Sound.PlayAt(DungeonSound.BossLob, BreathOrigin, .76f, 79, 1.12f, 76);
            for (int i = -1; i <= 1; i++)
            {
                Vector3 direction = Quaternion.AngleAxis(i * 7, Vector3.up) * (aim - BreathOrigin).normalized;
                Pool.Shoot(BreathOrigin, direction, 37, PhaseTwo ? 10 : 8, shot);
                ShotsFired++;
            }
            yield return new WaitForSeconds(.48f);
        }

        IEnumerator DivingSweep()
        {
            CurrentPattern = BossPattern.DivingSweep;
            Warn("급강하 준비 · 옆으로 이동");
            float z = Mathf.Clamp(ArenaPlayerPoint().z, -18, 18);
            Vector3 start = Encounter.Local(new Vector3(-17 * flightSide, FlightHeight, z));
            Vector3 end = Encounter.Local(new Vector3(17 * flightSide, FlightHeight, z));
            Vector3 axis = (end - start).normalized;
            Vector3 lane = Encounter.Local(new Vector3(0, 0, z));
            yield return FlyTo(start, .62f, -16 * flightSide);
            Face(end);
            Warn("급강하 · 표시된 길에서 벗어나기");
            Pool.Strip(lane, axis, 17, 2.85f, .94f, 0, Pool.NextAttack());
            Encounter.Game.Sound.PlayAt(DungeonSound.BossCharge, start, .87f, 83, 1.09f, 67);
            yield return new WaitForSeconds(.94f);
            ActionName = "급강하 중";
            SetFlightAnimation(GlideClip, 1.55f);
            int attack = Pool.NextAttack();
            const float duration = .86f;
            Vector3 previous = Ground(start);
            for (float time = 0; time < duration; time += Time.deltaTime)
            {
                float progress = Mathf.Clamp01(time / duration);
                float dip = Mathf.Sin(progress * Mathf.PI);
                transform.position = Vector3.Lerp(start, end, progress) + Vector3.down * (2.25f * dip);
                flightVisual.localRotation = Quaternion.Euler(Mathf.Lerp(18, -16, progress), 0, 0);
                Vector3 next = Ground(transform.position);
                Vector3 player = Ground(Player.transform.position);
                float along = Mathf.Clamp(Vector3.Dot(player - previous, axis), 0, Vector3.Distance(previous, next));
                Vector3 nearest = previous + axis * along;
                if (Vector3.Distance(player, nearest) < 2.8f && Player.transform.position.y < Encounter.transform.position.y + 2.8f)
                    Pool.Hurt(PhaseTwo ? 22 : 18, attack);
                previous = next;
                yield return null;
            }
            transform.position = end;
            flightVisual.localRotation = Quaternion.identity;
        }

        IEnumerator EmberRain()
        {
            CurrentPattern = BossPattern.EmberRain;
            Warn("불씨 폭격 · 바닥 표식 피하기");
            Vector3 start = transform.position;
            Vector3 end = Encounter.Local(new Vector3(16 * flightSide, FlightHeight + 1.30f, -6 * flightSide));
            const float duration = .87f;
            int attack = Pool.NextAttack(), launched = 0;
            SetFlightAnimation(GlideClip, 1.23f);
            for (float time = 0; time < duration; time += Time.deltaTime)
            {
                float progress = Mathf.Clamp01(time / duration);
                transform.position = Vector3.Lerp(start, end, progress);
                flightVisual.localRotation = Quaternion.Euler(0, 0, flightSide * 14 * Mathf.Sin(progress * Mathf.PI));
                Face(Player.transform.position);
                if (launched < 3 && time >= launched * .31f)
                {
                    Vector3 target = Player.transform.position + Vector3.ClampMagnitude(PlanarVelocity * .44f, 3.4f);
                    Vector3 position = Ground(target, clamp: true);
                    Pool.Lob(BreathOrigin, position, 1.23f, 3.4f, 23, attack);
                    Encounter.Game.Sound.PlayAt(DungeonSound.BossLob, BreathOrigin, .68f, 76, .92f, 79);
                    launched++;
                }
                yield return null;
            }
            flightVisual.localRotation = Quaternion.identity;
            SetFlightAnimation(HoverClip, 1);
            yield return new WaitForSeconds(1.08f);
        }

        IEnumerator FlameTrail(bool crossed)
        {
            CurrentPattern = crossed ? BossPattern.CrossFlames : BossPattern.FlameTrail;
            Warn(crossed ? "교차 화염 장막" : "화염 장막");
            Vector3 target = ArenaClamp(Player.transform.position, 27);
            Vector3 direction = AttackAxis(Ground(transform.position), target);
            Vector3 flank = Vector3.Cross(Vector3.up, direction) * flightSide;
            Vector3 perch = ArenaClamp(target - direction * 12 + flank * 8, 28);
            yield return FlyTo(perch + Vector3.up * (FlightHeight + .35f), .54f, 18 * flightSide);
            target = ArenaClamp(Player.transform.position, 27);
            direction = AttackAxis(Ground(transform.position), target);
            Face(target);
            int attack = Pool.NextAttack();
            float yaw = crossed ? 42 : 14;
            Pool.Strip(target, Quaternion.AngleAxis(yaw, Vector3.up) * direction, 15.5f, 2.2f, 1.13f, 21, attack);
            Encounter.Game.Sound.PlayAt(DungeonSound.BossCharge, BreathOrigin, .68f, 72, 1.1f);
            if (crossed)
            {
                yield return new WaitForSeconds(.47f);
                Vector3 next = ArenaClamp(Player.transform.position, 27);
                Face(next);
                Pool.Strip(next, Quaternion.AngleAxis(-yaw, Vector3.up) * direction, 15.5f, 2.1f, 1.02f, 22, attack);
                yield return new WaitForSeconds(1.09f);
            }
            else yield return new WaitForSeconds(1.23f);
        }

        IEnumerator LandWyvern()
        {
            CurrentPattern = BossPattern.PlayerPounce;
            Vector3 foot = Ground(Player.transform.position);
            float radius = PhaseTwo ? 5.15f : 4.4f;
            Warn("비룡 내려찍기 예고");
            Encounter.Game.Sound.PlayAt(DungeonSound.BossFuse, foot, .81f, 69, .74f, 67);
            int attack = Pool.NextAttack();
            Pool.Danger(foot, radius, 1.32f, 0, attack);
            yield return new WaitForSeconds(.50f);
            yield return FlyTo(foot + Vector3.up * perchHeight, .82f, -13 * flightSide);
            Pool.Danger(foot, radius, .055f, PhaseTwo ? 23 : 19, attack);

            CounterOpen = true;
            ActionName = "착지 · 반격 피해 +35%";
            rimLight.color = new Color(1, .74f, .31f);
            rimLight.intensity = 7;
            SetFlightAnimation(HoverClip, 0);
            var rest = flightAnimation[HoverClip];
            rest.normalizedTime = .26f;
            flightAnimation.Sample();
            yield return new WaitForSeconds(Mathf.Max(1.55f, 2.2f * recoveryScale));
            CounterOpen = false;
            rimLight.color = Encounter.AccentColor;
            rimLight.intensity = PhaseTwo ? 5 : 3;
            ActionName = "이륙 중";
            flightSide = -flightSide;
            float z = Mathf.Clamp(ArenaPlayerPoint().z + 7, -22, 22);
            yield return FlyTo(Encounter.Local(new Vector3(8 * flightSide, FlightHeight, z)), .71f * recoveryScale, 12 * flightSide);
        }

        IEnumerator WyvernBreath()
        {
            CurrentPattern = BossPattern.WyvernFireBreath;
            Vector3 target = ArenaClamp(Player.transform.position, 31);
            Vector3 axis = AttackAxis(Ground(transform.position), target);
            Vector3 start = ArenaClamp(target - axis * 16, 33);
            yield return FlyTo(start + Vector3.up * (perchHeight + 1.25f), .58f, 10 * flightSide);
            axis = AttackAxis(start);
            Face(start + axis);
            Warn("비룡 저공 화염 브레스");
            int attack = Pool.NextAttack();
            float sweep = PhaseTwo ? 21 : 10;
            Pool.Sector(start, axis, .15f, 24, 15 + sweep, 1.03f, 0, attack);
            yield return new WaitForSeconds(1.03f);
            yield return BreatheFire(() => BreathOrigin, axis, sweep, 24, 1.28f, attack);
        }
    }
}
