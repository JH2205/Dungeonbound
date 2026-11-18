using System.Collections;
using UnityEngine;
using UnityEngine.AI;

namespace FPSGame
{
    // 이동 → 예고 → 공격 → 회복. 큰 공격을 겹쳐 쓰지 않음
    public class BossBrain : MonoBehaviour
    {
        public NavMeshAgent agent;
        public BossHealth health;
        public WeaponController weapon;
        public BossEncounter Encounter { get; private set; }
        public string ActionName { get; private set; } = "등장";
        public bool PhaseTwo => health.Current <= health.Maximum * .5f;
        public int AttacksCompleted { get; private set; }
        public int ShotsFired { get; private set; }
        public bool AudioReady => weapon != null && weapon.audioSource != null && weapon.shotSound != null;
        Vector3 gunRest;
        float lastSound = -1, flashUntil;
        LineRenderer sight;
        Material sightMaterial;
        System.Random random;
        PlayerController Player => Encounter.Game.player;
        BossAttackPool Pool => Encounter.Pool;
        Vector3 Muzzle => weapon != null && weapon.muzzlePoint != null ? weapon.muzzlePoint.position : transform.position + Vector3.up * 2;
        public void Initialize(BossEncounter encounter)
        {
            Encounter = encounter; agent = GetComponent<NavMeshAgent>(); health = GetComponent<BossHealth>();
            health.Initialize(encounter, encounter.kind == BossKind.Enforcer ? 1800 : encounter.kind == BossKind.Marksman ? 1500 : 1700);
            random = new System.Random(encounter.generator.Layout.seed ^ 114);
            var glow = new GameObject("Boss Rim Light").AddComponent<Light>(); glow.transform.SetParent(transform);
            glow.transform.localPosition = new Vector3(0, 4, -2); glow.range = 13; glow.intensity = 3; glow.color = new Color(1,.8f,.52f); glow.shadows = LightShadows.None;
            agent.speed = 7; agent.acceleration = 30; agent.angularSpeed = 300; agent.stoppingDistance = .3f;
            sight = new GameObject("Boss Aim Warning").AddComponent<LineRenderer>(); sight.transform.SetParent(transform);
            sightMaterial = new Material(Shader.Find("Sprites/Default")); sightMaterial.color = new Color(1, .16f, .07f);
            sight.sharedMaterial = sightMaterial; sight.positionCount = 2; sight.widthMultiplier = .055f; sight.enabled = false;
            if (weapon != null)
            {
                weapon.enabled = false;
                weapon.audioSource = weapon.GetComponent<AudioSource>();
                if (weapon.audioSource == null) weapon.audioSource = weapon.gameObject.AddComponent<AudioSource>();
                weapon.audioSource.playOnAwake = false; weapon.audioSource.spatialBlend = 1; weapon.audioSource.minDistance = 4; weapon.audioSource.maxDistance = 100;
                if (weapon.weaponHolder != null) gunRest = weapon.weaponHolder.localPosition;
                if (weapon.muzzleFlashLight != null) weapon.muzzleFlashLight.enabled = false;
            }
        }
        void Update()
        {
            if (weapon == null) return;
            if (weapon.muzzleFlashLight != null) weapon.muzzleFlashLight.enabled = Time.time < flashUntil;
            if (weapon.weaponHolder != null) weapon.weaponHolder.localPosition = Vector3.Lerp(weapon.weaponHolder.localPosition, gunRest, 1 - Mathf.Exp(-12 * Time.deltaTime));
        }
        public void BeginFight() { health.Vulnerable = true; StartCoroutine(Fight()); }
        public void StopFight() { StopAllCoroutines(); flashUntil = 0; if (weapon != null && weapon.muzzleFlashLight != null) weapon.muzzleFlashLight.enabled = false; if (sight != null) sight.enabled = false; if (agent != null && agent.isOnNavMesh) agent.isStopped = true; ActionName = "종료"; }

