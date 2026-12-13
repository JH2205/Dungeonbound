using UnityEngine;

namespace FPSGame
{
    // 고정 수의 탄환과 예고 표시를 재사용. 공격이 끝나면 전부 회수
    public class BossAttackPool : MonoBehaviour
    {
        struct Shot { public GameObject model; public Vector3 velocity; public float life, damage; public int attack; }
        enum ZoneShape { Circle, Ring, Strip, Sector, Mine, SweepingWall }
        struct Zone
        {
            public LineRenderer line;
            public Vector3 center, axis;
            public float radius, halfWidth, remaining, duration, damage, halfAngle, innerRadius;
            public float windup;
            public bool overhead;
            public Color tint;
            public ZoneShape shape;
            public int attack;
        }
        struct Lobbed { public GameObject model; public Vector3 from, to; public float elapsed, duration; public bool falling; }
        struct Impact { public GameObject model; public float remaining, size; }
        readonly Shot[] shots = new Shot[40];
        Zone[] zones;
        readonly Lobbed[] grenades = new Lobbed[6];
        readonly Impact[] impacts = new Impact[12];
        readonly RaycastHit[] castBuffer = new RaycastHit[32];
        readonly System.Collections.Generic.HashSet<int> damaged = new System.Collections.Generic.HashSet<int>();
        readonly System.Collections.Generic.HashSet<int> landed = new System.Collections.Generic.HashSet<int>();
        readonly System.Collections.Generic.Dictionary<int, float> budgets = new System.Collections.Generic.Dictionary<int, float>();
        readonly System.Collections.Generic.Dictionary<int, float> damageTaken = new System.Collections.Generic.Dictionary<int, float>();
        BossEncounter encounter;
        float damageMultiplier;
        Material material, warningMaterial, impactMaterial;
        int serial;
        public int ActiveShots { get; private set; }
        public int ActiveZones { get; private set; }
        public int NextAttack() { if (++serial > 1000000) { serial = 1; damaged.Clear(); landed.Clear(); } return serial; }
        public void Initialize(BossEncounter owner)
        {
            encounter = owner; damageMultiplier = ExpeditionBalance.BossDamage(owner.Game.Depth);
            zones = new Zone[owner.kind switch
            {
                BossKind.Mimic => 8,
                BossKind.Bombardier or BossKind.Tyrannosaur => 6,
                BossKind.Colossus or BossKind.Wyvern => 4,
                _ => 3
            }];
            material = new Material(Shader.Find("Sprites/Default")); material.color = new Color(1, .15f, .04f);
            warningMaterial = new Material(material.shader);
            impactMaterial = new Material(Shader.Find("Sprites/Default")); impactMaterial.color = new Color(1,.58f,.08f,.8f);
            if (owner.kind == BossKind.Anglerfish)
            {
                material.color = new Color(.28f, .79f, 1);
                impactMaterial.color = new Color(.53f, .88f, 1, .82f);
            }
            for (int i = 0; i < shots.Length; i++)
            {
                var model = GameObject.CreatePrimitive(PrimitiveType.Sphere); model.name = "Pooled Boss Round"; model.transform.SetParent(transform);
                model.transform.localScale = Vector3.one * .32f; model.GetComponent<Collider>().enabled = false;
                model.GetComponent<Renderer>().sharedMaterial = material; model.SetActive(false); shots[i].model = model;
            }
            for (int i = 0; i < zones.Length; i++)
            {
                var line = new GameObject("Pooled Danger Circle").AddComponent<LineRenderer>(); line.transform.SetParent(transform);
                line.sharedMaterial = warningMaterial; line.widthMultiplier = .19f; line.loop = true; line.useWorldSpace = true; line.enabled = false; zones[i].line = line;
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
        internal void Flash(Vector3 position, float size)
        {
            for (int i = 0; i < impacts.Length; i++) if (impacts[i].remaining <= 0)
            { impacts[i].remaining = .28f; impacts[i].size = size; impacts[i].model.transform.position = position; impacts[i].model.transform.localScale = Vector3.one * size; impacts[i].model.SetActive(true); return; }
        }
        public void Lob(Vector3 from, Vector3 to, float flight, float radius, float damage, int attack)
        {
            LaunchLob(from, to, flight, radius, damage, attack, false);
        }

        internal void Meteor(Vector3 landing, float flight, float radius, float damage, int attack)
        {
            LaunchLob(landing + Vector3.up * 22, landing, flight, radius, damage, attack, true);
        }

        void LaunchLob(Vector3 from, Vector3 to, float flight, float radius, float damage, int attack, bool falling)
        {
            Danger(to, radius, flight, damage, attack);
            for (int i = 0; i < grenades.Length; i++) if (!grenades[i].model.activeSelf)
            {
                grenades[i].from = from; grenades[i].to = to; grenades[i].duration = flight; grenades[i].elapsed = 0;
                grenades[i].falling = falling;
                grenades[i].model.transform.localScale = Vector3.one * (falling ? 1.25f : .6f);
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
            AddZone(point, Vector3.zero, radius, 0, delay, damage, attack, ring ? ZoneShape.Ring : ZoneShape.Circle);
        }

        public void Strip(Vector3 point, Vector3 axis, float halfLength, float halfWidth, float delay, float damage, int attack)
        {
            AddZone(point, axis.normalized, halfLength, halfWidth, delay, damage, attack, ZoneShape.Strip);
        }

        public void Sector(Vector3 point, Vector3 axis, float innerRadius, float radius, float halfAngle, float delay, float damage, int attack)
        {
            AddZone(point, axis.normalized, radius, 0, delay, damage, attack, ZoneShape.Sector, halfAngle, innerRadius);
        }

        internal void CoinTrap(Vector3 point, float radius, float triggerRadius, float lifetime, float damage, int attack)
        {
            AddZone(point, Vector3.zero, radius, 0, lifetime, damage, attack, ZoneShape.Mine, innerRadius: triggerRadius);
        }

        internal void SweepingWall(Vector3 from, Vector3 to, float halfWidth, float windup, float travelTime, float damage,
            int attack, bool overhead, Color tint)
        {
            Vector3 offset = to - from;
            AddZone(from, offset.normalized, offset.magnitude, halfWidth, windup + travelTime, damage, attack,
                ZoneShape.SweepingWall, windup: windup, overhead: overhead, tint: tint);
        }

        internal void CancelZones(int attack)
        {
            for (int i = 0; i < zones.Length; i++)
            {
                if (zones[i].attack != attack || zones[i].remaining <= 0) continue;
                zones[i].remaining = 0;
                zones[i].line.enabled = false;
            }
        }

        void AddZone(Vector3 point, Vector3 axis, float radius, float halfWidth, float delay, float damage, int attack,
            ZoneShape shape, float halfAngle = 0, float innerRadius = 0, float windup = 0, bool overhead = false, Color tint = default)
        {
            for (int i = 0; i < zones.Length; i++) if (zones[i].remaining <= 0)
            {
                var line = zones[i].line;
                zones[i] = new Zone { line = line, center = point, axis = axis, radius = radius, halfWidth = halfWidth,
                    remaining = delay, duration = delay, damage = damage, attack = attack, shape = shape, halfAngle = halfAngle,
                    innerRadius = innerRadius, windup = windup, overhead = overhead, tint = tint };
                line.positionCount = shape is ZoneShape.Strip or ZoneShape.Mine or ZoneShape.SweepingWall ? 4 : 64;
                DrawZone(ref zones[i], 0);
                line.enabled = true;
                if (shape == ZoneShape.Ring)
                    encounter.Game.Sound.PlayAt(DungeonSound.BossWave, point, .78f, 90, .92f, 65);
                else if (damage > 0 && shape != ZoneShape.Mine)
                {
                    var cue = shape switch
                    {
                        ZoneShape.Strip => DungeonSound.SnipeWarning,
                        ZoneShape.Sector or ZoneShape.SweepingWall => DungeonSound.BossAim,
                        _ => DungeonSound.BossFuse
                    };
                    encounter.Game.Sound.PlayAt(cue, point, .57f, 57, 1, 68);
                }
                return;
            }
        }
        public bool DamagedPlayer(int attack) => landed.Contains(attack);
        public void SetDamageBudget(int attack, float maximum) { budgets[attack] = maximum * damageMultiplier; }
        public void Hurt(float amount, int attack, Vector3? origin = null)
        {
            if (encounter.State != BossEncounterState.Fighting || amount <= 0) return;
            amount *= damageMultiplier;
            if (budgets.TryGetValue(attack, out float maximum))
            {
                damageTaken.TryGetValue(attack, out float taken); amount = Mathf.Min(amount, maximum - taken);
                if (amount <= 0) return; damageTaken[attack] = taken + amount;
            }
            else { if (!damaged.Add(attack)) return; }
            var player = encounter.Game.player;
            float health = player.currentHealth;
            player.TakeDamage(amount, origin ?? encounter.Actor.transform.position);
            if (player.currentHealth < health) landed.Add(attack);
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
                grenade.model.transform.position = grenade.falling ? Vector3.Lerp(grenade.from, grenade.to, t * t)
                    : Vector3.Lerp(grenade.from, grenade.to, t) + Vector3.up * (4 * t * (1 - t) * 7);
                if (t >= 1)
                {
                    if (grenade.falling) Flash(grenade.to + Vector3.up * .45f, 2.8f);
                    grenade.model.SetActive(false);
                }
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
                    if (target != null && target.Team == DamageTeam.Player) Hurt(shot.damage, shot.attack, position - shot.velocity.normalized * 2);
                    if (target == null) encounter.Game.Sound.SurfaceImpact(hit.point);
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
                DrawZone(ref zone, progress);
                Vector3 player = encounter.Game.player.transform.position;
                Vector3 offset = Vector3.ProjectOnPlane(player - zone.center, Vector3.up);
                if (zone.shape == ZoneShape.Mine && zone.remaining > 0 && Mathf.Abs(offset.x) + Mathf.Abs(offset.z) <= zone.innerRadius
                    && player.y - zone.center.y < .7f)
                {
                    zone.shape = ZoneShape.Circle;
                    zone.remaining = zone.duration = .64f;
                    zone.line.positionCount = 64;
                    DrawZone(ref zone, 0);
                    encounter.Game.Sound.PlayAt(DungeonSound.BossFuse, zone.center, .76f, 55, 1.24f, 68);
                }
                if (zone.shape == ZoneShape.SweepingWall) HitSweepingWall(ref zone, offset, player.y - zone.center.y);
                bool ring = zone.shape == ZoneShape.Ring;
                // Compare the interval traversed this tick so a fast wave can't skip the player.
                if (ring && player.y - encounter.transform.position.y < .65f)
                {
                    float previous = zone.radius * Mathf.Max(0, progress - Time.fixedDeltaTime / zone.duration);
                    float distance = offset.magnitude;
                    if (distance >= previous - .75f && distance <= zone.radius * progress + .75f) Hurt(zone.damage, zone.attack, zone.center);
                }
                if (zone.remaining <= 0)
                {
                    if (zone.damage > 0 && zone.shape is (ZoneShape.Circle or ZoneShape.Strip or ZoneShape.Sector))
                        ResolveZone(ref zone, player, offset);
                    zone.line.enabled = false;
                }
                else ActiveZones++;
            }
        }

        static void DrawZone(ref Zone zone, float progress)
        {
            Vector3 center = zone.center + Vector3.up * .095f;
            if (zone.shape == ZoneShape.SweepingWall)
            {
                float distance = SweepingWallDistance(ref zone, zone.remaining);
                center += zone.axis * distance;
                Vector3 side = Vector3.Cross(Vector3.up, zone.axis) * zone.halfWidth;
                Vector3 bottom = Vector3.up * (zone.overhead ? 1.25f : .04f);
                Vector3 top = Vector3.up * (zone.overhead ? 2.9f : .66f);
                zone.line.SetPosition(0, center + bottom - side);
                zone.line.SetPosition(1, center + bottom + side);
                zone.line.SetPosition(2, center + top + side);
                zone.line.SetPosition(3, center + top - side);
                zone.line.widthMultiplier = zone.duration - zone.remaining < zone.windup ? .16f : .35f;
                zone.line.startColor = zone.line.endColor = zone.tint;
                return;
            }
            if (zone.shape == ZoneShape.Mine)
            {
                Vector3 spread = Vector3.right * zone.innerRadius;
                Vector3 depth = Vector3.forward * zone.innerRadius;
                zone.line.SetPosition(0, center + spread);
                zone.line.SetPosition(1, center + depth);
                zone.line.SetPosition(2, center - spread);
                zone.line.SetPosition(3, center - depth);
                zone.line.startColor = zone.line.endColor = new Color(1, .83f, .26f, .92f);
                zone.line.widthMultiplier = .24f;
                return;
            }
            if (zone.shape == ZoneShape.Strip)
            {
                Vector3 length = zone.axis * zone.radius;
                Vector3 width = Vector3.Cross(Vector3.up, zone.axis) * zone.halfWidth;
                zone.line.SetPosition(0, center - length - width);
                zone.line.SetPosition(1, center + length - width);
                zone.line.SetPosition(2, center + length + width);
                zone.line.SetPosition(3, center - length + width);
            }
            else if (zone.shape == ZoneShape.Sector)
            {
                int half = zone.line.positionCount / 2;
                for (int i = 0; i < half; i++)
                {
                    float angle = Mathf.Lerp(-zone.halfAngle, zone.halfAngle, i / (half - 1f));
                    Vector3 radial = Quaternion.AngleAxis(angle, Vector3.up) * zone.axis;
                    zone.line.SetPosition(i, center + radial * zone.radius);
                    zone.line.SetPosition(zone.line.positionCount - i - 1, center + radial * zone.innerRadius);
                }
            }
            else
            {
                float radius = zone.shape == ZoneShape.Ring ? zone.radius * progress : zone.radius;
                for (int i = 0; i < zone.line.positionCount; i++)
                {
                    float angle = i * Mathf.PI * 2 / zone.line.positionCount;
                    zone.line.SetPosition(i, center + new Vector3(Mathf.Cos(angle) * radius, 0, Mathf.Sin(angle) * radius));
                }
            }
            zone.line.widthMultiplier = zone.shape == ZoneShape.Ring ? .31f : Mathf.Lerp(.15f, .30f, progress);
            zone.line.startColor = zone.line.endColor = Color.Lerp(new Color(1, .79f, .16f), new Color(1, .18f, .08f), progress);
        }

        static float SweepingWallDistance(ref Zone zone, float remaining)
        {
            return zone.radius * Mathf.Clamp01(1 - remaining / (zone.duration - zone.windup));
        }

        void HitSweepingWall(ref Zone zone, Vector3 offset, float feetHeight)
        {
            if (zone.duration - zone.remaining < zone.windup) return;
            float along = Vector3.Dot(offset, zone.axis);
            float across = Vector3.Dot(offset, Vector3.Cross(Vector3.up, zone.axis));
            if (along < SweepingWallDistance(ref zone, zone.remaining + Time.fixedDeltaTime) - .5f
                || along > SweepingWallDistance(ref zone, zone.remaining) + .5f || Mathf.Abs(across) > zone.halfWidth) return;

            var player = encounter.Game.player;
            bool hitsHeight = zone.overhead ? feetHeight < 2.9f && (!player.IsCrouching || feetHeight > .45f) : feetHeight < .68f;
            if (hitsHeight && !BlastBlocked(zone.center + zone.axis * along + Vector3.Cross(Vector3.up, zone.axis) * across))
                Hurt(zone.damage, zone.attack, zone.center);
        }

        void ResolveZone(ref Zone zone, Vector3 player, Vector3 offset)
        {
            encounter.Game.Sound.PlayAt(DungeonSound.BossBlast, zone.center, .78f, 67,
                encounter.kind == BossKind.Enforcer ? .82f : zone.shape == ZoneShape.Strip ? .94f : 1, 70);
            if (zone.shape == ZoneShape.Strip)
            {
                float along = Vector3.Dot(offset, zone.axis);
                float sideways = Vector3.Dot(offset, Vector3.Cross(Vector3.up, zone.axis));
                Vector3 nearest = zone.center + zone.axis * Mathf.Clamp(along, -zone.radius, zone.radius);
                if (Mathf.Abs(along) <= zone.radius && Mathf.Abs(sideways) <= zone.halfWidth
                    && player.y - nearest.y < 3 && !BlastBlocked(nearest)) Hurt(zone.damage, zone.attack, zone.center);
                for (int i = -2; i <= 2; i++) Flash(zone.center + zone.axis * (.39f * zone.radius * i) + Vector3.up * .45f, 1.8f);
                return;
            }
            if (zone.shape == ZoneShape.Sector)
            {
                float distance = offset.magnitude;
                if (distance >= zone.innerRadius && distance <= zone.radius
                    && Vector3.Angle(zone.axis, offset) <= zone.halfAngle && player.y - zone.center.y < 3 && !BlastBlocked(zone.center))
                    Hurt(zone.damage, zone.attack, zone.center);
                for (int i = -1; i <= 1; i++)
                {
                    Vector3 radial = Quaternion.AngleAxis(i * zone.halfAngle * .55f, Vector3.up) * zone.axis;
                    Flash(zone.center + radial * (zone.radius * .68f) + Vector3.up * .45f, 2.3f);
                }
                return;
            }
            if (offset.sqrMagnitude <= zone.radius * zone.radius && player.y - zone.center.y < 3 && !BlastBlocked(zone.center))
                Hurt(zone.damage, zone.attack, zone.center);
            Flash(zone.center + Vector3.up * .5f, zone.radius * .5f);
        }
        bool BlastBlocked(Vector3 center) => !HasClearLine(center + Vector3.up * .4f, encounter.Game.player.AimPoint);

        internal bool HasClearLine(Vector3 origin, Vector3 target)
        {
            Vector3 delta = target - origin;
            float distance = delta.magnitude;
            if (distance < .01f) return true;
            Vector3 direction = delta / distance;
            int count = Physics.RaycastNonAlloc(origin, direction, castBuffer, distance, 1, QueryTriggerInteraction.Ignore);
            var hits = castBuffer;
            if (count == hits.Length)
            {
                hits = Physics.RaycastAll(origin, direction, distance, 1, QueryTriggerInteraction.Ignore);
                count = hits.Length;
            }
            for (int i = 0; i < count; i++)
                if (DamageTargets.Find(hits[i].collider) == null) return false;
            return true;
        }
        public void Clear()
        {
            for (int i = 0; i < shots.Length; i++) { shots[i].life = 0; if (shots[i].model != null) shots[i].model.SetActive(false); }
            for (int i = 0; i < zones.Length; i++) { zones[i].remaining = 0; if (zones[i].line != null) zones[i].line.enabled = false; }
            for (int i = 0; i < grenades.Length; i++) if (grenades[i].model != null) grenades[i].model.SetActive(false);
            for (int i = 0; i < impacts.Length; i++) { impacts[i].remaining = 0; if (impacts[i].model != null) impacts[i].model.SetActive(false); }
            ActiveShots = ActiveZones = 0; damaged.Clear(); landed.Clear(); budgets.Clear(); damageTaken.Clear();
        }
        void OnDestroy()
        {
            if (material != null) Destroy(material);
            if (warningMaterial != null) Destroy(warningMaterial);
            if (impactMaterial != null) Destroy(impactMaterial);
        }
    }
}
