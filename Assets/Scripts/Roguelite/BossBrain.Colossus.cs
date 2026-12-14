using System.Collections;
using UnityEngine;

namespace FPSGame
{
    public partial class BossBrain
    {
        class ColossusArm
        {
            public Transform shoulder;
            public ColossusHitZone weakPoint;
        }

        static readonly Color Basalt = new Color(.32f, .28f, .25f);
        static readonly Color IronPlate = new Color(.43f, .39f, .32f);
        Transform colossusUpper, colossusLeftLeg, colossusRightLeg, colossusHead;
        readonly GameObject[] colossusEyes = new GameObject[2];
        ColossusArm leftArm, rightArm;
        ColossusHitZone colossusChest;
        Material colossusGlow;

        internal static BossBrain SpawnColossus(BossEncounter encounter)
        {
            var root = new GameObject("Blackiron Colossus");
            root.transform.SetParent(encounter.transform, false);
            root.transform.SetPositionAndRotation(encounter.stageSpawn.position, encounter.facing * Quaternion.Euler(0, 180, 0));
            var brain = root.AddComponent<BossBrain>();
            brain.health = root.AddComponent<BossHealth>();
            brain.BuildColossus(encounter.generator);
            return brain;
        }

        void BuildColossus(DungeonGenerator generator)
        {
            colossusGlow = CreateColossusGlowMaterial(generator);
            colossusUpper = Pivot(transform, "Upper Body", Vector3.up * 5.4f);

            foreach (int side in new[] { -1, 1 })
            {
                var leg = Pivot(transform, side < 0 ? "Colossus Left Leg" : "Colossus Right Leg", ColossusLegRest(side));
                if (side < 0) colossusLeftLeg = leg;
                else colossusRightLeg = leg;
                generator.FoundryRock(leg, Vector3.zero, new Vector3(3.55f, 4.6f, 4.8f), side * 12, Basalt);
                generator.FoundryBlock(leg, "Iron Greave", new Vector3(0, 1.42f, 2), new Vector3(3.4f, 1.12f, .61f), IronPlate, side * 12, false);
                ColossusArmor(leg, "Leg Armor", Vector3.up * 2, new Vector3(3.5f, 4, 4.1f));
            }

            generator.FoundryRock(colossusUpper, new Vector3(0, -.4f, 0), new Vector3(9.1f, 6.55f, 5.9f), 8, Basalt);
            generator.FoundryBlock(colossusUpper, "Upper Chest Plate", new Vector3(0, 4.6f, 2.73f), new Vector3(5.5f, 1.63f, .68f), IronPlate, 0, false);
            generator.FoundryBlock(colossusUpper, "Waist Belt", new Vector3(0, .88f, 2.45f), new Vector3(6.8f, .75f, .63f), IronPlate, 0, false);
            foreach (int side in new[] { -1, 1 })
                generator.FoundryBlock(colossusUpper, "Chest Lateral Plate", new Vector3(side * 2.12f, 2.85f, 2.74f),
                    new Vector3(2.6f, 1.52f, .57f), IronPlate, side * 12, false);
            ColossusArmor(colossusUpper, "Torso Armor", new Vector3(0, 2.55f, 0), new Vector3(8.25f, 5.75f, 5.18f));
            colossusChest = ColossusWeakPoint(colossusUpper, "Chest Fissure", new Vector3(0, 3.09f, 3.05f), 1.13f);

            var head = colossusHead = Pivot(colossusUpper, "Stone Mask", new Vector3(0, 6.32f, .32f));
            generator.FoundryRock(head, Vector3.zero, new Vector3(4.15f, 3.22f, 3.75f), 2, new Color(.40f, .32f, .25f));
            generator.FoundryBlock(head, "Iron Visor", new Vector3(0, 1.68f, 1.53f),
                new Vector3(3.38f, 1.12f, .91f), new Color(.24f, .23f, .21f), 0, false);
            foreach (int side in new[] { -1, 1 })
            {
                generator.FoundryBlock(head, "Eyebrow Iron", new Vector3(side * 1.05f, 2.02f, 2.02f),
                    new Vector3(1.5f, .48f, .40f), IronPlate, side * 6, false);
                colossusEyes[(side + 1) / 2] = GlowShape(head, "Forge Eye", new Vector3(side * 1.04f, 1.64f, 2.09f), new Vector3(1.12f, .23f, .36f));
            }
            ColossusArmor(head, "Face Armor", new Vector3(0, 1.4f, .12f), new Vector3(3.8f, 2.8f, 3.77f));
            leftArm = BuildColossusArm(generator, -1);
            rightArm = BuildColossusArm(generator, 1);
        }

