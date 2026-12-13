using System.Collections;
using UnityEngine;
using UnityEngine.AI;

namespace FPSGame
{
    // 이동 → 예고 → 공격 → 회복. 큰 공격을 겹쳐 쓰지 않음
    public partial class BossBrain : MonoBehaviour
    {
        public NavMeshAgent agent;
        public BossHealth health;
        public WeaponController weapon;
        public BossEncounter Encounter { get; private set; }
        public string ActionName { get; private set; } = "등장";
        public bool PhaseTwo => health.Current <= health.Maximum * .5f;
        public int AttacksCompleted { get; private set; }
        public int ShotsFired { get; private set; }
        public bool CounterOpen { get; private set; }
        string counterReason;
        public bool AudioReady => weapon != null && weapon.audioSource != null && weapon.shotSound != null;
        public BossPattern CurrentPattern { get; private set; }
        public float FirstWarningTime { get; private set; }
        static readonly Quaternion CarryRotation = Quaternion.Euler(0, -90, 0);
        Transform weaponGrip;
        float weaponRecoil;
        bool aimingWeapon;
        Rigidbody playerBody;
        Light rimLight;
        NavMeshPath movementPath;
        BossPattern previousPattern;
        bool phaseTwoAnnounced;
        float fightStarted;
        float lastSound = -1, flashUntil, stepTravel;
        int specialAttacks;
        float recoveryScale;
        int RegularAttackIndex => AttacksCompleted - specialAttacks;
        bool SignatureDue => AttacksCompleted % 4 == 2;
        LineRenderer sight;
        Material sightMaterial;
        System.Random random;
        PlayerController Player => Encounter.Game.player;
        BossAttackPool Pool => Encounter.Pool;
        Vector3 Muzzle => weapon != null && weapon.muzzlePoint != null ? weapon.muzzlePoint.position : transform.position + Vector3.up * 2;
        public void Initialize(BossEncounter encounter)
        {
            Encounter = encounter; agent = GetComponent<NavMeshAgent>(); health = GetComponent<BossHealth>();
            float baseHealth = encounter.kind switch
            {
                BossKind.Enforcer => 1800,
                BossKind.Marksman => 1680,
                BossKind.Wyvern => 1780,
                BossKind.Colossus => 2150,
                BossKind.Mimic => 1820,
                BossKind.Anglerfish => 1770,
                BossKind.Twins => whiteTwin ? 825 : 975,
                BossKind.Ghost => 1750,
                BossKind.Tyrannosaur => 2750,
                _ => 1700
            };
            health.Initialize(encounter, baseHealth * ExpeditionBalance.BossHealth(encounter.Game.Depth));
            recoveryScale = ExpeditionBalance.BossRecovery(encounter.Game.Depth);
            random = new System.Random(encounter.generator.Layout.seed ^ 114);
            movementPath = new NavMeshPath();
            playerBody = Player.GetComponent<Rigidbody>();
            rimLight = new GameObject("Boss Rim Light").AddComponent<Light>();
            rimLight.transform.SetParent(transform, false);
            rimLight.transform.localPosition = new Vector3(0, 4, -2);
            rimLight.range = 13;
            rimLight.intensity = 3;
            rimLight.color = encounter.AccentColor;
            rimLight.shadows = LightShadows.None;
            if (agent != null)
            {
                agent.speed = 7;
                agent.acceleration = 30;
                agent.angularSpeed = 300;
                agent.stoppingDistance = .3f;
            }
            sight = new GameObject("Boss Aim Warning").AddComponent<LineRenderer>(); sight.transform.SetParent(transform);
            sightMaterial = new Material(Shader.Find("Sprites/Default")); sightMaterial.color = new Color(1, .16f, .07f);
            sight.sharedMaterial = sightMaterial; sight.positionCount = 2; sight.widthMultiplier = .055f; sight.enabled = false;
            if (weapon != null)
            {
                weapon.enabled = false;
                weapon.audioSource = weapon.GetComponent<AudioSource>();
                if (weapon.audioSource == null) weapon.audioSource = weapon.gameObject.AddComponent<AudioSource>();
                weapon.audioSource.playOnAwake = false; weapon.audioSource.spatialBlend = 1; weapon.audioSource.minDistance = 4; weapon.audioSource.maxDistance = 100;
                weapon.audioSource.rolloffMode = AudioRolloffMode.Linear;
                weapon.audioSource.dopplerLevel = 0;
                AttachWeaponToHand();
                if (weapon.muzzleFlashLight != null) weapon.muzzleFlashLight.enabled = false;
            }
        }

