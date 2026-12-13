using System;
using UnityEngine;
using UnityEngine.AI;
using Random = UnityEngine.Random;

namespace FPSGame
{
    // 역할에 따라 거점을 지키거나 측면 이동, 우회, 고지대 저격을 선택
    [RequireComponent(typeof(NavMeshAgent))]
    public partial class EnemyAI : MonoBehaviour, IDamageable
    {
        public float maxHealth = 40, sightRange = 30, attackRange = 12, rotationSpeed = 9;
        public int scoreValue = 100;
        public float aimToleranceDegrees = 4, aimHoldTime = .2f;
        public WeaponController enemyWeapon;
        public GameObject supplyPickupPrefab;
        [Range(0, 1)] public float dropChance = .35f;
        public EnemyRole role;
        public DungeonRegion Region { get; private set; }
        public EnemyAttackStyle AttackStyle { get; private set; }
        public float CurrentHealth => currentHealth;
        const float ShieldTurnSpeed = 48;
        const float ShieldRetargetInterval = .85f;
        Transform shieldPlate;
        Vector3 shieldFacing;
        float nextShieldRetarget;
        bool HasShield => role == EnemyRole.Shield && shieldPlate != null && !isDead;
        public bool IsDead => isDead;
        public bool IsAlerted => alerted;
        public DungeonRoom Encounter => encounter;
        public int ShotsFired { get; private set; }
        public bool SimulationActive { get; private set; } = true;
        public bool HasRecentThreat => alerted && Time.time - lastSeenAt < 6;
        public int SimulationTicks { get; private set; }
        public int SightChecks { get; private set; }
        public bool IsTelegraphing => chargeStarted >= 0 || blastStarted >= 0;
        public string CurrentAction { get; private set; }
        public Vector3 ChosenDestination { get; private set; }
        public Vector3 Anchor { get; private set; }
        public Transform[] TacticalPoints { get; private set; } = Array.Empty<Transform>();
        public event Action<EnemyAI> Died;
        float currentHealth, alignedSince = -1, visibleSince = -1, nextMoveAt, nextBurstAt, nextShotAt, chargeStarted = -1, nextSniperMove;
        DungeonRoom encounter;
        int remainingBurst;
        float strafeSign = 1;
        bool alerted;
        float homeYaw, firstAttackAt, lastSeenAt, nextPatrolAt, evadeUntil;
        Vector3 lastKnownPlayer;
        Vector3 TacticalTarget => alerted ? lastKnownPlayer : Anchor;
        bool isDead;
        NavMeshAgent agent;
        Transform playerTransform;
        PlayerController playerTarget;
        Vector3 PlayerAimPoint => playerTarget != null ? playerTarget.AimPoint : playerTransform.position + Vector3.up;
        Vector3 roomCenter;
        Vector2 roomSize = new Vector2(28, 28);
        LineRenderer laser;
        static Material laserMaterial;
        Animator[] simulationAnimators;
        DungeonEnemyVisual simulationVisual;
        readonly RaycastHit[] sightHits = new RaycastHit[32];
        float nextPerceptionAt, stepTravel;

