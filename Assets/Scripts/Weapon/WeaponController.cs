using System.Collections;
using UnityEngine;

namespace FPSGame
{
    // 무기별 발사 판정, 탄약, 재장전, 반동과 발사 효과 처리
    public class WeaponController : MonoBehaviour
    {
        [Header("Weapon Stats")]
        public float damage = 25f;
        public float fireRate = 0.15f;
        public float range = 100f;
        public bool isPlayerWeapon = true;

        [Header("Projectile Setup")]
        public bool useProjectiles = false;
        public float projectileSpeed = 15f;

        [Header("Spread & Shotgun Settings")]
        public int pelletsCount = 1;
        public float spreadAngle = 0f;

        [Header("Ammo Settings")]
        public int magazineSize = 12;
        public int currentClip;
        public int maxReserveAmmo = 60;
        public int currentReserve;
        public float reloadTime = 1.5f;

        [Header("Effects References")]
        public Transform muzzlePoint;
        public LineRenderer tracerPrefab;
        public GameObject hitImpactPrefab;
        public Light muzzleFlashLight;
        public ParticleSystem muzzleFlashParticles;

        [Header("Recoil Visuals")]
        public Transform weaponHolder;
        public float recoilAmount = 0.05f;
        public float recoilRecoverSpeed = 5f;

        [Header("Audio Setup")]
        public AudioSource audioSource;
        public AudioClip shotSound;
        public AudioClip hitSound;
        public AudioClip reloadSound;
        [Range(0f, 1f)]
        public float shotVolume = 1.0f;
        [Range(0f, 2f)]
        public float hitVolume = 0.6f;

        private float nextTimeToFire = 0f;
        private float nextDryClick;
        private float muzzleFlashEndsAt;
        private Vector3 originalWeaponPosition;
        private bool isReloading = false;
        private bool pickupRefillPending;
        private Coroutine reloadRoutine;
        private bool poseCached;
        readonly RaycastHit[] shotHits = new RaycastHit[24];
        static readonly RaycastHit[] grazeHits = new RaycastHit[32];

        void Awake()
        {
            CachePose();
            currentClip = magazineSize;
            currentReserve = maxReserveAmmo;
        }

        void Start()
        {
            CachePose();

            if (muzzleFlashLight != null)
            {
                muzzleFlashLight.enabled = false;
            }

            audioSource = GetComponent<AudioSource>();
            if (audioSource == null)
            {
                audioSource = gameObject.AddComponent<AudioSource>();
            }
            if (audioSource != null)
            {
                audioSource.playOnAwake = false;
                audioSource.spatialBlend = isPlayerWeapon ? 0f : 1f;
                audioSource.minDistance = 2f;
                audioSource.maxDistance = 40f;
                if (!isPlayerWeapon && RogueliteGame.Instance != null)
                {
                    audioSource.dopplerLevel = 0;
                    audioSource.rolloffMode = AudioRolloffMode.Linear;
                    audioSource.maxDistance = GetComponentInParent<EnemyAI>()?.role == EnemyRole.Sniper ? 68 : 49;
                }
            }
        }

        void OnDisable()
        {
            ApplyPickupRefill();
            isReloading = false;
            if (muzzleFlashLight != null) muzzleFlashLight.enabled = false;
            if (reloadRoutine != null) StopCoroutine(reloadRoutine);
            reloadRoutine = null;
            if (weaponHolder != null)
            {
                weaponHolder.localPosition = originalWeaponPosition;
                weaponHolder.localRotation = Quaternion.identity;
            }
        }

        // 반동 복귀
        void Update()
        {
            if (muzzleFlashLight != null && muzzleFlashLight.enabled && Time.time >= muzzleFlashEndsAt)
                muzzleFlashLight.enabled = false;
            if (weaponHolder != null && !isReloading && weaponHolder.localPosition != originalWeaponPosition)
            {
                weaponHolder.localPosition = Vector3.Lerp(weaponHolder.localPosition, originalWeaponPosition, Time.deltaTime * recoilRecoverSpeed);
            }
        }