        void AttachWeaponToHand()
        {
            var animator = GetComponent<DungeonEnemyVisual>()?.animator;
            if (animator == null) return;
            foreach (var bone in animator.GetComponentsInChildren<Transform>(true))
            {
                if (bone.name != "handslot.r") continue;
                weaponGrip = new GameObject("Weapon Grip").transform;
                weaponGrip.SetParent(bone, false);
                weaponGrip.localRotation = CarryRotation;
                weapon.transform.SetParent(weaponGrip, true);
                weapon.transform.localRotation = Quaternion.identity;
                // 각 총 모델에서 손잡이 가운데를 오른손 슬롯에 맞춘다.
                Vector3 handle = Encounter.kind switch
                {
                    BossKind.Marksman => new Vector3(0, -.070f, -.070f),
                    BossKind.Bombardier => new Vector3(0, -.037f, -.025f),
                    _ => new Vector3(0, -.068f, -.041f)
                };
                weapon.transform.localPosition = -Vector3.Scale(handle, weapon.transform.localScale);
                return;
            }
        }

        void UpdateWeaponPose()
        {
            if (weaponGrip == null) return;
            weaponGrip.localRotation = CarryRotation;
            if (aimingWeapon)
            {
                Vector3 direction = lockedAim - Muzzle;
                if (direction.sqrMagnitude > .01f)
                    weaponGrip.rotation = Quaternion.LookRotation(direction, transform.up);
            }
            weaponGrip.localRotation *= Quaternion.Euler(-weaponRecoil, 0, 0);
        }

        void LateUpdate()
        {
            weaponRecoil = Mathf.MoveTowards(weaponRecoil, 0, 38 * Time.deltaTime);
            UpdateWeaponPose();
            if (aimingWeapon && sight != null && sight.enabled) sight.SetPosition(0, Muzzle);
        }

        void Update()
        {
            if (agent != null && agent.enabled && Encounter.kind != BossKind.Twins
                && agent.isOnNavMesh && agent.velocity.sqrMagnitude > 1)
            {
                stepTravel += agent.velocity.magnitude * Time.deltaTime;
                float stride = Encounter.State == BossEncounterState.Intro ? 3.65f : 3.05f;
                if (stepTravel >= stride)
                {
                    stepTravel %= stride;
                    Encounter.Game.Sound.PlayAt(DungeonSound.StepHeavy, transform.position, .53f, 55, .9f, 133);
                }
            }
            if (weapon == null) return;
            if (weapon.muzzleFlashLight != null) weapon.muzzleFlashLight.enabled = Time.time < flashUntil;
        }
        public void BeginFight()
        {
            health.Vulnerable = true;
            fightStarted = Time.time;
            FirstWarningTime = -1;
            if (Encounter.kind == BossKind.Twins) StartTwinNavigation();
            StartCoroutine(Encounter.kind switch
            {
                BossKind.Wyvern => FlyFight(),
                BossKind.Colossus => ColossusFight(),
                BossKind.Twins => FightAsTwin(),
                BossKind.Mimic or BossKind.Anglerfish or BossKind.Ghost or BossKind.Tyrannosaur => FightExpansion(),
                _ => Fight()
            });
        }