        void Awake() { agent = GetComponent<NavMeshAgent>(); currentHealth = maxHealth; }
        void OnEnable() { alignedSince = visibleSince = -1; }
        void OnDisable() { CancelAttack(); if (blastMarker != null) blastMarker.enabled = false; alignedSince = visibleSince = -1; }
        void Start()
        {
            var player = FindFirstObjectByType<PlayerController>();
            playerTarget = player;
            if (player != null) playerTransform = player.transform;
            agent.updateRotation = false; agent.stoppingDistance = .35f;
            if (Anchor == Vector3.zero) Anchor = transform.position;
            homeYaw = transform.eulerAngles.y;
        }
        public void ConfigureDungeon(float health) { maxHealth = currentHealth = health; }
        public void ConfigureTactics(EnemyRole value, Vector3 center, Vector2 size, Transform[] points,
            DungeonRegion region = DungeonRegion.Ruins, EnemyAttackStyle attackStyle = EnemyAttackStyle.Standard)
        {
            role = value; Region = region; roomCenter = center; roomSize = size; Anchor = transform.position; TacticalPoints = points;
            AttackStyle = attackStyle;
            agent.speed = MoveSpeed;
            agent.acceleration = 14; agent.updateRotation = false; agent.stoppingDistance = .35f;
            sightRange = region == DungeonRegion.Desert ? (role == EnemyRole.Sniper ? 72 : 42)
                : role == EnemyRole.Sniper ? 60 : region == DungeonRegion.Jungle ? 30 : 34;
            enemyWeapon.isPlayerWeapon = false; enemyWeapon.useProjectiles = true;
            enemyWeapon.fireRate = role == EnemyRole.Sniper ? 4.5f : role == EnemyRole.Shield ? .9f
                : role == EnemyRole.Skirmisher ? .4f : role == EnemyRole.Flanker ? .65f : .5f;
            enemyWeapon.damage = role == EnemyRole.Sniper ? 22 : role == EnemyRole.Flanker ? 6 : role == EnemyRole.Skirmisher ? 7 : 9;
            enemyWeapon.projectileSpeed = role == EnemyRole.Sniper ? 45 : 24;
            enemyWeapon.pelletsCount = role == EnemyRole.Flanker ? 2 : 1;
            enemyWeapon.spreadAngle = role == EnemyRole.Flanker ? 4 : role == EnemyRole.Sniper ? 0 : 1;
            if (IsGunner)
            {
                enemyWeapon.fireRate = .15f;
                enemyWeapon.damage = 4.6f;
                enemyWeapon.spreadAngle = 2.8f;
            }
            strafeSign = UnityEngine.Random.value < .5f ? -1 : 1;
        }

        bool IsGunner => AttackStyle == EnemyAttackStyle.Gunner;
        public int BurstSize => IsGunner ? 5 : role is EnemyRole.Flanker or EnemyRole.Shield ? 1 : 2;
        float StrafeDistance => Region switch { DungeonRegion.Desert => 7, DungeonRegion.Jungle => 3.2f, _ => 4.5f };
        float SniperChargeDuration => Region == DungeonRegion.Desert ? 1.25f : 1.1f;

        float MoveSpeed => role switch
        {
            EnemyRole.Skirmisher => Region == DungeonRegion.Desert ? 5 : 4.6f,
            EnemyRole.Flanker => Region == DungeonRegion.Jungle ? 4.7f : 4.1f,
            EnemyRole.Sniper => 2.4f,
            EnemyRole.Shield => 2,
            _ => IsGunner ? 2.6f : 3
        };

        public void BuildShield(DungeonPalette palette, Material plateMaterial = null)
        {
            var plate = GameObject.CreatePrimitive(PrimitiveType.Cube);
            plate.name = "Iron Shield";
            plate.layer = gameObject.layer;
            shieldPlate = plate.transform;
            shieldPlate.SetParent(transform, false);
            // 걷는 동안 고개가 앞으로 내려와도 방패 윗부분과 겹치지 않게 가슴 아래에 둔다.
            shieldPlate.localPosition = new Vector3(0, .74f, .67f);
            shieldPlate.localScale = new Vector3(1.07f, .98f, .15f);
            plate.GetComponent<Renderer>().sharedMaterial = plateMaterial != null ? plateMaterial : palette.iron;
            foreach (float y in new[] { -.37f, .37f })
            {
                var band = GameObject.CreatePrimitive(PrimitiveType.Cube);
                band.name = "Shield Brace";
                band.layer = gameObject.layer;
                band.GetComponent<Collider>().enabled = false;
                Destroy(band.GetComponent<Collider>());
                band.transform.SetParent(shieldPlate, false);
                band.transform.localPosition = new Vector3(0, y, .55f);
                band.transform.localScale = new Vector3(.94f, .11f, .22f);
                band.GetComponent<Renderer>().sharedMaterial = palette.portalTrim;
            }
        }

        public bool BlocksShot(Collider hit, Vector3 source)
        {
            if (!HasShield || hit.transform != shieldPlate) return false;
            Vector3 direction = source - transform.position;
            direction.y = 0;
            if (Vector3.Dot(transform.forward, direction.normalized) < .74f) return false;
            if (playerTransform != null) Notice(playerTransform.position, true, true);
            return true;
        }

