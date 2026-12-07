using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.AI;

namespace FPSGame
{
    // 입장할 때 정해 둔 위치에 적과 등장 효과를 생성
    public class DungeonRoom : MonoBehaviour
    {
        public int roomIndex, combatNumber;
        public bool rewardRoom;
        public string displayName;
        public RoomTemplate template;
        public Vector2 roomSize;
        public int[] connections = System.Array.Empty<int>();
        public Transform walkPoint;
        public BossEncounter bossEncounter;
        public Transform[] entrances = System.Array.Empty<Transform>();
        public TacticalSpawn[] tacticalSpawns = System.Array.Empty<TacticalSpawn>();
        public Transform[] spawnPoints;
        public GameObject[] gates;
        public bool Started { get; private set; }
        public bool Cleared { get; private set; }
        public bool Spawning => pendingSpawns > 0;
        public int AliveCount => enemies.Count + pendingSpawns;
        public float FirstAttackAllowedAt { get; private set; }
        public string CombatHint => template switch
        {
            RoomTemplate.Gallery => "2층 조준선을 보고 엄폐하세요.",
            RoomTemplate.WideHall => "양쪽으로 움직이는 사수를 주의하세요.",
            RoomTemplate.PillarCourt => "기둥 사이에서 가까이 오는 적을 주의하세요.",
            RoomTemplate.FlankCourt => "중앙 벽 양옆에서 우회하는 적을 주의하세요.",
            _ => "방을 정리하면 문이 열립니다."
        };
        public EnemyAI[] Residents => residentCache;
        public bool SimulationActive { get; private set; }
        public bool CanFight => game != null && game.IsPlaying && Started && !Cleared;
        public bool CanNoticePlayer => CanFight
            && Mathf.Abs(game.player.transform.position.x - transform.position.x) <= roomSize.x / 2 + 6
            && Mathf.Abs(game.player.transform.position.z - transform.position.z) <= roomSize.y / 2 + 6;
        public int AttackLimit => game == null ? 2 : Mathf.Min(3, 2 + (game.Rank - 1) / 2);
        public int ActiveAttackCount => attacks.Count(p => p.Key != null && !p.Key.IsDead && p.Value > Time.time);
        readonly HashSet<EnemyAI> enemies = new HashSet<EnemyAI>();
        EnemyAI[] residentCache = System.Array.Empty<EnemyAI>();
        readonly Dictionary<EnemyAI, float> attacks = new Dictionary<EnemyAI, float>();
        readonly List<EnemyAI> expiredAttacks = new List<EnemyAI>();
        float nextAttackOpening;
        RogueliteGame game;
        struct SpawnSite
        {
            public Vector3 position;
            public TacticalSpawn marker;
            public bool heavy;
        }
        List<SpawnSite> spawnPlan;
        Vector3[] reservedSpawnPositions;
        int pendingSpawns;
        Transform arrivalEffects;

        void OnTriggerEnter(Collider other)
        {
            if (other.GetComponentInParent<PlayerController>() != null && RogueliteGame.Instance != null)
                RogueliteGame.Instance.EnterRoom(roomIndex);
        }

        public void ResetRoom()
        {
            StopAllCoroutines();
            pendingSpawns = 0;
            spawnPlan = null;
            reservedSpawnPositions = null;
            FirstAttackAllowedAt = 0;
            if (arrivalEffects != null)
            {
                arrivalEffects.gameObject.SetActive(false);
                Destroy(arrivalEffects.gameObject);
                arrivalEffects = null;
            }
            foreach (var enemy in enemies) if (enemy != null) { enemy.Died -= EnemyDied; enemy.gameObject.SetActive(false); Destroy(enemy.gameObject); }
            enemies.Clear();
            residentCache = System.Array.Empty<EnemyAI>(); SimulationActive = false;
            attacks.Clear(); nextAttackOpening = 0;
            Started = Cleared = false;
            foreach (var gate in gates) gate.SetActive(false);
        }

        public void Begin(RogueliteGame owner)
        {
            if (Started) return;
            Started = true;
            game = owner;
            if (template == RoomTemplate.Antechamber) { Cleared = true; return; }
            if (template == RoomTemplate.BossArena) return;
            if (rewardRoom) { Cleared = true; game.ui.Notify("보상방 · 상자를 보고 E키로 보상을 선택하세요."); return; }
            if (spawnPlan == null) PrepareEncounter(owner);
            pendingSpawns = spawnPlan.Count;
            if (pendingSpawns == 0) { CompleteCombat(); return; }
            foreach (var gate in gates) gate.SetActive(true);
            PlayGate(.44f, .85f);
            game.ui.Notify(displayName + " · " + CombatHint);
            SpawnEncounter();
        }

