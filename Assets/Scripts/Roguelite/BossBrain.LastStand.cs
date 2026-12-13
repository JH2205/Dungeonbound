using System.Collections;
using UnityEngine;

namespace FPSGame
{
    public partial class BossBrain
    {
        const float LastStandThreshold = .20f;
        const float LastStandHealthFloor = .10f;
        static readonly Color RageGlow = new Color(1, .32f, .10f);
        bool finaleSpent, finaleInvulnerable;
        public bool FinalStandActive { get; private set; }
        public bool FinalStandInvulnerable => FinalStandActive && finaleInvulnerable;
        public bool TwinEnraged { get; private set; }
        bool RequiresLastStand => Encounter.kind != BossKind.Twins || TwinEnraged;
        public bool FinalStandDue => RequiresLastStand && !finaleSpent && !health.Dead && health.Current <= health.Maximum * LastStandThreshold;
        internal bool AtLastStandFloor => RequiresLastStand && !finaleSpent && health.Current <= health.Maximum * LastStandHealthFloor;

        internal float KeepLastStandHealth(float remaining)
        {
            // 대미지가 한꺼번에 몰려도 마지막 패턴을 시작할 체력은 남긴다.
            if (!RequiresLastStand || finaleSpent) return remaining;
            return Mathf.Max(remaining, Mathf.Min(health.Current, health.Maximum * LastStandHealthFloor));
        }

        internal void EnrageTwin()
        {
            if (TwinEnraged) return;
            TwinEnraged = true;
            rimLight.color = whiteTwin ? new Color(.83f, .86f, 1) : RageGlow;
            rimLight.intensity = 8;
            rimLight.range = 14;
            Encounter.Game.Sound.PlayAt(DungeonSound.BossPhase, transform.position, .75f, 72, 1.1f, 64);
        }

        IEnumerator LastStand()
        {
            var kind = Encounter.kind;
            finaleSpent = FinalStandActive = true;
            finaleInvulnerable = kind is BossKind.Mimic or BossKind.Bombardier or BossKind.Anglerfish or BossKind.Ghost
                or BossKind.Wyvern or BossKind.Colossus;
            // 진행하던 공격이 끝난 뒤 진입한다. 이전 탄과 예고는 화면에 남기지 않는다.
            Pool.Clear();
            StopMoving();
            StopFlames();
            aimingWeapon = false;
            sight.enabled = false;
            CounterOpen = false;
            counterReason = null;
            rimLight.color = finaleInvulnerable ? new Color(.64f, .76f, 1) : RageGlow;
            rimLight.intensity = 9;
            Encounter.Game.Sound.PlayAt(DungeonSound.BossPhase, transform.position, .87f, 91, .87f, 60);

            yield return kind switch
            {
                BossKind.Mimic => MimicLastStand(),
                BossKind.Enforcer => EnforcerLastStand(),
                BossKind.Marksman => MarksmanLastStand(),
                BossKind.Bombardier => BombardierLastStand(),
                BossKind.Anglerfish => AnglerLastStand(),
                BossKind.Ghost => GhostLastStand(),
                BossKind.Wyvern => WyvernLastStand(),
                BossKind.Colossus => ColossusLastStand(),
                _ => RexLastStand()
            };

            if (health.Dead || Encounter.State != BossEncounterState.Fighting) yield break;
            finaleInvulnerable = false;
            FinalStandActive = false;
            if (kind is BossKind.Colossus or BossKind.Wyvern) yield break;
            CounterOpen = true;
            StopMoving();
            if (kind == BossKind.Mimic) customArmor = 1;
            if (!RexFrenzy)
            {
                rimLight.color = new Color(1, .72f, .30f);
                rimLight.intensity = 7;
            }
            yield return new WaitForSeconds(1.45f);
            CounterOpen = false;
            if (kind == BossKind.Mimic)
            {
                customArmor = MimicArmor;
                SetChestOpening(.08f);
            }
            if (!RexFrenzy) rimLight.color = Encounter.AccentColor;
            rimLight.intensity = RexFrenzy ? 9 : 5;
        }