        ColossusArm BuildColossusArm(DungeonGenerator generator, int side)
        {
            var shoulder = Pivot(colossusUpper, side < 0 ? "Left Shoulder" : "Right Shoulder", new Vector3(side * 4.89f, 5.09f, .21f));
            generator.FoundryRock(shoulder, new Vector3(side * .45f, -1.68f, 0), new Vector3(3.9f, 3.2f, 3.7f), side * 10, IronPlate);
            generator.FoundryRock(shoulder, new Vector3(side * .63f, -5.3f, .09f), new Vector3(3.12f, 3.85f, 2.7f), side * -11, Basalt);
            generator.FoundryRock(shoulder, new Vector3(side * .73f, -8.77f, .32f), new Vector3(3.7f, 3.75f, 3.65f), side * 13, IronPlate);
            ColossusArmor(shoulder, "Shoulder Armor", new Vector3(side * .42f, -1.06f, 0), new Vector3(3.27f, 3.75f, 3.18f));
            ColossusArmor(shoulder, "Forearm Armor", new Vector3(side * .63f, -4.58f, .24f), new Vector3(2.74f, 3.8f, 2.58f));
            ColossusArmor(shoulder, "Fist Armor", new Vector3(side * .74f, -7.18f, .31f), new Vector3(3.21f, 2.7f, 2.94f));
            return new ColossusArm {
                shoulder = shoulder,
                weakPoint = ColossusWeakPoint(shoulder, side < 0 ? "Left Arm Fissure" : "Right Arm Fissure",
                    new Vector3(side * 1.47f, -6.67f, 1.9f), .92f)
            };
        }

        static Transform Pivot(Transform parent, string name, Vector3 position)
        {
            var joint = new GameObject(name).transform;
            joint.SetParent(parent, false);
            joint.localPosition = position;
            return joint;
        }

        void ColossusArmor(Transform parent, string name, Vector3 center, Vector3 size)
        {
            var piece = Pivot(parent, name, center).gameObject;
            piece.AddComponent<BoxCollider>().size = size;
            piece.AddComponent<ColossusHitZone>().Configure(health);
        }

        ColossusHitZone ColossusWeakPoint(Transform parent, string name, Vector3 position, float radius)
        {
            var point = Pivot(parent, name, position);
            point.gameObject.AddComponent<SphereCollider>().radius = radius;
            var lit = GlowShape(point, "Open Fissure", Vector3.zero, new Vector3(radius * 1.52f, radius * 1.78f, .65f));
            lit.SetActive(false);
            var weakPoint = point.gameObject.AddComponent<ColossusHitZone>();
            weakPoint.Configure(health, lit);
            return weakPoint;
        }

        static Material CreateColossusGlowMaterial(DungeonGenerator generator)
        {
            var glowColor = new Color(1, .43f, .09f);
            var unlit = Shader.Find("Universal Render Pipeline/Unlit");
            if (unlit != null)
                return new Material(unlit) { color = glowColor };
            // 독립 빌드에서 미참조 Unlit 셰이더가 제거되면 이미 포함된 포탈 재질(URP/Lit)을 복제해 발광색을 적용한다.
            if (generator != null && generator.palette != null && generator.palette.portal != null)
            {
                var lit = new Material(generator.palette.portal) { color = glowColor };
                lit.SetColor("_BaseColor", glowColor);
                lit.EnableKeyword("_EMISSION");
                lit.SetColor("_EmissionColor", glowColor * 1.6f);
                return lit;
            }
            return new Material(Shader.Find("Sprites/Default")) { color = glowColor };
        }

