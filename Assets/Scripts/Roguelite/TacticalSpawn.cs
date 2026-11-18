using UnityEngine;

namespace FPSGame
{
    public enum EnemyRole { Rifleman, Skirmisher, Sniper, Flanker }

    // 방 템플릿에서 정한 역할별 생성 지점
    public class TacticalSpawn : MonoBehaviour
    {
        public EnemyRole role;
        public int minimumRank = 1;
        public Transform[] positions;
    }
}
