using System.Collections;
using UnityEngine;
using UnityEngine.AI;

namespace FPSGame
{
    // 웨이브 진행과 적 생성 수, 생성 위치 관리
    public class EnemySpawner : MonoBehaviour
    {
        [Header("Spawn Settings")]
        public GameObject enemyPrefab;
        public float initialSpawnInterval = 4f;
        public float minimumSpawnInterval = 1f;
        public float spawnIntervalReduction = 0.15f;
        public float initialDelay = 5.0f;

        [Header("Heavy Enemy Spawn Settings")]
        public GameObject heavyEnemyPrefab;
        public float initialHeavySpawnChance = 0.05f;
        public float maxHeavySpawnChance = 0.45f;
        public float heavyChanceIncreaseRate = 0.05f;

        private float currentHeavySpawnChance;

        [Header("Distance Limits")]
        public float minSpawnRadius = 15f;
        public float maxSpawnRadius = 35f;
        
        [Header("Difficulty Limits")]
        public int maxEnemiesAtOnce = 20;

        [Header("Wave Configuration")]
        public TMPro.TMP_Text waveText;
        public float timeBetweenWaves = 8f;
        public int baseEnemyCount = 5;
        public int enemiesPerWaveIncrease = 3;

        private float currentSpawnInterval;
        private float nextSpawnTime = 0f;
        private Transform playerTransform;

        private int currentWave = 0;
        private int totalEnemiesThisWave;
        private int enemiesSpawnedThisWave;
        private bool isWaveActive = false;
        private float waveTimer = 0f;

        void Start()
        {
            currentSpawnInterval = initialSpawnInterval;
            currentHeavySpawnChance = initialHeavySpawnChance;
            
            currentWave = 0;
            isWaveActive = false;
            waveTimer = initialDelay; 
            
            GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
            if (playerObj != null)
            {
                playerTransform = playerObj.transform;
            }

            UpdateWaveUI();
        }

        // 생성 시간과 남은 적 수를 계속 확인
        void Update()
        {
            if (GameManager.Instance == null || GameManager.Instance.IsGameOver() || enemyPrefab == null)
                return;

            if (playerTransform == null)
            {
                GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
                if (playerObj != null) playerTransform = playerObj.transform;
                return;
            }

            // 웨이브 대기 중
            if (!isWaveActive)
            {
                waveTimer -= Time.deltaTime;
                UpdateWaveUI();

                if (waveTimer <= 0f)
                {
                    StartNextWave();
                }
            }
            // 웨이브 진행 중
            else
            {
                if (enemiesSpawnedThisWave < totalEnemiesThisWave && Time.time >= nextSpawnTime)
                {
                    int activeEnemies = FindObjectsByType<EnemyAI>(FindObjectsSortMode.None).Length;
                    if (activeEnemies < maxEnemiesAtOnce)
                    {
                        SpawnEnemyNearPlayer();
                        enemiesSpawnedThisWave++;
                        nextSpawnTime = Time.time + currentSpawnInterval;
                        UpdateWaveUI();
                    }
                }

                int currentEnemyCount = FindObjectsByType<EnemyAI>(FindObjectsSortMode.None).Length;
                if (enemiesSpawnedThisWave >= totalEnemiesThisWave && currentEnemyCount == 0)
                {
                    EndCurrentWave();
                }
            }
        }

        // 다음 웨이브의 적 수, 생성 간격, 중장갑 적 확률 계산
        private void StartNextWave()
        {
            currentWave++;
            isWaveActive = true;
            enemiesSpawnedThisWave = 0;
            
            totalEnemiesThisWave = baseEnemyCount + (currentWave - 1) * enemiesPerWaveIncrease;
            currentSpawnInterval = Mathf.Max(initialSpawnInterval - (currentWave - 1) * spawnIntervalReduction, minimumSpawnInterval);
            currentHeavySpawnChance = Mathf.Min(initialHeavySpawnChance + (currentWave - 1) * heavyChanceIncreaseRate, maxHeavySpawnChance);
            
            nextSpawnTime = Time.time + 1.0f;
            
            UpdateWaveUI();
        }

        // 모든 적이 사라지면 다음 웨이브까지 대기
        private void EndCurrentWave()
        {
            isWaveActive = false;
            waveTimer = timeBetweenWaves;
            UpdateWaveUI();
        }

        private void UpdateWaveUI()
        {
            if (waveText == null) return;

            if (!isWaveActive)
            {
                waveText.text = $"NEXT WAVE IN {Mathf.CeilToInt(waveTimer)}s";
                waveText.color = Color.yellow;
            }
            else
            {
                int activeEnemies = FindObjectsByType<EnemyAI>(FindObjectsSortMode.None).Length;
                int remainingEnemies = (totalEnemiesThisWave - enemiesSpawnedThisWave) + activeEnemies;
                waveText.text = $"WAVE {currentWave}  |  ENEMIES: {remainingEnemies}";
                waveText.color = Color.white;
            }
        }

        // 플레이어 반대편에 적 스폰
        private void SpawnEnemyNearPlayer()
        {
            int maxAttempts = 10;
            for (int attempt = 0; attempt < maxAttempts; attempt++)
            {
                Vector3 spawnTargetCenter;

                Vector3 playerPosFromCenter = playerTransform.position;
                playerPosFromCenter.y = 0f;
                float distFromCenter = playerPosFromCenter.magnitude;

                if (distFromCenter > 5f)
                {
                    spawnTargetCenter = -playerPosFromCenter;
                }
                else
                {
                    spawnTargetCenter = playerTransform.position - playerTransform.forward * minSpawnRadius;
                }

                Vector2 randomCircle = Random.insideUnitCircle * (6f + attempt * 1f);
                Vector3 spawnTarget = spawnTargetCenter + new Vector3(randomCircle.x, 0f, randomCircle.y);

                NavMeshHit hit;
                // 후보 위치 근처에서 NavMesh 위의 지점을 찾음
                if (NavMesh.SamplePosition(spawnTarget, out hit, 15f, NavMesh.AllAreas))
                {
                    if (IsSpawnPositionClear(hit.position))
                    {
                        GameObject prefabToSpawn = enemyPrefab;
                        if (heavyEnemyPrefab != null && Random.value < currentHeavySpawnChance)
                        {
                            prefabToSpawn = heavyEnemyPrefab;
                        }

                        GameObject enemy = Instantiate(prefabToSpawn, hit.position, Quaternion.identity);
                        
                        Vector3 lookDir = (playerTransform.position - enemy.transform.position).normalized;
                        lookDir.y = 0;
                        if (lookDir != Vector3.zero)
                        {
                            enemy.transform.rotation = Quaternion.LookRotation(lookDir);
                        }

                        break;
                    }
                }
            }
        }

        // 스폰 위치 장애물 겹침 체크
        private bool IsSpawnPositionClear(Vector3 position)
        {
            Vector3 pointBottom = position + Vector3.up * 0.2f;
            Vector3 pointTop = position + Vector3.up * 1.8f;
            float radius = 0.6f;

            Collider[] colliders = Physics.OverlapCapsule(pointBottom, pointTop, radius);
            foreach (var col in colliders)
            {
                if (col.gameObject.name.Equals("Floor") || col.CompareTag("Player"))
                {
                    continue;
                }
                return false;
            }
            return true;
        }
    }
}
