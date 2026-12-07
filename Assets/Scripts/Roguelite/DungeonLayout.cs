using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace FPSGame
{
    public enum RoomTemplate { Entry, WideHall, PillarCourt, FlankCourt, Gallery, Treasury, Fortress, Antechamber, BossArena }

    [Serializable]
    public class DungeonNode
    {
        public int index;
        public Vector2Int cell;
        public RoomTemplate template;
        public bool exit;
        public int[] neighbors;
        public bool worldOverride;
        public Vector2 worldCenter;
        public Vector2Int forward;
        public Vector2 Size => template == RoomTemplate.BossArena ? new Vector2(80, 80) : template == RoomTemplate.Antechamber ? new Vector2(24, 24) : template == RoomTemplate.WideHall ? new Vector2(44, 36)
            : template == RoomTemplate.Gallery ? new Vector2(40, 40)
            : template == RoomTemplate.FlankCourt ? new Vector2(38, 32)
            : template == RoomTemplate.PillarCourt ? new Vector2(32, 38)
            : template == RoomTemplate.Fortress ? new Vector2(42, 38)
            : template == RoomTemplate.Treasury ? new Vector2(24, 26) : new Vector2(28, 28);
        public string Title => new[] { "입구 경비실", "넓은 전투실", "기둥 정원", "갈라진 회랑", "2층 저격 회랑", "숨겨진 보상실", "마지막 요새", "봉인의 전실", "보스 투기장" }[(int)template];
    }

    // 연결 구조를 먼저 뽑고 조건을 만족하는 지도에 방 템플릿 배치
    [Serializable]
    public class DungeonLayout
    {
        public const float CellSize = 60;
        public const int BossKindCount = 3;
        public const int AllBossKinds = (1 << BossKindCount) - 1;
        public int seed;
        public DungeonNode[] nodes;
        public int bossKind;
        public int ExitIndex => nodes.Length - 1;
        public string Signature => string.Join(";", nodes.Select(n => n.cell + ":" + n.template + ":" + string.Join(",", n.neighbors)));
        static readonly Vector2Int[] Directions = { Vector2Int.up, Vector2Int.right, Vector2Int.down, Vector2Int.left };

        public static DungeonLayout Create(int seed, int bossMask = AllBossKinds)
        {
            var random = new System.Random(seed);
            int bossKind = ChooseBoss(seed, bossMask);
            for (int attempt = 0; attempt < 600; attempt++)
            {
                int count = random.Next(7, 10);
                var cells = new List<Vector2Int> { Vector2Int.zero, Vector2Int.up };
                while (cells.Count < count)
                {
                    var frontier = cells.Skip(1).SelectMany(c => Directions.Select(d => c + d)).Distinct()
                        .Where(c => !cells.Contains(c) && c.x >= -2 && c.x <= 2 && c.y >= 1 && c.y <= 4
                            && (Mathf.Abs(c.x) + Mathf.Abs(c.y) != 1)).ToArray();
                    if (frontier.Length == 0) break;
                    cells.Add(frontier[random.Next(frontier.Length)]);
                }
                if (cells.Count != count) continue;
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
                nodes[internalRooms.First(i => i != gallery)].template = RoomTemplate.WideHall;
                var ante = nodes[count - 1]; ante.exit = false;
                var outward = Directions.Where(d => !nodes.Any(n => Vector2.Dot(n.cell - ante.cell, d) > 0)).ToArray();
                Vector2Int forward = outward[random.Next(outward.Length)];
                Vector2 anteCenter = (Vector2)ante.cell * CellSize;
                float edge = nodes.Max(n => Vector2.Dot((Vector2)n.cell * CellSize, forward) + (forward.x != 0 ? n.Size.x : n.Size.y) / 2);
                float distance = Mathf.Max(30, edge - Vector2.Dot(anteCenter, forward) + 8) + 40;
                var boss = new DungeonNode { index = count, cell = ante.cell + forward, template = RoomTemplate.BossArena, exit = true,
                    neighbors = new[] { count - 1 }, worldOverride = true, worldCenter = anteCenter + (Vector2)forward * distance, forward = forward };
                ante.neighbors = ante.neighbors.Concat(new[] { count }).ToArray();
                return new DungeonLayout { seed = seed, nodes = nodes.Concat(new[] { boss }).ToArray(), bossKind = bossKind };
            }
            throw new InvalidOperationException("연결 조건을 만족하는 던전을 만들지 못했습니다.");
        }

        static int ChooseBoss(int seed, int mask)
        {
            mask &= AllBossKinds;
            if (mask == 0) mask = AllBossKinds;
            var candidates = Enumerable.Range(0, BossKindCount).Where(kind => (mask & (1 << kind)) != 0).ToArray();
            return candidates[new System.Random(seed ^ 0x4B055EED).Next(candidates.Length)];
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
