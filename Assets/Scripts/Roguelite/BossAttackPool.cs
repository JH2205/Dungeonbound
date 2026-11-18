using UnityEngine;

namespace FPSGame
{
    // 고정 수의 탄환과 예고 표시를 재사용. 공격이 끝나면 전부 회수
    public class BossAttackPool : MonoBehaviour
    {
        struct Shot { public GameObject model; public Vector3 velocity; public float life, damage; public int attack; }
        struct Zone { public LineRenderer line; public Vector3 center; public float radius, remaining, duration, damage; public bool ring; public int attack; }
        struct Lobbed { public GameObject model; public Vector3 from, to; public float elapsed, duration; }
        struct Impact { public GameObject model; public float remaining, size; }
        readonly Shot[] shots = new Shot[40];
        readonly Zone[] zones = new Zone[3];
        readonly Lobbed[] grenades = new Lobbed[6];
        readonly Impact[] impacts = new Impact[12];
        readonly RaycastHit[] castBuffer = new RaycastHit[32];
        readonly System.Collections.Generic.HashSet<int> damaged = new System.Collections.Generic.HashSet<int>();
        readonly System.Collections.Generic.Dictionary<int, float> budgets = new System.Collections.Generic.Dictionary<int, float>();
        readonly System.Collections.Generic.Dictionary<int, float> damageTaken = new System.Collections.Generic.Dictionary<int, float>();
        BossEncounter encounter;
        Material material, impactMaterial;
        int serial;
        public int ActiveShots { get; private set; }
        public int ActiveZones { get; private set; }
        public int NextAttack() { if (++serial > 1000000) { serial = 1; damaged.Clear(); } return serial; }
        public void Initialize(BossEncounter owner)
        {
            encounter = owner; material = new Material(Shader.Find("Sprites/Default")); material.color = new Color(1, .15f, .04f);
            impactMaterial = new Material(Shader.Find("Sprites/Default")); impactMaterial.color = new Color(1,.58f,.08f,.8f);
            for (int i = 0; i < shots.Length; i++)
            {
                var model = GameObject.CreatePrimitive(PrimitiveType.Sphere); model.name = "Pooled Boss Round"; model.transform.SetParent(transform);
                model.transform.localScale = Vector3.one * .32f; model.GetComponent<Collider>().enabled = false;
                model.GetComponent<Renderer>().sharedMaterial = material; model.SetActive(false); shots[i].model = model;
            }
            for (int i = 0; i < zones.Length; i++)
            {
                var line = new GameObject("Pooled Danger Circle").AddComponent<LineRenderer>(); line.transform.SetParent(transform);
                line.sharedMaterial = material; line.widthMultiplier = .12f; line.loop = true; line.positionCount = 65; line.useWorldSpace = true; line.enabled = false; zones[i].line = line;
            }
            for (int i = 0; i < grenades.Length; i++)
            {
                var model = GameObject.CreatePrimitive(PrimitiveType.Sphere); model.name = "Pooled Boss Grenade"; model.transform.SetParent(transform);
                model.transform.localScale = Vector3.one * .6f; model.GetComponent<Collider>().enabled = false;
                model.GetComponent<Renderer>().sharedMaterial = material; model.SetActive(false); grenades[i].model = model;
            }
            for (int i = 0; i < impacts.Length; i++)
            {
                var model = GameObject.CreatePrimitive(PrimitiveType.Sphere); model.name = "Pooled Impact Flash"; model.transform.SetParent(transform);
                model.GetComponent<Collider>().enabled = false; model.GetComponent<Renderer>().sharedMaterial = impactMaterial;
                model.SetActive(false); impacts[i].model = model;
            }
        }
        void Flash(Vector3 position, float size)
        {
            for (int i = 0; i < impacts.Length; i++) if (impacts[i].remaining <= 0)
            { impacts[i].remaining = .28f; impacts[i].size = size; impacts[i].model.transform.position = position; impacts[i].model.transform.localScale = Vector3.one * size; impacts[i].model.SetActive(true); return; }
        }
        public void Lob(Vector3 from, Vector3 to, float flight, float radius, float damage, int attack)
        {
            Danger(to, radius, flight, damage, attack);
            for (int i = 0; i < grenades.Length; i++) if (!grenades[i].model.activeSelf)
            {
                grenades[i].from = from; grenades[i].to = to; grenades[i].duration = flight; grenades[i].elapsed = 0;
                grenades[i].model.transform.position = from; grenades[i].model.SetActive(true); return;
            }
        }
        public void Shoot(Vector3 position, Vector3 direction, float speed, float damage, int attack)
        {
            for (int i = 0; i < shots.Length; i++) if (shots[i].life <= 0)
            {
                shots[i].model.transform.position = position; shots[i].velocity = direction.normalized * speed;
                shots[i].damage = damage; shots[i].attack = attack; shots[i].life = 6; shots[i].model.SetActive(true); return;
            }
        }
        public void Danger(Vector3 point, float radius, float delay, float damage, int attack, bool ring = false)
        {
            for (int i = 0; i < zones.Length; i++) if (zones[i].remaining <= 0)
            {
                zones[i].center = point; zones[i].radius = radius; zones[i].remaining = zones[i].duration = delay;
                zones[i].damage = damage; zones[i].attack = attack; zones[i].ring = ring; zones[i].line.enabled = true; return;
            }
        }
        public void SetDamageBudget(int attack, float maximum) { budgets[attack] = maximum; }
        public void Hurt(float amount, int attack)
        {
            if (encounter.State != BossEncounterState.Fighting || amount <= 0) return;
            if (budgets.TryGetValue(attack, out float maximum))
            {
                damageTaken.TryGetValue(attack, out float taken); amount = Mathf.Min(amount, maximum - taken);
                if (amount <= 0) return; damageTaken[attack] = taken + amount;
            }
            else { if (!damaged.Add(attack)) return; }
            encounter.Game.player.TakeDamage(amount);
        }
        void FixedUpdate()
        {
            if (encounter == null || encounter.State != BossEncounterState.Fighting) return;
            ActiveShots = ActiveZones = 0;
            for (int i = 0; i < impacts.Length; i++)
            {
                ref var impact = ref impacts[i]; if (impact.remaining <= 0) continue;
                impact.remaining -= Time.fixedDeltaTime;
                impact.model.transform.localScale = Vector3.one * impact.size * Mathf.Clamp01(impact.remaining / .28f);
                if (impact.remaining <= 0) impact.model.SetActive(false);
            }
            for (int i = 0; i < grenades.Length; i++)
            {
                ref var grenade = ref grenades[i]; if (!grenade.model.activeSelf) continue;
                grenade.elapsed += Time.fixedDeltaTime; float t = Mathf.Clamp01(grenade.elapsed / grenade.duration);
                grenade.model.transform.position = Vector3.Lerp(grenade.from, grenade.to, t) + Vector3.up * (4 * t * (1 - t) * 7);
                if (t >= 1) grenade.model.SetActive(false);
            }
            for (int i = 0; i < shots.Length; i++)
            {
                ref var shot = ref shots[i]; if (shot.life <= 0) continue;
                shot.life -= Time.fixedDeltaTime; Vector3 position = shot.model.transform.position;
                int count = Physics.SphereCastNonAlloc(position, .15f, shot.velocity.normalized, castBuffer, shot.velocity.magnitude * Time.fixedDeltaTime, ~0, QueryTriggerInteraction.Ignore);
                var hits = castBuffer;
                if (count == castBuffer.Length) { hits = Physics.SphereCastAll(position, .15f, shot.velocity.normalized, shot.velocity.magnitude * Time.fixedDeltaTime, ~0, QueryTriggerInteraction.Ignore); count = hits.Length; }
                int nearest = -1; float nearestDistance = float.PositiveInfinity;
                for (int h = 0; h < count; h++)
                {
                    var hit = hits[h];
                    var target = DamageTargets.Find(hit.collider);
                    if (target != null && target.Team == DamageTeam.Enemy) continue;
                    if (hit.collider.GetComponentInParent<Projectile>() != null) continue;
                    if (hit.distance < nearestDistance) { nearest = h; nearestDistance = hit.distance; }
                }
                if (nearest >= 0)
                {
                    var hit = hits[nearest]; var target = DamageTargets.Find(hit.collider);
                    if (target != null && target.Team == DamageTeam.Player) Hurt(shot.damage, shot.attack);
                    Flash(hit.point, .35f); shot.life = 0;
                }
                if (shot.life <= 0) shot.model.SetActive(false);
                else { shot.model.transform.position += shot.velocity * Time.fixedDeltaTime; ActiveShots++; }
            }
            for (int i = 0; i < zones.Length; i++)
            {
                ref var zone = ref zones[i]; if (zone.remaining <= 0) continue;
                zone.remaining -= Time.fixedDeltaTime;
                float progress = 1 - Mathf.Max(0, zone.remaining) / zone.duration;
                float radius = zone.ring ? zone.radius * progress : zone.radius;
                for (int p = 0; p < 65; p++)
                { float angle = p / 64f * Mathf.PI * 2; zone.line.SetPosition(p, zone.center + new Vector3(Mathf.Cos(angle) * radius, .12f, Mathf.Sin(angle) * radius)); }
                zone.line.startColor = zone.line.endColor = Color.Lerp(new Color(1,.65f,.08f), Color.red, progress);
                Vector3 player = encounter.Game.player.transform.position;
                float distance = Vector2.Distance(new Vector2(player.x, player.z), new Vector2(zone.center.x, zone.center.z));
                if (zone.ring && Mathf.Abs(distance - radius) < .8f && player.y - encounter.transform.position.y < .65f) Hurt(zone.damage, zone.attack);
                if (zone.remaining <= 0)
                {
                    if (!zone.ring && distance <= zone.radius && player.y - zone.center.y < 3 && !BlastBlocked(zone.center)) Hurt(zone.damage, zone.attack);
                    if (!zone.ring && zone.damage > 0) Flash(zone.center + Vector3.up * .5f, zone.radius * .5f);
                    zone.line.enabled = false;
                }
                else ActiveZones++;
            }
        }
        bool BlastBlocked(Vector3 center)
        {
            foreach (var hit in Physics.RaycastAll(center + Vector3.up * .4f, encounter.Game.player.AimPoint - (center + Vector3.up * .4f), Vector3.Distance(center + Vector3.up * .4f, encounter.Game.player.AimPoint), 1, QueryTriggerInteraction.Ignore))
                if (DamageTargets.Find(hit.collider) == null) return true;
            return false;
        }
        public void Clear()
        {
            for (int i = 0; i < shots.Length; i++) { shots[i].life = 0; if (shots[i].model != null) shots[i].model.SetActive(false); }
            for (int i = 0; i < zones.Length; i++) { zones[i].remaining = 0; if (zones[i].line != null) zones[i].line.enabled = false; }
            for (int i = 0; i < grenades.Length; i++) if (grenades[i].model != null) grenades[i].model.SetActive(false);
            for (int i = 0; i < impacts.Length; i++) { impacts[i].remaining = 0; if (impacts[i].model != null) impacts[i].model.SetActive(false); }
            ActiveShots = ActiveZones = 0; damaged.Clear(); budgets.Clear(); damageTaken.Clear();
        }
        void OnDestroy() { if (material != null) Destroy(material); if (impactMaterial != null) Destroy(impactMaterial); }
    }
}
