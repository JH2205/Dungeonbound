using UnityEngine;

namespace FPSGame
{
    // 짧게 보이는 탄도선의 시작점을 총구에 맞춰 이동 중 잔상을 줄임
    [DefaultExecutionOrder(100)]
    public class ShotTracer : MonoBehaviour
    {
        LineRenderer line;
        Transform muzzle;
        Vector3 endPoint;

        public void Initialize(LineRenderer renderer, Transform origin, Vector3 destination)
        {
            line = renderer;
            muzzle = origin;
            endPoint = destination;
        }

        void LateUpdate()
        {
            if (line == null || muzzle == null) return;
            line.SetPosition(0, muzzle.position);
            line.SetPosition(1, endPoint);
        }
    }
}
