using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.AI;

namespace FPSGame
{
    // 적은 미리 배치하고, 플레이어가 들어오면 문을 잠가 전투 진행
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
        public bool Populated { get; private set; }
        public int AliveCount => enemies.Count;
        public EnemyAI[] Residents => residentCache;
        public bool SimulationActive { get; private set; }
        public bool CanFight => game != null && game.IsPlaying && (roomIndex == 0 || Started || connections.Any(i => game.rooms[i].Cleared));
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

        void OnTriggerEnter(Collider other)
        {
            if (other.GetComponentInParent<PlayerController>() != null && RogueliteGame.Instance != null)
                RogueliteGame.Instance.EnterRoom(roomIndex);
        }

        public void ResetRoom()
        {
            foreach (var enemy in enemies) if (enemy != null) { enemy.Died -= EnemyDied; enemy.gameObject.SetActive(false); Destroy(enemy.gameObject); }
            enemies.Clear();
            residentCache = System.Array.Empty<EnemyAI>(); SimulationActive = false;
            attacks.Clear(); nextAttackOpening = 0;
            Started = Cleared = Populated = false;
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
            if (Cleared) return;
            Populate(owner);
            foreach (var gate in gates) gate.SetActive(true);
            game.ui.Notify(displayName + (template == RoomTemplate.Gallery ? " · 2층의 저격수를 주의하세요." : " · 전투 중에는 문이 잠깁니다."));
        }

        public void Populate(RogueliteGame owner)
        {
            if (Populated) return;
            Populated = true; game = owner;
            if (template == RoomTemplate.BossArena || template == RoomTemplate.Antechamber) return;
            if (rewardRoom) return;
            if (tacticalSpawns.Length > 0)
            {
                var occupied = new List<Vector3>();
                foreach (var marker in tacticalSpawns.Where(s => s.minimumRank <= game.Rank))
                {
                    Vector3 position = SpawnPosition(marker, occupied); occupied.Add(position);
                    Vector3 direction = transform.position - position; direction.y = 0;
                    if (direction.sqrMagnitude < .01f) direction = Quaternion.Euler(0, roomIndex * 71 + occupied.Count * 127, 0) * Vector3.forward;
                    var prefab = game.generator.PrefabFor(marker.role);
                    var enemy = Instantiate(prefab, position, Quaternion.LookRotation(direction), transform).GetComponent<EnemyAI>();
                    enemy.ConfigureDungeon((marker.role == EnemyRole.Rifleman ? 50 : marker.role == EnemyRole.Sniper ? 40 : 35) * (1 + (game.Rank - 1) * .12f));
                    enemy.ConfigureTactics(marker.role, transform.position, roomSize, marker.positions);
                    enemy.SetEncounter(this, 1 + (game.Rank - 1) * .1f);
                    enemy.SetSimulationActive(false);
                    enemy.Died += EnemyDied; enemies.Add(enemy);
                }
                residentCache = enemies.ToArray();
                return;
            }
            int count = 2 + combatNumber;
            int offset = Random.Range(0, spawnPoints.Length);
            for (int i = 0; i < count; i++)
            {
                Vector3 position = spawnPoints[(i + offset) % spawnPoints.Length].position;
                if (!NavMesh.SamplePosition(position, out var hit, 2, NavMesh.AllAreas))
                    throw new System.InvalidOperationException("적 생성 지점에 NavMesh가 없습니다: " + name);
                bool heavy = combatNumber == 3 && i == count - 1;
                Vector3 facing = game.player.transform.position - hit.position;
                facing.y = 0;
                var rotation = facing.sqrMagnitude > .001f ? Quaternion.LookRotation(facing) : Quaternion.identity;
                var enemy = Instantiate(heavy ? game.heavyEnemyPrefab : game.enemyPrefab, hit.position, rotation).GetComponent<EnemyAI>();
                enemy.ConfigureDungeon((heavy ? 100 : 40) * (1 + (game.Rank - 1) * .15f));
                enemy.Died += EnemyDied;
                enemies.Add(enemy);
            }
            residentCache = enemies.ToArray();
        }

        Vector3 SpawnPosition(TacticalSpawn marker, List<Vector3> occupied)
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
                    || occupied.Any(p => Vector3.Distance(p, at.position) < 2)) continue;
                if (Physics.CheckCapsule(at.position + Vector3.up * .5f, at.position + Vector3.up * 1.6f, .4f, 1, QueryTriggerInteraction.Ignore)) continue;
                return at.position;
            }
            throw new System.InvalidOperationException("입구와 떨어진 적 생성 공간이 부족합니다: " + name + "/" + marker.role);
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
            if (!CanFight) return false;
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
            if (enemies.Count != 0 || Cleared) return;
            Cleared = true;
            foreach (var gate in gates) gate.SetActive(false);
            game.OnRoomCleared(this);
        }

        void OnDestroy() { foreach (var enemy in enemies) if (enemy != null) enemy.Died -= EnemyDied; }
        public void MarkBossCleared() { if (Cleared) return; Started = Cleared = true; RogueliteGame.Instance.OnRoomCleared(this); }
    }
}
