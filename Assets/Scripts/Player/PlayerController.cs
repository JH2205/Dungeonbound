using UnityEngine;
using UnityEngine.InputSystem;

namespace FPSGame
{
    // 플레이어 입력, 이동, 시점, 체력 처리
    [RequireComponent(typeof(Rigidbody), typeof(CapsuleCollider), typeof(PlayerInput))]
    public class PlayerController : MonoBehaviour, IDamageable
    {
        [Header("Movement")]
        public float walkSpeed = 6f;
        public float sprintSpeed = 10f;
        public float gravity = 9.81f;
        public float jumpHeight = 1.8f;
        public float acceleration = 60f;
        public float deceleration = 80f;
        [Range(0, 1)] public float airControl = .65f;
        public float groundProbeDistance = .12f;
        public float maxGroundAngle = 50f;
        public float jumpBufferTime = .12f;
        public float coyoteTime = .1f;
        public LayerMask groundLayers = ~0;

        [Header("Crouch and Dodge")]
        public float crouchSpeed = 3f;
        public float crouchHeight = 1.15f;
        public float dodgeHeight = 1.05f;
        public float dodgeSpeed = 12f;
        public float dodgeDuration = .48f;
        public float dodgeRecovery = .7f;
        public float postureCameraSpeed = 14f;

        [Header("Stamina")]
        public float maxStamina = 120f;
        public float dodgeStaminaCost = 22f;
        public float sprintStaminaPerSecond = 15f;
        public float staminaRecoveryPerSecond = 20f;
        public float staminaRecoveryDelay = 1.3f;
        public float sprintResumeStamina = 20f;

        [Header("Camera Look")]
        public Transform playerCamera;
        public float mouseSensitivity = .15f;
        public float gamepadLookSpeed = 180f;
        public float upperLookLimit = 80f;
        public float lowerLookLimit = -80f;

        [Header("Combat & Health")]
        public float maxHealth = 100f;
        public float currentHealth;
        public WeaponController currentWeapon;

        [Header("Input Setup")]
        [SerializeField] private PlayerInput playerInput;

        [Header("Audio Setup")]
        public AudioClip hurtSound;

        Rigidbody body;
        CapsuleCollider capsule;
        AudioSource playerAudioSource;
        readonly RaycastHit[] groundHits = new RaycastHit[16];
        readonly Collider[] standingHits = new Collider[32];
        Vector2 moveInput, lookInput;
        bool sprintHeld, crouchHeld, attackHeld, pointerLook, isDead, jumpConsumed, sprintExhausted;
        float pitch, yaw, jumpRequestedUntil = -1, lastGroundedTime = float.NegativeInfinity;
        float standingHeight, dodgeStartedAt, dodgeEndsAt, nextDodgeAt, dodgeRequestedUntil = -1, lastStaminaUse = float.NegativeInfinity;
        float lastDodgeMovementAt = float.NegativeInfinity;
        float hitMotionUntil, hitMotionSide;
        Vector3 audioStepOrigin;
        float stepDistance;
        bool hasStepOrigin, alternateStep;
        Vector3 standingCenter, standingCameraPosition, dodgeDirection;
        public Vector2 MoveInput => moveInput;
        public bool IsGrounded { get; private set; }
        public bool SprintHeld => sprintHeld;
        public bool IsDead => isDead;
        public DamageTeam Team => DamageTeam.Player;
        public bool IsCrouching { get; private set; }
        public bool IsDodging { get; private set; }
        public bool IsSprinting { get; private set; }
        internal bool IsEnteringQuickly => IsSprinting || IsDodging || Time.time - lastDodgeMovementAt <= .18f;
        public float CurrentStamina { get; private set; }
        public float DodgeCooldownRemaining => Mathf.Max(0, nextDodgeAt - Time.time);
        public Vector3 AimPoint => transform.TransformPoint(capsule.center + Vector3.up * capsule.height * .25f);
        bool CanControl => !isDead && GameManager.Instance != null && !GameManager.Instance.IsGameOver()
            && (RogueliteGame.Instance == null || !RogueliteGame.Instance.OverlayOpen && !RogueliteGame.Instance.CinematicActive);