        GameObject GlowShape(Transform parent, string name, Vector3 position, Vector3 size)
        {
            var shape = GameObject.CreatePrimitive(PrimitiveType.Cube);
            shape.name = name;
            shape.transform.SetParent(parent, false);
            shape.transform.SetLocalPositionAndRotation(position, Quaternion.Euler(0, 0, 12));
            shape.transform.localScale = size;
            shape.GetComponent<Collider>().enabled = false;
            Destroy(shape.GetComponent<Collider>());
            shape.GetComponent<Renderer>().sharedMaterial = colossusGlow;
            return shape;
        }

        internal void PresentColossusAwakening(float rise, float headLift, bool awake)
        {
            float seated = 1 - rise;
            colossusUpper.localPosition = new Vector3(0, 5.4f - 2.55f * seated, -.62f * seated);
            colossusUpper.localRotation = Quaternion.Euler(23 * seated, 0, 0);
            colossusHead.localRotation = Quaternion.Euler(29 * (1 - headLift), 0, 0);
            colossusLeftLeg.localPosition = ColossusLegRest(-1) + new Vector3(-.76f, 0, 1.05f) * seated;
            colossusRightLeg.localPosition = ColossusLegRest(1) + new Vector3(.76f, 0, 1.05f) * seated;
            colossusLeftLeg.localRotation = Quaternion.Euler(-24 * seated, -12 * seated, 0);
            colossusRightLeg.localRotation = Quaternion.Euler(-24 * seated, 12 * seated, 0);
            SetColossusArm(null, Quaternion.Euler(-47 * seated, 0, 0));
            foreach (var eye in colossusEyes) if (eye.activeSelf != awake) eye.SetActive(awake);
        }

        IEnumerator ColossusFight()
        {
            ActionName = "제련소의 거신 각성";
            rimLight.range = 26;
            rimLight.intensity = 4;
            yield return new WaitForSeconds(.57f);
            while (!health.Dead && Encounter.State == BossEncounterState.Fighting)
            {
                if (PhaseTwo && !phaseTwoAnnounced)
                {
                    phaseTwoAnnounced = true;
                    Warn("2단계 · 제련소 붕괴");
                    Encounter.Game.Sound.Play(DungeonSound.BossPhase, .79f);
                    yield return new WaitForSeconds(.80f);
                    Encounter.foundryPillars[2].Collapse(Encounter.Game.Sound);
                    Encounter.foundryPillars[3].Collapse(Encounter.Game.Sound);
                    yield return new WaitForSeconds(.36f);
                }

                if (FinalStandDue) { yield return LastStand(); continue; }
                if (AttacksCompleted > 0) yield return AdvanceColossus();
                int pattern = RegularAttackIndex % (PhaseTwo ? 6 : 5);
                if (SignatureDue) yield return FightSignature();
                else if (pattern == 0) yield return FoundrySlam((RegularAttackIndex / 3 & 1) == 0 ? leftArm : rightArm);
                else if (pattern == 1) yield return FoundrySweep();
                else if (pattern == 2) yield return FoundryWave();
                else if (pattern == 3) yield return FoundryFlares();
                else if (PhaseTwo && pattern == 4) yield return FoundryPincer();
                else yield return FoundryFissures();
                AttacksCompleted++;
            }
        }

        IEnumerator TurnColossus()
        {
            Vector3 axis = Ground(Player.transform.position) - Ground(transform.position);
            if (axis.sqrMagnitude < .01f) yield break;
            Quaternion start = transform.rotation;
            Quaternion finish = Quaternion.LookRotation(axis);
            for (float elapsed = 0; elapsed < .38f; elapsed += Time.deltaTime)
            {
                transform.rotation = Quaternion.Slerp(start, finish, Mathf.SmoothStep(0, 1, elapsed / .38f));
                yield return null;
            }
            transform.rotation = finish;
        }

        static Vector3 ColossusLegRest(int side) => new Vector3(2.25f * side, .02f, .35f);

