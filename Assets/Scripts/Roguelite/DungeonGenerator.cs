using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.AI;

namespace FPSGame
{
    // 검증한 연결도에 맞춰 방, 복도, 고저차와 이동 영역 생성
    public partial class DungeonGenerator : MonoBehaviour
    {
        public DungeonPalette palette;
        public Vector3 origin = new Vector3(1100, 0, 100);
        public DungeonLayout Layout { get; private set; }
        public DungeonRoom[] Rooms { get; private set; } = Array.Empty<DungeonRoom>();
        public Transform Entry { get; private set; }
        public GameObject ReturnPortal { get; private set; }
        public NavMeshSurface Surface { get; private set; }
        public GameObject World { get; private set; }
        public bool NavigationVerified { get; private set; }
        public int RouteFork { get; private set; }
        public int SupplyRoute { get; private set; }
        public int TreasureRoute { get; private set; }
        public int TreasureDestination { get; private set; }
        public GameObject PrefabFor(EnemyRole role) => role == EnemyRole.Sniper ? palette.sniper : role == EnemyRole.Skirmisher ? palette.skirmisher : role == EnemyRole.Flanker ? palette.flanker : palette.rifleman;
        int expeditionDepth;
        RuinsVisibility ruinsVisibility;
        Material routeSignFont;

        public void Generate(int seed, int depth = 1, BossKind? testBoss = null)
        {
            Clear();
            Layout = DungeonLayout.Create(seed, depth, testBoss);
            PlanRouteRewards();
            if (Region == DungeonRegion.Ruins) ruinsVisibility = new RuinsVisibility(Layout.nodes.Length);
            PreloadRegionalEnemies();
            expeditionDepth = depth;
            NavigationVerified = false;
            World = new GameObject("Generated Dungeon " + seed);
            BossGeometry = new GameObject("Boss Navigation Geometry"); BossGeometry.transform.SetParent(World.transform);
            Surface = World.AddComponent<NavMeshSurface>();
            Surface.collectObjects = CollectObjects.Children;
            Surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            Surface.layerMask = 1;
            Surface.overrideVoxelSize = true; Surface.voxelSize = .12f;
            Rooms = Layout.nodes.Select(BuildRoom).ToArray();
            foreach (var node in Layout.nodes)
                foreach (int next in node.neighbors.Where(i => i > node.index)) BuildCorridor(node, Layout.nodes[next]);
            var first = Layout.nodes[Layout.ArrivalIndex];
            Vector3 forward = (Center(Layout.nodes[first.neighbors[0]]) - Center(first)).normalized;
            float half = Mathf.Abs(forward.x) > .5f ? first.Size.x / 2 : first.Size.y / 2;
            Entry = Marker("Dungeon Entry", Center(first) - forward * (half - 5) + Vector3.up * .06f, World.transform);
            Entry.rotation = Quaternion.LookRotation(forward);
            ReturnPortal = BuildReturnPortal(Rooms[Rooms.Length - 1]);
            Boss.returnPortal = ReturnPortal;
            BuildMapChunks(sceneryMeshes);
            Physics.SyncTransforms();
            Surface.BuildNavMesh();
            BuildBossNavigation();
            ValidateDoorApproaches();
            ValidateNavigation();
            NavigationVerified = true;
            Boss.Seal();
            if (!Boss.HasOpenArena && RogueliteGame.Instance?.player?.playerCamera is Transform view)
                ruinsVisibility?.Start(view.GetComponent<Camera>());
        }

        public void Clear()
        {
            ruinsVisibility?.Dispose();
            ruinsVisibility = null;
            if (Boss != null) Boss.Cleanup();
            if (BossSurface != null) { BossSurface.RemoveData(); if (BossSurface.navMeshData != null) Destroy(BossSurface.navMeshData); }
            if (Surface != null)
            {
                Surface.RemoveData();
                var data = Surface.navMeshData;
                if (data != null && Application.isPlaying) Destroy(data);
            }
            if (World != null)
            {
                World.SetActive(false);
                if (Application.isPlaying) Destroy(World); else DestroyImmediate(World);
            }
            ClearMapRendering();
            World = null;
            Surface = null;
            BossGeometry = null;
            BossSurface = null;
            Boss = null;
            Entry = null;
            ReturnPortal = null;
            Layout = null;
            Rooms = Array.Empty<DungeonRoom>();
            NavigationVerified = false;
        }

