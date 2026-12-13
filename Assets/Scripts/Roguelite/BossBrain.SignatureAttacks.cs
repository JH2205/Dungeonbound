using System.Collections;
using UnityEngine;
using UnityEngine.AI;

namespace FPSGame
{
    public partial class BossBrain
    {
        GameObject shieldPlate;
        Mesh shieldMesh;
        bool twinRelayReady;
        static readonly WaitForFixedUpdate PhysicsTick = new WaitForFixedUpdate();

        internal float FrontalGuard => shieldPlate != null && shieldPlate.activeSelf
            && Vector3.Dot(transform.forward, AttackAxis(Ground(transform.position))) > .55f ? .22f : 1;

        IEnumerator FightSignature()
        {
            specialAttacks++;
            yield return Encounter.kind switch
            {
                BossKind.Mimic => MimicCoinTraps(),
                BossKind.Enforcer => ShieldPress(),
                BossKind.Marksman => RicochetShot(),
                BossKind.Bombardier => AlternatingBarrage(),
                BossKind.Anglerfish => AnglerSuction(),
                BossKind.Twins => TwinRelay(),
                BossKind.Ghost => GhostSoulBind(),
                BossKind.Wyvern => WyvernWingGust(),
                BossKind.Colossus => FoundryOverload(),
                _ => RexFireHunt()
            };
        }

        Vector3 RaidFloor(Vector3 point, float edge)
        {
            point = ArenaClamp(point, edge);
            var filter = new NavMeshQueryFilter { agentTypeID = Encounter.generator.BossSurface.agentTypeID, areaMask = NavMesh.AllAreas };
            return NavMesh.SamplePosition(point, out var hit, 3, filter) ? Ground(hit.position) : point;
        }

        IEnumerator MimicCoinTraps()
        {
            CurrentPattern = BossPattern.MimicCoinTraps;
            Warn("금화 덫 · 반짝이는 바닥을 피하기");
            SetChestOpening(1);
            Vector3 target = Ground(Player.transform.position);
            Vector3 axis = AttackAxis(Ground(transform.position), target);
            Vector3 side = Vector3.Cross(Vector3.up, axis);
            Face(target);
            int attack = Pool.NextAttack();
            for (int i = -1; i <= 1; i++)
            {
                Vector3 coin = RaidFloor(target + side * (i * 5.2f) + axis * (i == 0 ? 5.4f : -3.6f), 30);
                Pool.CoinTrap(coin, 3.1f, 1.65f, PhaseTwo ? 5.8f : 4.5f, 19, attack);
                Pool.Flash(coin + Vector3.up * .35f, .9f);
            }
            if (PhaseTwo)
                Pool.CoinTrap(RaidFloor(target - axis * 8.5f, 30), 3.3f, 1.65f, 5.8f, 20, attack);
            Encounter.Game.Sound.PlayAt(DungeonSound.BossLob, transform.position, .68f, 66, 1.15f);
            yield return new WaitForSeconds(.52f);
            yield return MimicRecovery(PhaseTwo);
        }

        void ShowGatekeeperShield()
        {
            if (shieldPlate == null)
            {
                shieldPlate = new GameObject("Gatekeeper Shield");
                shieldPlate.transform.SetParent(transform, false);
                shieldPlate.transform.localPosition = new Vector3(0, 1.48f, 1.18f);
                shieldMesh = BuildKiteShieldMesh();
                var palette = Encounter.generator.palette;
                AddShieldPlate("Forged Shield Rim", Vector3.zero, new Vector3(1.09f, 1.11f, .23f), palette.portalTrim);
                AddShieldPlate("Forged Shield Face", new Vector3(0, .01f, .115f), new Vector3(.95f, .96f, .10f), palette.iron);
                AddShieldPlate("Shield Crest", new Vector3(0, .06f, .19f), new Vector3(.31f, .48f, .13f), palette.portalTrim);
                foreach (float side in new[] { -1f, 1f })
                    foreach (float height in new[] { -.33f, .49f })
                        ExpansionDetail(shieldPlate.transform, "Shield Rivet", PrimitiveType.Sphere,
                            new Vector3(side * .68f, height, .18f), new Vector3(.14f, .14f, .075f), Color.white, palette.portalTrim);
            }
            shieldPlate.SetActive(true);
            if (weapon != null) weapon.gameObject.SetActive(false);
        }

