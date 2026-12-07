using TMPro;
using UnityEngine;

namespace FPSGame
{
    // 런타임 방 생성에 사용할 모델과 재질
    public class DungeonPalette : ScriptableObject
    {
        public GameObject floor, wall, column, box, barrel, torch, chest, coins;
        public GameObject rifleman, skirmisher, sniper, flanker;
        public GameObject[] bosses;
        public int bossAgentTypeID = 1981401;
        public Material atlas, stone, iron, seal, portal;
        public Mesh portalArch;
        public Material portalSurface, portalTrim, enemyArrival;
        public TMP_FontAsset font;
        public Vector3 torchPlateRatio, torchHeadRatio;
    }
}
