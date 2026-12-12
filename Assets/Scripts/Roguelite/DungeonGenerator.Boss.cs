using System;
using UnityEngine;
using UnityEngine.AI;
using Unity.AI.Navigation;

namespace FPSGame
{
    public partial class DungeonGenerator
    {
        public GameObject BossGeometry { get; private set; }
        public NavMeshSurface BossSurface { get; private set; }
        public BossEncounter Boss { get; private set; }

        DungeonRoom BuildBossRoom(DungeonNode node)
        {
            if (node.foundry) return BuildFoundryRoom(node);
            var root = new GameObject(node.index + " " + node.Title);
            root.transform.SetParent(BossGeometry.transform); root.transform.position = Center(node);
            var room = root.AddComponent<DungeonRoom>();
            room.roomIndex = node.index; room.displayName = node.Title; room.template = node.template;
            room.roomSize = node.Size; room.connections = node.neighbors; room.gates = Array.Empty<GameObject>();
            room.tacticalSpawns = Array.Empty<TacticalSpawn>(); room.spawnPoints = Array.Empty<Transform>();
            var rotation = Quaternion.LookRotation(new Vector3(node.forward.x, 0, node.forward.y));
            // 바닥은 정사각형. 장식과 출입구만 전실을 바라보도록 회전
            Vector3 At(float x, float y, float z) => Center(node) + rotation * new Vector3(x, y, z);
            Floor(Center(node), 80, 80, root.transform);
            if (Region == DungeonRegion.Ruins)
                Cube("Arena Ceiling", At(0, 14.15f, 0), new Vector3(81, .3f, 81), palette.stone, root.transform).layer = 2;
            var walls = new GameObject("Arena Walls").transform; walls.SetParent(root.transform); walls.position = Center(node); walls.rotation = rotation;
            // 로컬 좌표로 벽을 만들고 회전. 문 앞 12m와 중앙은 비워 둠
            void Block(string name, Vector3 p, Vector3 size)
            {
                var block = Cube(name, walls.TransformPoint(p), size, palette.stone, walls);
                block.transform.rotation = rotation;
            }
            Block("West Wall", new Vector3(-40, 7, 0), new Vector3(.8f, 14, 80));
            Block("East Wall", new Vector3(40, 7, 0), new Vector3(.8f, 14, 80));
            foreach (int side in new[] { -1, 1 })
            {
                Block("Entrance Wall", new Vector3(side * 22, 7, -40), new Vector3(36, 14, .8f));
                Block("Stage Wall", new Vector3(side * 22.5f, 7, 40), new Vector3(35, 14, .8f));
                Block("Pillar", new Vector3(side * 26, 4, -18), new Vector3(3, 8, 3));
                Block("Pillar", new Vector3(side * 26, 4, 18), new Vector3(3, 8, 3));
                foreach (int z in new[] { -8, 8 }) Cover(At(side * 24, 0, z), root.transform);
                Prop(palette.box, At(side * 10, 0, -8), new Vector3(3.7f, 1.32f, 2.1f), rotation.eulerAngles.y, root.transform, true);
                Prop(palette.box, At(side * 14, 0, 7), new Vector3(3.7f, 1.50f, 2.1f), rotation.eulerAngles.y, root.transform, true);
                foreach (int z in new[] { -28, 0, 28 }) Torch(At(side * 39.08f, 3, z), rotation * Vector3.left * side, root.transform);
                for (int z = -38; z <= 38; z += 4)
                    Prop(palette.wall, At(side * 39.5f, 0, z), new Vector3(4, 7.5f, .8f), rotation.eulerAngles.y + 90, root.transform);
                for (int x = -38; x <= 38; x += 4) if (Mathf.Abs(x) >= 8)
                    Prop(palette.wall, At(x, 0, side * 39.5f), new Vector3(4, 7.5f, .8f), rotation.eulerAngles.y, root.transform);
                foreach (int z in new[] { -18, 18 })
                    Prop(palette.column, At(side * 26, 0, z), new Vector3(3.1f, 8.1f, 3.1f), rotation.eulerAngles.y, root.transform);
            }
            Block("Entrance Lintel", new Vector3(0, 10, -40), new Vector3(8, 8, .8f));
            Block("Stage Lintel", new Vector3(0, 10, 40), new Vector3(10, 8, .8f));
            Floor(At(0, 0, 45), node.forward.x == 0 ? 12 : 10, node.forward.x == 0 ? 10 : 12, root.transform);
            Block("Stage Back", new Vector3(0, 4, 50), new Vector3(12, 8, .8f));
            Block("Stage Side", new Vector3(-6, 4, 45), new Vector3(.8f, 8, 10));
            Block("Stage Side", new Vector3(6, 4, 45), new Vector3(.8f, 8, 10));
            var fill = new GameObject("Arena Light").AddComponent<Light>(); fill.transform.SetParent(root.transform);
            fill.transform.position = At(0, 11, 0); fill.range = 85; fill.intensity = 3.5f; fill.color = new Color(.68f, .76f, 1);
            foreach (int x in new[] { -18, 18 }) foreach (int z in new[] { -18, 18 })
            {
                var light = new GameObject("Arena Side Light").AddComponent<Light>(); light.transform.SetParent(root.transform);
                light.transform.position = At(x, 8, z); light.range = 44; light.intensity = 3; light.color = new Color(.82f,.85f,1); light.shadows = LightShadows.None;
            }
            room.walkPoint = Marker("Arena Walk Point", At(0, .05f, -28), root.transform);
            room.entrances = new[] { Marker("Arena Entrance", At(0, .05f, -36), root.transform) };
            Boss = root.AddComponent<BossEncounter>(); room.bossEncounter = Boss;
            Boss.generator = this; Boss.room = room; Boss.kind = (BossKind)Layout.bossKind; Boss.facing = rotation;
            if (Boss.UsesExpansionActor) DressExpansionArena(walls, fill);
            DressRegionRoom(room, fill);
            Boss.stageSpawn = Marker("Hidden Boss Spawn", At(0, .05f, 46), root.transform);
            Boss.fightStart = Marker("Boss Fight Start", At(0, .05f, 17), root.transform);
            Boss.playerStart = Marker("Player Arena Start", At(0, .06f, -17), root.transform);
            Boss.innerSeal = BuildBossGate("Arena Entry Seal", At(0, 0, -40), rotation, 8, root.transform);
            Boss.stageGate = BuildBossGate("Opaque Stage Gate", At(0, 0, 40), rotation, 10, root.transform);
            DressBossGate(At(0, 0, -40), rotation, 8, root.transform, false);
            Boss.revealLights = DressBossGate(At(0, 0, 40), rotation, 10, root.transform, true);
            // 전실에서 E를 눌렀을 때만 보스가 생성됨
            var ante = Layout.nodes[node.neighbors[0]];
            BuildBossPedestal(Center(ante) + rotation * new Vector3(0, 0, 4.15f), rotation, BossGeometry.transform);
            return room;
        }