        // 탄약과 발사 간격을 확인하고, 레이캐스트 또는 발사체로 공격
        public bool Fire()
        {
            if (isPlayerWeapon && RogueliteGame.Instance != null && !RogueliteGame.Instance.CanShoot) return false;
            if (isPlayerWeapon)
            {
                if (isReloading)
                    return false;

                if (currentClip <= 0)
                {
                    if (currentReserve == 0 && Time.time >= nextDryClick)
                    {
                        nextDryClick = Time.time + .43f;
                        DungeonAudio.Current?.Play(DungeonSound.Dry, .55f);
                    }
                    Reload();
                    return false;
                }
            }

            if (Time.time < nextTimeToFire)
                return false;

            var expedition = isPlayerWeapon ? RogueliteGame.Instance : null;
            var mod = expedition != null ? expedition.ActiveModification(this) : WeaponModification.Standard;
            nextTimeToFire = Time.time + fireRate * WeaponModifications.ShotIntervalScale(mod);

            if (isPlayerWeapon)
            {
                currentClip--;
                if (WeaponManager.Instance != null)
                {
                    WeaponManager.Instance.UpdateAmmoUI();
                }
            }

            PlayMuzzleFlash();
            ApplyRecoil();

            if (audioSource != null && shotSound != null)
            {
                float mix = DungeonAudio.Current == null ? 1 : isPlayerWeapon ? .65f : .72f;
                audioSource.PlayOneShot(shotSound, shotVolume * mix * RogueOptions.Effects);
            }

            // 플레이어는 카메라 방향, 적은 무기가 향한 방향으로 발사
            Vector3 rayOrigin = transform.position;
            Vector3 rayDirection = transform.forward;
            
            if (isPlayerWeapon && Camera.main != null)
            {
                rayOrigin = Camera.main.transform.position;
                rayDirection = Camera.main.transform.forward;
            }
            else
            {
                rayOrigin = muzzlePoint != null ? muzzlePoint.position : transform.position;
                rayDirection = muzzlePoint != null ? muzzlePoint.forward : transform.forward;
            }

            if (expedition != null) expedition.ReportPlayerShot(rayOrigin);
            float shotDamage = damage * WeaponModifications.ShotDamageScale(mod) * (expedition != null ? expedition.ConsumeShotBonus(mod) : 1);
            float weakPointMultiplier = expedition != null ? expedition.WeakPointMultiplier(this, mod) : 1;
            float shotSpread = mod == WeaponModification.FocusedChoke ? spreadAngle * .65f : spreadAngle;

            var sound = DungeonAudio.Current;
            bool hitAnyEnemy = false;
            bool hitWeakPoint = false;
            bool armoredImpact = false;
            Vector3 enemyImpact = default;
            Vector3? surfaceImpact = null, shieldImpact = null;

            if (useProjectiles)
            {
                for (int i = 0; i < pelletsCount; i++)
                {
                    Vector3 spreadDir = GetDirectionWithSpread(rayDirection, shotSpread);
                    LaunchProjectile(rayOrigin, spreadDir, shotDamage, weakPointMultiplier);
                }
            }
            else
            {
                // 자신을 제외한 첫 충돌 대상을 거리순으로 확인
                for (int i = 0; i < pelletsCount; i++)
                {
                    Vector3 spreadDir = GetDirectionWithSpread(rayDirection, shotSpread);
                    Vector3 targetPoint = rayOrigin + spreadDir * range;

                    bool hitValid = FindShotHit(rayOrigin, spreadDir, range, out var validHit);
                    RaycastHit graze = default;
                    bool grazed = isPlayerWeapon && (!hitValid || DamageTargets.Find(validHit.collider) == null)
                        && FindGraze(rayOrigin, spreadDir, hitValid ? validHit.distance : range, out graze);
                    if (grazed)
                    {
                        validHit = graze;
                        hitValid = true;
                    }

                    if (hitValid)
                    {
                        targetPoint = validHit.point;
                        var target = DamageTargets.Find(validHit.collider);
                        if (target == null && !surfaceImpact.HasValue) surfaceImpact = targetPoint;

                        if (isPlayerWeapon)
                        {
                            if (DamageTargets.IsProtected(target) || (target is EnemyAI guard && guard.BlocksShot(validHit.collider, rayOrigin)))
                            {
                                shieldImpact ??= targetPoint;
                            }
                            else if (target != null && target.Team == DamageTeam.Enemy)
                            {
                                bool weak = target is ColossusHitZone zone ? zone.IsExposed
                                    : !grazed && weakPointMultiplier > 1 && DamageTargets.IsWeakPoint(validHit.collider, validHit.point);
                                if (!hitAnyEnemy || weak && !hitWeakPoint)
                                {
                                    enemyImpact = targetPoint;
                                    armoredImpact = DamageTargets.IsArmored(target);
                                }
                                target.TakeDamage(shotDamage * (weak ? weakPointMultiplier : 1));
                                hitAnyEnemy = true;
                                hitWeakPoint |= weak;
                            }
                        }
                        else
                        {
                            PlayerController player = validHit.collider.GetComponentInParent<PlayerController>();
                            if (player != null)
                            {
                                player.TakeDamage(damage, rayOrigin);
                            }
                        }

                        SpawnHitImpact(validHit);
                    }

                    SpawnTracer(targetPoint);
                }
            }

            // 산탄도 한 발에 명중음 한 번. 여러 명중 중 약점 소리를 우선한다.
            if (isPlayerWeapon && hitAnyEnemy)
            {
                if (sound != null) sound.EnemyImpact(enemyImpact, hitWeakPoint, armoredImpact);
                else if (hitSound != null && audioSource != null)
                {
                    audioSource.PlayOneShot(hitSound, hitVolume * RogueOptions.Effects);
                }
                if (GameManager.Instance != null)
                {
                    GameManager.Instance.TriggerHitmarker(hitWeakPoint);
                }
            }
            else if (shieldImpact.HasValue) sound?.EnemyImpact(shieldImpact.Value, false, true);
            else if (surfaceImpact.HasValue) sound?.SurfaceImpact(surfaceImpact.Value);

            return true;
        }

