using UnityEngine;

namespace FPSGame
{
    public enum DamageTeam { Player, Enemy }
    public interface IDamageable { DamageTeam Team { get; } void TakeDamage(float amount); }

    // 무기 쪽에서는 일반 적과 보스를 같은 피격 대상으로 취급
    public static class DamageTargets
    {
        public static IDamageable Find(Collider collider)
        {
            return collider.GetComponentInParent<IDamageable>();
        }

        public static bool IsArmored(IDamageable target) => target is BossHealth || target is ColossusHitZone;

        public static bool IsProtected(IDamageable target) => target switch
        {
            BossHealth boss => !boss.CanReceiveDamage,
            ColossusHitZone zone => zone.IsProtected,
            _ => false
        };

        public static bool IsWeakPoint(Collider collider, Vector3 point)
        {
            if (!(collider is CapsuleCollider capsule) || capsule.direction != 1) return false;
            float localHeight = capsule.transform.InverseTransformPoint(point).y - capsule.center.y;
            return localHeight >= capsule.height * .20f;
        }
    }

    public class BossHealth : MonoBehaviour, IDamageable
    {
        public DamageTeam Team => DamageTeam.Enemy;
        public float Maximum { get; private set; }
        public float Current { get; private set; }
        public bool Dead => Current <= 0;
        public bool Vulnerable { get; set; }
        public bool CanReceiveDamage => Vulnerable && !Dead && encounter.State == BossEncounterState.Fighting
            && !actor.FinalStandInvulnerable && !actor.AtLastStandFloor;
        public BossEncounter encounter;
        BossBrain actor;
        public void Initialize(BossEncounter owner, float hp)
        {
            encounter = owner; Maximum = Current = hp; Vulnerable = false;
            actor = GetComponent<BossBrain>();
        }
        public void TakeDamage(float amount)
        {
            if (amount <= 0 || !CanReceiveDamage) return;
            float multiplier = encounter.kind != BossKind.Colossus && actor.CounterOpen ? 1.35f : 1;
            Current = actor.KeepLastStandHealth(Mathf.Max(0, Current - amount * multiplier * actor.ExpansionArmor * actor.FrontalGuard));
            encounter.OnBossDamaged();
            // 결산은 LateUpdate에서 수행. 같은 물리 프레임의 플레이어 사망을 먼저 확인
        }
    }
}