        void BeginLastStandPattern(BossPattern pattern, string action)
        {
            CurrentPattern = pattern;
            Warn(action);
        }

        IEnumerator MimicLastStand()
        {
            BeginLastStandPattern(BossPattern.MimicLastStand, "금화가 떨어진 자리에서 계속 이동하세요");
            SetChestOpening(.03f);
            for (int wave = 0; wave < 5; wave++)
            {
                Vector3 target = RaidFloor(Player.transform.position, 29);
                Vector3 axis = AttackAxis(Ground(transform.position), target);
                Vector3 flank = Vector3.Cross(Vector3.up, axis);
                Face(target);
                int pulse = Pool.NextAttack();
                float sign = wave % 2 == 0 ? 1 : -1;
                Pool.Lob(transform.TransformPoint(MimicMouth), target, 1.12f, 3.25f, 17, pulse);
                Vector3 bank = RaidFloor(target + flank * sign * 6 + axis * 2, 29);
                Pool.Lob(transform.TransformPoint(MimicMouth), bank, 1.32f, 3.1f, 17, pulse);
                Pool.CoinTrap(RaidFloor(target - flank * sign * 5.6f, 32), 2.7f, 1.35f, 1.55f, 14, pulse);
                yield return new WaitForSeconds(1.40f);
                Pool.CancelZones(pulse);
            }
            SetChestOpening(1);
        }

        IEnumerator EnforcerLastStand()
        {
            BeginLastStandPattern(BossPattern.EnforcerLastStand, "방패가 향한 길을 벗어나 측면을 노리세요");
            ShowGatekeeperShield();
            for (int pass = 0; pass < 4; pass++)
            {
                Vector3 from = Ground(transform.position);
                Vector3 axis = AttackAxis(from);
                float distance = Mathf.Clamp(DistanceToPlayer + 2, 4, 24);
                if (agent != null && agent.isOnNavMesh && agent.Raycast(from + axis * distance, out var edge))
                    distance = Mathf.Max(0, Vector3.Dot(edge.position - from, axis) - .35f);
                Face(from + axis);
                Pool.Strip(from + axis * (distance * .5f), axis, distance * .5f + 1.6f, 1.9f, 1.06f, 25, Pool.NextAttack());
                Encounter.Game.Sound.PlayAt(DungeonSound.BossCharge, from, .85f, 79);
                yield return new WaitForSeconds(.69f);
                if (agent != null && agent.isOnNavMesh)
                {
                    agent.isStopped = false;
                    agent.updateRotation = false;
                    for (float moved = 0, clock = 0; moved < distance && clock < .37f && agent.isOnNavMesh;)
                    {
                        float dt = Mathf.Min(Time.deltaTime, .37f - clock);
                        float step = Mathf.Min(distance - moved, distance * (dt / .37f));
                        agent.Move(axis * step);
                        moved += step;
                        clock += dt;
                        yield return null;
                    }
                    StopMoving();
                }
                yield return new WaitForSeconds(.24f);
            }
            HideGatekeeperShield();
        }

        IEnumerator MarksmanLastStand()
        {
            BeginLastStandPattern(BossPattern.MarksmanLastStand, "연속 저격");
            int volley = Pool.NextAttack();
            Pool.SetDamageBudget(volley, 42);
            for (int shot = 0; shot < 5; shot++)
            {
                if (shot > 0)
                {
                    MoveAroundPlayer(20, shot % 2 == 1 ? 46 : -49, 13);
                    yield return new WaitForSeconds(.28f);
                    StopMoving();
                }
                yield return Aim(shot == 0 ? 1.02f : .77f, "연속 저격");
                Fire(lockedAim, 23, volley, 0, 68);
                yield return new WaitForSeconds(.16f);
            }
            aimingWeapon = false;
        }