        // 로딩 중에는 점유와 이동 경로를 검사하고 좌표만 저장
        public void PrepareEncounter(RogueliteGame owner)
        {
            game = owner;
            if (spawnPlan != null || rewardRoom || template == RoomTemplate.BossArena || template == RoomTemplate.Antechamber) return;
            spawnPlan = new List<SpawnSite>();
            var occupied = new List<Vector3>();
            if (tacticalSpawns.Length > 0)
            {
                foreach (var marker in tacticalSpawns.Where(s => s.minimumRank <= owner.Rank))
                {
                    if (!FindSpawnPosition(marker, occupied, false, out Vector3 position))
                        throw new System.InvalidOperationException("입구와 떨어진 적 생성 공간이 부족합니다: " + name + "/" + marker.role);
                    occupied.Add(position);
                    spawnPlan.Add(new SpawnSite { position = position, marker = marker });
                }
                return;
            }

            int count = 2 + combatNumber;
            if (spawnPoints == null || spawnPoints.Length == 0) return;
            int offset = Random.Range(0, spawnPoints.Length);
            for (int i = 0; i < count; i++)
            {
                Vector3 position = spawnPoints[(i + offset) % spawnPoints.Length].position;
                if (!NavMesh.SamplePosition(position, out var hit, 2, NavMesh.AllAreas))
                    throw new System.InvalidOperationException("적 생성 지점에 NavMesh가 없습니다: " + name);
                spawnPlan.Add(new SpawnSite { position = hit.position, heavy = combatNumber == 3 && i == count - 1 });
            }
        }

        void SpawnEncounter()
        {
            arrivalEffects = new GameObject("Room Arrival Effects").transform;
            arrivalEffects.SetParent(transform, false);
            float enteredAt = Time.time;
            var material = game.generator != null ? game.generator.palette.enemyArrival : null;
            reservedSpawnPositions = spawnPlan.Select(site => site.position).ToArray();
            bool fastEntry = game.player.IsEnteringQuickly;
            FirstAttackAllowedAt = enteredAt + SpawnStagger(spawnPlan.Count - 1) + EnemyArrivalEffect.AppearanceDelay + (fastEntry ? .72f : .51f);
            for (int i = 0; i < spawnPlan.Count; i++)
                StartCoroutine(SpawnWithCue(spawnPlan[i], i, material, enteredAt + SpawnStagger(i)));
        }

        IEnumerator SpawnWithCue(SpawnSite site, int index, Material material, float cueAt)
        {
            EnemyRole role = site.marker != null ? site.marker.role : EnemyRole.Rifleman;
            EnemyArrivalEffect.Play(site.position, arrivalEffects, material, game.ArrivalCue, role, cueAt);
            yield return WaitUntilAppearance(cueAt);
            // 입장 직후 달려들어 표시를 밟았다면 새 위치에도 다시 예고한다.
            while (game.IsPlaying && IsNearPlayer(site.position, 3))
            {
                var otherSites = reservedSpawnPositions.Where((_, i) => i != index);
                if (site.marker != null && FindSpawnPosition(site.marker, otherSites, true, out Vector3 alternate))
                {
                    site.position = reservedSpawnPositions[index] = alternate;
                    cueAt = Time.time;
                    EnemyArrivalEffect.Play(alternate, arrivalEffects, material, game.ArrivalCue, role, cueAt);
                    yield return WaitUntilAppearance(cueAt);
                }
                else yield return new WaitForSeconds(.1f);
            }
            if (!game.IsPlaying) yield break;
            SpawnEnemy(site, index);
            pendingSpawns--;
        }

        IEnumerator WaitUntilAppearance(float cueAt)
        {
            float appearAt = cueAt + EnemyArrivalEffect.AppearanceDelay;
            while (Time.time < appearAt) yield return null;
        }

        static float SpawnStagger(int index) => Mathf.Min(index, 4) * .052f;

        bool IsNearPlayer(Vector3 position, float distance)
        {
            Vector3 playerPosition = game.player.transform.position;
            return Mathf.Abs(playerPosition.y - position.y) < 2.2f && HorizontalDistance(playerPosition, position) < distance;
        }

        void SpawnEnemy(SpawnSite site, int index)
        {
            bool tactical = site.marker != null;
            Vector3 direction = (tactical ? transform.position : game.player.transform.position) - site.position;
            direction.y = 0;
            if (direction.sqrMagnitude < .01f) direction = Quaternion.Euler(0, roomIndex * 71 + (index + 1) * 127, 0) * Vector3.forward;
            var prefab = tactical ? game.generator.PrefabFor(site.marker.role) : site.heavy ? game.heavyEnemyPrefab : game.enemyPrefab;
            var enemy = Instantiate(prefab, site.position, Quaternion.LookRotation(direction), transform).GetComponent<EnemyAI>();
            if (tactical)
            {
                var role = site.marker.role;
                float health = role == EnemyRole.Rifleman ? 50 : role == EnemyRole.Sniper ? 40 : 35;
                enemy.ConfigureDungeon(health * (1 + (game.Rank - 1) * .12f));
                enemy.ConfigureTactics(role, transform.position, roomSize, site.marker.positions);
            }
            else enemy.ConfigureDungeon((site.heavy ? 100 : 40) * (1 + (game.Rank - 1) * .15f));
            enemy.SetEncounter(this, 1 + (game.Rank - 1) * .1f);
            enemy.SetSimulationActive(SimulationActive);
            enemy.Died += EnemyDied;
            enemies.Add(enemy);
            residentCache = enemies.ToArray();
        }

