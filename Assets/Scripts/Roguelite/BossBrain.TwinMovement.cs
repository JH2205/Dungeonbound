using System.Collections;
using UnityEngine;
using UnityEngine.AI;

namespace FPSGame
{
    public partial class BossBrain
    {
        const float TwinRadius = .76f;
        const float TwinHeight = 3.28f;
        const float TwinSeparation = 2 * TwinRadius + .12f;
        float twinFlank;

        void StartTwinNavigation()
        {
            // 등장 연출이 끝난 위치에서 전투용 NavMesh에 붙인다.
            int agentType = Encounter.generator.BossSurface.agentTypeID;
            var filter = new NavMeshQueryFilter { agentTypeID = agentType, areaMask = NavMesh.AllAreas };
            if (!NavMesh.SamplePosition(transform.position, out var start, 2, filter)) return;

            transform.position = start.position;
            agent = gameObject.AddComponent<NavMeshAgent>();
            agent.enabled = false;
            agent.agentTypeID = agentType;
            agent.radius = TwinRadius;
            agent.height = TwinHeight;
            agent.acceleration = 45;
            agent.stoppingDistance = .25f;
            agent.updateRotation = false;
            agent.autoTraverseOffMeshLink = false;
            agent.obstacleAvoidanceType = ObstacleAvoidanceType.HighQualityObstacleAvoidance;
            agent.avoidancePriority = whiteTwin ? 55 : 35;
            twinFlank = whiteTwin ? -1 : 1;
            agent.enabled = true;
        }

        IEnumerator TwinReposition(float ideal, float speed, float duration)
        {
            if (TwinEnraged) speed *= 1.22f;
            float angle = Mathf.Abs(ideal - DistanceToPlayer) < 2 ? 30 : 15;
            bool moving = MoveAroundPlayer(ideal, angle * twinFlank, speed, false);
            if (!moving)
            {
                twinFlank = -twinFlank;
                moving = MoveAroundPlayer(ideal, angle * twinFlank, speed, false);
            }

            float blocked = 0;
            bool rerouted = false, running = false;
            SetExpansionClip(RogueIdle, true);
            for (float elapsed = 0; elapsed < duration && !twinRelayReady; elapsed += Time.deltaTime)
            {
                Face(Player.transform.position);
                if (moving && !agent.pathPending)
                {
                    moving = agent.hasPath && agent.remainingDistance > agent.stoppingDistance;
                    if (moving)
                    {
                        blocked = agent.velocity.sqrMagnitude < .20f ? blocked + Time.deltaTime : 0;
                        if (!rerouted && blocked >= .22f)
                        {
                            twinFlank = -twinFlank;
                            moving = MoveAroundPlayer(ideal, angle * twinFlank, speed, false);
                            if (!moving) StopMoving();
                            rerouted = true;
                        }
                    }
                }

                bool walking = moving && agent.velocity.sqrMagnitude > .20f;
                if (running != walking)
                {
                    running = walking;
                    SetExpansionClip(running ? RogueRun : RogueIdle, true, running ? .91f : 1);
                }
                yield return null;
            }
            StopMoving();
            SetExpansionClip(RogueIdle, true);
        }

        float TwinDashClearance(Vector3 start, Vector3 axis, float distance)
        {
            if (agent == null || !agent.isOnNavMesh) return 0;
            Vector3 end = ArenaClamp(start + axis * distance, 34);
            distance = Mathf.Min(distance, Mathf.Max(0, Vector3.Dot(end - start, axis)));
            distance = FreeTravel(start, axis, distance, TwinRadius, 1.1f);
            if (agent.Raycast(start + axis * distance, out var edge))
                distance = Mathf.Max(0, Vector3.Dot(edge.position - start, axis) - .08f);
            return LimitDashAtTwin(start, axis, distance);
        }

        float LimitDashAtTwin(Vector3 start, Vector3 axis, float distance)
        {
            if (!Encounter.BothTwinsAlive) return distance;
            var twin = whiteTwin ? Encounter.Actor : Encounter.SecondaryActor;
            Vector3 offset = Ground(twin.transform.position) - start;
            float ahead = Vector3.Dot(offset, axis);
            if (ahead <= 0) return distance;
            float acrossSquared = (offset - axis * ahead).sqrMagnitude;
            float clearanceSquared = TwinSeparation * TwinSeparation - acrossSquared;
            return clearanceSquared <= 0 ? distance : Mathf.Min(distance, Mathf.Max(0, ahead - Mathf.Sqrt(clearanceSquared)));
        }

        IEnumerator TwinDash(Vector3 axis, float distance, float duration)
        {
            if (agent == null || !agent.isOnNavMesh || distance <= 0) yield break;
            agent.updateRotation = false;
            agent.isStopped = false;
            float speed = distance / duration;
            Vector3 start = Ground(agent.nextPosition);
            distance = TwinDashClearance(start, axis, distance);
            for (float moved = 0; moved < distance && agent.isOnNavMesh;)
            {
                Vector3 position = Ground(agent.nextPosition);
                float step = Mathf.Min(distance - moved, speed * Time.deltaTime);
                if (step > 0)
                {
                    step = LimitDashAtTwin(position, axis, step);
                    if (step <= .001f) break;
                    agent.Move(axis * step);
                    moved += step;
                }
                yield return null;
            }
            StopMoving();
        }
    }
}
