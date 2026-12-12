using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace FPSGame
{
    public enum RoomTemplate
    {
        Entry, WideHall, PillarCourt, FlankCourt, Gallery, Treasury, Fortress, Antechamber, BossArena,
        FungalCave, FloodedCrypt, DesertBasin, DesertRidge, JungleFork, JungleBridge, JungleGrove, JungleShrine, AshPass, AshBastion,
        Arrival
    }

    public enum DungeonShape { Compact, Wide, Deep }
    public enum DungeonRegion { Ruins, Desert, Jungle, Ash }

    [Serializable]
    public class DungeonNode
    {
        public int index;
        public Vector2Int cell;
        public RoomTemplate template;
        public bool exit;
        public int[] neighbors;
        public bool worldOverride, foundry, fossil;
        public Vector2 worldCenter;
        public Vector2Int forward;
        public Vector2Int terrainForward = Vector2Int.up;
        public Vector2 Size
        {
            get
            {
                Vector2 metrics = TemplateSize;
                return terrainForward.x == 0 ? metrics : new Vector2(metrics.y, metrics.x);
            }
        }
        Vector2 TemplateSize => template == RoomTemplate.BossArena ? Vector2.one * (foundry ? 104 : 80) : template == RoomTemplate.Antechamber ? new Vector2(24, 24) : template == RoomTemplate.WideHall ? new Vector2(44, 36)
            : template == RoomTemplate.FungalCave ? new Vector2(42, 36)
            : template == RoomTemplate.FloodedCrypt ? new Vector2(44, 40)
            : template == RoomTemplate.Gallery ? new Vector2(40, 40)
            : template == RoomTemplate.FlankCourt ? new Vector2(38, 32)
            : template == RoomTemplate.PillarCourt ? new Vector2(32, 38)
            : template == RoomTemplate.Fortress ? new Vector2(42, 38)
            : template == RoomTemplate.DesertBasin ? new Vector2(78, 72)
            : template == RoomTemplate.DesertRidge ? new Vector2(42, 38)
            : template == RoomTemplate.JungleBridge || template == RoomTemplate.JungleFork ? new Vector2(48, 46)
            : template == RoomTemplate.JungleGrove || template == RoomTemplate.JungleShrine ? new Vector2(40, 40)
            : template == RoomTemplate.AshPass ? new Vector2(28, 48)
            : template == RoomTemplate.AshBastion ? new Vector2(42, 36)
            : template == RoomTemplate.Arrival ? new Vector2(18, 18)
            : template == RoomTemplate.Treasury ? new Vector2(24, 26) : new Vector2(28, 28);
        public string Title => fossil ? "화석 발굴장" : foundry ? "폐제련소" : Titles[(int)template];
        static readonly string[] Titles =
        {
            "관문", "중앙 홀", "기둥 뜰", "이중 통로", "상층 회랑", "보물고", "방어 진지",
            "전실", "전투장", "버섯 동굴", "침수 묘실", "모래 분지", "사암 능선", "밀림 갈림길",
            "수관 다리", "밀림 폐허", "안쪽 신전", "채석로", "사격 진지", "진입실"
        };
    }

    // 연결 구조를 먼저 뽑고 조건을 만족하는 지도에 방 템플릿 배치
    [Serializable]
    public class DungeonLayout
    {
        public const float CellSize = 60;
        public const int MaxDepth = 10;
        public const int BossKindCount = (int)BossKind.Tyrannosaur + 1;
        public const int AllBossKinds = (1 << BossKindCount) - 1;
        public static int BossBit(BossKind kind) => 1 << (int)kind;
        public static BossKind BossAtDepth(int depth) => depth switch
        {
            <= 1 => BossKind.Mimic,
            2 => BossKind.Enforcer,
            3 => BossKind.Marksman,
            4 => BossKind.Bombardier,
            5 => BossKind.Anglerfish,
            6 => BossKind.Twins,
            7 => BossKind.Ghost,
            8 => BossKind.Wyvern,
            9 => BossKind.Colossus,
            _ => BossKind.Tyrannosaur
        };
        public int seed;
        public DungeonNode[] nodes;
        public int bossKind;
        public DungeonShape shape;
        public DungeonRegion region;
        public float CellSpacing => CellSize;
        public static DungeonRegion RegionAtDepth(int depth) => depth switch
        {
            <= 3 => DungeonRegion.Ruins,
            <= 6 => DungeonRegion.Desert,
            <= 8 => DungeonRegion.Jungle,
            _ => DungeonRegion.Ash
        };
        public string RegionName => region switch
        {
            DungeonRegion.Desert => "마른 강",
            DungeonRegion.Jungle => "밀림 사원",
            DungeonRegion.Ash => "현무암 채석장",
            _ => DungeonNames.Ruins
        };
        public int ExitIndex => nodes.Length - 1;
        public int ArrivalIndex => nodes.Length - 3;
        public string Signature => string.Join(";", nodes.Select(n => n.cell + ":" + n.template + (n.foundry ? "-Foundry" : "") + ":" + string.Join(",", n.neighbors)));
        static readonly Vector2Int[] Directions = { Vector2Int.up, Vector2Int.right, Vector2Int.down, Vector2Int.left };

        public static DungeonLayout Create(int seed, int depth = 1, BossKind? testBoss = null)
        {
            var random = new System.Random(seed);
            int bossKind = (int)BossAtDepth(depth);
            if (depth < MaxDepth && testBoss is BossKind selected && (int)selected >= 0 && (int)selected < (int)BossKind.Tyrannosaur)
                bossKind = (int)selected;
            DungeonRegion region = RegionAtDepth(depth);
            if (region != DungeonRegion.Ruins) return CreateRegion(seed, region, bossKind, random);
            DungeonShape shape = (DungeonShape)new System.Random(seed ^ 0x4C55F2).Next(3);
            int halfWidth = shape == DungeonShape.Wide ? 3 : 2;
            int maxDepth = shape == DungeonShape.Deep ? 5 : shape == DungeonShape.Wide ? 3 : 4;
            for (int attempt = 0; attempt < 600; attempt++)
            {
                int count = random.Next(7, 10);
                var cells = new List<Vector2Int> { Vector2Int.zero, Vector2Int.up };
                while (cells.Count < count)
                {
                    var frontier = cells.Skip(1).SelectMany(c => Directions.Select(d => c + d)).Distinct()
                        .Where(c => !cells.Contains(c) && c.x >= -halfWidth && c.x <= halfWidth && c.y >= 1 && c.y <= maxDepth
                            && (Mathf.Abs(c.x) + Mathf.Abs(c.y) != 1)).ToArray();
                    if (frontier.Length == 0) break;
                    cells.Add(frontier[random.Next(frontier.Length)]);
                }
                if (cells.Count != count) continue;
                if (shape == DungeonShape.Wide && cells.Max(c => c.x) - cells.Min(c => c.x) < 3) continue;
                if (shape == DungeonShape.Deep && cells.Max(c => c.y) < 4) continue;
                var links = cells.Select(c => cells.Select((p, i) => new { p, i }).Where(x => Manhattan(x.p, c) == 1).Select(x => x.i).ToArray()).ToArray();
                int edgeCount = links.Sum(n => n.Length) / 2;
                var leaves = Enumerable.Range(1, count - 1).Where(i => links[i].Length == 1).ToArray();
                if (edgeCount < count || leaves.Length < 2 || !links.Any(n => n.Length >= 3)) continue;
                int[] distances = Distances(links, 0);
                var boundaryLeaves = leaves.Where(i => cells[i].x == cells.Min(c => c.x) || cells[i].x == cells.Max(c => c.x) || cells[i].y == cells.Min(c => c.y) || cells[i].y == cells.Max(c => c.y)).Where(i => distances[i] >= 3).ToArray();
                if (boundaryLeaves.Length == 0) continue;
                int exit = boundaryLeaves.OrderByDescending(i => distances[i]).First();
                if (distances[exit] < 3) continue;
                var rewards = leaves.Where(i => i != exit && distances[i] >= 2).ToArray();
                if (rewards.Length == 0) continue;
                int reward = rewards[random.Next(rewards.Length)];
                var order = Enumerable.Range(0, count).Where(i => i != exit).Concat(new[] { exit }).ToArray();
                int[] inverse = new int[count];
                for (int i = 0; i < count; i++) inverse[order[i]] = i;
                int rotation = random.Next(4);
                var nodes = order.Select((old, index) => new DungeonNode {
                    index = index, cell = Rotate(cells[old], rotation), exit = old == exit,
                    neighbors = links[old].Select(i => inverse[i]).ToArray(),
                    template = old == 0 ? RoomTemplate.Entry : old == reward ? RoomTemplate.Treasury : old == exit ? RoomTemplate.Antechamber : (RoomTemplate)random.Next(1, 4)
                }).ToArray();
                var route = Route(nodes.Select(n => n.neighbors).ToArray(), 0, count - 1);
                var internalRooms = route.Where(i => i != 0 && i != count - 1).ToArray();
                int gallery = internalRooms[random.Next(internalRooms.Length)];
                nodes[gallery].template = RoomTemplate.Gallery;
                int wideHall = internalRooms.First(i => i != gallery);
                nodes[wideHall].template = RoomTemplate.WideHall;
                PlaceSceneryRooms(nodes, internalRooms, gallery, wideHall, random);
                var ante = nodes[count - 1];
                var outward = Directions.Where(d => !nodes.Any(n => Vector2.Dot(n.cell - ante.cell, d) > 0)).ToArray();
                Vector2Int forward = outward[random.Next(outward.Length)];
                return Finish(seed, region, shape, bossKind, nodes, forward);
            }
            throw new InvalidOperationException("연결 조건을 만족하는 던전을 만들지 못했습니다.");
        }

        static DungeonLayout CreateRegion(int seed, DungeonRegion region, int bossKind, System.Random random)
        {
            var cells = new List<Vector2Int>();
            var templates = new List<RoomTemplate>();
            var edges = new List<(int from, int to)>();
            void Room(int x, int z, RoomTemplate template)
            {
                cells.Add(new Vector2Int(x, z));
                templates.Add(template);
            }
            void Link(int from, int to) => edges.Add((from, to));

            int bend = random.Next(2) == 0 ? -1 : 1;
            DungeonShape shape;
            Room(0, 0, RoomTemplate.Entry);
            if (region == DungeonRegion.Desert)
            {
                shape = DungeonShape.Compact;
                bool detourBeforeBasin = random.Next(2) == 0;
                Room(0, 1, RoomTemplate.PillarCourt);
                Room(bend, 1, RoomTemplate.FlankCourt);
                Room(bend, 2, RoomTemplate.DesertBasin);
                Room(bend, 3, RoomTemplate.WideHall);
                int detourX = detourBeforeBasin ? -bend : bend * 2;
                int detourZ = detourBeforeBasin ? 1 : 3;
                Room(detourX, detourZ, RoomTemplate.DesertRidge);
                Room(detourX + (detourBeforeBasin ? -bend : bend), detourZ, RoomTemplate.Treasury);
                Room(bend, 4, RoomTemplate.Antechamber);
                Link(0, 1); Link(1, 2); Link(2, 3); Link(3, 4); Link(4, 7);
                Link(detourBeforeBasin ? 1 : 4, 5); Link(5, 6);
            }
            else if (region == DungeonRegion.Jungle)
            {
                shape = DungeonShape.Wide;
                Room(0, 1, RoomTemplate.JungleFork);
                Room(bend, 1, RoomTemplate.JungleBridge);
                Room(bend, 2, RoomTemplate.JungleBridge);
                Room(-bend, 1, RoomTemplate.JungleGrove);
                Room(-bend, 2, RoomTemplate.JungleGrove);
                Room(0, 2, RoomTemplate.JungleShrine);
                Room(bend * 2, 2, RoomTemplate.Treasury);
                Room(0, 3, RoomTemplate.Antechamber);
                Link(0, 1); Link(1, 2); Link(1, 4); Link(2, 3); Link(4, 5);
                Link(3, 6); Link(5, 6); Link(3, 7); Link(6, 8);
            }
            else
            {
                shape = DungeonShape.Compact;
                Room(0, 1, RoomTemplate.AshPass);
                Room(bend, 1, RoomTemplate.AshBastion);
                Room(bend, 2, RoomTemplate.AshPass);
                Room(bend * 2, 2, RoomTemplate.Treasury);
                Room(bend, 3, RoomTemplate.AshBastion);
                Room(bend, 4, RoomTemplate.Antechamber);
                Link(0, 1); Link(1, 2); Link(2, 3); Link(3, 4); Link(3, 5); Link(5, 6);
            }

            int rotation = random.Next(4);
            Vector2Int forward = Rotate(Vector2Int.up, rotation);
            var nodes = cells.Select((cell, index) => new DungeonNode
            {
                index = index, cell = Rotate(cell, rotation), terrainForward = forward, template = templates[index],
                neighbors = edges.Where(link => link.from == index || link.to == index)
                    .Select(link => link.from == index ? link.to : link.from).ToArray()
            }).ToArray();
            return Finish(seed, region, shape, bossKind, nodes, forward);
        }

        static DungeonLayout Finish(int seed, DungeonRegion region, DungeonShape shape, int bossKind, DungeonNode[] nodes, Vector2Int forward)
        {
            int count = nodes.Length;
            var ante = nodes[count - 1];
            ante.exit = false;
            const float spacing = CellSize;
            Vector2 anteCenter = (Vector2)ante.cell * spacing;
            float edge = nodes.Max(n => Vector2.Dot((Vector2)n.cell * spacing, forward) + (forward.x != 0 ? n.Size.x : n.Size.y) / 2);
            bool foundry = bossKind == (int)BossKind.Colossus || bossKind == (int)BossKind.Tyrannosaur;
            float distance = Mathf.Max(30, edge - Vector2.Dot(anteCenter, forward) + 8) + (foundry ? 52 : 40);
            var boss = new DungeonNode
            {
                index = count + 1, cell = ante.cell + forward, template = RoomTemplate.BossArena, exit = true, foundry = foundry,
                fossil = bossKind == (int)BossKind.Tyrannosaur, neighbors = new[] { count }, worldOverride = true,
                worldCenter = anteCenter + (Vector2)forward * distance, forward = forward
            };
            // 기존 전투방과 보상방 번호를 유지하고 끝의 전실·투기장 앞에 시작방 번호를 넣는다.
            int arrivalIndex = ante.index;
            var first = nodes[0];
            Vector2Int entryDirection = nodes[first.neighbors[0]].cell - first.cell;
            var arrival = new DungeonNode
            {
                index = arrivalIndex, cell = first.cell - entryDirection, template = RoomTemplate.Arrival,
                neighbors = new[] { first.index }, worldOverride = true,
                worldCenter = (Vector2)first.cell * spacing - (Vector2)entryDirection * 28
            };
            foreach (int neighbor in ante.neighbors)
            {
                var links = nodes[neighbor].neighbors;
                links[Array.IndexOf(links, arrivalIndex)] = count;
            }
            ante.index = count;
            ante.neighbors = ante.neighbors.Concat(new[] { boss.index }).ToArray();
            first.neighbors = first.neighbors.Concat(new[] { arrivalIndex }).ToArray();
            var rooms = nodes.Take(arrivalIndex).Concat(new[] { arrival, ante, boss }).ToArray();
            return new DungeonLayout { seed = seed, nodes = rooms, bossKind = bossKind, shape = shape, region = region };
        }

        static void PlaceSceneryRooms(DungeonNode[] nodes, int[] mainRoute, int gallery, int hall, System.Random random)
        {
            var available = nodes.Where(node => node.index != gallery && node.index != hall
                && (node.template == RoomTemplate.WideHall || node.template == RoomTemplate.PillarCourt
                    || node.template == RoomTemplate.FlankCourt)).ToArray();
            var routeRooms = available.Where(node => mainRoute.Contains(node.index)).ToArray();
            if (routeRooms.Length == 0) routeRooms = available;
            var first = routeRooms[random.Next(routeRooms.Length)];
            bool caveFirst = random.Next(2) == 0;
            first.template = caveFirst ? RoomTemplate.FungalCave : RoomTemplate.FloodedCrypt;
            var remaining = available.Where(node => node != first).ToArray();
            remaining[random.Next(remaining.Length)].template = caveFirst ? RoomTemplate.FloodedCrypt : RoomTemplate.FungalCave;
        }

        public static int Manhattan(Vector2Int a, Vector2Int b) => Mathf.Abs(a.x - b.x) + Mathf.Abs(a.y - b.y);
        static Vector2Int Rotate(Vector2Int c, int turns) { for (int i = 0; i < turns; i++) c = new Vector2Int(-c.y, c.x); return c; }
        static int[] Distances(int[][] graph, int start)
        {
            var distance = Enumerable.Repeat(-1, graph.Length).ToArray(); distance[start] = 0;
            var queue = new Queue<int>(); queue.Enqueue(start);
            while (queue.Count > 0) { int n = queue.Dequeue(); foreach (int next in graph[n]) if (distance[next] < 0) { distance[next] = distance[n] + 1; queue.Enqueue(next); } }
            return distance;
        }
        public static int[] Route(int[][] graph, int start, int end)
        {
            var previous = Enumerable.Repeat(-1, graph.Length).ToArray(); previous[start] = start;
            var queue = new Queue<int>(); queue.Enqueue(start);
            while (queue.Count > 0) { int n = queue.Dequeue(); foreach (int next in graph[n]) if (previous[next] < 0) { previous[next] = n; queue.Enqueue(next); } }
            if (previous[end] < 0) return Array.Empty<int>();
            var route = new List<int>(); for (int i = end; ; i = previous[i]) { route.Add(i); if (i == start) break; }
            route.Reverse(); return route.ToArray();
        }
    }
}