        IEnumerator AdvanceColossus()
        {
            Vector3 start = Ground(transform.position);
            Vector3 towards = AttackAxis(start);
            Vector3 side = Vector3.Cross(Vector3.up, towards) * ((AttacksCompleted & 1) == 0 ? 1 : -1);
            Vector3 desired = towards * Mathf.Clamp(DistanceToPlayer - 17, 0, PhaseTwo ? 11 : 8)
                + side * (DistanceToPlayer < 19 ? 5 : 2.5f);
            Vector3 move = ArenaClamp(start + desired, 28) - start;
            Vector3 direction = move.normalized;
            float distance = FreeTravel(start, direction, move.magnitude, 5.25f, 6.2f);
            if (distance < 1)
            {
                Vector3 alternative = ArenaClamp(start - side * 7, 28) - start;
                direction = alternative.normalized;
                distance = FreeTravel(start, direction, alternative.magnitude, 5.25f, 6.2f);
            }
            if (distance < 1) yield break;

            ActionName = "거신 이동";
            Quaternion before = transform.rotation;
            Quaternion facing = Quaternion.LookRotation(direction);
            float duration = Mathf.Max(.65f, distance / (PhaseTwo ? 8f : 6.6f));
            int steps = Mathf.Max(1, Mathf.RoundToInt(distance / 3.7f));
            int lastStep = -1;
            for (float elapsed = 0; elapsed < duration; elapsed += Time.deltaTime)
            {
                float t = elapsed / duration;
                float beat = t * steps;
                int stepNumber = Mathf.FloorToInt(beat * 2);
                var stride = Mathf.Sin(beat * 2 * Mathf.PI);
                transform.position = start + direction * (distance * t);
                transform.rotation = Quaternion.Slerp(before, facing, Mathf.SmoothStep(0, 1, t * 3));
                colossusLeftLeg.localPosition = ColossusLegRest(-1) + new Vector3(0, Mathf.Max(0, stride) * .75f, stride * 1.4f);
                colossusRightLeg.localPosition = ColossusLegRest(1) + new Vector3(0, Mathf.Max(0, -stride) * .75f, -stride * 1.4f);
                colossusUpper.localPosition = Vector3.up * (5.4f + Mathf.Abs(stride) * .25f);
                if (stepNumber != lastStep)
                {
                    lastStep = stepNumber;
                    Encounter.Game.Sound.PlayAt(DungeonSound.StepHeavy, transform.position, .61f, 72, .68f);
                }
                yield return null;
            }
            transform.position = start + direction * distance;
            colossusLeftLeg.localPosition = ColossusLegRest(-1);
            colossusRightLeg.localPosition = ColossusLegRest(1);
            colossusUpper.localPosition = Vector3.up * 5.4f;
        }

        IEnumerator FoundrySlam(ColossusArm arm)
        {
            CurrentPattern = BossPattern.FoundrySlam;
            Warn("내려찍기 준비 · 바닥 표시 확인");
            yield return TurnColossus();
            int side = arm == leftArm ? -1 : 1;
            Vector3 target = transform.TransformPoint(new Vector3(side * 5, 0, 9.5f));
            Warn("내려찍기 · 원 밖으로 회피");
            Pool.Danger(target, 9.1f, 1.33f, PhaseTwo ? 25 : 21, Pool.NextAttack());
            yield return PoseColossus(arm, Quaternion.Euler(-145, 0, 0), 5.4f, 1.02f);
            yield return PoseColossus(arm, Quaternion.Euler(-42, 0, 0), 4.18f, .31f);
            yield return ExposeColossus(arm.weakPoint, side < 0 ? "왼팔 약점 노출" : "오른팔 약점 노출", 3.0f);
            yield return PoseColossus(arm, Quaternion.identity, 5.4f, .42f);
        }

        IEnumerator FoundrySweep()
        {
            CurrentPattern = BossPattern.FoundrySweep;
            Warn("휩쓸기 준비 · 옆 통로 확보");
            yield return TurnColossus();
            Warn("부채꼴 휩쓸기 · 옆으로 이탈하거나 엄폐");
            Pool.Sector(Ground(transform.position), transform.forward, 7.5f, 34, 48, 1.72f,
                PhaseTwo ? 25 : 20, Pool.NextAttack());
            yield return PoseColossus(rightArm, Quaternion.Euler(-84, 66, -20), 5.4f, 1.33f);
            yield return PoseColossus(rightArm, Quaternion.Euler(-86, -64, 11), 5.12f, .39f);
            yield return ExposeColossus(colossusChest, "가슴 약점 노출", PhaseTwo ? 3.35f : 2.75f);
            yield return PoseColossus(rightArm, Quaternion.identity, 5.4f, .44f);
        }