        public void SetEncounter(DungeonRoom room, float damageScale)
        {
            encounter = room;
            encounterDamageScale = damageScale;
            enemyWeapon.damage *= damageScale;
        }

        // 외형과 충돌체는 남겨 두고 멀리 있는 적의 연산만 중지
        public void SetSimulationActive(bool active)
        {
            if (isDead || SimulationActive == active) return;
            if (simulationAnimators == null)
            {
                simulationAnimators = GetComponentsInChildren<Animator>();
                simulationVisual = GetComponent<DungeonEnemyVisual>();
                foreach (var animator in simulationAnimators) if (animator.enabled) animator.Update(0);
            }
            SimulationActive = active;
            if (active)
            {
                if (agent != null) agent.enabled = true;
                foreach (var animator in simulationAnimators) animator.enabled = true;
                if (simulationVisual != null) simulationVisual.SetSimulationActive(true);
                if (enemyWeapon != null) enemyWeapon.enabled = true;
                enabled = true;
            }
            else
            {
                Stop();
                if (agent != null && agent.enabled) { if (agent.isOnNavMesh) agent.ResetPath(); agent.enabled = false; }
                if (simulationVisual != null) simulationVisual.SetSimulationActive(false);
                foreach (var animator in simulationAnimators) animator.enabled = false;
                if (enemyWeapon != null) enemyWeapon.enabled = false;
                enabled = false;
            }
        }

        public DamageTeam Team => DamageTeam.Enemy;
        void Update()
        {
            if (RogueliteGame.Instance != null && RogueliteGame.Instance.CinematicActive) { CancelAttack(); return; }
            SimulationTicks++;
            if (isDead || playerTransform == null || GameManager.Instance == null || GameManager.Instance.IsGameOver()
                || (encounter != null && !RogueliteGame.Instance.IsPlaying)) { Stop(); CancelAttack(); return; }
            if (blastMarker != null && blastStarted < 0 && Time.time >= blastFadeAt) blastMarker.enabled = false;
            if (blastStarted >= 0)
            {
                if (encounter != null && !encounter.CanAttackPlayer) CancelAttack();
                else UpdateAreaAttack();
                return;
            }
            if (encounter != null && agent.enabled && agent.isOnNavMesh && agent.velocity.sqrMagnitude > .45f)
            {
                stepTravel += agent.velocity.magnitude * Time.deltaTime;
                if (stepTravel >= 1.45f)
                {
                    stepTravel %= 1.45f;
                    DungeonAudio.Current?.PlayAt(DungeonSound.StepBone, transform.position, .35f, 16,
                        role == EnemyRole.Flanker ? 1.14f : .96f, 172);
                }
            }
            if (!alerted)
            {
                if (Time.time < nextPerceptionAt) { Patrol(); return; }
                nextPerceptionAt = Time.time + .12f;
                Vector3 toPlayer = playerTransform.position - transform.position; toPlayer.y = 0;
                bool facing = toPlayer.magnitude <= 4 || Vector3.Angle(transform.forward, toPlayer) <= 60;
                if ((encounter == null || encounter.CanNoticePlayer) && toPlayer.magnitude <= sightRange && facing && HasSight(transform.position + Vector3.up * 1.5f))
                    Notice(playerTransform.position, false, true);
                else { Patrol(); return; }
            }
            agent.speed = MoveSpeed;
            float distance = Vector3.Distance(transform.position, playerTransform.position);
            Transform muzzle = enemyWeapon != null && enemyWeapon.muzzlePoint != null ? enemyWeapon.muzzlePoint : transform;
            // 머리만 보이고 총구는 엄폐물에 가려진 경우에도 위치를 바꿈
            bool visible = distance <= sightRange && HasSight(muzzle.position);
            if (visible) { lastKnownPlayer = playerTransform.position; lastSeenAt = Time.time; }
            else if (Time.time - lastSeenAt > 5) { alerted = false; alignedSince = visibleSince = -1; CancelAttack(); Patrol(); return; }
            distance = Vector3.Distance(transform.position, TacticalTarget);
            MoveTactically(visible, distance);
            Vector3 horizontal = TacticalTarget - transform.position; horizontal.y = 0;
            if (HasShield) TurnShield(horizontal);
            else if (horizontal.sqrMagnitude > .001f)
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(horizontal), Time.deltaTime * rotationSpeed);
            if (!visible || enemyWeapon == null || (encounter != null && !encounter.CanAttackPlayer))
            { alignedSince = visibleSince = -1; CancelAttack(); return; }
            if (visibleSince < 0) visibleSince = Time.time;
            float targetAngle = Vector3.Angle(transform.forward, horizontal);
            if (HasShield && targetAngle > 25) { alignedSince = -1; CancelAttack(); return; }
            Vector3 direction = PlayerAimPoint - muzzle.position;
            if (direction.sqrMagnitude > .001f)
                enemyWeapon.transform.rotation = Quaternion.Slerp(enemyWeapon.transform.rotation, Quaternion.FromToRotation(muzzle.forward, direction.normalized) * enemyWeapon.transform.rotation, Time.deltaTime * rotationSpeed);
            float tolerance = aimToleranceDegrees + (IsGunner && remainingBurst > 0 ? 2 : 0);
            bool aligned = Vector3.Angle(muzzle.forward, direction) <= tolerance && targetAngle <= 12;
            if (!aligned) { alignedSince = -1; CancelAttack(); return; }
            if (alignedSince < 0) alignedSince = Time.time;
            if (Time.time < firstAttackAt || Time.time - visibleSince < .35f || Time.time - alignedSince < aimHoldTime) return;
            if (role == EnemyRole.Sniper) SniperAttack(muzzle);
            else if (AttackStyle == EnemyAttackStyle.Grenadier && distance is >= 4 and <= 21) BeginAreaAttack();
            else BurstAttack();
        }

