using UnityEngine;

namespace FPSGame
{
    // 날아가는 총알의 이동, 접촉 판정, 피격 효과 처리
    public class Projectile : MonoBehaviour
    {
        public float speed = 28f;
        public float damage = 10f;
        public bool isPlayerBullet = false;
        public GameObject hitImpactPrefab;

        private Vector3 direction;
        private bool hasHit = true;
        private Transform owner;
        private Rigidbody body;
        MeshRenderer mesh;
        TrailRenderer trail;
        GunfirePool pool;
        private float radius = .1f;
        float weakPointMultiplier = 1;
        float expiresAt;
        bool checkOverlap;
        static readonly Collider[] overlaps = new Collider[24];
        static readonly RaycastHit[] castHits = new RaycastHit[24];

        internal void Configure(Rigidbody rigidbody, SphereCollider sphere, MeshRenderer renderer, TrailRenderer trailRenderer)
        {
            body = rigidbody;
            mesh = renderer;
            trail = trailRenderer;
            var scale = transform.lossyScale;
            radius = sphere.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z));
        }

        internal void Launch(GunfirePool source, Vector3 start, Vector3 direction, WeaponController weapon,
            Transform shooter, float dmg, float weakPoint, Material color)
        {
            pool = source;
            this.direction = direction.normalized;
            damage = dmg;
            weakPointMultiplier = weakPoint;
            speed = weapon.projectileSpeed;
            isPlayerBullet = weapon.isPlayerWeapon;
            hitImpactPrefab = weapon.hitImpactPrefab;
            owner = shooter;
            hasHit = false;
            checkOverlap = true;
            expiresAt = Time.time + 5;
            var rotation = direction.sqrMagnitude > .001f ? Quaternion.LookRotation(direction) : Quaternion.identity;
            transform.SetPositionAndRotation(start, rotation);
            body.position = start;
            body.rotation = rotation;
            mesh.sharedMaterial = trail.sharedMaterial = color;
            trail.Clear();
            trail.emitting = true;
            gameObject.SetActive(true);
        }

        internal void Park()
        {
            hasHit = true;
            owner = null;
            hitImpactPrefab = null;
            trail.emitting = false;
            trail.Clear();
            gameObject.SetActive(false);
        }

        bool HitInitialOverlap(Vector3 position)
        {
            int count = Physics.OverlapSphereNonAlloc(position, radius, overlaps, ~0, QueryTriggerInteraction.Ignore);
            var hits = overlaps;
            if (count == hits.Length)
            {
                hits = Physics.OverlapSphere(position, radius, ~0, QueryTriggerInteraction.Ignore);
                count = hits.Length;
            }
            for (int i = 0; i < count; i++)
            {
                var other = hits[i];
                if (ShouldIgnore(other)) continue;
                Hit(other, other.ClosestPoint(position), -direction);
                return true;
            }
            return false;
        }

        // 이동 구간을 구로 검사해 빠른 탄환도 얇은 벽을 통과하지 않게 함
        void FixedUpdate()
        {
            if (hasHit || pool == null) return;
            if (Time.time >= expiresAt) { pool.Return(this); return; }
            if (direction == Vector3.zero) return;
            Vector3 position = body.position;
            if (checkOverlap)
            {
                checkOverlap = false;
                if (HitInitialOverlap(position)) return;
            }
            float distance = speed * Time.fixedDeltaTime;
            int count = Physics.SphereCastNonAlloc(position, radius, direction, castHits, distance, ~0, QueryTriggerInteraction.Ignore);
            var hits = castHits;
            if (count == hits.Length)
            {
                hits = Physics.SphereCastAll(position, radius, direction, distance, ~0, QueryTriggerInteraction.Ignore);
                count = hits.Length;
            }
            int closest = -1;
            float nearest = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                var hit = hits[i];
                if (hit.distance >= nearest || ShouldIgnore(hit.collider)) continue;
                closest = i;
                nearest = hit.distance;
            }
            if (closest < 0) body.MovePosition(position + direction * distance);
            else
            {
                var hit = hits[closest];
                Hit(hit.collider, hit.point, hit.normal);
            }
        }

        // 같은 편은 무시하고, 상대에게 맞으면 피해를 준 뒤 제거
        void OnTriggerEnter(Collider other)
        {
            if (!ShouldIgnore(other)) Hit(other, other.ClosestPoint(transform.position), -direction);
        }

        bool ShouldIgnore(Collider other)
        {
            if (hasHit || other == null || other.isTrigger) return true;
            if (other.GetComponentInParent<Projectile>() != null) return true;
            if (owner != null && (other.transform == owner || other.transform.IsChildOf(owner))) return true;
            return isPlayerBullet
                ? other.GetComponentInParent<PlayerController>() != null
                : DamageTargets.Find(other)?.Team == DamageTeam.Enemy;
        }

        void Hit(Collider other, Vector3 point, Vector3 normal)
        {
            if (hasHit) return;
            hasHit = true;
            var target = DamageTargets.Find(other);
            var sound = DungeonAudio.Current;
            if (target == null) sound?.SurfaceImpact(point);
            if (isPlayerBullet)
            {
                IDamageable enemy = target;
                if (DamageTargets.IsProtected(enemy) || (enemy is EnemyAI guard && guard.BlocksShot(other, point - direction)))
                {
                    sound?.EnemyImpact(point, false, true);
                }
                else if (enemy != null && enemy.Team == DamageTeam.Enemy)
                {
                    bool weak = target is ColossusHitZone zone ? zone.IsExposed
                        : weakPointMultiplier > 1 && DamageTargets.IsWeakPoint(other, point);
                    enemy.TakeDamage(damage * (weak ? weakPointMultiplier : 1));
                    sound?.EnemyImpact(point, weak, DamageTargets.IsArmored(target));
                    if (GameManager.Instance != null)
                    {
                        GameManager.Instance.TriggerHitmarker(weak);
                    }
                }
            }
            else
            {
                PlayerController player = other.GetComponentInParent<PlayerController>();
                if (player != null)
                {
                    player.TakeDamage(damage, owner != null ? owner.position : point - direction * 2);
                }
            }

            // 피해 처리 중 탐험이 끝나면 그 시점에 이미 반납된 탄환이다.
            if (!gameObject.activeInHierarchy) return;
            pool.Spark(hitImpactPrefab, point, normal, isPlayerBullet);
            pool.Return(this);
        }
    }
}