        void HideGatekeeperShield()
        {
            if (shieldPlate == null || !shieldPlate.activeSelf) return;
            shieldPlate.SetActive(false);
            if (weapon != null) weapon.gameObject.SetActive(true);
        }

        void AddShieldPlate(string label, Vector3 position, Vector3 size, Material material)
        {
            var plate = Pivot(shieldPlate.transform, label, position);
            plate.localScale = size;
            plate.gameObject.AddComponent<MeshFilter>().sharedMesh = shieldMesh;
            plate.gameObject.AddComponent<MeshRenderer>().sharedMaterial = material;
        }

        static Mesh BuildKiteShieldMesh()
        {
            Vector2[] points = { new Vector2(-.77f, .91f), new Vector2(.77f, .91f), new Vector2(1, .65f),
                new Vector2(.80f, -.38f), new Vector2(0, -1.14f), new Vector2(-.80f, -.38f), new Vector2(-1, .65f) };
            int count = points.Length;
            var vertices = new Vector3[count * 2 + 2];
            var triangles = new int[count * 12];
            vertices[count * 2] = new Vector3(0, 0, .70f);
            vertices[count * 2 + 1] = new Vector3(0, 0, -.5f);
            for (int i = 0; i < count; i++)
            {
                int next = (i + 1) % count;
                vertices[i] = new Vector3(points[i].x, points[i].y, .37f);
                vertices[i + count] = new Vector3(points[i].x, points[i].y, -.5f);
                int t = i * 12;
                triangles[t] = count * 2; triangles[t + 1] = next; triangles[t + 2] = i;
                triangles[t + 3] = count * 2 + 1; triangles[t + 4] = i + count; triangles[t + 5] = next + count;
                triangles[t + 6] = i; triangles[t + 7] = next; triangles[t + 8] = i + count;
                triangles[t + 9] = next; triangles[t + 10] = next + count; triangles[t + 11] = i + count;
            }
            var mesh = new Mesh { name = "Forged Kite Shield", vertices = vertices, triangles = triangles };
            mesh.RecalculateNormals();
            return mesh;
        }

        IEnumerator ShieldPress()
        {
            CurrentPattern = BossPattern.ShieldPress;
            Warn("방패 전진 · 측면이나 뒤를 노리기");
            ShowGatekeeperShield();
            Face(Player.transform.position);
            Encounter.Game.Sound.PlayAt(DungeonSound.Armor, transform.position, .82f, 72, .86f);
            MoveAroundPlayer(5.6f, 0, PhaseTwo ? 12 : 10, false);
            for (float time = 0; time < .76f; time += Time.deltaTime)
            {
                Face(Player.transform.position);
                yield return null;
            }
            StopMoving();
            Vector3 start = Ground(transform.position);
            Vector3 axis = transform.forward;
            int attack = Pool.NextAttack();
            Pool.Sector(start, axis, 0, 9.4f, 50, .68f, 25, attack);
            if (PhaseTwo)
            {
                yield return new WaitForSeconds(.49f);
                Vector3 flank = Quaternion.AngleAxis(56 * (specialAttacks % 2 == 0 ? -1 : 1), Vector3.up) * axis;
                Pool.Sector(start, flank, 0, 9.4f, 35, .64f, 24, attack);
                yield return new WaitForSeconds(.69f);
            }
            else yield return new WaitForSeconds(.72f);
            HideGatekeeperShield();
            counterReason = "방패 내림";
        }