        IEnumerator BombardierLastStand()
        {
            BeginLastStandPattern(BossPattern.BombardierLastStand, "포격 구역 사이의 빈 통로로 이동하세요");
            Vector3 x = Encounter.facing * Vector3.right, z = Encounter.facing * Vector3.forward;
            for (int wave = 0; wave < 5; wave++)
            {
                bool across = wave % 2 == 1;
                Vector3 side = across ? z : x;
                Vector3 lane = across ? x : z;
                float playerLane = Vector3.Dot(Ground(Player.transform.position) - Encounter.transform.position, side);
                int nearest = Mathf.Clamp(Mathf.RoundToInt(playerLane / 22) + 1, 0, 2);
                int safe = (nearest + (wave % 2 == 0 ? 1 : 2)) % 3;
                int attack = Pool.NextAttack();
                for (int i = 0; i < 3; i++)
                {
                    if (i == safe) continue;
                    Vector3 at = Encounter.transform.position + side * ((i - 1) * 22);
                    Pool.Strip(at, lane, 36, 8.4f, 1.45f, 23, attack);
                }
                yield return new WaitForSeconds(1.55f);
            }
        }

        IEnumerator AnglerLastStand()
        {
            BeginLastStandPattern(BossPattern.AnglerLastStand, "범람하는 물길 · 좁은 파도는 점프로 넘으세요");
            lure.intensity = 12;
            SetExpansionClip(FishIdle, true, 1.28f);
            float water = AnglerWaterHeight;
            for (int wave = 0; wave < 3; wave++)
            {
                int side = wave % 2 == 0 ? -1 : 1;
                Vector3 player = ArenaPlayerPoint();
                float z = Mathf.Clamp(player.z, -17, 17);
                var from = Encounter.Local(new Vector3(side * 33, water, z));
                var to = Encounter.Local(new Vector3(-side * 33, water, z));
                var fish = Encounter.Local(new Vector3(side * 18, 0, Mathf.Clamp(z + 11, -28, 28)));
                Pool.SweepingWall(from, to, 12.8f, .83f, 1.68f, 23, Pool.NextAttack(), false, new Color(.35f, .89f, 1));
                Encounter.Game.Sound.PlayAt(DungeonSound.BossWave, from, .80f, 88, .73f, 68);
                Face(Player.transform.position);
                Vector3 origin = Ground(transform.position);
                Vector3 direction = (fish - origin).normalized;
                Vector3 finish = AnglerTravel(origin, direction, Vector3.Distance(origin, fish));
                yield return MoveExpansion(finish + Vector3.up * (water + .05f), .95f, .12f);
                yield return new WaitForSeconds(1.64f);
            }
            lure.intensity = 3.6f;
            SetExpansionClip(FishIdle, true);
        }

        IEnumerator GhostLastStand()
        {
            BeginLastStandPattern(BossPattern.GhostLastStand, "잔영이 서로 교차합니다 · 표시된 길을 피하세요");
            Vector3 reveal = RaidFloor(Ground(Player.transform.position) + Encounter.facing * Vector3.forward * 12, 30);
            foreach (var renderer in ghostRenderers) renderer.enabled = false;
            for (int wave = 0; wave < 4; wave++)
            {
                Vector3 target = RaidFloor(Player.transform.position, 28);
                Vector3 axis = Encounter.facing * Quaternion.Euler(0, wave * 65, 0) * Vector3.right;
                Vector3 flank = Vector3.Cross(Vector3.up, axis);
                int attack = Pool.NextAttack();
                for (int echo = 0; echo < ghostDecoys.Length; echo++)
                {
                    int side = echo == 0 ? -1 : 1;
                    var shadow = ghostDecoys[echo].transform;
                    Vector3 start = RaidFloor(target + axis * (14 * side) + flank * (6 * side), 32);
                    Vector3 direction = AttackAxis(start, target);
                    shadow.SetPositionAndRotation(start, Quaternion.LookRotation(direction));
                    Pool.Strip(start + direction * 12.5f, direction, 12.5f, 1.48f, 1.10f + echo * .22f, 22, attack);
                }
                ShowGhostDecoys(true);
                yield return new WaitForSeconds(1.48f);
                ShowGhostDecoys(false);
            }
            transform.position = reveal;
            Face(Player.transform.position);
            foreach (var renderer in ghostRenderers) renderer.enabled = true;
        }