        // 발견 전에도 움직이고 둘러봄. 플레이어 위치를 계속 따라보지는 않음
        void Patrol()
        {
            CurrentAction = role == EnemyRole.Sniper ? "경계" : "순찰";
            HideLaser(); alignedSince = visibleSince = -1;
            if (agent == null || !agent.enabled || !agent.isOnNavMesh) return;
            agent.speed = 1.6f;
            if (role == EnemyRole.Sniper) Stop();
            else if (Time.time >= nextPatrolAt)
            {
                nextPatrolAt = Time.time + Random.Range(2.5f, 4);
                Vector3 offset = Quaternion.Euler(0, homeYaw + Random.Range(-65, 65), 0) * Vector3.forward * 1.7f;
                MoveTo(Anchor + offset);
            }
            Vector3 look = agent.velocity.sqrMagnitude > .1f ? agent.velocity : Quaternion.Euler(0, homeYaw + Mathf.Sin(Time.time * .5f + Anchor.x) * 35, 0) * Vector3.forward;
            look.y = 0;
            if (look.sqrMagnitude > .01f)
            {
                var direction = Quaternion.LookRotation(look);
                transform.rotation = HasShield
                    ? Quaternion.RotateTowards(transform.rotation, direction, ShieldTurnSpeed * Time.deltaTime)
                    : Quaternion.Slerp(transform.rotation, direction, Time.deltaTime * 2);
            }
        }

        void TurnShield(Vector3 target)
        {
            // 잠깐 정한 방향을 지킨 뒤 다시 조준해 측면으로 돌 틈을 준다.
            if (Time.time >= nextShieldRetarget && target.sqrMagnitude > .001f)
            {
                shieldFacing = target;
                nextShieldRetarget = Time.time + ShieldRetargetInterval;
            }
            if (shieldFacing.sqrMagnitude > .001f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation,
                    Quaternion.LookRotation(shieldFacing), ShieldTurnSpeed * Time.deltaTime);
        }

        void Notice(Vector3 position, bool hit, bool share)
        {
            if (isDead) return;
            SetSimulationActive(true);
            bool wasAlerted = alerted;
            alerted = true; lastKnownPlayer = position; lastSeenAt = Time.time;
            if (!wasAlerted)
            {
                firstAttackAt = Time.time + (hit ? .25f : .85f);
                alignedSince = visibleSince = -1;
                nextMoveAt = nextShieldRetarget = 0;
            }
            else if (hit) firstAttackAt = Mathf.Min(firstAttackAt, Time.time + .25f);
            if (!wasAlerted && share && encounter != null) encounter.AlertNearby(this, position);
        }