        public void Reload()
        {
            if (isPlayerWeapon && RogueliteGame.Instance != null && RogueliteGame.Instance.CinematicActive) return;
            if (isReloading || currentClip >= magazineSize || currentReserve <= 0)
                return;

            reloadRoutine = StartCoroutine(ReloadCoroutine());
        }

        // 무기를 움직이며 재장전하고, 완료되면 예비 탄약을 탄창에 채움
        private IEnumerator ReloadCoroutine()
        {
            isReloading = true;
            var sound = isPlayerWeapon ? DungeonAudio.Current : null;
            if (sound != null) sound.Play(DungeonSound.ReloadOut, .52f);
            else if (audioSource != null && reloadSound != null)
            {
                audioSource.PlayOneShot(reloadSound, RogueOptions.Effects);
            }
            
            if (WeaponManager.Instance != null && isPlayerWeapon)
            {
                WeaponManager.Instance.ResetZoom();
                WeaponManager.Instance.UpdateAmmoUI();
            }

            Vector3 startPos = originalWeaponPosition;
            float elapsed = 0f;
            var expedition = isPlayerWeapon ? RogueliteGame.Instance : null;
            var mod = expedition != null ? expedition.ActiveModification(this) : WeaponModification.Standard;
            float duration = reloadTime * WeaponModifications.ReloadScale(mod) * (expedition != null ? expedition.ReloadDurationMultiplier : 1);
            bool inserted = false;

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                if (sound != null && !inserted && t >= .72f)
                {
                    inserted = true;
                    sound.Play(DungeonSound.ReloadIn, .65f);
                }
                
                float curve = Mathf.Sin(t * Mathf.PI);

                if (weaponHolder != null)
                {
                    weaponHolder.localRotation = Quaternion.Euler(22f * curve, -5f * curve, 0f);
                    weaponHolder.localPosition = startPos + new Vector3(-0.04f * curve, -0.22f * curve, -0.08f * curve);
                }

                yield return null;
            }

            if (weaponHolder != null)
            {
                weaponHolder.localPosition = originalWeaponPosition;
                weaponHolder.localRotation = Quaternion.identity;
            }

            if (!ApplyPickupRefill())
            {
                int toReload = Mathf.Min(magazineSize - currentClip, currentReserve);
                currentClip += toReload;
                currentReserve -= toReload;
            }

            isReloading = false;
            reloadRoutine = null;

            if (WeaponManager.Instance != null && isPlayerWeapon)
            {
                WeaponManager.Instance.UpdateAmmoUI();
            }
        }

        // 새 탐험이나 거점 보급 시 탄약과 재장전 상태 초기화
        public void ResetAmmo()
        {
            CachePose();
            StopAllCoroutines();
            isReloading = false;
            pickupRefillPending = false;
            reloadRoutine = null;
            nextTimeToFire = 0;
            nextDryClick = 0;
            currentClip = magazineSize;
            currentReserve = maxReserveAmmo;
            if (weaponHolder != null)
            {
                weaponHolder.localPosition = originalWeaponPosition;
                weaponHolder.localRotation = Quaternion.identity;
            }
            if (muzzleFlashLight != null) muzzleFlashLight.enabled = false;
        }

        public void AddReserveAmmo(int amount)
        {
            currentReserve = Mathf.Min(currentReserve + amount, maxReserveAmmo);
        }

        public void LoadExtraAmmo(int loaded, int spare)
        {
            currentClip = Mathf.Min(currentClip + loaded, magazineSize);
            AddReserveAmmo(spare);
        }

        internal void SetRestPosition(Vector3 localPosition)
        {
            if (weaponHolder == null) return;
            weaponHolder.localPosition = originalWeaponPosition = localPosition;
            poseCached = true;
        }

        public void RefillMagazine()
        {
            if (isReloading) pickupRefillPending = true;
            else currentClip = magazineSize;
        }

        bool ApplyPickupRefill()
        {
            if (!pickupRefillPending) return false;
            pickupRefillPending = false;
            currentClip = magazineSize;
            return true;
        }

        public bool IsReloading()
        {
            return isReloading;
        }

