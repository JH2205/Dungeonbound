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
        private bool hasHit = false;
        private Transform owner;
        private Rigidbody body;
        private float radius = .1f;
        float weakPointMultiplier = 1;

        public void Initialize(Vector3 dir, float dmg, bool fromPlayer, GameObject impactPrefab, Transform shooter = null, float weakPoint = 1)
        {
            direction = dir.normalized;
            damage = dmg;
            weakPointMultiplier = weakPoint;
            isPlayerBullet = fromPlayer;
            hitImpactPrefab = impactPrefab;
            owner = shooter;
            body = GetComponent<Rigidbody>();
            var sphere = GetComponent<SphereCollider>();
            if (sphere != null)
            {
                var scale = transform.lossyScale;
                radius = sphere.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z));
            }
            if (direction != Vector3.zero) transform.rotation = Quaternion.LookRotation(direction);
            
            Destroy(gameObject, 5f);
        }

        // 스폰 직후 초기 겹침 체크
        void Start()
        {
            Collider[] colliders = Physics.OverlapSphere(transform.position, radius, ~0, QueryTriggerInteraction.Ignore);
            foreach (var col in colliders)
            {
                if (!hasHit)
                {
                    if (!ShouldIgnore(col)) Hit(col, col.ClosestPoint(transform.position), -direction);
                }
            }
        }

        // 이동 구간을 구로 검사해 빠른 탄환도 얇은 벽을 통과하지 않게 함
        void FixedUpdate()
        {
            if (hasHit || direction == Vector3.zero) return;
            Vector3 position = body != null ? body.position : transform.position;
            float distance = speed * Time.fixedDeltaTime;
            var hits = Physics.SphereCastAll(position, radius, direction, distance, ~0, QueryTriggerInteraction.Ignore);
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            foreach (var hit in hits)
            {
                if (ShouldIgnore(hit.collider)) continue;
                Hit(hit.collider, hit.point, hit.normal);
                return;
            }
            Vector3 next = position + direction * distance;
            if (body != null) body.MovePosition(next);
            else transform.position = next;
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
            DungeonAudio.Current?.Impact(target?.Team, point);
            if (isPlayerBullet)
            {
                IDamageable enemy = target;
                if (enemy != null && enemy.Team == DamageTeam.Enemy)
                {
                    bool weak = weakPointMultiplier > 1 && DamageTargets.IsWeakPoint(other, point);
                    enemy.TakeDamage(damage * (weak ? weakPointMultiplier : 1));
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
                    player.TakeDamage(damage);
                }
            }

            SpawnHitImpact(point, normal);
            Destroy(gameObject);
        }

        // 피격 효과 프리팹이 없으면 파티클로 불꽃 생성
        private void SpawnHitImpact(Vector3 point, Vector3 normal)
        {
            if (hitImpactPrefab != null)
            {
                Instantiate(hitImpactPrefab, point, Quaternion.LookRotation(normal));
            }
            else
            {
                GameObject sparkObj = new GameObject("ProceduralSpark");
                sparkObj.transform.position = point;
                sparkObj.transform.rotation = Quaternion.LookRotation(normal);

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
                renderer.material.color = isPlayerBullet ? Color.yellow : Color.red;

                ps.Play();
            }
        }
    }
}