        void Awake()
        {
            body = GetComponent<Rigidbody>();
            capsule = GetComponent<CapsuleCollider>();
            playerInput = GetComponent<PlayerInput>();
            currentHealth = maxHealth;
            CurrentStamina = maxStamina;
            standingHeight = capsule.height; standingCenter = capsule.center;
            if (playerCamera != null) standingCameraPosition = playerCamera.localPosition;
            yaw = transform.eulerAngles.y;
            if (playerCamera != null) pitch = Mathf.DeltaAngle(0, playerCamera.localEulerAngles.x);
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        void Start()
        {
            playerAudioSource = GetComponent<AudioSource>();
            if (playerAudioSource == null) playerAudioSource = gameObject.AddComponent<AudioSource>();
            playerAudioSource.playOnAwake = false;
            playerAudioSource.spatialBlend = 0;
            if (GameManager.Instance != null) GameManager.Instance.UpdateHealthUI(currentHealth, maxHealth);
        }

        // PlayerInput에서 받은 입력값을 저장
        public void OnMove(InputValue value) { moveInput = Vector2.ClampMagnitude(value.Get<Vector2>(), 1); }
        public void OnSprint(InputValue value) { sprintHeld = value.isPressed; }
        public void OnCrouch(InputValue value) { crouchHeld = value.isPressed; }
        public void OnDodge(InputValue value) { if (value.isPressed && CanControl) dodgeRequestedUntil = Time.time + .12f; }
        public void OnAttack(InputValue value) { attackHeld = value.isPressed; }
        public void OnJump(InputValue value)
        {
            // 착지 직전에 누른 점프도 잠깐 기억
            if (value.isPressed && CanControl && !IsDodging && !IsCrouching) jumpRequestedUntil = Time.time + jumpBufferTime;
        }
        public void OnLook(InputValue value)
        {
            lookInput = value.Get<Vector2>();
            pointerLook = playerInput.actions.FindAction("Player/Look")?.activeControl?.device is Pointer;
        }

        void OnDisable()
        {
            ClearControls();
        }

        void Update()
        {
            if (!CanControl) { lookInput = Vector2.zero; return; }
            if (Time.timeSinceLevelLoad > .2f)
            {
                // 마우스는 이동량, 패드는 스틱을 기울인 시간으로 회전
                var delta = lookInput * (pointerLook ? mouseSensitivity * RogueOptions.Sensitivity : gamepadLookSpeed * Time.deltaTime);
                yaw += delta.x;
                pitch = Mathf.Clamp(pitch - delta.y, lowerLookLimit, upperLookLimit);
            }
            if (pointerLook) lookInput = Vector2.zero;
            ApplyCameraRotation();
            // 누르고 있는 동안 발사 시도. 발사 간격은 무기에서 확인
            if (attackHeld)
            {
                var weapon = WeaponManager.Instance != null ? WeaponManager.Instance.GetCurrentWeapon() : currentWeapon;
                if (weapon != null) weapon.Fire();
            }
        }

        void LateUpdate()
        {
            // 물리 위치 보간 뒤에도 카메라 방향을 맞춤
            if (CanControl)
            {
                UpdateCameraPosture();
                ApplyCameraRotation();
            }
        }
        void ApplyCameraRotation()
        {
            float tilt = IsDodging ? Mathf.Sin(Mathf.Clamp01((Time.time - dodgeStartedAt) / dodgeDuration) * Mathf.PI) * -7 * Vector3.Dot(dodgeDirection, Quaternion.Euler(0, yaw, 0) * Vector3.right) : 0;
            float impact = Mathf.Clamp01((hitMotionUntil - Time.time) / .21f);
            if (playerCamera != null) playerCamera.rotation = Quaternion.Euler(pitch + .8f * impact * RogueOptions.Motion, yaw,
                (tilt + hitMotionSide * 2.6f * impact) * RogueOptions.Motion);
        }

        void UpdateCameraPosture()
        {
            if (playerCamera == null) return;
            Vector3 desired = standingCameraPosition - Vector3.up * (standingHeight - capsule.height);
            playerCamera.localPosition = Vector3.Lerp(playerCamera.localPosition, desired, 1 - Mathf.Exp(-postureCameraSpeed * Time.deltaTime));
        }

        // 일정한 물리 주기마다 이동 속도와 점프, 중력을 적용
        void FixedUpdate()
        {
            if (!CanControl) { IsSprinting = false; return; }
            var velocity = body.linearVelocity;
            float previousVerticalSpeed = velocity.y;
            float lastGroundContact = lastGroundedTime;
            bool wasCrouching = IsCrouching;
            bool wasGrounded = IsGrounded;
            // 경사로를 오를 때의 위쪽 속도는 점프로 취급하지 않음
            RaycastHit ground = default;
            IsGrounded = (velocity.y <= .1f || !jumpConsumed) && ProbeGround(out ground);
            if (IsGrounded) { lastGroundedTime = Time.time; jumpConsumed = false; }

            bool wasDodging = IsDodging;
            if (IsDodging && (Time.time >= dodgeEndsAt || Time.time - lastGroundedTime > coyoteTime)) IsDodging = false;
            if (dodgeRequestedUntil >= Time.time)
            {
                dodgeRequestedUntil = -1;
                if (!IsDodging && IsGrounded && Time.time >= nextDodgeAt && CurrentStamina >= dodgeStaminaCost)
                {
                    Vector3 inputDirection = moveInput.sqrMagnitude > .01f ? new Vector3(moveInput.x, 0, moveInput.y).normalized : Vector3.forward;
                    dodgeDirection = Quaternion.Euler(0, yaw, 0) * inputDirection;
                    IsDodging = true; dodgeStartedAt = Time.time; dodgeEndsAt = Time.time + dodgeDuration;
                    nextDodgeAt = dodgeEndsAt + dodgeRecovery; jumpRequestedUntil = -1;
                    SpendStamina(dodgeStaminaCost);
                }
            }
            UpdateColliderPosture();
            if (!wasDodging && !IsDodging && wasCrouching != IsCrouching)
                DungeonAudio.Current?.Play(DungeonSound.Stance, .34f);

            if (sprintExhausted && CurrentStamina >= sprintResumeStamina) sprintExhausted = false;
            IsSprinting = sprintHeld && moveInput.sqrMagnitude > .01f && IsGrounded && !IsCrouching && !IsDodging && !sprintExhausted && CurrentStamina > 0;
            if (IsSprinting)
            {
                SpendStamina(sprintStaminaPerSecond * Time.fixedDeltaTime);
                if (CurrentStamina <= .001f) { sprintExhausted = true; IsSprinting = false; }
            }
            else if (!IsDodging && Time.time - lastStaminaUse >= staminaRecoveryDelay)
                CurrentStamina = Mathf.Min(maxStamina, CurrentStamina + staminaRecoveryPerSecond * Time.fixedDeltaTime);

            // 바라보는 방향을 기준으로 이동하고 가속·감속 적용
            var facing = Quaternion.Euler(0, yaw, 0);
            float speed = IsCrouching ? crouchSpeed : IsSprinting ? sprintSpeed : walkSpeed;
            var desired = facing * new Vector3(moveInput.x, 0, moveInput.y) * speed;
            var horizontal = new Vector3(velocity.x, 0, velocity.z);
            float rate = moveInput.sqrMagnitude > .001f ? acceleration : deceleration;
            if (!IsGrounded) rate *= airControl;
            horizontal = Vector3.MoveTowards(horizontal, desired, rate * Time.fixedDeltaTime);
            if (IsDodging)
            {
                float progress = Mathf.Clamp01((Time.time - dodgeStartedAt) / dodgeDuration);
                float rollSpeed = Mathf.Lerp(dodgeSpeed, dodgeSpeed * .55f, progress);
                // 충돌체를 유지한 채 이동. 바로 앞 벽을 만나면 회피를 끝냄
                bool blocked = false;
                float feet = capsule.bounds.min.y;
                foreach (var hit in body.SweepTestAll(dodgeDirection, rollSpeed * Time.fixedDeltaTime + .06f, QueryTriggerInteraction.Ignore))
                    // 같은 높이의 타일을 지나갈 때 바닥의 옆면은 건너뛴다.
                    if (hit.normal.y < .6f && hit.collider.bounds.max.y > feet + .045f) { blocked = true; break; }
                if (blocked) { IsDodging = false; horizontal = Vector3.zero; }
                else
                {
                    if (!wasDodging) DungeonAudio.Current?.Play(DungeonSound.Dodge, .36f);
                    horizontal = dodgeDirection * rollSpeed;
                    lastDodgeMovementAt = Time.time;
                }
            }
            if (wasDodging && !IsDodging && Time.time - lastDodgeMovementAt <= .18f)
                RogueliteGame.Instance?.ArmDodgeRound();
            velocity.x = horizontal.x;
            velocity.z = horizontal.z;

            // 땅에서 막 벗어난 직후에도 점프 허용. 공중 연속 점프는 막음
            if (!IsCrouching && !IsDodging && !jumpConsumed && jumpRequestedUntil >= Time.time && Time.time - lastGroundedTime <= coyoteTime)
            {
                velocity.y = Mathf.Sqrt(2 * gravity * jumpHeight);
                jumpRequestedUntil = -1;
                lastGroundedTime = float.NegativeInfinity;
                jumpConsumed = true;
                IsGrounded = false;
                DungeonAudio.Current?.Play(DungeonSound.Jump, .46f);
            }
            else if (IsGrounded)
            {
                // 수평 입력이 경사면과 나란히 움직이도록 높이 변화량도 계산한다.
                float slopeSpeed = -Vector3.Dot(horizontal, ground.normal) / ground.normal.y;
                velocity.y = slopeSpeed - .4f;
            }
            else if (wasGrounded && !jumpConsumed && velocity.y > 0)
            {
                // 경사로를 벗어날 때 직전 오르막의 상승 속도가 점프처럼 남지 않게 한다.
                velocity.y = 0;
            }
            PlayGroundSounds(lastGroundContact, previousVerticalSpeed);
            body.linearVelocity = velocity;
            body.AddForce(Vector3.down * gravity, ForceMode.Acceleration);
            body.MoveRotation(facing);
        }

        void PlayGroundSounds(float lastGroundContact, float verticalSpeed)
        {
            var sound = DungeonAudio.Current;
            if (sound == null) return;
            Vector3 position = body.position;
            Vector3 travel = position - audioStepOrigin;
            travel.y = 0;
            audioStepOrigin = position;
            if (IsGrounded && Time.time - lastGroundContact > .14f && verticalSpeed < -1)
            {
                hasStepOrigin = true;
                stepDistance = 0;
                sound.Play(DungeonSound.Land, Mathf.Lerp(.27f, .49f, Mathf.InverseLerp(1, 14, -verticalSpeed)));
                return;
            }
            if (!IsGrounded || IsDodging || !hasStepOrigin)
            {
                stepDistance = 0;
                hasStepOrigin = IsGrounded;
                return;
            }
            stepDistance += travel.magnitude;
            float stride = IsSprinting ? 2.12f : IsCrouching ? 1.3f : 1.68f;
            if (stepDistance < stride) return;
            stepDistance %= stride;
            alternateStep = !alternateStep;
            sound.Play(alternateStep ? DungeonSound.StepStoneA : DungeonSound.StepStoneB, IsSprinting ? .22f : IsCrouching ? .075f : .14f);
        }

        void SpendStamina(float amount)
        {
            CurrentStamina = Mathf.Max(0, CurrentStamina - amount);
            lastStaminaUse = Time.time;
            if (CurrentStamina <= .001f) sprintExhausted = true;
        }

        void UpdateColliderPosture()
        {
            bool low = crouchHeld || IsDodging;
            if (!low && IsCrouching && !CanStand()) low = true;
            IsCrouching = low;
            float height = low ? (IsDodging ? dodgeHeight : crouchHeight) : standingHeight;
            capsule.height = Mathf.Max(capsule.radius * 2 + .02f, height);
            capsule.center = standingCenter - Vector3.up * (standingHeight - capsule.height) * .5f;
        }

        bool CanStand()
        {
            Vector3 scale = transform.lossyScale;
            float radius = Mathf.Max(.05f, capsule.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z)) - .02f);
            float half = Mathf.Max(standingHeight * Mathf.Abs(scale.y) / 2 - radius, 0);
            Vector3 center = transform.TransformPoint(standingCenter) + Vector3.up * .02f;
            int count = Physics.OverlapCapsuleNonAlloc(center + Vector3.up * half, center - Vector3.up * half, radius, standingHits, groundLayers, QueryTriggerInteraction.Ignore);
            if (count == standingHits.Length) return false;
            for (int i = 0; i < count; i++) if (standingHits[i].attachedRigidbody != body && !standingHits[i].transform.IsChildOf(transform)) return false;
            return true;
        }