        // 발사 방향에 무기별 탄 퍼짐 적용
        private Vector3 GetDirectionWithSpread(Vector3 forward, float spread)
        {
            if (spread <= 0f) return forward;

            float randomYaw = Random.Range(-spread, spread);
            float randomPitch = Random.Range(-spread, spread);
            
            Quaternion spreadRotation = Quaternion.Euler(randomPitch, randomYaw, 0f);
            return spreadRotation * forward;
        }

        bool FindShotHit(Vector3 origin, Vector3 direction, float distance, out RaycastHit nearestHit)
        {
            // 방 트리거, 발사체와 발사자 자신을 건너뛴 첫 번째 충돌을 찾는다.
            var hits = shotHits;
            int count = Physics.RaycastNonAlloc(origin, direction, hits, distance, ~0, QueryTriggerInteraction.Ignore);
            if (count == hits.Length)
            {
                hits = Physics.RaycastAll(origin, direction, distance, ~0, QueryTriggerInteraction.Ignore);
                count = hits.Length;
            }

            nearestHit = default;
            float nearest = float.PositiveInfinity;
            var shooter = transform.root;
            for (int i = 0; i < count; i++)
            {
                var hit = hits[i];
                var collider = hit.collider;
                if (hit.distance >= nearest || collider.transform.IsChildOf(shooter)
                    || collider.GetComponentInParent<Projectile>() != null) continue;
                if (isPlayerWeapon ? collider.GetComponentInParent<PlayerController>() != null
                    : DamageTargets.Find(collider)?.Team == DamageTeam.Enemy) continue;
                nearestHit = hit;
                nearest = hit.distance;
            }
            return nearestHit.collider != null;
        }

        bool FindGraze(Vector3 origin, Vector3 direction, float distance, out RaycastHit nearestHit)
        {
            nearestHit = default;
            if (distance <= .01f) return false;
            float radius = pelletsCount > 1 ? .12f : .20f;
            var hits = grazeHits;
            int count = Physics.SphereCastNonAlloc(origin, radius, direction, hits, distance, ~0, QueryTriggerInteraction.Ignore);
            if (count == hits.Length)
            {
                hits = Physics.SphereCastAll(origin, radius, direction, distance, ~0, QueryTriggerInteraction.Ignore);
                count = hits.Length;
            }

            float nearest = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                var candidate = hits[i];
                if (candidate.distance <= 0 || candidate.distance >= nearest
                    || DamageTargets.Find(candidate.collider) is not EnemyAI enemy || enemy.IsDead) continue;
                // 실제 몸의 가장자리를 다시 겨눠 벽이나 방패 너머로 보정되지 않게 한다.
                Vector3 offset = Vector3.Lerp(candidate.point, candidate.collider.bounds.center, .095f) - origin;
                float length = offset.magnitude;
                if (length <= .01f || length > range || !FindShotHit(origin, offset / length, length + .02f, out var confirmed)
                    || confirmed.distance > distance + .03f || !ReferenceEquals(DamageTargets.Find(confirmed.collider), enemy)) continue;
                nearest = candidate.distance;
                nearestHit = confirmed;
            }
            return nearestHit.collider != null;
        }

        private void LaunchProjectile(Vector3 origin, Vector3 direction, float shotDamage, float weakPointMultiplier)
        {
            Vector3 start = muzzlePoint != null ? muzzlePoint.position : origin;
            Transform shooter = isPlayerWeapon ? GetComponentInParent<PlayerController>()?.transform : GetComponentInParent<EnemyAI>()?.transform;
            GunfirePool.Current.Launch(start, direction, this, shooter, shotDamage, weakPointMultiplier);
        }

        private void PlayMuzzleFlash()
        {
            if (muzzleFlashLight != null)
            {
                muzzleFlashLight.enabled = true;
                muzzleFlashEndsAt = Time.time + .04f;
            }
            if (muzzleFlashParticles != null)
            {
                muzzleFlashParticles.Play();
            }

        }

        // 총구를 움직이는 동안에도 짧은 탄도선의 시작점을 따라가게 한다.
        private void SpawnTracer(Vector3 endPoint)
        {
            Vector3 start = muzzlePoint != null ? muzzlePoint.position : transform.position;
            GunfirePool.Current.Trace(tracerPrefab, muzzlePoint, start, endPoint, isPlayerWeapon);
        }

        private void SpawnHitImpact(RaycastHit hit) =>
            GunfirePool.Current.Spark(hitImpactPrefab, hit.point, hit.normal, isPlayerWeapon);

        private void ApplyRecoil()
        {
            if (weaponHolder != null)
            {
                weaponHolder.localPosition = originalWeaponPosition - Vector3.forward * recoilAmount;
            }
        }

        void CachePose()
        {
            if (!poseCached && weaponHolder != null)
            {
                originalWeaponPosition = weaponHolder.localPosition;
                poseCached = true;
            }
        }
    }
}
