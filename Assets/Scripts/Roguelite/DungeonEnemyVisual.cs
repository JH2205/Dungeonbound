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
        Animation regionalAnimation;
        string[] regionalClips;
        int previousMotion = -1;
        static readonly string[] Motions = { "1H_Ranged_Aiming", "Running_A", "Running_Strafe_Left", "Running_Strafe_Right", "Walking_Backwards" };

        void Awake() { agent = GetComponent<NavMeshAgent>(); }

        internal bool UseRegionalAnimation(Animation legacyAnimation)
        {
            if (legacyAnimation == null) return false;
            var clips = new string[Motions.Length];
            foreach (AnimationState state in legacyAnimation)
                for (int i = 0; i < Motions.Length; i++)
                    if (state.name.EndsWith(Motions[i], System.StringComparison.Ordinal)) clips[i] = state.name;
            if (clips[0] == null || clips[1] == null) return false;
            for (int i = 0; i < clips.Length; i++)
            {
                clips[i] ??= clips[1];
                legacyAnimation[clips[i]].wrapMode = WrapMode.Loop;
            }
            regionalAnimation = legacyAnimation;
            regionalClips = clips;
            regionalAnimation.Play(regionalClips[0]);
            regionalAnimation.Sample();
            return true;
        }

        internal void SetSimulationActive(bool active)
        {
            enabled = active;
            if (regionalAnimation != null) regionalAnimation.enabled = active;
            previousMotion = -1;
        }

        void Update()
        {
            if (regionalAnimation == null && (animator == null || !hasLocomotion || !animator.isInitialized)) return;
            bool moving = agent != null && agent.enabled && agent.velocity.sqrMagnitude > .1f;
            Vector3 local = moving ? transform.InverseTransformDirection(agent.velocity) : Vector3.zero;
            int motion = !moving ? 0 : !directionalAnimation && regionalAnimation == null ? 1
                : Mathf.Abs(local.x) > Mathf.Abs(local.z) ? (local.x < 0 ? 2 : 3) : local.z < 0 ? 4 : 1;
            if (motion == previousMotion) return;
            previousMotion = motion;
            if (regionalAnimation != null) regionalAnimation.CrossFade(regionalClips[motion], .12f);
            else if (directionalAnimation) animator.SetInteger("Motion", motion);
            else animator.SetBool("Walking", moving);
        }
    }
}
