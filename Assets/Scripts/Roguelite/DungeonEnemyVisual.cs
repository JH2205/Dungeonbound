using UnityEngine;
using UnityEngine.AI;

namespace FPSGame
{
    // AI의 이동 상태를 모델의 걷기 애니메이션에 연결
    public class DungeonEnemyVisual : MonoBehaviour
    {
        public Animator animator;
        public bool hasLocomotion;
        public bool directionalAnimation;
        NavMeshAgent agent;
        void Awake() { agent = GetComponent<NavMeshAgent>(); }
        void Update()
        {
            if (animator != null && hasLocomotion && animator.isInitialized)
            {
                bool moving = agent != null && agent.enabled && agent.velocity.sqrMagnitude > .1f;
                if (!directionalAnimation) animator.SetBool("Walking", moving);
                else
                {
                    Vector3 local = transform.InverseTransformDirection(moving ? agent.velocity : Vector3.zero);
                    int motion = !moving ? 0 : Mathf.Abs(local.x) > Mathf.Abs(local.z) ? (local.x < 0 ? 2 : 3) : local.z < 0 ? 4 : 1;
                    animator.SetInteger("Motion", motion);
                }
            }
        }
    }
}
