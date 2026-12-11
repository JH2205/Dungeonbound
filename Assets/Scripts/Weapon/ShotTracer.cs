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

        internal int Key { get; private set; }
        internal float EndsAt { get; private set; }

        internal void Configure(LineRenderer renderer, int key)
        {
            line = renderer;
            Key = key;
            line.positionCount = 2;
            line.useWorldSpace = true;
        }

        internal void Begin(Transform origin, Vector3 start, Vector3 destination, bool procedural, bool player)
        {
            muzzle = origin;
            endPoint = destination;
            if (procedural)
            {
                line.startColor = player ? Color.yellow : Color.red;
                line.endColor = new Color(line.startColor.r, line.startColor.g, line.startColor.b, 0);
            }
            line.SetPosition(0, start);
            line.SetPosition(1, destination);
            EndsAt = Time.time + .05f;
            gameObject.SetActive(true);
        }

        internal void Park()
        {
            muzzle = null;
            gameObject.SetActive(false);
        }

        void LateUpdate()
        {
            if (line == null || muzzle == null) return;
            line.SetPosition(0, muzzle.position);
            line.SetPosition(1, endPoint);
        }
    }
}