        IEnumerator RicochetShot()
        {
            CurrentPattern = BossPattern.RicochetShot;
            Warn("도탄 저격 · 꺾이는 조준선에서 벗어나기");
            Vector3 aim = Player.AimPoint;
            Vector3 origin = Muzzle;
            if (!TryRicochetPoint(origin, aim, out var bounce))
            {
                MoveAroundPlayer(21, specialAttacks % 2 == 0 ? 34 : -34, 10);
                yield return new WaitForSeconds(.52f);
                StopMoving();
                aim = Player.AimPoint;
                origin = Muzzle;
                if (!TryRicochetPoint(origin, aim, out bounce))
                {
                    yield return Snipe(false);
                    aimingWeapon = false;
                    yield break;
                }
            }

            Face(bounce);
            origin = Muzzle;
            sightMaterial.color = Color.white;
            sight.widthMultiplier = .12f;
            sight.startColor = sight.endColor = new Color(.47f, .86f, 1);
            sight.positionCount = 3;
            sight.SetPosition(0, origin);
            sight.SetPosition(1, bounce);
            sight.SetPosition(2, aim + (aim - bounce).normalized * (PhaseTwo ? 4.3f : 2.3f));
            sight.enabled = true;
            Encounter.Game.Sound.PlayAt(DungeonSound.SnipeWarning, origin, .78f, 90, 1.13f, 68);
            yield return new WaitForSeconds(1.04f);
            Vector3 end = sight.GetPosition(2);
            sight.enabled = false;
            sight.positionCount = 2;
            sight.startColor = sight.endColor = Color.white;
            sightMaterial.color = new Color(1, .16f, .07f);
            ShotEffects(false);
            ShotsFired++;
            Pool.Flash(bounce, .85f);
            int attack = Pool.NextAttack();
            if (OnRicochetLine(origin, bounce) || (Pool.HasClearLine(origin, bounce) && OnRicochetLine(bounce, end)))
                Pool.Hurt(PhaseTwo ? 28 : 25, attack);
            else counterReason = "도탄 회피";
        }

        bool TryRicochetPoint(Vector3 origin, Vector3 aim, out Vector3 bounce)
        {
            const float wall = 38.7f;
            var inverse = Quaternion.Inverse(Encounter.facing);
            Vector3 start = inverse * (origin - Encounter.transform.position);
            Vector3 target = inverse * (aim - Encounter.transform.position);
            bool canReachWall = false;
            bounce = Vector3.zero;
            float firstSide = specialAttacks % 2 == 0 ? -1 : 1;
            for (int i = 0; i < 4; i++)
            {
                float edge = (i % 2 == 0 ? firstSide : -firstSide) * wall;
                Vector3 plane = i < 2 ? Vector3.right : Vector3.forward;
                float fromPlane = Vector3.Dot(start, plane);
                float targetPlane = Vector3.Dot(target, plane);
                Vector3 mirror = target + plane * (2 * (edge - targetPlane));
                Vector3 local = Vector3.Lerp(start, mirror, Mathf.InverseLerp(fromPlane, 2 * edge - targetPlane, edge));
                if (i >= 2 && Mathf.Abs(local.x) < 5.6f) continue;
                Vector3 point = Encounter.Local(local);
                if (!Pool.HasClearLine(origin, point)) continue;
                if (Pool.HasClearLine(point, aim)) { bounce = point; return true; }
                if (canReachWall) continue;
                bounce = point;
                canReachWall = true;
            }
            return canReachWall;
        }

        bool OnRicochetLine(Vector3 from, Vector3 to)
        {
            Vector3 axis = to - from;
            Vector3 aim = Player.AimPoint;
            float t = Mathf.Clamp01(Vector3.Dot(aim - from, axis) / Mathf.Max(.01f, axis.sqrMagnitude));
            return (aim - (from + axis * t)).sqrMagnitude < .75f * .75f && Pool.HasClearLine(from, aim);
        }

        IEnumerator AlternatingBarrage()
        {
            CurrentPattern = BossPattern.AlternatingBarrage;
            Warn("교대 포격 · 표시가 없는 통로로 이동");
            Vector3 target = ArenaClamp(Player.transform.position, 23);
            Vector3 axis = AttackAxis(Ground(transform.position), target);
            Vector3 side = Vector3.Cross(Vector3.up, axis);
            int attack = Pool.NextAttack();
            int safeLane = specialAttacks % 2 == 0 ? -1 : 1;
            float width = PhaseTwo ? 3.05f : 2.65f;
            for (int salvo = 0; salvo < 2; salvo++)
            {
                for (int lane = -1; lane <= 1; lane++)
                {
                    if (lane == safeLane) continue;
                    Vector3 center = target + side * (lane * 6.55f);
                    Pool.Strip(center, axis, PhaseTwo ? 22 : 18, width, 1.05f, 24, attack);
                }
                Face(target);
                ShotEffects(true);
                safeLane = -safeLane;
                yield return new WaitForSeconds(1.11f);
            }
            if (!Pool.DamagedPlayer(attack)) counterReason = "포격 회피 · 재장전";
        }