        public PickupItem Supply(Vector3 position, Transform parent, PickupItem.PickupType type = PickupItem.PickupType.Supply)
        {
            var cube = Cube("Supply Cube", position, Vector3.one * .55f, palette.portal, parent);
            cube.GetComponent<Collider>().isTrigger = true;
            var item = cube.AddComponent<PickupItem>(); item.type = type; item.lifetime = 45;
            return item;
        }

        void BuildBossNavigation()
        {
            BossSurface = BossGeometry.AddComponent<NavMeshSurface>(); BossSurface.agentTypeID = palette.bossAgentTypeID;
            BossSurface.collectObjects = CollectObjects.Children; BossSurface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            BossSurface.layerMask = 1; BossSurface.overrideVoxelSize = true; BossSurface.voxelSize = .2f; BossSurface.BuildNavMesh();
            if (Boss.HasOpenArena || Boss.UsesExpansionActor) return;
            var filter = new NavMeshQueryFilter { agentTypeID = palette.bossAgentTypeID, areaMask = NavMesh.AllAreas };
            var path = new NavMeshPath();
            if (!NavMesh.CalculatePath(Boss.stageSpawn.position, Boss.fightStart.position, filter, path) || path.status != NavMeshPathStatus.PathComplete)
                throw new InvalidOperationException("보스 등장 경로가 끊겼습니다.");
        }
    }
}