        // 발밑을 구 모양으로 검사하고, 너무 가파른 면은 지면에서 제외
        bool ProbeGround(out RaycastHit nearest)
        {
            nearest = default;
            var scale = transform.lossyScale;
            float radius = capsule.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z)) * .95f;
            float halfHeight = Mathf.Max(capsule.height * Mathf.Abs(scale.y) * .5f, radius);
            var origin = transform.TransformPoint(capsule.center) - Vector3.up * (halfHeight - radius) + Vector3.up * .05f;
            int count = Physics.SphereCastNonAlloc(origin, radius, Vector3.down, groundHits, groundProbeDistance + .05f, groundLayers, QueryTriggerInteraction.Ignore);
            float minimumNormalY = Mathf.Cos(maxGroundAngle * Mathf.Deg2Rad);
            float distance = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                var hit = groundHits[i];
                if (hit.rigidbody == body || hit.normal.y < minimumNormalY || hit.distance >= distance) continue;
                nearest = hit;
                distance = hit.distance;
            }
            return nearest.collider != null;
        }

        // 피격음과 체력 UI 갱신, 체력이 없으면 사망
        public void TakeDamage(float damageAmount) => ReceiveDamage(damageAmount, null);
        public void TakeDamage(float damageAmount, Vector3 from) => ReceiveDamage(damageAmount, from);

        void ReceiveDamage(float damageAmount, Vector3? from)
        {
            var expedition = RogueliteGame.Instance;
            if (damageAmount <= 0 || isDead || expedition?.CinematicActive == true) return;
            currentHealth = Mathf.Max(0, currentHealth - damageAmount * (expedition?.DamageTakenMultiplier ?? 1));
            hitMotionUntil = Time.time + .21f;
            hitMotionSide = 0;
            if (from.HasValue)
            {
                Vector3 displacement = Vector3.ProjectOnPlane(from.Value - transform.position, Vector3.up);
                if (displacement.sqrMagnitude > .04f)
                {
                    hitMotionSide = Vector3.Dot(transform.right, displacement.normalized);
                    expedition?.ui?.ShowDamageDirection(displacement.normalized);
                }
            }
            if (DungeonAudio.Current is DungeonAudio sound) sound.Hurt();
            else if (playerAudioSource != null && hurtSound != null) playerAudioSource.PlayOneShot(hurtSound);
            if (GameManager.Instance != null)
            {
                GameManager.Instance.TriggerDamageFlash();
                GameManager.Instance.UpdateHealthUI(currentHealth, maxHealth);
            }
            if (currentHealth <= 0) Die();
        }
        // 조작을 멈추고 GameManager에 게임오버 요청
        void Die()
        {
            isDead = true;
            ClearControls();
            body.linearVelocity = Vector3.zero;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            if (GameManager.Instance != null) GameManager.Instance.OnPlayerDeath();
        }
        // 메뉴를 닫거나 장소를 바꿀 때 이전 입력을 비움
        public void ClearControls()
        {
            moveInput = lookInput = Vector2.zero;
            attackHeld = sprintHeld = crouchHeld = false;
            jumpRequestedUntil = dodgeRequestedUntil = -1;
            IsDodging = IsSprinting = false;
            lastDodgeMovementAt = float.NegativeInfinity;
            hasStepOrigin = false;
            stepDistance = 0;
            if (body != null) { var velocity = body.linearVelocity; velocity.x = velocity.z = 0; body.linearVelocity = velocity; }
        }

        public void FaceArena(float direction)
        {
            yaw = direction; pitch = 0;
            body.rotation = Quaternion.Euler(0, yaw, 0); transform.rotation = body.rotation;
            ApplyCameraRotation();
        }

        public void ResetForExpedition(Vector3 position, float direction, bool refillVitals = true)
        {
            ClearControls();
            isDead = false;
            jumpConsumed = false;
            lastGroundedTime = float.NegativeInfinity;
            if (refillVitals)
            {
                currentHealth = maxHealth;
                CurrentStamina = maxStamina;
                sprintExhausted = false;
                lastStaminaUse = float.NegativeInfinity;
            }
            nextDodgeAt = 0; IsCrouching = IsDodging = IsSprinting = false;
            hitMotionUntil = 0;
            RogueliteGame.Instance?.ui?.ClearDamageDirection();
            capsule.height = standingHeight; capsule.center = standingCenter;
            if (playerCamera != null) playerCamera.localPosition = standingCameraPosition;
            yaw = direction;
            pitch = 0;
            body.linearVelocity = body.angularVelocity = Vector3.zero;
            body.position = position;
            body.rotation = Quaternion.Euler(0, yaw, 0);
            transform.SetPositionAndRotation(position, body.rotation);
            Physics.SyncTransforms();
            ApplyCameraRotation();
            GameManager.Instance.UpdateHealthUI(currentHealth, maxHealth);
        }

        // 최대 체력을 넘지 않게 회복
        public void RestoreHealth(float amount)
        {
            if (isDead || (RogueliteGame.Instance != null && RogueliteGame.Instance.CinematicActive)) return;
            currentHealth = Mathf.Min(maxHealth, currentHealth + amount);
            if (GameManager.Instance != null) GameManager.Instance.UpdateHealthUI(currentHealth, maxHealth);
        }

        public void RestoreStamina(float amount)
        {
            if (isDead || amount <= 0) return;
            CurrentStamina = Mathf.Min(maxStamina, CurrentStamina + amount);
            if (CurrentStamina >= sprintResumeStamina) sprintExhausted = false;
        }
    }
}