        IEnumerator Fight()
        {
            yield return new WaitForSeconds(1.4f);
            int turn = random.Next(3);
            while (!health.Dead && Encounter.State == BossEncounterState.Fighting)
            {
                ActionName = "위치 이동";
                Vector3 playerLocal = Quaternion.Inverse(Encounter.facing) * (Player.transform.position - Encounter.transform.position);
                float angle = (float)random.NextDouble() * Mathf.PI * 2;
                float distance = Encounter.kind == BossKind.Enforcer ? 12 : 22;
                Vector3 local = playerLocal + new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * distance;
                local.x = Mathf.Clamp(local.x, -31, 31); local.z = Mathf.Clamp(local.z, -27, 28); local.y = .05f;
                var filter = new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = NavMesh.AllAreas };
                if (NavMesh.SamplePosition(Encounter.Local(local), out var destination, 4, filter)) { agent.isStopped = false; agent.speed = Encounter.kind == BossKind.Marksman ? 8 : 6; agent.SetDestination(destination.position); }
                for (float t = 0; t < 1.8f; t += Time.deltaTime) { if (!agent.pathPending && agent.remainingDistance < .5f) break; yield return null; }
                agent.isStopped = true;
                int pattern = turn++ % 3;
                if (Encounter.kind == BossKind.Enforcer)
                { if (pattern == 0) yield return Fan(5, 6, 2, 14); else if (pattern == 1) yield return Charge(); else yield return Slam(); }
                else if (Encounter.kind == BossKind.Marksman)
                { if (pattern == 0) yield return Snipe(); else if (pattern == 1) yield return Burst(); else yield return Fan(7, 10, 1, 30); }
                else
                { if (pattern == 0) yield return Mortars(); else if (pattern == 1) yield return Grenades(); else yield return Shockwave(); }
                AttacksCompleted++;
                ActionName = "회복 중"; sight.enabled = false;
                yield return new WaitForSeconds(PhaseTwo ? 2 : 2.5f);
            }
        }