        IEnumerator FoundryWave()
        {
            CurrentPattern = BossPattern.FoundryWave;
            Warn("충격파 준비 · 바닥의 고리를 점프로 넘기");
            Vector3 center = Ground(transform.position);
            // 외곽에 머물러도 충격파가 제련소 모서리까지 닿는다.
            Vector3 offset = Quaternion.Inverse(Encounter.facing) * (center - Encounter.transform.position);
            float waveRadius = (Encounter.room.roomSize * .5f + new Vector2(Mathf.Abs(offset.x), Mathf.Abs(offset.z))).magnitude + 1;
            float waveDuration = waveRadius / 24;
            Pool.Danger(center, 36, .98f, 0, Pool.NextAttack());
            Encounter.Game.Sound.PlayAt(DungeonSound.BossCharge, center, .75f, 78, .57f, 70);
            yield return PoseColossus(null, Quaternion.Euler(-126, 0, 0), 5.4f, .73f);
            yield return PoseColossus(null, Quaternion.Euler(-19, 0, 0), 4.52f, .25f);
            ActionName = "충격파 · 점프";
            Pool.Danger(center, waveRadius, waveDuration, 19, Pool.NextAttack(), true);
            if (PhaseTwo)
            {
                yield return new WaitForSeconds(.66f);
                Warn("두 번째 충격파 · 다시 점프");
                Pool.Danger(center, waveRadius, waveDuration, 19, Pool.NextAttack(), true);
            }
            yield return new WaitForSeconds(waveDuration + .06f);
            yield return ExposeColossus(colossusChest, "충격파 종료 · 가슴 약점 노출", PhaseTwo ? 3.0f : 2.45f);
            yield return PoseColossus(null, Quaternion.identity, 5.4f, .44f);
        }

        IEnumerator FoundryFlares()
        {
            CurrentPattern = BossPattern.FoundryFlares;
            Warn("거신 용광로 분출");
            yield return TurnColossus();
            Vector3 target = ArenaClamp(Player.transform.position, 44);
            Vector3 flank = transform.right;
            int attack = Pool.NextAttack();
            for (int i = -1; i <= 1; i++)
            {
                Vector3 vent = ArenaClamp(target + flank * (i * 9.3f), 46);
                Pool.Danger(vent, 4.2f, 1.06f + Mathf.Abs(i) * .42f, PhaseTwo ? 24 : 20, attack);
            }
            yield return PoseColossus(null, Quaternion.Euler(-94, 0, 0), 5.2f, .87f);
            yield return PoseColossus(null, Quaternion.Euler(-38, 0, 0), 4.7f, .62f);
            yield return ExposeColossus(colossusChest, "분출 종료 · 가슴 약점 노출", 2.5f);
            yield return PoseColossus(null, Quaternion.identity, 5.4f, .42f);
        }

        IEnumerator FoundryPincer()
        {
            CurrentPattern = BossPattern.FoundryPincer;
            Warn("거신 양팔 협공");
            yield return TurnColossus();
            Vector3 center = Ground(transform.position);
            int attack = Pool.NextAttack();
            Pool.Sector(center, Quaternion.AngleAxis(36, Vector3.up) * transform.forward, 5, 29, 32, 1.19f, 24, attack);
            yield return PoseColossus(rightArm, Quaternion.Euler(-101, 40, 0), 5.4f, .57f);
            Pool.Sector(center, Quaternion.AngleAxis(-36, Vector3.up) * transform.forward, 5, 29, 32, .96f, 24, attack);
            yield return PoseColossus(rightArm, Quaternion.Euler(-68, -38, 0), 5.15f, .62f);
            yield return PoseColossus(leftArm, Quaternion.Euler(-74, 36, 0), 4.93f, .39f);
            yield return ExposeColossus(colossusChest, "협공 종료 · 가슴 약점 노출", 2.35f);
            yield return PoseColossus(null, Quaternion.identity, 5.4f, .42f);
        }

