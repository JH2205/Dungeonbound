using UnityEngine;

namespace FPSGame
{
    public partial class EnemyAI
    {
        const float BlastWindup = 1.12f;
        const float BlastRadius = 2.9f;
        const int BlastSegments = 40;
        Vector3 blastCenter;
        float blastStarted = -1, blastFadeAt, encounterDamageScale = 1;
        LineRenderer blastMarker;

        static Material TelegraphMaterial => laserMaterial != null
            ? laserMaterial : laserMaterial = new Material(Shader.Find("Sprites/Default"));

        void BeginAreaAttack()
        {
            if (Time.time < nextBurstAt || (encounter != null && !encounter.TryBeginAttack(this, BlastWindup + .2f, true))) return;
            if (!FindBlastFloor(out blastCenter))
            {
                encounter?.EndAttack(this);
                nextBurstAt = Time.time + .65f;
                return;
            }
            Stop();
            blastStarted = Time.time;
            ShowBlastMarker();
            DungeonAudio.Current?.PlayAt(DungeonSound.BossFuse, transform.position, .52f, 32, 1.26f, 96);
        }

        bool FindBlastFloor(out Vector3 floor)
        {
            floor = default;
            Vector3 start = playerTransform.position + Vector3.up * .55f;
            int count = Physics.RaycastNonAlloc(start, Vector3.down, sightHits, 4.6f, 1, QueryTriggerInteraction.Ignore);
            float nearest = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = sightHits[i];
                if (hit.normal.y < .65f || hit.distance >= nearest || IsBlastActor(hit.collider)) continue;
                floor = hit.point;
                nearest = hit.distance;
            }
            return nearest < float.PositiveInfinity;
        }

        void ShowBlastMarker()
        {
            if (blastMarker == null)
            {
                var marker = new GameObject("Grenadier Blast Warning");
                marker.transform.SetParent(transform, false);
                blastMarker = marker.AddComponent<LineRenderer>();
                blastMarker.sharedMaterial = TelegraphMaterial;
                blastMarker.positionCount = BlastSegments;
                blastMarker.loop = true;
                blastMarker.useWorldSpace = true;
            }
            for (int i = 0; i < BlastSegments; i++)
            {
                float angle = i * (2 * Mathf.PI / BlastSegments);
                blastMarker.SetPosition(i, blastCenter + new Vector3(Mathf.Cos(angle) * BlastRadius, .065f, Mathf.Sin(angle) * BlastRadius));
            }
            blastMarker.startColor = blastMarker.endColor = new Color(1, .72f, .18f, .94f);
            blastMarker.widthMultiplier = .07f;
            blastMarker.enabled = true;
        }

        void UpdateAreaAttack()
        {
            CurrentAction = "범위 공격 예고";
            float progress = Mathf.Clamp01((Time.time - blastStarted) / BlastWindup);
            blastMarker.startColor = blastMarker.endColor = Color.Lerp(new Color(1, .72f, .18f), new Color(1, .16f, .05f), progress);
            blastMarker.widthMultiplier = Mathf.Lerp(.07f, .23f, progress);
            if (progress < 1) return;

            blastStarted = -1;
            blastFadeAt = Time.time + .16f;
            nextBurstAt = Time.time + Random.Range(4.4f, 5.1f);
            encounter?.EndAttack(this);
            DungeonAudio.Current?.PlayAt(DungeonSound.BossBlast, blastCenter, .54f, 39, 1.24f, 100);
            Vector3 offset = playerTransform.position - blastCenter;
            if (playerTarget != null && Mathf.Abs(offset.y) < 1.45f && offset.x * offset.x + offset.z * offset.z <= BlastRadius * BlastRadius
                && !BlastBlocked()) playerTarget.TakeDamage(15.5f * encounterDamageScale, blastCenter);
        }

        bool BlastBlocked()
        {
            Vector3 origin = blastCenter + Vector3.up * .3f;
            Vector3 offset = PlayerAimPoint - origin;
            int count = Physics.RaycastNonAlloc(origin, offset.normalized, sightHits, offset.magnitude, 1, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++) if (!IsBlastActor(sightHits[i].collider)) return true;
            return false;
        }

        static bool IsBlastActor(Collider collider) => collider.GetComponentInParent<EnemyAI>() != null
            || collider.GetComponentInParent<PlayerController>() != null || collider.GetComponentInParent<Projectile>() != null;

        void CancelAttack()
        {
            if (chargeStarted >= 0 || remainingBurst > 0 || blastStarted >= 0) encounter?.EndAttack(this);
            if (IsGunner && remainingBurst > 0) nextBurstAt = Mathf.Max(nextBurstAt, Time.time + 1.9f);
            if (blastStarted >= 0 && blastMarker != null) blastMarker.enabled = false;
            chargeStarted = blastStarted = -1;
            remainingBurst = 0;
            HideLaser();
        }
    }
}