        public void ReceiveAlert(Vector3 position) { if (encounter == null || encounter.CanFight) Notice(position, false, false); }
        public void HearGunfire(Vector3 position) { if (Vector3.Distance(transform.position, position) <= 22) Notice(position, false, true); }

        void MoveTactically(bool visible, float distance)
        {
            if (agent == null || !agent.enabled || !agent.isOnNavMesh) return;
            if (Time.time < evadeUntil) return;
            if (role == EnemyRole.Sniper)
            {
                CurrentAction = visible ? "고지대 조준" : "저격 위치 변경";
                if (visible) { Stop(); return; }
                if (Time.time >= nextSniperMove) { nextSniperMove = Time.time + 2.5f; MoveTo(BestPosition(true)); }
                return;
            }
            if (Time.time < nextMoveAt) return;
            nextMoveAt = Time.time + (role == EnemyRole.Skirmisher ? .75f
                : role == EnemyRole.Flanker && Region == DungeonRegion.Jungle ? .8f : 1.1f);
            Vector3 away = transform.position - TacticalTarget; away.y = 0; away.Normalize();
            Vector3 side = Vector3.Cross(Vector3.up, away) * strafeSign;
            if (HasShield)
            {
                CurrentAction = "방패 전진";
                if (visible && distance < 6) Stop();
                else MoveTo(TacticalTarget + away * 4.5f);
            }
            else if (role == EnemyRole.Skirmisher)
            {
                CurrentAction = Region == DungeonRegion.Desert ? "외곽 기동 사격" : "측면 이동 사격";
                if (Region == DungeonRegion.Desert && !visible && MoveTo(BestPosition(false, 20))) return;
                if (UnityEngine.Random.value < .4f) strafeSign *= -1;
                float close = Region == DungeonRegion.Desert ? 11 : 8;
                float far = Region == DungeonRegion.Desert ? 24 : 18;
                Vector3 spacing = distance < close ? away * 3 : distance > far ? -away * 4 : Vector3.zero;
                if (!MoveTo(transform.position + side * StrafeDistance + spacing))
                {
                    strafeSign = -strafeSign;
                    MoveTo(transform.position - side * StrafeDistance + spacing);
                }
            }
            else if (role == EnemyRole.Flanker)
            {
                CurrentAction = "측면 우회";
                bool narrow = Region == DungeonRegion.Jungle || encounter?.template == RoomTemplate.PillarCourt;
                float preferredRange = narrow ? 8 : 11;
                MoveTo(!visible || distance > preferredRange ? BestPosition(false, preferredRange)
                    : transform.position + side * (narrow ? 2.7f : 3.5f) - away * 1.5f);
                strafeSign *= -1;
            }
            else
            {
                CurrentAction = IsGunner ? "보루 엄호 사격" : "엄폐 지점 방어";
                if (!visible) MoveTo(BestPosition(false));
                else if (!IsGunner && distance < 7) MoveTo(transform.position + away * 3 + side * 2);
                else Stop();
            }
        }

        Vector3 BestPosition(bool upper, float groundRange = 12)
        {
            if (TacticalPoints.Length == 0) return Anchor;
            Transform best = TacticalPoints[0]; float bestScore = float.NegativeInfinity;
            foreach (var t in TacticalPoints)
            {
                float visibleScore = playerTransform != null && Time.time - lastSeenAt < 1 && HasSight(t.position + Vector3.up * 1.5f) ? 20 : 0;
                float travel = Vector3.Distance(t.position, transform.position);
                float score = visibleScore + (travel > 3 ? 7 : -10) - Mathf.Abs(Vector3.Distance(t.position, TacticalTarget) - (upper ? 22 : groundRange)) * .4f - travel * .15f;
                if (score > bestScore) { bestScore = score; best = t; }
            }
            return best.position;
        }
        bool MoveTo(Vector3 desired)
        {
            desired.x = Mathf.Clamp(desired.x, roomCenter.x - roomSize.x / 2 + 3, roomCenter.x + roomSize.x / 2 - 3);
            desired.z = Mathf.Clamp(desired.z, roomCenter.z - roomSize.y / 2 + 3, roomCenter.z + roomSize.y / 2 - 3);
            desired.y = Anchor.y;
            if (!NavMesh.SamplePosition(desired, out var hit, 2, NavMesh.AllAreas) || Mathf.Abs(hit.position.y - Anchor.y) > .8f) return false;
            agent.isStopped = false; ChosenDestination = hit.position; agent.SetDestination(hit.position);
            return true;
        }
        void Stop() { if (agent != null && agent.enabled && agent.isOnNavMesh) agent.isStopped = true; }

