using UnityEngine;

namespace FPSGame
{
    // 벽에 붙인 횃불의 설치 기준점과 실내 방향
    public class WallTorchMount : MonoBehaviour
    {
        public Vector3 wallPoint;
        public Vector3 inwardNormal;
        public Vector3 localPlateCenter;
        public Vector3 localHeadCenter;
    }
}