        public void StopFight()
        {
            StopAllCoroutines();
            StopFlames();
            flashUntil = 0;
            aimingWeapon = false;
            weaponRecoil = 0;
            CounterOpen = false;
            FinalStandActive = false;
            finaleInvulnerable = false;
            if (ghostDecoys != null) ShowGhostDecoys(false);
            if (ghostRenderers != null) foreach (var renderer in ghostRenderers) renderer.enabled = true;
            if (flightAnimation != null) flightAnimation.Stop();
            if (colossusChest != null) CloseColossusWeakPoints();
            if (weapon != null && weapon.muzzleFlashLight != null) weapon.muzzleFlashLight.enabled = false;
            if (sight != null)
            {
                sight.enabled = false;
                sight.positionCount = 2;
            }
            HideGatekeeperShield();
            twinRelayReady = false;
            ReleaseTwinRelay();
            StopMoving();
            if (Encounter.kind == BossKind.Twins && agent != null) agent.enabled = false;
            ActionName = "종료";
        }

        IEnumerator Fight()
        {
            ActionName = "전투 시작";
            yield return new WaitForSeconds(.48f);
            while (!health.Dead && Encounter.State == BossEncounterState.Fighting)
            {
                if (FinalStandDue) { yield return LastStand(); continue; }
                if (PhaseTwo && !phaseTwoAnnounced)
                {
                    phaseTwoAnnounced = true;
                    rimLight.intensity = 5;
                    Encounter.Game.Sound.Play(DungeonSound.BossPhase, .65f);
                    yield return Attack(SignaturePattern());
                }
                else if (SignatureDue)
                {
                    previousPattern = CurrentPattern;
                    counterReason = null;
                    StopMoving();
                    yield return FightSignature();
                    AttacksCompleted++;
                }
                else
                {
                    yield return Reposition(AttacksCompleted == 0);
                    yield return Attack(SelectPattern());
                }

                if (health.Dead || Encounter.State != BossEncounterState.Fighting) yield break;
                yield return Recover();
            }
        }

        IEnumerator Recover()
        {
            StopMoving();
            if (counterReason == null)
            {
                ActionName = "회복 중";
                yield return new WaitForSeconds((PhaseTwo ? .82f : 1.12f) * recoveryScale);
                yield break;
            }

            CounterOpen = true;
            ActionName = counterReason + " · 반격 피해 +35%";
            rimLight.color = new Color(1, .70f, .25f);
            rimLight.intensity = 7;
            if (Encounter.kind == BossKind.Marksman && !MoveAroundPlayer(21, 39, 8)) MoveAroundPlayer(21, -39, 8);
            yield return new WaitForSeconds(Mathf.Max(1.04f, (Encounter.kind == BossKind.Marksman ? 1.6f : 2) * recoveryScale));
            CounterOpen = false;
            rimLight.color = Encounter.AccentColor;
            rimLight.intensity = PhaseTwo ? 5 : 3;
        }

        IEnumerator Reposition(bool opening)
        {
            if (Encounter.kind == BossKind.Bombardier && opening) yield break;
            if (Encounter.kind == BossKind.Enforcer && DistanceToPlayer < 8 && HasShot()) yield break;

            ActionName = Encounter.kind == BossKind.Enforcer ? "거리 좁히는 중" : "사격 위치 변경";
            float range = Encounter.kind == BossKind.Enforcer ? 7 : Encounter.kind == BossKind.Marksman ? 23 : 25;
            float angle = (random.Next(2) == 0 ? -1 : 1) * (Encounter.kind == BossKind.Enforcer ? 12 : 52);
            float speed = Encounter.kind == BossKind.Enforcer ? 13 : Encounter.kind == BossKind.Marksman ? 10.5f : 8;
            if (!MoveAroundPlayer(range, angle, speed) && !MoveAroundPlayer(range, -angle, speed)) yield break;
            float window = opening ? .52f : (Encounter.kind == BossKind.Enforcer ? 1.12f : .85f) * recoveryScale;
            for (float elapsed = 0; elapsed < window; elapsed += Time.deltaTime)
            {
                if (!agent.pathPending && agent.remainingDistance < .6f) break;
                yield return null;
            }
            StopMoving();
        }