        IEnumerator WyvernLastStand()
        {
            BeginLastStandPattern(BossPattern.WyvernLastStand, "높은 돌풍은 앉고 낮은 돌풍은 점프로 피하세요");
            for (int pass = 0; pass < 4; pass++)
            {
                float z = Mathf.Clamp(ArenaPlayerPoint().z, -18, 18);
                int side = pass % 2 == 0 ? -1 : 1;
                Vector3 start = Encounter.Local(new Vector3(side * 31, 0, z));
                Vector3 end = Encounter.Local(new Vector3(-side * 31, 0, z));
                bool overhead = (pass == 0 || pass == 3);
                Pool.SweepingWall(start, end, 13, 1.04f, 1.20f, 24, Pool.NextAttack(), overhead,
                    overhead ? new Color(.57f, .86f, 1) : new Color(1, .56f, .25f));
                Encounter.Game.Sound.PlayAt(DungeonSound.BossWave, start, .83f, 85, overhead ? 1.28f : .76f, 66);
                yield return FlyTo(start + Vector3.up * (FlightHeight + 1.2f), .75f, 17 * side);
                yield return new WaitForSeconds(.29f);
                yield return FlyTo(end + Vector3.up * (FlightHeight + .7f), 1.20f, -13 * side);
                yield return new WaitForSeconds(.14f);
            }
            finaleInvulnerable = false;
            yield return LandWyvern();
        }

        IEnumerator ColossusLastStand()
        {
            BeginLastStandPattern(BossPattern.ColossusLastStand, "운석 낙하 · 바닥의 착탄 표시를 피하세요");
            CloseColossusWeakPoints();
            yield return PoseColossus(null, Quaternion.Euler(-62, 0, 0), .65f, .53f);
            for (int wave = 0; wave < 5; wave++)
            {
                Vector3 center = RaidFloor(Player.transform.position + Vector3.ClampMagnitude(PlanarVelocity * .26f, 3), 35);
                int attack = Pool.NextAttack();
                for (int rock = 0; rock < 4; rock++)
                {
                    float angle = wave * 50 + 120 * rock;
                    Vector3 offset = Quaternion.Euler(0, angle, 0) * Encounter.facing * Vector3.forward * (rock == 0 ? 0 : 8.8f);
                    Vector3 landing = RaidFloor(center + offset, 38);
                    Pool.Meteor(landing, 1.18f + rock * .11f, 3.85f, 23, attack);
                }
                yield return new WaitForSeconds(1.64f);
            }
            yield return PoseColossus(null, Quaternion.identity, 0, .37f);
            finaleInvulnerable = false;
            yield return ExposeColossus(colossusChest, "운석 낙하 종료 · 가슴 약점 노출", 2.32f);
        }

        IEnumerator RexLastStand()
        {
            BeginLastStandPattern(BossPattern.RexLastStand, "화염 폭주 · 불길이 지난 뒤 돌진 경로를 피하세요");
            for (int rush = 0; rush < 2; rush++)
            {
                Vector3 start = Ground(transform.position);
                Vector3 axis = AttackAxis(start);
                yield return TurnRex(axis, .34f);
                int fire = Pool.NextAttack();
                Pool.Sector(start, axis, 0, 33, 44, 1.06f, 0, fire);
                Encounter.Game.Sound.PlayAt(DungeonSound.BossFuse, start, .87f, 83, .71f, 64);
                yield return new WaitForSeconds(1.09f);
                SetExpansionClip("TRex_Attack", false, .77f);
                yield return BreatheFire(() => mouth.position + transform.forward * .86f, axis, 27, 33, 1.62f, fire);
                yield return new WaitForSeconds(.24f);
                start = Ground(transform.position);
                axis = AttackAxis(start);
                yield return TurnRex(axis, .28f);
                yield return RexCharge(start, axis, Pool.NextAttack());
            }
            SetExpansionClip(RexIdle, true);
        }
    }
}