        void Face(Vector3 point)
        { Vector3 direction = point - transform.position; direction.y = 0; if (direction.sqrMagnitude > .01f) transform.rotation = Quaternion.LookRotation(direction); }
        IEnumerator Aim(float duration, string title)
        {
            ActionName = title; sight.enabled = true;
            for (float t = 0; t < duration; t += Time.deltaTime)
            {
                if (t < duration - .4f) lockedAim = Player.AimPoint;
                Face(lockedAim); sight.SetPosition(0, Muzzle); sight.SetPosition(1, lockedAim); yield return null;
            }
            sight.enabled = false;
        }
        Vector3 lockedAim;
        void Fire(Vector3 aim, float damage, int attack, float yaw = 0, float speed = 25)
        {
            Vector3 dir = Quaternion.AngleAxis(yaw, Vector3.up) * (aim - Muzzle).normalized;
            Pool.Shoot(Muzzle, dir, speed, damage, attack);
            ShotsFired++; ShotEffects();
        }
        void ShotEffects()
        {
            if (Time.time - lastSound < .04f) return;
            lastSound = Time.time; flashUntil = Time.time + .06f;
            if (AudioReady) weapon.audioSource.PlayOneShot(weapon.shotSound, .65f);
            if (weapon != null && weapon.weaponHolder != null) weapon.weaponHolder.localPosition = gunRest - Vector3.forward * .07f;
        }
        IEnumerator Fan(int count, float damage, int volleys, float spread)
        {
            yield return Aim(1.2f, "산개 사격 · 옆으로 회피");
            if (PhaseTwo) spread += 8;
            int id = Pool.NextAttack(); Pool.SetDamageBudget(id, Encounter.kind == BossKind.Enforcer ? 30 : 20);
            for (int row = 0; row < volleys; row++)
            {
                for (int i = 0; i < count; i++) Fire(lockedAim, damage, id, Mathf.Lerp(-spread, spread, i / (float)(count - 1)), 22);
                if (row + 1 < volleys) yield return new WaitForSeconds(.6f);
            }
        }
        IEnumerator Snipe()
        { yield return Aim(1.3f, "저격 · 붉은 조준선에서 벗어나기"); Fire(lockedAim, 24, Pool.NextAttack(), 0, 65); }
        IEnumerator Burst()
        {
            int count = PhaseTwo ? 4 : 3;
            yield return Aim(1, count + "점 사격 · 이동 또는 엄폐");
            for (int i = 0; i < count; i++) { Fire(lockedAim, 14, Pool.NextAttack(), 0, 30); yield return new WaitForSeconds(.65f); }
        }
        IEnumerator Charge()
        {
            yield return Aim(1.2f, "돌진 · 진행 방향에서 피하기");
            Vector3 direction = lockedAim - transform.position; direction.y = 0; direction.Normalize();
            float distance = Mathf.Clamp(Vector3.Distance(transform.position, lockedAim), 10, 24);
            int id = Pool.NextAttack(); ActionName = "돌진";
            for (float moved = 0; moved < distance;)
            {
                float step = 18 * Time.deltaTime;
                if (Physics.SphereCast(transform.position + Vector3.up * 1.7f, 1.15f, direction, out var hit, step + .15f, 1, QueryTriggerInteraction.Ignore)
                    && hit.collider.GetComponentInParent<BossBrain>() == null && hit.collider.GetComponentInParent<PlayerController>() == null) break;
                agent.Move(direction * step); moved += step;
                if (Vector3.Distance(Player.AimPoint, transform.position + Vector3.up * 1.5f) < 2.2f) Pool.Hurt(26, id);
                yield return null;
            }
        }
        IEnumerator Slam()
        {
            ActionName = "내려치기 · 원 밖으로 회피";
            Pool.Danger(transform.position, PhaseTwo ? 6 : 5, 1.1f, 22, Pool.NextAttack());
            yield return new WaitForSeconds(1.2f);
        }
        IEnumerator Mortars()
        {
            ActionName = "표적 포격 · 바닥 표시에서 벗어나기";
            int id = Pool.NextAttack(); Vector3 initial = Player.transform.position; initial.y = Encounter.transform.position.y;
            for (int i = 0; i < 3; i++)
            {
                Vector3 point = initial + Encounter.facing * (i == 0 ? Vector3.zero : new Vector3(i == 1 ? -5 : 5, 0, 3));
                Pool.Danger(point, PhaseTwo ? 3.4f : 3, 1.6f, 24, id);
                yield return new WaitForSeconds(.45f);
            }
            yield return new WaitForSeconds(1.2f);
        }
        IEnumerator Grenades()
        {
            ActionName = "유탄 · 낙하지점에서 벗어나기";
            int id = Pool.NextAttack(); Vector3 target = Player.transform.position; target.y = Encounter.transform.position.y;
            ShotEffects();
            Pool.Lob(Muzzle, target + Encounter.facing * Vector3.left * 3, 1.6f, PhaseTwo ? 4 : 3.5f, 22, id);
            yield return new WaitForSeconds(.45f);
            ShotEffects();
            Pool.Lob(Muzzle, target + Encounter.facing * Vector3.right * 3, 1.6f, PhaseTwo ? 4 : 3.5f, 22, id);
            yield return new WaitForSeconds(1.7f);
        }
        IEnumerator Shockwave()
        {
            ActionName = "충격파 준비 · 파동이 오면 점프";
            Pool.Danger(transform.position, 3, 1.2f, 0, Pool.NextAttack());
            yield return new WaitForSeconds(1.2f);
            ActionName = "충격파 · 점프로 넘기";
            Pool.Danger(transform.position, 65, 3.4f, 18, Pool.NextAttack(), true);
            yield return new WaitForSeconds(3.5f);
        }
        void OnDestroy() { if (sightMaterial != null) Destroy(sightMaterial); }
    }
}