        bool MoveAroundPlayer(float range, float angle, float speed, bool faceMovement = true)
        {
            if (agent == null || !agent.isOnNavMesh) return false;
            Vector3 at = Ground(Player.transform.position);
            Vector3 away = Vector3.ProjectOnPlane(transform.position - at, Vector3.up).normalized;
            if (away.sqrMagnitude < .01f) away = Encounter.facing * Vector3.forward;
            Vector3 desired = at + Quaternion.AngleAxis(angle, Vector3.up) * away * range;
            var filter = new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = agent.areaMask };
            if (!NavMesh.SamplePosition(Ground(desired, clamp: true), out var destination, 3, filter)
                || !agent.CalculatePath(destination.position, movementPath) || movementPath.status != NavMeshPathStatus.PathComplete)
                return false;
            agent.speed = speed;
            agent.isStopped = false;
            agent.updateRotation = faceMovement;
            return agent.SetPath(movementPath);
        }

        void StopMoving()
        {
            if (agent == null || !agent.isOnNavMesh) return;
            agent.isStopped = true;
            agent.ResetPath();
            agent.updateRotation = true;
        }

        float DistanceToPlayer => Vector3.Distance(Ground(transform.position), Ground(Player.transform.position));

        Vector3 Ground(Vector3 point, bool clamp = false)
        {
            Vector3 local = Quaternion.Inverse(Encounter.facing) * (point - Encounter.transform.position);
            local.y = 0;
            if (clamp) { local.x = Mathf.Clamp(local.x, -36, 36); local.z = Mathf.Clamp(local.z, -36, 36); }
            return Encounter.Local(local);
        }

        bool HasShot()
        {
            if (!Physics.Linecast(Muzzle, Player.AimPoint, out var hit, 1, QueryTriggerInteraction.Ignore)) return true;
            return hit.collider.transform.IsChildOf(Player.transform) || hit.collider.transform.IsChildOf(transform);
        }

        void Face(Vector3 point)
        {
            Vector3 direction = point - transform.position;
            direction.y = 0;
            if (direction.sqrMagnitude > .01f) transform.rotation = Quaternion.LookRotation(direction);
        }

        void Warn(string title)
        {
            ActionName = title;
            if (FirstWarningTime < 0) FirstWarningTime = Time.time - fightStarted;
        }

        IEnumerator Aim(float duration, string title)
        {
            Warn(title);
            aimingWeapon = true;
            lockedAim = Player.AimPoint;
            bool sniper = CurrentPattern is BossPattern.Snipe or BossPattern.DoubleSnipe or BossPattern.MarksmanLastStand;
            Encounter.Game.Sound.PlayAt(sniper ? DungeonSound.SnipeWarning : DungeonSound.BossAim, Muzzle, .72f,
                92, sniper ? .92f : 1, 62);
            agent.updateRotation = false;
            sight.widthMultiplier = .065f;
            sight.enabled = true;
            for (float elapsed = 0; elapsed < duration; elapsed += Time.deltaTime)
            {
                if (elapsed < duration - .30f) lockedAim = Player.AimPoint;
                Face(lockedAim);
                sight.SetPosition(0, Muzzle);
                sight.SetPosition(1, lockedAim);
                yield return null;
            }
            sight.enabled = false;
            agent.updateRotation = true;
        }

        Vector3 lockedAim;
        void Fire(Vector3 aim, float damage, int attack, float yaw = 0, float speed = 25)
        {
            UpdateWeaponPose();
            Vector3 dir = Quaternion.AngleAxis(yaw, Vector3.up) * (aim - Muzzle).normalized;
            Pool.Shoot(Muzzle, dir, speed, damage, attack);
            ShotsFired++; ShotEffects();
        }
        void ShotEffects(bool lob = false)
        {
            if (Time.time - lastSound < .04f) return;
            lastSound = Time.time; flashUntil = Time.time + .06f;
            if (lob) Encounter.Game.Sound.PlayAt(DungeonSound.BossLob, Muzzle, .75f, 87, 1, 96);
            else if (AudioReady) weapon.audioSource.PlayOneShot(weapon.shotSound, .65f * RogueOptions.Effects);
            weaponRecoil = 5;
        }
        void OnDestroy()
        {
            if (sightMaterial != null) Destroy(sightMaterial);
            if (shieldMesh != null) Destroy(shieldMesh);
            if (colossusGlow != null) Destroy(colossusGlow);
            if (flameMaterial != null) Destroy(flameMaterial);
            if (flameTexture != null) Destroy(flameTexture);
        }
    }
}