        public Vector3 Center(DungeonNode node) => origin + (node.worldOverride ? new Vector3(node.worldCenter.x, 0, node.worldCenter.y) : new Vector3(node.cell.x * Layout.CellSpacing, 0, node.cell.y * Layout.CellSpacing));
        void PlanRouteRewards()
        {
            var graph = Layout.nodes.Select(node => node.neighbors).ToArray();
            TreasureDestination = Array.FindIndex(Layout.nodes, node => node.template == RoomTemplate.Treasury);
            int ante = Array.FindIndex(Layout.nodes, node => node.template == RoomTemplate.Antechamber);
            var towardTreasure = DungeonLayout.Route(graph, 0, TreasureDestination);
            var towardBoss = DungeonLayout.Route(graph, 0, ante);
            int split = 0;
            while (split < towardTreasure.Length && split < towardBoss.Length && towardTreasure[split] == towardBoss[split]) split++;
            RouteFork = split > 0 ? towardBoss[split - 1] : -1;
            SupplyRoute = split < towardBoss.Length ? towardBoss[split] : -1;
            TreasureRoute = split < towardTreasure.Length ? towardTreasure[split] : -1;
        }
        public void ValidateDoorApproaches()
        {
            // 문 안쪽 6m는 넓게 비워 경사로나 엄폐물을 돌아서 입장하지 않게 함
            foreach (var node in Layout.nodes)
                foreach (int next in node.neighbors)
                {
                    if (node.template == RoomTemplate.BossArena) continue;
                    Vector3 outward = (Center(Layout.nodes[next]) - Center(node)).normalized;
                    float half = Mathf.Abs(outward.x) > .5f ? node.Size.x / 2 : node.Size.y / 2;
                    Vector3 from = Center(node) + outward * (half - .6f) + Vector3.up * 1.2f;
                    var facing = Quaternion.LookRotation(-outward);
                    if (Physics.BoxCast(from, new Vector3(2.5f, .9f, .05f), -outward, out var hit, facing, 5.4f, 1, QueryTriggerInteraction.Ignore))
                        throw new InvalidOperationException($"문 앞 통행 공간이 막혔습니다: {node.index} -> {next} ({node.Title}, {hit.collider.name}, 시드 {Layout.seed})");
                }
        }
        public void ValidateNavigation()
        {
            var path = new NavMeshPath();
            foreach (var room in Rooms)
            {
                if (!NavMesh.SamplePosition(room.walkPoint.position, out var start, 2, NavMesh.AllAreas)) throw new InvalidOperationException("방 바닥의 이동 영역 누락: " + room.name);
                foreach (int next in room.connections)
                {
                    if (!NavMesh.SamplePosition(Rooms[next].walkPoint.position, out var end, 2, NavMesh.AllAreas)
                        || !NavMesh.CalculatePath(start.position, end.position, NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete)
                        throw new InvalidOperationException("방 사이 경로가 끊겼습니다: " + room.roomIndex + " -> " + next);
                }
                foreach (var spawn in room.tacticalSpawns)
                {
                    if (!NavMesh.SamplePosition(spawn.transform.position, out var at, .8f, NavMesh.AllAreas))
                        throw new InvalidOperationException($"적 생성 지점의 이동 영역 누락: {room.template}/{spawn.name} {spawn.transform.localPosition}");
                    if (!NavMesh.CalculatePath(start.position, at.position, NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete)
                        throw new InvalidOperationException($"적 생성 지점까지 경로가 끊겼습니다: {room.template}/{spawn.name} {spawn.transform.localPosition} ({path.status})");
                }
            }
        }

        DungeonRoom BuildRoom(DungeonNode node)
        {
            if (node.template == RoomTemplate.BossArena)
            {
                var arena = BuildBossRoom(node);
                ruinsVisibility?.Room(node.index, arena.transform, node.Size, 14);
                return arena;
            }
            Vector3 center = Center(node); Vector2 size = node.Size;
            var root = new GameObject(node.index + " " + node.Title); root.transform.SetParent(node.template == RoomTemplate.Antechamber ? BossGeometry.transform : World.transform); root.transform.position = center;
            var room = root.AddComponent<DungeonRoom>();
            room.roomIndex = node.index; room.combatNumber = node.index + 1; room.rewardRoom = node.template == RoomTemplate.Treasury;
            room.displayName = node.Title; room.template = node.template; room.roomSize = size; room.connections = node.neighbors;
            room.EliteReward = room.rewardRoom && expeditionDepth >= 6 && (Layout.seed & 1) == 0;
            if (room.EliteReward) room.displayName = "경비 보물고";
            else if (room.rewardRoom && expeditionDepth >= 3) room.displayName = "보급 창고";
            var trigger = root.AddComponent<BoxCollider>(); trigger.isTrigger = true; trigger.center = Vector3.up * 3; trigger.size = new Vector3(size.x - 5, 7, size.y - 5);
            Floor(center, size.x, size.y, root.transform);
            float height = node.template switch
            {
                RoomTemplate.FungalCave => 8.8f,
                RoomTemplate.FloodedCrypt => 7,
                RoomTemplate.Gallery => 8,
                RoomTemplate.Antechamber => 7,
                RoomTemplate.Arrival => 6.4f,
                RoomTemplate.DesertBasin => 2.8f,
                RoomTemplate.JungleBridge or RoomTemplate.JungleFork => 7.2f,
                RoomTemplate.AshPass => 8.2f,
                _ => 5.8f
            };
            if (Region == DungeonRegion.Ruins || node.template is RoomTemplate.Antechamber or RoomTemplate.Arrival)
                Cube("Ceiling", center + Vector3.up * (height + .15f), new Vector3(size.x + 1, .3f, size.y + 1), palette.stone, root.transform).layer = 2;
            ruinsVisibility?.Room(node.index, root.transform, size, height);
            var fill = new GameObject("Room Fill Light").AddComponent<Light>();
            fill.transform.SetParent(root.transform); fill.transform.position = center + Vector3.up * (height - 1);
            fill.type = LightType.Point; fill.range = Mathf.Max(size.x, size.y); fill.intensity = 2;
            fill.color = new Color(.73f, .82f, 1); fill.shadows = LightShadows.None;
            var gates = new List<GameObject>();
            var entrances = new List<Transform>();
            foreach (var direction in new[] { Vector3.forward, Vector3.back, Vector3.right, Vector3.left })
            {
                var neighbor = node.neighbors.Select(i => Layout.nodes[i])
                    .FirstOrDefault(next => Vector3.Dot((Center(next) - center).normalized, direction) > .9f);
                bool port = neighbor != null;
                Boundary(center, size, height, direction, port, neighbor?.template == RoomTemplate.BossArena, root.transform, gates);
                if (port)
                {
                    float half = Mathf.Abs(direction.x) > .5f ? size.x / 2 : size.y / 2;
                    var entry = Marker("Door Approach", center + direction * (half - 3) + Vector3.up * .05f, root.transform);
                    entry.rotation = Quaternion.LookRotation(-direction); entrances.Add(entry);
                }
            }
            room.gates = gates.ToArray();
            room.entrances = entrances.ToArray();
            room.walkPoint = Marker("Ground Route", center + new Vector3(0, .05f, -size.y / 2 + 5), root.transform);
            if (room.rewardRoom)
            {
                var chest = Prop(palette.chest, center + Vector3.forward * 2, new Vector3(3, 1.8f, 2), 0, root.transform, true);
                var item = chest.AddComponent<RogueInteractable>(); item.kind = InteractionKind.Treasure; item.prompt = "보상 상자 열기"; item.focusOffset = Vector3.up * 1.1f;
                Prop(palette.coins, center + new Vector3(-2.5f, 0, 2), Vector3.one * 1.2f, 0, root.transform);
                if (room.EliteReward) BuildEliteGuards(room);
                else room.tacticalSpawns = Array.Empty<TacticalSpawn>();
            }
            else if (node.template == RoomTemplate.FungalCave || node.template == RoomTemplate.FloodedCrypt)
                BuildSceneryEncounter(node, room, fill);
            else if (node.template == RoomTemplate.Antechamber)
                BuildAntechamberSupply(room, Layout.nodes[^1].forward);
            else if (node.template == RoomTemplate.Arrival)
                DressArrivalRoom(node, room, fill);
            else if (node.template >= RoomTemplate.DesertBasin)
                BuildRegionEncounter(node, room);
            else BuildEncounter(node, room);
            if (node.template != RoomTemplate.Arrival)
            {
                DressRegionRoom(room, fill);
                DressRegionalLandmarks(room);
                Sign(room.displayName, center + new Vector3(0, height - .8f, size.y / 2 - .5f), root.transform);
            }
            return room;
        }

        void DressArrivalRoom(DungeonNode node, DungeonRoom room, Light fill)
        {
            Vector3 center = room.transform.position;
            Vector3 forward = (Center(Layout.nodes[node.neighbors[0]]) - center).normalized;
            var facing = Quaternion.LookRotation(forward);
            fill.color = new Color(.69f, .82f, 1);
            fill.intensity = 2.55f;
            var label = Sign("전투 구역", center + forward * 8.46f + Vector3.up * 5.34f, room.transform);
            label.transform.rotation = facing;
            label.fontSize = 3.25f;
        }

        void BuildEncounter(DungeonNode node, DungeonRoom room)
        {
            var parent = room.transform; Vector3 c = parent.position; Vector2 size = node.Size;
            var spawns = new List<TacticalSpawn>();
            void spawn(EnemyRole role, Vector3 position, Vector3[] points) =>
                spawns.Add(AddTacticalSpawn(parent, role, position, points));
            if (node.template == RoomTemplate.Gallery)
            {
                Cube("Balcony", c + new Vector3(0, 3.4f, 15), new Vector3(34, .4f, 6.1f), palette.stone, parent);
                for (int side = -1; side <= 1; side += 2)
                {
                    // 좌우 출입문은 z=0. 경사로는 z=4 이후의 뒤쪽에만 배치
                    Ramp(c + new Vector3(side * 15, 0, 8), 3.6f, 8, 3.5f, parent);
                    Cube("Balcony Support", c + new Vector3(side * 11, 1.6f, 16), new Vector3(.7f, 3.2f, .7f), palette.iron, parent);
                    // 경사로가 닿는 양 끝은 난간을 비워 상층으로 올라갈 수 있게 함
                    Cube("Balcony Parapet", c + new Vector3(side * 11.5f, 4.05f, 11.9f), new Vector3(2, .9f, .45f), palette.stone, parent);
                    spawn(EnemyRole.Sniper, new Vector3(side * 8, 3.65f, 13.5f), new[] { new Vector3(side * 5, 3.65f, 14), new Vector3(side * 10, 3.65f, 15.5f) });
                }
                Cube("Balcony Center Cover", c + new Vector3(0, 4.05f, 11.9f), new Vector3(8, .9f, .45f), palette.stone, parent);
                for (int side = -1; side <= 1; side += 2) Torch(c + new Vector3(side * 10, 5.6f, size.y / 2 - .4f), Vector3.back, parent);
                Cover(c + new Vector3(-5, 0, 1), parent); Cover(c + new Vector3(5, 0, 1), parent);
                var groundPositions = new[] { new Vector3(-10, .05f, -6), new Vector3(10, .05f, -6), new Vector3(-10, .05f, 7), new Vector3(10, .05f, 7) };
                spawn(EnemyRole.Flanker, new Vector3(-9, .05f, 5), groundPositions);
                spawn(expeditionDepth >= 6 ? EnemyRole.Flanker : EnemyRole.Skirmisher,
                    new Vector3(9, .05f, 3), groundPositions);
                spawn(EnemyRole.Rifleman, new Vector3(-7, .05f, -6), groundPositions);
                spawn(EnemyRole.Rifleman, new Vector3(7, .05f, -6), groundPositions);
            }
            else if (node.template == RoomTemplate.Entry)
            {
                Cover(c + new Vector3(-5, 0, 0), parent); Cover(c + new Vector3(5, 0, 0), parent);
                spawn(EnemyRole.Rifleman, new Vector3(-7, .05f, 5), GroundPoints(size));
                spawn(EnemyRole.Skirmisher, new Vector3(7, .05f, 5), GroundPoints(size));
                spawn(EnemyRole.Rifleman, new Vector3(0, .05f, 8), GroundPoints(size));
            }
            else if (node.template == RoomTemplate.WideHall)
            {
                foreach (int side in new[] { -1, 1 })
                {
                    Cover(c + new Vector3(side * 8, 0, -4), parent);
                    Cover(c + new Vector3(side * 11, 0, 5), parent);
                    var lane = new[] { new Vector3(side * 14, .05f, -8), new Vector3(side * 15, .05f, 0), new Vector3(side * 13, .05f, 9) };
                    spawn(EnemyRole.Skirmisher, lane[0], lane);
                    spawn(EnemyRole.Skirmisher, lane[2], lane);
                }
                spawn(EnemyRole.Rifleman, new Vector3(-5, .05f, 9), GroundPoints(size));
                spawn(expeditionDepth >= 3 ? EnemyRole.Shield : EnemyRole.Flanker,
                    new Vector3(5, .05f, -9), GroundPoints(size));
            }
            else if (node.template == RoomTemplate.PillarCourt)
            {
                foreach (float x in new[] { -6f, 6f }) foreach (float z in new[] { -5f, 5f })
                    Prop(palette.column, c + new Vector3(x, 0, z), new Vector3(2, 5, 2), 0, parent, true);
                var corners = new[] { new Vector3(-9, .05f, -6), new Vector3(9, .05f, -6), new Vector3(-9, .05f, 6), new Vector3(9, .05f, 6) };
                int side = ((Layout.seed + node.index) & 1) == 0 ? -1 : 1;
                spawn(EnemyRole.Flanker, new Vector3(side * 9, .05f, -6), corners);
                spawn(EnemyRole.Flanker, new Vector3(-side * 9, .05f, 6), corners);
                spawn(expeditionDepth >= 3 ? EnemyRole.Shield : EnemyRole.Flanker, new Vector3(0, .05f, 5), corners);
                spawn(EnemyRole.Rifleman, new Vector3(-side * 9, .05f, -7), corners);
                spawn(EnemyRole.Rifleman, new Vector3(side * 9, .05f, 8), corners);
            }
            else
            {
                Cube("Central Divider", c + new Vector3(0, 1.6f, 0), new Vector3(2, 3.2f, 13), palette.stone, parent);
                Cover(c + new Vector3(-7, 0, 3), parent);
                Cover(c + new Vector3(7, 0, -3), parent);
                var approaches = new[] { new Vector3(-12, .05f, -7), new Vector3(-12, .05f, 9), new Vector3(12, .05f, -9), new Vector3(12, .05f, 7) };
                spawn(EnemyRole.Flanker, approaches[1], approaches);
                spawn(EnemyRole.Flanker, approaches[2], approaches);
                spawn(EnemyRole.Rifleman, new Vector3(-5, .05f, -7), approaches);
                spawn(EnemyRole.Rifleman, new Vector3(5, .05f, 7), approaches);
                spawn(EnemyRole.Skirmisher, new Vector3(8, .05f, 7), approaches);
            }
            spawn(EnemyRole.Flanker, new Vector3(-3, .05f, -size.y / 2 + 6), GroundPoints(size)); spawns.Last().minimumDepth = 3;
            spawn(EnemyRole.Rifleman, new Vector3(3, .05f, -size.y / 2 + 6), GroundPoints(size)); spawns.Last().minimumDepth = 5;
            spawn(EnemyRole.Skirmisher, new Vector3(size.x * .31f, .05f, -size.y * .28f), GroundPoints(size)); spawns.Last().minimumDepth = 8;
            room.tacticalSpawns = spawns.ToArray();
        }

        void BuildEliteGuards(DungeonRoom room)
        {
            var parent = room.transform;
            var positions = new[] { new Vector3(-5, .05f, -4), new Vector3(5, .05f, -4), new Vector3(-5, .05f, 4), new Vector3(5, .05f, 4) };
            // 24m 방의 좌우 출입문 앞 6m까지 비워 둔다.
            Cover(parent.position + new Vector3(-3.9f, 0, 0), parent);
            Cover(parent.position + new Vector3(3.9f, 0, 0), parent);
            var points = positions.Select(point => Marker("Elite Cover", parent.position + point, parent)).ToArray();
            var roles = new[] { EnemyRole.Shield, EnemyRole.Flanker, EnemyRole.Rifleman };
            room.tacticalSpawns = roles.Select((role, i) =>
            {
                var spawn = Marker(role.ToString(), points[i].position, parent).gameObject.AddComponent<TacticalSpawn>();
                spawn.role = role;
                spawn.positions = points;
                return spawn;
            }).ToArray();
        }

        Vector3[] GroundPoints(Vector2 size) => new[] { new Vector3(-size.x / 2 + 5, .05f, -5), new Vector3(size.x / 2 - 5, .05f, -5), new Vector3(-size.x / 2 + 5, .05f, 5), new Vector3(size.x / 2 - 5, .05f, 5) };
        void Cover(Vector3 p, Transform parent) => Prop(palette.box, p, new Vector3(3, 1.25f, 2), 0, parent, true);

        void Ramp(Vector3 midpoint, float height, float run, float width, Transform parent)
        {
            var ramp = WalkableRamp("Walkable Ramp", midpoint, height, run, width, Quaternion.identity, parent);
            for (int side = -1; side <= 1; side += 2)
            {
                var rail = Cube("Ramp Rail", midpoint + new Vector3(side * (width / 2 + .1f), height / 2 + .4f, 0), new Vector3(.15f, .8f, Mathf.Sqrt(run * run + height * height)), palette.iron, parent);
                rail.transform.rotation = ramp.transform.rotation;
            }
        }

        GameObject WalkableRamp(string name, Vector3 footMidpoint, float height, float run, float width, Quaternion heading, Transform parent)
        {
            const float thickness = .3f;
            float angle = Mathf.Atan2(height, run) * Mathf.Rad2Deg;
            var rotation = heading * Quaternion.Euler(-angle, 0, 0);
            Vector3 surfaceMidpoint = footMidpoint + Vector3.up * (height * .5f);
            // 상판 끝이 지정한 바닥과 발코니 높이에 정확히 닿도록 회전축 기준으로 두께를 뺀다.
            var ramp = Cube(name, surfaceMidpoint - rotation * Vector3.up * (thickness * .5f),
                new Vector3(width, thickness, Mathf.Sqrt(run * run + height * height)), palette.stone, parent);
            ramp.transform.rotation = rotation;
            return ramp;
        }

        void Boundary(Vector3 c, Vector2 size, float height, Vector3 direction, bool port, bool bossDoor,
            Transform parent, List<GameObject> gates)
        {
            bool horizontal = Mathf.Abs(direction.z) > .5f;
            Vector3 tangent = horizontal ? Vector3.right : Vector3.forward;
            float half = (horizontal ? size.y : size.x) / 2;
            float width = horizontal ? size.x : size.y;
            Vector3 wallCenter = c + direction * half;
            var template = parent.GetComponent<DungeonRoom>().template;
            if (template is RoomTemplate.DesertBasin or RoomTemplate.AshPass)
            {
                RockBoundary(wallCenter, width, height, horizontal, port, parent, template == RoomTemplate.AshPass);
                if (port) gates.Add(Gate(wallCenter, horizontal, parent, 6, template == RoomTemplate.AshPass ? 4.5f : 2.8f));
                return;
            }
            if (port)
            {
                float doorWidth = bossDoor ? 8 : 6, doorHeight = bossDoor ? 6 : 4.5f;
                float length = width / 2 - doorWidth / 2;
                foreach (int sign in new[] { -1, 1 }) WallSegment(wallCenter + tangent * sign * (doorWidth / 2 + length / 2), length, height, horizontal, parent);
                Cube("Door Lintel", wallCenter + Vector3.up * (doorHeight + (height - doorHeight) / 2), horizontal ? new Vector3(doorWidth, height - doorHeight, .8f) : new Vector3(.8f, height - doorHeight, doorWidth), palette.stone, parent);
                gates.Add(Gate(wallCenter, horizontal, parent, doorWidth, doorHeight));
            }
            else WallSegment(wallCenter, width, height, horizontal, parent);
            foreach (int sign in new[] { -1, 1 }) Torch(wallCenter + tangent * sign * (width / 2 - 5) - direction * .4f + Vector3.up * 2.5f, -direction, parent);
        }

        void WallSegment(Vector3 p, float length, float height, bool horizontal, Transform parent)
        {
            Proxy("Wall Collider", p + Vector3.up * height / 2, horizontal ? new Vector3(length, height, .8f) : new Vector3(.8f, height, length), parent);
            int count = Mathf.CeilToInt(length / 4);
            Vector3 tangent = horizontal ? Vector3.right : Vector3.forward;
            for (int i = 0; i < count; i++) Prop(palette.wall, p + tangent * (-length / 2 + length / count * (i + .5f)), new Vector3(length / count, height, .8f), horizontal ? 0 : 90, parent);
        }

        void BuildCorridor(DungeonNode a, DungeonNode b)
        {
            Vector3 direction = (Center(b) - Center(a)).normalized;
            bool horizontal = Mathf.Abs(direction.x) > .5f;
            float halfA = (horizontal ? a.Size.x : a.Size.y) / 2;
            float halfB = (horizontal ? b.Size.x : b.Size.y) / 2;
            Vector3 from = Center(a) + direction * halfA, to = Center(b) - direction * halfB, center = (from + to) / 2;
            float length = Vector3.Distance(from, to);
            bool bossLink = b.template == RoomTemplate.BossArena || a.template == RoomTemplate.BossArena;
            float corridorWidth = bossLink ? 8 : 6, corridorHeight = bossLink ? 6 : 4.5f;
            var root = new GameObject("Corridor " + a.index + " - " + b.index); root.transform.SetParent(bossLink ? BossGeometry.transform : World.transform);
            Floor(center, horizontal ? length : corridorWidth, horizontal ? corridorWidth : length, root.transform);
            if (Region == DungeonRegion.Ruins || bossLink || a.template is RoomTemplate.Arrival or RoomTemplate.Antechamber
                || b.template is RoomTemplate.Arrival or RoomTemplate.Antechamber)
            {
                float roofLength = length + .36f;
                Cube("Corridor Ceiling", center + Vector3.up * (corridorHeight + .15f),
                    horizontal ? new Vector3(roofLength, .3f, corridorWidth + .8f) : new Vector3(corridorWidth + .8f, .3f, roofLength),
                    palette.stone, root.transform).layer = 2;
            }
            Vector3 side = Vector3.Cross(Vector3.up, direction);
            for (int sign = -1; sign <= 1; sign += 2)
            {
                Vector3 p = center + side * sign * (corridorWidth / 2 + .4f);
                WallSegment(p, length, corridorHeight, horizontal, root.transform);
                Torch(center + side * sign * corridorWidth / 2 + Vector3.up * 2.5f, -side * sign, root.transform);
            }
            if (bossLink) DressBossApproach(from, to, direction, root.transform);
            if (a.index == RouteFork) MarkRoute(b.index, from, direction);
            else if (b.index == RouteFork) MarkRoute(a.index, to, -direction);
            ruinsVisibility?.Corridor(a.index, b.index, root.transform, from, to, direction, corridorWidth, corridorHeight);
        }

        void MarkRoute(int next, Vector3 door, Vector3 direction)
        {
            if (SupplyRoute < 0 || TreasureRoute < 0 || (next != SupplyRoute && next != TreasureRoute)) return;
            bool supply = next == SupplyRoute;
            var fork = Rooms[RouteFork];
            var rotation = Quaternion.LookRotation(direction);
            float setback = fork.template is RoomTemplate.DesertBasin or RoomTemplate.AshPass ? 1.65f : .51f;
            Vector3 mount = door + rotation * Vector3.right * 4.75f - direction * setback + Vector3.up * 2.37f;
            var frame = Marker("Route Sign", mount, fork.transform);
            frame.rotation = rotation;
            var board = Cube("Route Sign Backplate", mount, new Vector3(3.38f, .72f, .13f), palette.iron, frame, false);
            board.transform.rotation = rotation;
            var text = Sign(supply ? "보급 경로" : Rooms[TreasureDestination].EliteReward ? "정예 보상" : "유물 보상",
                mount - direction * .078f, frame);
            text.name = supply ? "Resupply Route Sign" : "Treasure Route Sign";
            text.transform.rotation = rotation;
            text.fontSize = 3.2f;
            text.color = supply ? new Color(.52f, 1, .78f) : new Color(1, .80f, .44f);
            text.rectTransform.sizeDelta = new Vector2(3.2f, .68f);
            text.textWrappingMode = TextWrappingModes.NoWrap;
            if (routeSignFont == null)
            {
                routeSignFont = new Material(text.fontSharedMaterial) { name = "One-sided route lettering" };
                routeSignFont.SetFloat("_CullMode", (float)UnityEngine.Rendering.CullMode.Back);
            }
            text.fontSharedMaterial = routeSignFont;
        }

        GameObject Gate(Vector3 p, bool horizontal, Transform parent, float width = 6, float height = 4.5f)
        {
            var root = new GameObject("Combat Gate"); root.transform.SetParent(parent); root.transform.position = p;
            if (!horizontal) root.transform.rotation = Quaternion.Euler(0, 90, 0);
            var collider = root.AddComponent<BoxCollider>(); collider.center = Vector3.up * (height / 2); collider.size = new Vector3(width, height, .35f);
            var obstacle = root.AddComponent<NavMeshObstacle>(); obstacle.shape = NavMeshObstacleShape.Box; obstacle.center = collider.center; obstacle.size = collider.size; obstacle.carving = true;
            for (int i = -4; i <= 4; i++)
            {
                var bar = Cube("Bar", p, new Vector3(.14f, height, .16f), palette.iron, root.transform, false);
                bar.transform.localPosition = new Vector3(i * width * .10833f, height / 2, 0); bar.transform.localRotation = Quaternion.identity;
            }
            var seal = Cube("Seal", p, new Vector3(width, .1f, .2f), palette.seal, root.transform, false); seal.transform.localPosition = Vector3.up * (height / 2); seal.transform.localRotation = Quaternion.identity;
            root.SetActive(false); return root;
        }

        GameObject BuildReturnPortal(DungeonRoom room)
        {
            var root = new GameObject("Return Portal");
            var frame = root.transform;
            frame.SetParent(room.transform);
            frame.SetPositionAndRotation(Boss.Local(new Vector3(0, 0, Boss.HasOpenArena ? 43 : 32)), Boss.facing);

            var arch = new GameObject("Stone Portal Arch", typeof(MeshFilter), typeof(MeshRenderer));
            arch.transform.SetParent(frame, false);
            arch.GetComponent<MeshFilter>().sharedMesh = palette.portalArch;
            arch.GetComponent<MeshRenderer>().sharedMaterials = new[] { palette.stone, palette.iron, palette.portalTrim };

            for (int side = -1; side <= 1; side += 2)
            {
                Prop(palette.column, frame.TransformPoint(new Vector3(side * 2.06f, 0, 0)),
                    new Vector3(.94f, 2.11f, 1.14f), frame.eulerAngles.y, frame);
                Detail(frame, "Return Portal Trim", new Vector3(side * 1.79f, 1.16f, -.58f),
                    new Vector3(.055f, 1.62f, .05f), palette.portalTrim);
            }
            Detail(frame, "Portal Threshold", new Vector3(0, .045f, -.3f), new Vector3(4.75f, .09f, 1.75f), palette.stone);
            Detail(frame, "Inner Threshold", new Vector3(0, .105f, -.12f), new Vector3(3.42f, .10f, 1.12f), palette.iron);

            var surface = GameObject.CreatePrimitive(PrimitiveType.Quad);
            surface.name = "Animated Return Portal";
            surface.transform.SetParent(frame, false);
            surface.transform.localPosition = new Vector3(0, 2.31f, .06f);
            surface.transform.localScale = new Vector3(5.2f, 4.9f, 1);
            var collider = surface.GetComponent<Collider>();
            collider.enabled = false;
            Destroy(collider);
            var renderer = surface.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = palette.portalSurface;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            var light = AccentLight(frame, new Vector3(0, 2, -.85f), 12, 0, new Color(.52f, .43f, 1));
            root.AddComponent<ReturnPortalVisual>().Configure(renderer, light);
            var item = root.AddComponent<RogueInteractable>();
            item.kind = InteractionKind.Return;
            item.prompt = expeditionDepth == DungeonLayout.MaxDepth ? "정산 후 귀환" : "하강 또는 귀환";
            item.focusOffset = Vector3.up * 1.7f;
            Sign(DungeonNames.Passage, frame.TransformPoint(new Vector3(0, 4.95f, -.28f)), frame);
            frame.GetChild(frame.childCount - 1).rotation = frame.rotation;
            root.SetActive(false);
            return root;
        }

        void Floor(Vector3 p, float width, float depth, Transform parent)
        {
            if (Region == DungeonRegion.Desert || Region == DungeonRegion.Ash)
            {
                var floor = Cube(Region == DungeonRegion.Desert ? "Sand Court Floor" : "Ash Court Floor",
                    p - Vector3.up * .25f, new Vector3(width, .5f, depth), palette.stone, parent);
                DressRegionGround(floor, width, depth);
                return;
            }
            Proxy("Floor", p - Vector3.up * .25f, new Vector3(width, .5f, depth), parent);
            int nx = Mathf.CeilToInt(width / 5), nz = Mathf.CeilToInt(depth / 5);
            for (int x = 0; x < nx; x++) for (int z = 0; z < nz; z++)
                Prop(palette.floor, p + new Vector3(-width / 2 + width / nx * (x + .5f), -.18f, -depth / 2 + depth / nz * (z + .5f)), new Vector3(width / nx, .18f, depth / nz), 0, parent);
        }

        GameObject Prop(GameObject source, Vector3 p, Vector3 size, float yaw, Transform parent, bool solid = false,
            bool preserveSourceMaterials = false)
        {
            var root = new GameObject(source.name); root.transform.SetParent(parent); root.transform.position = p;
            var model = Instantiate(source, root.transform); model.transform.localPosition = Vector3.zero;
            var renderers = model.GetComponentsInChildren<Renderer>(); var bounds = renderers[0].bounds;
            if (!preserveSourceMaterials)
                foreach (var renderer in renderers) renderer.sharedMaterial = palette.atlas;
            foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
            model.transform.localScale = Vector3.Scale(model.transform.localScale, new Vector3(size.x / bounds.size.x, size.y / bounds.size.y, size.z / bounds.size.z));
            bounds = renderers[0].bounds; foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
            model.transform.position += new Vector3(p.x - bounds.center.x, p.y - bounds.min.y, p.z - bounds.center.z);
            root.transform.rotation = Quaternion.Euler(0, yaw, 0);
            if (solid) { var collider = root.AddComponent<BoxCollider>(); collider.center = Vector3.up * size.y / 2; collider.size = size; }
            if (!preserveSourceMaterials)
            {
                if (Region != DungeonRegion.Ruins && (source == palette.wall || source == palette.floor || source == palette.column))
                    TintRegionProp(renderers);
                if (source == palette.wall || source == palette.floor)
                    CollectMasonry(source, parent, renderers);
            }
            return root;
        }
        void Torch(Vector3 point, Vector3 inward, Transform parent)
        {
            var size = new Vector3(.45f, 1.05f, .45f);
            var root = Prop(palette.torch, point, size, Quaternion.LookRotation(inward).eulerAngles.y, parent);
            var mount = root.AddComponent<WallTorchMount>(); mount.wallPoint = point; mount.inwardNormal = inward;
            mount.localPlateCenter = Vector3.Scale(palette.torchPlateRatio, size); mount.localHeadCenter = Vector3.Scale(palette.torchHeadRatio, size);
            root.transform.position += point + inward * .005f - root.transform.TransformPoint(mount.localPlateCenter);
            var light = new GameObject("Torch Light").AddComponent<Light>(); light.transform.SetParent(root.transform); light.transform.position = root.transform.TransformPoint(mount.localHeadCenter) + inward * .12f;
            light.type = LightType.Point; light.range = 12; light.intensity = 4; light.color = new Color(1, .68f, .32f);
        }
        GameObject Cube(string name, Vector3 p, Vector3 size, Material material, Transform parent, bool collider = true)
        {
            var root = GameObject.CreatePrimitive(PrimitiveType.Cube); root.name = name; root.transform.SetParent(parent); root.transform.position = p; root.transform.localScale = size; root.GetComponent<Renderer>().sharedMaterial = material;
            if (material == palette.stone && Region != DungeonRegion.Ruins)
                TintScenery(root, RegionMasonry, .23f);
            if (!collider)
            {
                var component = root.GetComponent<Collider>(); component.enabled = false;
                if (Application.isPlaying) Destroy(component); else DestroyImmediate(component);
            }
            return root;
        }
        void Proxy(string name, Vector3 p, Vector3 size, Transform parent) { var root = Cube(name, p, size, palette.stone, parent); root.GetComponent<Renderer>().enabled = false; }
        Transform Marker(string name, Vector3 p, Transform parent) { var root = new GameObject(name).transform; root.SetParent(parent); root.position = p; return root; }
        TextMeshPro Sign(string title, Vector3 p, Transform parent)
        {
            var text = new GameObject(title).AddComponent<TextMeshPro>(); text.transform.SetParent(parent); text.transform.position = p;
            text.font = palette.font; text.fontSize = 4; text.text = title; text.alignment = TextAlignmentOptions.Center; text.color = new Color(1, .8f, .4f); text.rectTransform.sizeDelta = new Vector2(14, 1.2f);
            return text;
        }
    }
}
