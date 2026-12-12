using System.Collections;
using UnityEngine;

namespace FPSGame
{
    public partial class BossBrain
    {
        static readonly Vector3 AnglerMouth = new Vector3(0, 2.12f, 2.12f);
        LineRenderer[] anglerWake;
        float AnglerWaterHeight => PhaseTwo ? .26f : .055f;

        void PresentAnglerEntrance(Vector3 start, Vector3 end, float travel)
        {
            transform.position = Vector3.Lerp(start, end, travel) + Vector3.up * (.38f * Mathf.Sin(travel * Mathf.PI));
            SetExpansionClip(travel < .82f ? "Swimming_Fast" : FishIdle, true, travel < .82f ? .84f : 1);
            lure.intensity = Mathf.Lerp(.8f, 3.6f, Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.09f, .75f, travel)));
            if (travel >= 1)
            {
                if (anglerWake != null)
                    foreach (var line in anglerWake) line.enabled = false;
                return;
            }
            if (anglerWake == null)
            {
                sightMaterial.color = Color.white;
                anglerWake = new LineRenderer[2];
                for (int i = 0; i < anglerWake.Length; i++)
                {
                    var line = new GameObject("Angler Wake " + i).AddComponent<LineRenderer>();
                    line.transform.SetParent(transform, false);
                    line.useWorldSpace = true;
                    line.sharedMaterial = sightMaterial;
                    line.positionCount = 9;
                    line.startWidth = .12f;
                    line.endWidth = .045f;
                    anglerWake[i] = line;
                }
            }
            Vector3 surface = Ground(transform.position) + Vector3.up * .077f;
            float opacity = .78f * Mathf.Sin(travel * Mathf.PI);
            for (int i = 0; i < anglerWake.Length; i++)
            {
                var line = anglerWake[i];
                line.startColor = new Color(.45f, .87f, .91f, opacity);
                line.endColor = new Color(.34f, .68f, .78f, 0);
                float side = i == 0 ? -1 : 1;
                for (int p = 0; p < line.positionCount; p++)
                {
                    float along = p / (line.positionCount - 1f);
                    line.SetPosition(p, surface - transform.forward * (along * 9)
                        + transform.right * (side * (1.1f + along * 4.7f)));
                }
            }
        }

        IEnumerator RaiseFlood()
        {
            var water = Encounter.floodSurface;
            Warn("아귀 범람");
            lure.intensity = 9;
            Vector3 start = water.localPosition;
            Vector3 end = start + Vector3.up * .22f;
            for (float t = 0; t < 1.45f; t += Time.deltaTime)
            {
                water.localPosition = Vector3.Lerp(start, end, Mathf.SmoothStep(0, 1, t / 1.45f));
                yield return null;
            }
            water.localPosition = end;
        }

        IEnumerator AnglerAttack()
        {
            bool flooded = PhaseTwo;
            int attack = Pool.NextAttack();
            lure.intensity = flooded ? 9.5f : 7.5f;
            CurrentPattern = BossPattern.None;
            switch (RegularAttackIndex % (flooded ? 6 : 5))
            {
                case 0: yield return AnglerJet(attack, flooded); break;
                case 1: yield return AnglerRush(attack, flooded); break;
                case 2: yield return AnglerWaterBursts(attack, flooded); break;
                case 3: yield return AnglerFan(attack, flooded); break;
                case 4 when flooded: yield return AnglerWave(attack); break;
                default: yield return AnglerBackwash(attack, flooded); break;
            }
            lure.intensity = 3.6f;
            SetExpansionClip(FishIdle, true);
            yield return new WaitForSeconds((flooded ? .40f : .58f) * recoveryScale);
        }

        IEnumerator AnglerBackwash(int attack, bool flooded)
        {
            CurrentPattern = BossPattern.AnglerBackwash;
            Vector3 target = ArenaClamp(Player.transform.position, 33);
            Vector3 here = Ground(transform.position);
            Vector3 forward = AttackAxis(here, target);
            Vector3 flank = Vector3.Cross(Vector3.up, forward) * ((AttacksCompleted & 1) == 0 ? -1 : 1);
            Vector3 desired = ArenaClamp(here + flank * 9, 34) - here;
            Vector3 destination = AnglerTravel(here, desired.normalized, desired.magnitude);
            Warn("아귀 측면 물결");
            SetExpansionClip("Swimming_Fast", true, 1.18f);
            yield return MoveExpansion(destination + Vector3.up * AnglerWaterHeight, .55f, .48f);
            Vector3 start = Ground(transform.position);
            Face(target);
            Vector3 spray = AttackAxis(start, target);
            Pool.Sector(start + Vector3.up * AnglerWaterHeight, spray, .25f, 22, 32, .87f, 20, attack);
            yield return new WaitForSeconds(.55f);
            SetExpansionClip("Attack", false, .90f);
            Vector3 undertow = ArenaClamp(target - forward * 6, 36);
            Pool.Strip(undertow + Vector3.up * AnglerWaterHeight, flank, 13, flooded ? 2.7f : 2.1f, .94f, 22, attack);
            yield return new WaitForSeconds(1.01f);
        }

        IEnumerator AnglerJet(int attack, bool flooded)
        {
            Warn("유인등 물줄기");
            yield return TrackExpansionAim(.44f, AnglerMouth, Encounter.AccentColor);
            Vector3 start = Ground(transform.position);
            Vector3 target = Ground(lockedAim);
            Vector3 direction = AttackAxis(start, target);
            float length = Mathf.Max(8, Vector3.Distance(start, target) + 3.2f);
            Face(start + direction);
            Pool.Strip(start + direction * (length * .5f) + Vector3.up * AnglerWaterHeight,
                direction, length * .5f, flooded ? 2.55f : 2.2f, .72f, flooded ? 21 : 19, attack);
            yield return new WaitForSeconds(.59f);
            SetExpansionClip("Attack", false);
            yield return new WaitForSeconds(.27f);
        }

        IEnumerator AnglerRush(int attack, bool flooded)
        {
            if (DistanceToPlayer > 28)
            {
                Vector3 here = Ground(transform.position);
                Vector3 approach = AttackAxis(here);
                Vector3 flank = Vector3.Cross(Vector3.up, approach);
                Vector3 lead = AnglerTravel(here, approach, Mathf.Min(DistanceToPlayer - 18, 22));
                if (Vector3.Distance(lead, here) < 3)
                {
                    Vector3 right = AnglerTravel(here, (approach + flank).normalized, 14);
                    Vector3 left = AnglerTravel(here, (approach - flank).normalized, 14);
                    lead = Vector3.Distance(here, right) >= Vector3.Distance(here, left) ? right : left;
                }
                Face(lead);
                SetExpansionClip("Swimming_Fast", true, .88f);
                yield return MoveExpansion(lead + Vector3.up * .05f, .82f, .16f);
            }

            Warn("아귀 급류 돌진");
            yield return TrackExpansionAim(.28f, AnglerMouth, Encounter.AccentColor);
            Vector3 start = Ground(transform.position);
            Vector3 target = Ground(lockedAim);
            Vector3 direction = AttackAxis(start, target);
            Vector3 end = AnglerTravel(start, direction, Mathf.Clamp(Vector3.Distance(start, target) + 3, 4, 35));
            float reach = Vector3.Distance(start, end);
            Face(start + direction);
            const float warning = .68f;
            const float burst = .54f;
            // 몸은 엄폐물에서 멈추고, 물살 판정도 진행한 통로를 따라간다.
            Pool.Strip(start + direction * (reach * .5f) + Vector3.up * AnglerWaterHeight,
                direction, reach * .5f + 2.55f, flooded ? 3.35f : 2.9f, warning + burst, flooded ? 25 : 23, attack);
            yield return new WaitForSeconds(warning);
            SetExpansionClip("Swimming_Fast", true, 1.33f);
            yield return MoveExpansion(end + Vector3.up * .05f, burst, .22f);
            yield return new WaitForSeconds(.14f);
        }

        IEnumerator AnglerWaterBursts(int attack, bool flooded)
        {
            Warn("아귀 수압탄");
            const float flight = .98f;
            yield return new WaitForSeconds(.47f);
            int count = flooded ? 3 : 2;
            for (int i = 0; i < count; i++)
            {
                Vector3 target = ArenaClamp(Player.transform.position, 37.7f);
                Face(target);
                SetExpansionClip("Attack", false, 1.16f);
                Pool.Lob(transform.TransformPoint(AnglerMouth), target + Vector3.up * AnglerWaterHeight,
                    flight, flooded ? 4.6f : 4, flooded ? 20 : 18, attack);
                yield return new WaitForSeconds(i == count - 1 ? flight + .10f : .44f);
            }
        }

        IEnumerator AnglerFan(int attack, bool flooded)
        {
            Warn("유인등 산개탄");
            yield return TrackExpansionAim(.58f, AnglerMouth, Encounter.AccentColor);
            // 조준을 끊은 뒤 잠깐 피할 시간을 준다.
            yield return new WaitForSeconds(.30f);
            SetExpansionClip("Attack", false);
            Vector3 origin = transform.TransformPoint(AnglerMouth);
            Vector3 direction = (lockedAim - origin).normalized;
            int arms = flooded ? 3 : 2;
            for (int i = -arms; i <= arms; i++)
            {
                Pool.Shoot(origin, Quaternion.AngleAxis(i * 8, Vector3.up) * direction, flooded ? 32 : 28, flooded ? 19 : 16, attack);
                ShotsFired++;
            }
            Encounter.Game.Sound.PlayAt(DungeonSound.BossAim, origin, .73f, 69, .88f);
            yield return new WaitForSeconds(.52f);
        }

        IEnumerator AnglerWave(int attack)
        {
            Warn("아귀 범람 파동");
            Vector3 center = Ground(transform.position) + Vector3.up * AnglerWaterHeight;
            Face(Player.transform.position);
            Pool.Danger(center, 4.5f, .70f, 0, attack);
            Encounter.Game.Sound.PlayAt(DungeonSound.BossCharge, center, .68f, 76, .72f);
            yield return new WaitForSeconds(.70f);
            SetExpansionClip("Attack", false);
            Pool.Danger(center, Mathf.Clamp(DistanceToPlayer + 15, 30, 74), 1.7f, 22, attack, true);
            yield return new WaitForSeconds(1.77f);
        }

        Vector3 AnglerTravel(Vector3 start, Vector3 direction, float distance)
        {
            const float edge = 36;
            var inverse = Quaternion.Inverse(Encounter.facing);
            Vector3 local = inverse * (start - Encounter.transform.position);
            Vector3 heading = inverse * direction;
            if (Mathf.Abs(heading.x) > .001f)
                distance = Mathf.Min(distance, (Mathf.Sign(heading.x) * edge - local.x) / heading.x);
            if (Mathf.Abs(heading.z) > .001f)
                distance = Mathf.Min(distance, (Mathf.Sign(heading.z) * edge - local.z) / heading.z);
            return start + direction * FreeTravel(start, direction, Mathf.Max(0, distance), 1.55f, 2.65f);
        }
    }
}