        IEnumerator AnglerSuction()
        {
            CurrentPattern = BossPattern.AnglerSuction;
            Warn("아귀 흡류 · 물길의 옆으로 빠지기");
            Vector3 start = Ground(transform.position);
            Vector3 axis = AttackAxis(start);
            Face(start + axis);
            SetExpansionClip("Attack", false, .82f);
            lure.intensity = 12;
            int attack = Pool.NextAttack();
            const float range = 35;
            const float halfAngle = 32;
            float drawTime = PhaseTwo ? 1.27f : 1.02f;
            Pool.Sector(start, axis, .5f, range, halfAngle, .71f + drawTime, 0, attack);
            Encounter.Game.Sound.PlayAt(DungeonSound.BossWave, start, .81f, 91, .72f, 67);
            yield return new WaitForSeconds(.71f);

            Pool.Sector(start, axis, 0, 10.5f, 54, drawTime, 25, attack);
            for (float time = 0; time < drawTime; time += Time.fixedDeltaTime)
            {
                Vector3 offset = Ground(Player.transform.position) - start;
                if (Player.IsGrounded && !Player.IsDodging && offset.sqrMagnitude > 2.5f && offset.sqrMagnitude < range * range
                    && Vector3.Angle(axis, offset) < halfAngle && Pool.HasClearLine(start + Vector3.up * 1.2f, Player.AimPoint))
                {
                    Vector3 towardMouth = -offset.normalized;
                    float speed = Vector3.Dot(playerBody.linearVelocity, towardMouth);
                    float acceleration = ((PhaseTwo ? 5.6f : 4.6f) - speed) / Time.fixedDeltaTime;
                    playerBody.AddForce(towardMouth * Mathf.Clamp(acceleration, 0, PhaseTwo ? 155 : 128), ForceMode.Acceleration);
                }
                yield return PhysicsTick;
            }
            lure.intensity = 3.6f;
            SetExpansionClip(FishIdle, true);
        }

        void ReleaseTwinRelay()
        {
            if (!whiteTwin || Encounter.kind != BossKind.Twins || Encounter.Actor == null) return;
            var partner = Encounter.Actor;
            if (partner.twinRelayReady) partner.StopMoving();
            partner.twinRelayReady = false;
        }

        IEnumerator TwinRelay()
        {
            CurrentPattern = BossPattern.TwinRelay;
            Warn("쌍둥이 협공 · 칼날과 석궁 경로에서 벗어나기");
            var blade = Encounter.Actor;
            blade.twinRelayReady = true;
            blade.StopMoving();
            yield return null;
            Vector3 target = Ground(Player.transform.position);
            Vector3 aim = Player.AimPoint;
            Vector3 start = Ground(blade.transform.position);
            Vector3 axis = blade.AttackAxis(start, target);
            float distance = blade.TwinDashClearance(start, axis, Mathf.Clamp(Vector3.Distance(start, target) - 1, 0, 15));
            blade.Face(start + axis);
            blade.SetExpansionClip("2H_Melee_Idle", true);
            Face(aim);
            SetExpansionClip("1H_Ranged_Aiming", true);
            int attack = Pool.NextAttack();
            Pool.SetDamageBudget(attack, PhaseTwo ? 29 : 25);
            Pool.Strip(start + axis * (distance * .5f), axis, distance * .5f + 1.55f, 1.35f, 1.12f, 22, attack);
            sight.startColor = sight.endColor = Ivory;
            sight.widthMultiplier = .11f;
            sight.SetPosition(0, TwinBoltOrigin);
            sight.SetPosition(1, aim);
            sight.enabled = true;
            yield return new WaitForSeconds(.78f);
            sight.enabled = false;
            SetExpansionClip("1H_Ranged_Shoot", false, 1.2f);
            Vector3 origin = TwinBoltOrigin;
            Vector3 bolt = (aim - origin).normalized;
            for (int i = -1; i <= 1; i++)
            {
                Pool.Shoot(origin, Quaternion.AngleAxis(i * 6, Vector3.up) * bolt, 34, 13, attack);
                ShotsFired++;
            }
            Encounter.Game.Sound.PlayAt(DungeonSound.BossAim, origin, .68f, 70, 1.14f);
            if (Encounter.BothTwinsAlive)
            {
                blade.SetExpansionClip("1H_Melee_Attack_Slice_Horizontal", false, 1.26f);
                yield return blade.TwinDash(axis, distance, .29f);
                if (!blade.health.Dead) blade.SetExpansionClip(RogueIdle, true);
            }
            else Pool.CancelZones(attack);
            ReleaseTwinRelay();
            SetExpansionClip(RogueIdle, true);
            yield return new WaitForSeconds(.20f);
        }