        void BurstAttack()
        {
            if (Time.time < nextBurstAt || Time.time < nextShotAt) return;
            if (remainingBurst == 0)
            {
                if (encounter != null && !encounter.TryBeginAttack(this, (BurstSize - 1) * enemyWeapon.fireRate + .35f, IsGunner)) return;
                remainingBurst = BurstSize;
                if (IsGunner) Stop();
            }
            if (IsGunner) CurrentAction = "기관총 연사";
            if (!enemyWeapon.Fire()) return;
            ShotsFired++;
            remainingBurst--; nextShotAt = Time.time + enemyWeapon.fireRate;
            if (remainingBurst == 0)
            {
                encounter?.EndAttack(this);
                nextBurstAt = Time.time + (IsGunner ? 4.05f : HasShield ? 4.1f
                    : role == EnemyRole.Skirmisher ? 3.3f : role == EnemyRole.Flanker ? 3.2f : 3) + Random.Range(0, .7f);
            }
        }
        void SniperAttack(Transform muzzle)
        {
            if (Time.time < nextBurstAt) { HideLaser(); return; }
            if (chargeStarted < 0)
            {
                if (encounter != null && !encounter.TryBeginAttack(this, SniperChargeDuration + .2f, true)) return;
                chargeStarted = Time.time;
                DungeonAudio.Current?.PlayAt(DungeonSound.SnipeWarning, muzzle.position, .66f, 70, 1, 62);
            }
            ShowLaser(muzzle);
            if (Time.time - chargeStarted < SniperChargeDuration) return;
            if (enemyWeapon.Fire())
            {
                ShotsFired++; nextBurstAt = Time.time + 4.5f + Random.Range(0, .7f);
                chargeStarted = -1; HideLaser(); encounter?.EndAttack(this);
            }
        }
        bool HasSight(Vector3 origin)
        {
            if (playerTransform == null) return false;
            SightChecks++;
            Vector3 target = PlayerAimPoint;
            var hits = sightHits;
            int count = Physics.RaycastNonAlloc(origin, (target - origin).normalized, hits, Vector3.Distance(origin, target), ~0, QueryTriggerInteraction.Ignore);
            if (count == hits.Length) { hits = Physics.RaycastAll(origin, (target - origin).normalized, Vector3.Distance(origin, target), ~0, QueryTriggerInteraction.Ignore); count = hits.Length; }
            float nearest = float.PositiveInfinity; bool playerHit = false;
            for (int i = 0; i < count; i++)
            {
                var hit = hits[i];
                if (hit.collider.GetComponentInParent<EnemyAI>() != null || hit.collider.GetComponentInParent<Projectile>() != null) continue;
                if (hit.distance < nearest) { nearest = hit.distance; playerHit = hit.collider.GetComponentInParent<PlayerController>() != null; }
            }
            return playerHit;
        }
        void ShowLaser(Transform muzzle)
        {
            if (laser == null)
            {
                var root = new GameObject("Sniper Aim Warning"); root.transform.SetParent(transform);
                laser = root.AddComponent<LineRenderer>(); laser.positionCount = 2; laser.useWorldSpace = true; laser.startWidth = laser.endWidth = .025f;
                laser.sharedMaterial = TelegraphMaterial;
            }
            laser.enabled = true;
            Color color = Color.Lerp(new Color(1, .55f, .15f, .5f), new Color(1, .08f, .04f, .9f), (Time.time - chargeStarted) / SniperChargeDuration);
            laser.startColor = laser.endColor = color;
            laser.SetPosition(0, muzzle.position); laser.SetPosition(1, PlayerAimPoint);
        }
        void HideLaser() { if (laser != null) laser.enabled = false; }

