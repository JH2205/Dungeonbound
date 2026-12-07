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
        private Vector3 originalWeaponPosition;
        private bool isReloading = false;
        private bool poseCached;
        private PlayerController ownerPlayer;

        void Awake()
        {
            CachePose();
            ownerPlayer = GetComponentInParent<PlayerController>();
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
            isReloading = false;
            if (weaponHolder != null)
            {
                weaponHolder.localPosition = originalWeaponPosition;
                weaponHolder.localRotation = Quaternion.identity;
            }
        }

        // 반동 복귀
        void Update()
        {
            if (weaponHolder != null && !isReloading && weaponHolder.localPosition != originalWeaponPosition)
            {
                weaponHolder.localPosition = Vector3.Lerp(weaponHolder.localPosition, originalWeaponPosition, Time.deltaTime * recoilRecoverSpeed);
            }
        }

        // 탄약과 발사 간격을 확인하고, 레이캐스트 또는 발사체로 공격
        public bool Fire()
        {
            if (isPlayerWeapon && ownerPlayer != null && ownerPlayer.IsDodging) return false;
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

            nextTimeToFire = Time.time + fireRate;

            if (isPlayerWeapon)
            {
                currentClip--;
                if (WeaponManager.Instance != null)
                {
                    WeaponManager.Instance.UpdateAmmoUI();
                }
            }

            StartCoroutine(PlayMuzzleFlash());
            ApplyRecoil();

            if (audioSource != null && shotSound != null)
            {
                float mix = DungeonAudio.Current == null ? 1 : isPlayerWeapon ? .65f : .72f;
                audioSource.PlayOneShot(shotSound, shotVolume * mix);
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

            var expedition = isPlayerWeapon ? RogueliteGame.Instance : null;
            if (expedition != null) expedition.ReportPlayerShot(rayOrigin);
            float shotDamage = damage * (expedition != null ? expedition.ConsumeShotBonus() : 1);
            float weakPointMultiplier = expedition != null ? expedition.WeakPointMultiplier(this) : 1;

            bool hitAnyEnemy = false;
            bool hitWeakPoint = false;

            if (useProjectiles)
            {
                for (int i = 0; i < pelletsCount; i++)
                {
                    Vector3 spreadDir = GetDirectionWithSpread(rayDirection);
                    LaunchProjectile(rayOrigin, spreadDir, shotDamage, weakPointMultiplier);
                }
            }
            else
            {
                // 자신을 제외한 첫 충돌 대상을 거리순으로 확인
                for (int i = 0; i < pelletsCount; i++)
                {
                    Vector3 spreadDir = GetDirectionWithSpread(rayDirection);
                    Vector3 targetPoint = rayOrigin + spreadDir * range;

                    // 방 감지 영역과 아이템 트리거는 총알을 막지 않음
                    RaycastHit[] hits = Physics.RaycastAll(rayOrigin, spreadDir, range, ~0, QueryTriggerInteraction.Ignore);
                    System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

                    bool hitValid = false;
                    RaycastHit validHit = default;

                    foreach (var h in hits)
                    {
                        if (h.collider.GetComponentInParent<Projectile>() != null) continue;
                        if (isPlayerWeapon)
                        {
                            if (h.collider.GetComponentInParent<PlayerController>() != null || h.collider.transform.IsChildOf(transform.root)) continue;
                        }
                        else
                        {
                            if (h.collider.transform.IsChildOf(transform.root) || (DamageTargets.Find(h.collider)?.Team == DamageTeam.Enemy)) continue;
                        }

                        validHit = h;
                        hitValid = true;
                        break;
                    }

                    if (hitValid)
                    {
                        targetPoint = validHit.point;
                        var target = DamageTargets.Find(validHit.collider);
                        DungeonAudio.Current?.Impact(target?.Team, targetPoint);

                        if (isPlayerWeapon)
                        {
                            if (target != null && target.Team == DamageTeam.Enemy)
                            {
                                bool weak = weakPointMultiplier > 1 && DamageTargets.IsWeakPoint(validHit.collider, validHit.point);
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
                                player.TakeDamage(damage);
                            }
                        }

                        SpawnHitImpact(validHit);
                    }

                    SpawnTracer(targetPoint);
                }
            }

            // 적 명중 시 히트 사운드 + 히트마커 표시
            if (isPlayerWeapon && hitAnyEnemy)
            {
                if (DungeonAudio.Current == null && hitSound != null && audioSource != null)
                {
                    audioSource.PlayOneShot(hitSound, hitVolume);
                }
                if (GameManager.Instance != null)
                {
                    GameManager.Instance.TriggerHitmarker(hitWeakPoint);
                }
            }

            return true;
        }

        public void Reload()
        {
            if (isPlayerWeapon && RogueliteGame.Instance != null && RogueliteGame.Instance.CinematicActive) return;
            if (isReloading || currentClip >= magazineSize || currentReserve <= 0)
                return;

            StartCoroutine(ReloadCoroutine());
        }

        // 무기를 움직이며 재장전하고, 완료되면 예비 탄약을 탄창에 채움
        private IEnumerator ReloadCoroutine()
        {
            isReloading = true;
            var sound = isPlayerWeapon ? DungeonAudio.Current : null;
            if (sound != null) sound.Play(DungeonSound.ReloadOut, .52f);
            else if (audioSource != null && reloadSound != null)
            {
                audioSource.PlayOneShot(reloadSound);
            }
            
            if (WeaponManager.Instance != null && isPlayerWeapon)
            {
                WeaponManager.Instance.ResetZoom();
                WeaponManager.Instance.UpdateAmmoUI();
            }

            Vector3 startPos = originalWeaponPosition;
            float elapsed = 0f;
            var expedition = isPlayerWeapon ? RogueliteGame.Instance : null;
            float duration = reloadTime * (expedition != null ? expedition.ReloadDurationMultiplier : 1);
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

            int needed = magazineSize - currentClip;
            int toReload = Mathf.Min(needed, currentReserve);

            currentClip += toReload;
            currentReserve -= toReload;

            isReloading = false;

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

        public bool IsReloading()
        {
            return isReloading;
        }

        // 발사 방향에 무기별 탄 퍼짐 적용
        private Vector3 GetDirectionWithSpread(Vector3 forward)
        {
            if (spreadAngle <= 0f) return forward;

            float randomYaw = Random.Range(-spreadAngle, spreadAngle);
            float randomPitch = Random.Range(-spreadAngle, spreadAngle);
            
            Quaternion spreadRotation = Quaternion.Euler(randomPitch, randomYaw, 0f);
            return spreadRotation * forward;
        }

        // 투사체 생성
        private void LaunchProjectile(Vector3 origin, Vector3 direction, float shotDamage, float weakPointMultiplier)
        {
            Vector3 startPoint = muzzlePoint != null ? muzzlePoint.position : origin;

            GameObject bullet = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            bullet.name = "BulletProjectile";
            bullet.transform.position = startPoint;
            bullet.transform.localScale = new Vector3(0.2f, 0.2f, 0.2f);

            // 기본 콜라이더를 그대로 트리거로 전환해 중복 충돌체가 남지 않게 함
            SphereCollider sc = bullet.GetComponent<SphereCollider>();
            sc.isTrigger = true;

            Rigidbody rb = bullet.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            rb.useGravity = false;

            Renderer rend = bullet.GetComponent<Renderer>();
            rend.sharedMaterial = new Material(Shader.Find("Sprites/Default"));
            Color bulletColor = isPlayerWeapon ? Color.yellow : Color.red;
            rend.sharedMaterial.color = bulletColor;

            TrailRenderer trail = bullet.AddComponent<TrailRenderer>();
            trail.time = 0.15f;
            trail.startWidth = 0.15f;
            trail.endWidth = 0.01f;
            trail.material = rend.sharedMaterial;

            Projectile proj = bullet.AddComponent<Projectile>();
            proj.speed = projectileSpeed;
            Transform shooter = isPlayerWeapon
                ? GetComponentInParent<PlayerController>()?.transform
                : GetComponentInParent<EnemyAI>()?.transform;
            proj.Initialize(direction, shotDamage, isPlayerWeapon, hitImpactPrefab, shooter, weakPointMultiplier);
        }

        private IEnumerator PlayMuzzleFlash()
        {
            if (muzzleFlashLight != null)
            {
                muzzleFlashLight.enabled = true;
            }
            if (muzzleFlashParticles != null)
            {
                muzzleFlashParticles.Play();
            }

            yield return new WaitForSeconds(0.04f);

            if (muzzleFlashLight != null)
            {
                muzzleFlashLight.enabled = false;
            }
        }

        // 탄도선 표시용. 실제 명중 판정은 레이캐스트에서 처리
        private void SpawnTracer(Vector3 endPoint)
        {
            Vector3 startPoint = muzzlePoint != null ? muzzlePoint.position : transform.position;

            if (tracerPrefab != null)
            {
                LineRenderer tracer = Instantiate(tracerPrefab, startPoint, Quaternion.identity);
                tracer.SetPosition(0, startPoint);
                tracer.SetPosition(1, endPoint);
                tracer.useWorldSpace = true;
                tracer.gameObject.AddComponent<ShotTracer>().Initialize(tracer, muzzlePoint, endPoint);
                Destroy(tracer.gameObject, 0.05f);
            }
            else
            {
                GameObject tracerObj = new GameObject("ProceduralTracer");
                LineRenderer lr = tracerObj.AddComponent<LineRenderer>();
                lr.startWidth = 0.05f;
                lr.endWidth = 0.01f;
                lr.positionCount = 2;
                lr.SetPosition(0, startPoint);
                lr.SetPosition(1, endPoint);
                lr.useWorldSpace = true;
                
                lr.material = new Material(Shader.Find("Sprites/Default"));
                Color tracerColor = isPlayerWeapon ? Color.yellow : Color.red;
                lr.startColor = tracerColor;
                lr.endColor = new Color(tracerColor.r, tracerColor.g, tracerColor.b, 0f);
                tracerObj.AddComponent<ShotTracer>().Initialize(lr, muzzlePoint, endPoint);

                Destroy(tracerObj, 0.05f);
            }
        }

        // 피격 효과 프리팹이 없으면 파티클로 불꽃 생성
        private void SpawnHitImpact(RaycastHit hit)
        {
            if (hitImpactPrefab != null)
            {
                Instantiate(hitImpactPrefab, hit.point, Quaternion.LookRotation(hit.normal));
            }
            else
            {
                GameObject sparkObj = new GameObject("ProceduralSpark");
                sparkObj.transform.position = hit.point;
                sparkObj.transform.rotation = Quaternion.LookRotation(hit.normal);

                ParticleSystem ps = sparkObj.AddComponent<ParticleSystem>();
                ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                var main = ps.main;
                main.startSize = 0.06f;
                main.startSpeed = 4f;
                main.startLifetime = 0.3f;
                main.gravityModifier = 2.5f;
                main.duration = 0.25f;
                main.loop = false;
                main.stopAction = ParticleSystemStopAction.Destroy;

                var emission = ps.emission;
                emission.rateOverTime = 0f;
                emission.burstCount = 1;
                emission.SetBurst(0, new ParticleSystem.Burst(0f, 12));

                var shape = ps.shape;
                shape.shapeType = ParticleSystemShapeType.Cone;
                shape.angle = 35f;
                shape.radius = 0.01f;

                var renderer = sparkObj.GetComponent<ParticleSystemRenderer>();
                renderer.material = new Material(Shader.Find("Sprites/Default"));
                renderer.material.color = isPlayerWeapon ? Color.yellow : Color.red;

                ps.Play();
            }
        }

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