        IEnumerator GhostSoulBind()
        {
            CurrentPattern = BossPattern.GhostSoulBind;
            Warn("영혼 속박 · 빛나는 본체를 쏴서 끊기");
            Vector3 target = ArenaClamp(Player.transform.position, 25);
            Vector3 direction = AttackAxis(target, Ground(transform.position));
            transform.position = RaidFloor(target + direction * 13, 33);
            Face(target);
            customArmor = 1;
            rimLight.intensity = 9;
            SetExpansionClip("Headbutt", false, .63f);
            int attack = Pool.NextAttack();
            float startHealth = health.Current;
            float interruptDamage = Mathf.Clamp(health.Maximum * .023f, 55, 105);
            float channel = PhaseTwo ? 1.23f : 1.47f;
            for (int i = 0; i < ghostDecoys.Length; i++)
            {
                var decoy = ghostDecoys[i].transform;
                Vector3 flank = Quaternion.AngleAxis(i == 0 ? -113 : 109, Vector3.up) * direction;
                decoy.position = RaidFloor(target + flank * 13, 33);
                decoy.rotation = Quaternion.LookRotation(AttackAxis(decoy.position, target));
                GhostBindLane(decoy.position, target, channel + .09f * (i + 1), attack);
            }
            GhostBindLane(Ground(transform.position), target, channel, attack);
            ShowGhostDecoys(true);
            Encounter.Game.Sound.PlayAt(DungeonSound.BossAim, transform.position, .77f, 71, .71f, 70);
            bool interrupted = false;
            for (float time = 0; time < channel - .07f; time += Time.deltaTime)
            {
                interrupted = startHealth - health.Current >= interruptDamage;
                if (interrupted) break;
                yield return null;
            }
            if (interrupted)
            {
                Pool.CancelZones(attack);
                Pool.Flash(transform.position + Vector3.up * 2, 2);
                ActionName = "속박 끊김 · 반격 기회";
            }
            else yield return new WaitForSeconds(.32f);

            ShowGhostDecoys(false);
            rimLight.intensity = PhaseTwo ? 5.4f : 3;
            CounterOpen = true;
            SetExpansionClip(GhostIdle, true);
            yield return GhostRecovery();
        }

        void GhostBindLane(Vector3 origin, Vector3 target, float warning, int attack)
        {
            Vector3 axis = AttackAxis(origin, target);
            float length = Vector3.Distance(origin, target) + 3.6f;
            Pool.Strip(origin + axis * (length * .5f), axis, length * .5f, PhaseTwo ? 1.35f : 1.05f, warning, 24, attack);
        }