        public void TakeDamage(float damageAmount)
        {
            if (isDead) return;
            SetSimulationActive(true);
            if (role == EnemyRole.Skirmisher) { strafeSign = -strafeSign; nextMoveAt = 0; }

            currentHealth -= damageAmount;
            currentHealth = Mathf.Max(currentHealth, 0f);

            if (currentHealth <= 0f)
            {
                Die();
            }
            else
            {
                if (playerTransform == null) { var player = FindFirstObjectByType<PlayerController>(); playerTarget = player; if (player != null) playerTransform = player.transform; }
                if (playerTransform != null) Notice(playerTransform.position, true, true);
                if (!HasShield && isActiveAndEnabled && agent != null && agent.enabled && agent.isOnNavMesh)
                {
                    Vector3 away = transform.position - TacticalTarget; away.y = 0;
                    Vector3 side = Vector3.Cross(Vector3.up, away.normalized) * strafeSign;
                    agent.speed = role == EnemyRole.Sniper ? 2.4f : 4;
                    MoveTo(role == EnemyRole.Sniper ? BestPosition(true) : transform.position + side * 3);
                    evadeUntil = Time.time + .6f;
                }
            }
        }

        // 사망 처리
        private void Die()
        {
            isDead = true;
            if (shieldPlate != null) shieldPlate.GetComponent<Collider>().enabled = false;
            CancelAttack();
            DungeonAudio.Current?.PlayAt(DungeonSound.BonesFall, transform.position + Vector3.up * .65f, .56f, 29, 1, 125);
            
            if (agent != null)
            {
                if (agent.isActiveAndEnabled && agent.isOnNavMesh)
                {
                    agent.isStopped = true;
                }
                agent.enabled = false;
            }

            Collider col = GetComponent<Collider>();
            if (col != null)
            {
                col.enabled = false;
            }

            if (GameManager.Instance != null)
            {
                GameManager.Instance.AddScore(scoreValue);
            }

            SpawnDropItem();
            Died?.Invoke(this);
            StartCoroutine(PlayDeathAnimation());
        }

        // 설정된 확률에 따라 보급 아이템 생성
        private void SpawnDropItem()
        {
            if (Random.value > dropChance) return;

            if (supplyPickupPrefab != null)
            {
                Vector3 spawnPos = transform.position + Vector3.up * 0.5f;
                Instantiate(supplyPickupPrefab, spawnPos, Quaternion.identity);
            }
        }

        // 사망 애니메이션
        private System.Collections.IEnumerator PlayDeathAnimation()
        {
            float duration = 0.4f;
            float elapsed = 0f;

            Vector3 tipDirection = transform.forward;
            if (playerTransform != null)
            {
                tipDirection = (transform.position - playerTransform.position).normalized;
                tipDirection.y = 0;
            }
            if (tipDirection == Vector3.zero) tipDirection = Vector3.forward;

            Vector3 rotationAxis = Vector3.Cross(Vector3.up, tipDirection).normalized;
            if (rotationAxis == Vector3.zero) rotationAxis = Vector3.right;

            Quaternion startRotation = transform.rotation;
            Quaternion targetRotation = Quaternion.AngleAxis(90f, rotationAxis) * startRotation;

            while (elapsed < duration)
            {
                transform.rotation = Quaternion.Slerp(startRotation, targetRotation, elapsed / duration);
                elapsed += Time.deltaTime;
                yield return null;
            }
            transform.rotation = targetRotation;

            yield return new WaitForSeconds(0.2f);

            elapsed = 0f;
            float sinkDuration = 0.8f;
            Vector3 startPos = transform.position;
            Vector3 targetPos = startPos - Vector3.up * 2f;

            while (elapsed < sinkDuration)
            {
                transform.position = Vector3.Lerp(startPos, targetPos, elapsed / sinkDuration);
                elapsed += Time.deltaTime;
                yield return null;
            }

            Destroy(gameObject);
        }
    }
}