        IEnumerator FoundryFissures()
        {
            CurrentPattern = BossPattern.FoundryFissures;
            Warn("거신 지면 균열");
            yield return TurnColossus();
            Vector3 center = Ground(transform.position);
            Vector3 axis = transform.forward;
            Vector3 side = transform.right;
            int attack = Pool.NextAttack();
            float length = PhaseTwo ? 24 : 20;
            Pool.Strip(center + axis * length + side * 4.1f, axis, length, 2.15f, 1.13f, 24, attack);
            yield return PoseColossus(rightArm, Quaternion.Euler(-115, 0, 8), 5.32f, .73f);
            Pool.Strip(center + axis * length - side * 4.1f, axis, length, 2.15f, 1.00f, 24, attack);
            yield return PoseColossus(rightArm, Quaternion.Euler(-37, 0, 4), 4.58f, .40f);
            yield return PoseColossus(leftArm, Quaternion.Euler(-116, 0, -8), 5.15f, .30f);
            if (PhaseTwo)
                Pool.Strip(center + axis * (length + 2), axis, length, 1.65f, .87f, 24, attack);
            yield return PoseColossus(leftArm, Quaternion.Euler(-38, 0, -4), 4.60f, .34f);
            if (PhaseTwo) yield return new WaitForSeconds(.55f);
            yield return ExposeColossus(colossusChest, "균열 종료 · 가슴 약점 노출", 2.2f);
            yield return PoseColossus(null, Quaternion.identity, 5.4f, .44f);
        }

        IEnumerator PoseColossus(ColossusArm arm, Quaternion rotation, float height, float duration)
        {
            Quaternion fromLeft = leftArm.shoulder.localRotation, fromRight = rightArm.shoulder.localRotation;
            float fromHeight = colossusUpper.localPosition.y;
            for (float elapsed = 0; elapsed < duration; elapsed += Time.deltaTime)
            {
                float progress = Mathf.SmoothStep(0, 1, elapsed / duration);
                if (arm == null || arm == leftArm) leftArm.shoulder.localRotation = Quaternion.Slerp(fromLeft, rotation, progress);
                if (arm == null || arm == rightArm) rightArm.shoulder.localRotation = Quaternion.Slerp(fromRight, rotation, progress);
                colossusUpper.localPosition = Vector3.up * Mathf.Lerp(fromHeight, height, progress);
                yield return null;
            }
            SetColossusArm(arm, rotation);
            colossusUpper.localPosition = Vector3.up * height;
        }

        void SetColossusArm(ColossusArm arm, Quaternion rotation)
        {
            if (arm == null || arm == leftArm) leftArm.shoulder.localRotation = rotation;
            if (arm == null || arm == rightArm) rightArm.shoulder.localRotation = rotation;
        }

        IEnumerator ExposeColossus(ColossusHitZone weakPoint, string label, float duration)
        {
            weakPoint.SetExposed(true);
            CounterOpen = true;
            ActionName = label + " · 약점 피해 +80%";
            rimLight.color = new Color(1, .68f, .23f);
            rimLight.intensity = 7;
            yield return new WaitForSeconds(Mathf.Max(1.55f, duration * recoveryScale));
            CloseColossusWeakPoints();
            rimLight.color = Encounter.AccentColor;
            rimLight.intensity = PhaseTwo ? 5 : 4;
        }

        void CloseColossusWeakPoints()
        {
            CounterOpen = false;
            colossusChest.SetExposed(false);
            leftArm.weakPoint.SetExposed(false);
            rightArm.weakPoint.SetExposed(false);
        }
    }

    public class ColossusHitZone : MonoBehaviour, IDamageable
    {
        public DamageTeam Team => DamageTeam.Enemy;
        public bool IsExposed { get; private set; }
        internal bool IsProtected => !health.CanReceiveDamage;
        BossHealth health;
        GameObject lit;

        internal void Configure(BossHealth owner, GameObject glow = null) { health = owner; lit = glow; }

        internal void SetExposed(bool exposed)
        {
            IsExposed = exposed && lit != null;
            if (lit != null) lit.SetActive(IsExposed);
        }

        public void TakeDamage(float amount) => health.TakeDamage(amount * (IsExposed ? 1.8f : .40f));
    }
}