        IEnumerator WyvernWingGust()
        {
            CurrentPattern = BossPattern.WyvernWingGust;
            Warn("날갯바람 · 높은 바람은 앉아서 피하기");
            Vector3 center = ArenaClamp(Player.transform.position, 19);
            Vector3 across = Encounter.facing * Vector3.right * flightSide;
            Vector3 from = center + across * 18;
            Vector3 to = center - across * 19;
            int attack = Pool.NextAttack();
            var gust = new Color(.47f, .91f, 1);
            Pool.SweepingWall(from, to, 12, .89f, 1.13f, 24, attack, true, gust);
            yield return FlyTo(from + Vector3.up * FlightHeight, .85f, 21 * flightSide);
            yield return FlyTo(to + Vector3.up * FlightHeight, 1.17f, -23 * flightSide);
            if (PhaseTwo)
            {
                Warn("지면 돌풍 · 바람이 오면 점프");
                Pool.SweepingWall(to, from, 12, .75f, 1.10f, 24, Pool.NextAttack(), false, new Color(.92f, .76f, .34f));
                yield return new WaitForSeconds(.75f);
                yield return FlyTo(from + Vector3.up * FlightHeight, 1.13f, 20 * flightSide);
            }
        }

        IEnumerator FoundryOverload()
        {
            CurrentPattern = BossPattern.FoundryOverload;
            Warn("용광로 과부하 · 가슴 약점을 쏴서 중단시키기");
            Vector3 target = ArenaClamp(Player.transform.position, 27);
            Vector3 axis = AttackAxis(Ground(transform.position), target);
            Face(target);
            Vector3 flank = Vector3.Cross(Vector3.up, axis);
            int attack = Pool.NextAttack();
            float windup = PhaseTwo ? 1.20f : 1.43f;
            var heat = new Color(1, .36f, .11f);
            for (int i = -1; i <= 1; i += 2)
            {
                Vector3 channel = target + flank * (i * 10);
                Pool.SweepingWall(channel - axis * 19, channel + axis * 19, PhaseTwo ? 8.2f : 7,
                    windup, 1.44f, 27, attack, false, heat);
            }
            colossusChest.SetExposed(true);
            CounterOpen = true;
            rimLight.intensity = 9;
            float startHealth = health.Current;
            float interruptDamage = Mathf.Clamp(health.Maximum * .026f, 75, 165);
            yield return PoseColossus(null, Quaternion.Euler(-83, 0, 0), 5.4f, .46f);
            for (float time = .46f; time < windup - .06f && startHealth - health.Current < interruptDamage; time += Time.deltaTime)
                yield return null;
            if (startHealth - health.Current >= interruptDamage)
            {
                Pool.CancelZones(attack);
                Pool.Flash(colossusChest.transform.position, 3.5f);
                yield return ExposeColossus(colossusChest, "과부하 차단 · 가슴 약점 노출", 2.15f);
            }
            else
            {
                CloseColossusWeakPoints();
                yield return PoseColossus(null, Quaternion.Euler(-21, 0, 0), 4.7f, 1.53f);
            }
            rimLight.intensity = PhaseTwo ? 5 : 4;
            yield return PoseColossus(null, Quaternion.identity, 5.4f, .31f);
        }

        IEnumerator RexFireHunt()
        {
            CurrentPattern = BossPattern.RexFireHunt;
            Warn("화염 사냥 · 불길을 피한 뒤 돌진을 따돌리기");
            Vector3 start = Ground(transform.position);
            Vector3 toward = AttackAxis(start);
            Vector3 stream = Quaternion.AngleAxis((specialAttacks % 2 == 0 ? -1 : 1) * 19, Vector3.up) * toward;
            int flame = Pool.NextAttack();
            float sweep = PhaseTwo ? 21 : 11;
            Pool.Sector(start, stream, .15f, 32, 15 + sweep, .92f, 0, flame);
            yield return TurnRex(stream, .35f);
            yield return new WaitForSeconds(.57f);
            SetExpansionClip("TRex_Attack", false, .82f);
            yield return BreatheFire(() => mouth.position + transform.forward * .75f, stream, sweep, 32, PhaseTwo ? 1.18f : .93f, flame);
            Vector3 charge = AttackAxis(start);
            yield return TurnRex(charge, .23f);
            yield return RexCharge(start, charge, Pool.NextAttack());
            SetExpansionClip(RexIdle, true);
        }
    }
}