        bool FindSpawnPosition(TacticalSpawn marker, IEnumerable<Vector3> occupied, bool avoidPlayer, out Vector3 position)
        {
            // 어느 문으로 들어와도 적이 붙어 있지 않게 모든 입구에서 거리 확보
            var candidates = new List<Vector3> { marker.transform.position };
            candidates.AddRange(marker.positions.Select(p => p.position));
            candidates.AddRange(tacticalSpawns.Where(p => Mathf.Abs(p.transform.position.y - marker.transform.position.y) < .4f).Select(p => p.transform.position));
            if (marker.transform.position.y - transform.position.y < 1)
                foreach (float x in new[] { -.32f, -.2f, 0, .2f, .32f }) foreach (float z in new[] { -.32f, -.2f, 0, .2f, .32f })
                    candidates.Add(transform.position + new Vector3(roomSize.x * x, .05f, roomSize.y * z));
            foreach (var desired in candidates.OrderBy(p => Vector3.SqrMagnitude(p - marker.transform.position)))
            {
                if (!NavMesh.SamplePosition(desired, out var at, .8f, NavMesh.AllAreas) || Mathf.Abs(at.position.y - marker.transform.position.y) > .4f) continue;
                if (entrances.Any(e => HorizontalDistance(at.position, e.position) < 9)
                    || (roomIndex == 0 && game.dungeonSpawn != null && HorizontalDistance(at.position, game.dungeonSpawn.position) < 9)
                    || occupied.Any(p => Vector3.Distance(p, at.position) < 2)
                    || (avoidPlayer && IsNearPlayer(at.position, 5.5f))) continue;
                if (Physics.CheckCapsule(at.position + Vector3.up * .5f, at.position + Vector3.up * 1.6f, .4f, 1, QueryTriggerInteraction.Ignore)) continue;
                position = at.position;
                return true;
            }
            position = default;
            return false;
        }

        static float HorizontalDistance(Vector3 a, Vector3 b) => Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z));

        public float DistanceFrom(Vector3 position)
        {
            float dx = Mathf.Max(0, Mathf.Abs(position.x - transform.position.x) - roomSize.x / 2);
            float dz = Mathf.Max(0, Mathf.Abs(position.z - transform.position.z) - roomSize.y / 2);
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        public void SetSimulationActive(bool active)
        {
            SimulationActive = active;
            foreach (var enemy in residentCache) if (enemy != null && !enemy.IsDead) enemy.SetSimulationActive(active || enemy.HasRecentThreat);
        }

        public void HearGunfire(Vector3 origin)
        {
            if (!CanNoticePlayer || Cleared) return;
            foreach (var enemy in Residents) enemy.HearGunfire(origin);
        }

        public void AlertNearby(EnemyAI source, Vector3 position)
        {
            foreach (var enemy in Residents)
                if (enemy != source && Vector3.Distance(enemy.transform.position, source.transform.position) <= 12) enemy.ReceiveAlert(position);
        }

        public bool TryBeginAttack(EnemyAI enemy, float duration)
        {
            expiredAttacks.Clear();
            foreach (var pair in attacks) if (pair.Key == null || pair.Key.IsDead || pair.Value <= Time.time) expiredAttacks.Add(pair.Key);
            foreach (var key in expiredAttacks) attacks.Remove(key);
            if (!CanFight || Time.time < FirstAttackAllowedAt) return false;
            if (attacks.ContainsKey(enemy)) { attacks[enemy] = Mathf.Max(attacks[enemy], Time.time + duration); return true; }
            if (Time.time < nextAttackOpening || attacks.Count >= AttackLimit) return false;
            attacks[enemy] = Time.time + duration;
            nextAttackOpening = Time.time + .35f;
            return true;
        }

        void EnemyDied(EnemyAI enemy)
        {
            enemy.Died -= EnemyDied;
            attacks.Remove(enemy);
            if (!enemies.Remove(enemy)) return;
            residentCache = enemies.ToArray();
            if (AliveCount == 0) CompleteCombat();
        }

        void CompleteCombat()
        {
            if (Cleared) return;
            Cleared = true;
            foreach (var gate in gates) gate.SetActive(false);
            PlayGate(.49f, 1.12f);
            game.OnRoomCleared(this);
        }

        void PlayGate(float volume, float pitch)
        {
            if (gates.Length == 0) return;
            Vector3 playerPosition = game.player.transform.position;
            var gate = gates.OrderBy(item => (playerPosition - item.transform.position).sqrMagnitude).First();
            game.Sound.PlayAt(DungeonSound.Gate, gate.transform.position + Vector3.up * 1.3f, volume, 28, pitch);
        }

        void OnDestroy() { foreach (var enemy in enemies) if (enemy != null) enemy.Died -= EnemyDied; }
        public void MarkBossCleared() { if (Cleared) return; Started = Cleared = true; RogueliteGame.Instance.OnRoomCleared(this); }
    }
}
