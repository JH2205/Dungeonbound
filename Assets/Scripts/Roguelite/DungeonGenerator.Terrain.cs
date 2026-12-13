using System.Collections.Generic;
using UnityEngine;

namespace FPSGame
{
    public partial class DungeonGenerator
    {
        void BuildRegionEncounter(DungeonNode node, DungeonRoom room)
        {
            var parent = room.transform;
            var rotation = Quaternion.LookRotation(new Vector3(node.terrainForward.x, 0, node.terrainForward.y));
            var spawns = new List<TacticalSpawn>();
            var localPatrol = new[] { new Vector3(-10, .05f, -7), new Vector3(10, .05f, -7), new Vector3(-10, .05f, 7), new Vector3(10, .05f, 7) };
            var groundPatrol = System.Array.ConvertAll(localPatrol, point => rotation * point);
            int side = (((Layout.seed >> 3) + node.index) & 1) == 0 ? 1 : -1;
            bool alternateSquad = (((Layout.seed >> 5) ^ (node.index * 19) ^ expeditionDepth) & 1) == 0;

            void Spawn(EnemyRole role, float x, float z, int wave = 0, float y = .05f, Vector3[] patrol = null)
            {
                spawns.Add(AddTacticalSpawn(parent, role, rotation * new Vector3(x, y, z), patrol ?? groundPatrol));
                spawns[^1].wave = wave;
            }
            void Block(string name, Vector3 offset, Vector3 size, bool solid = true)
            {
                var piece = Cube(name, parent.position + rotation * offset, size, palette.stone, parent, solid);
                piece.transform.rotation = rotation;
            }
            void Rock(Vector3 offset, Vector3 size, float yaw = 0)
            {
                var rock = RegionRock(parent, rotation * offset, size, rotation.eulerAngles.y + yaw, Region == DungeonRegion.Ash);
                if (rock == null || Region == DungeonRegion.Ash) return;
                var collider = rock.AddComponent<BoxCollider>();
                collider.size = size * .83f;
                collider.center = Vector3.up * collider.size.y / 2;
            }

            void RampTo(Vector3 position, float height, float distance, float width, bool fromFar, float yawOffset = 0)
            {
                var look = rotation * Quaternion.Euler(0, yawOffset + (fromFar ? 180 : 0), 0);
                WalkableRamp("Regional Walkable Ramp", parent.position + rotation * position, height, distance, width, look, parent);
            }

            switch (node.template)
            {
                case RoomTemplate.DesertBasin:
                    room.CombatHint = "세 차례 교전 · 엄폐물을 옮겨 다니며 대응";
                    room.WaveHints = new[] { "중앙 정찰대 접근", "측면 증원 접근", "방패 전열과 양쪽 증원 접근" };
                    Rock(new Vector3(-20, 0, -12), new Vector3(10, 1.55f, 4), -17);
                    Rock(new Vector3(19, 0, 3), new Vector3(11, 2.15f, 5), 26);
                    Rock(new Vector3(-12, 0, 14), new Vector3(7, 1.4f, 4), 12);
                    Rock(new Vector3(16, 0, 19), new Vector3(7, 1.8f, 4), -11);
                    Block("Basin Relay Cover", new Vector3(side * 6, .72f, 7), new Vector3(6, 1.44f, 1.15f));
                    Block("Basin Relay Cover", new Vector3(-side * 5, .72f, -5), new Vector3(6, 1.44f, 1.15f));
                    // 분지의 좌우와 뒤쪽까지 각 웨이브의 적을 분산한다.
                    Spawn(EnemyRole.Rifleman, -12, -6);
                    Spawn(EnemyRole.Skirmisher, 10, -5);
                    Spawn(EnemyRole.Flanker, side * 23, 8);
                    Spawn(EnemyRole.Rifleman, -side * 24, -17);
                    Spawn(EnemyRole.Skirmisher, -side * 21, 8);
                    Spawn(EnemyRole.Rifleman, side * 9, 21);
                    if (expeditionDepth >= 5) Spawn(EnemyRole.Flanker, side * 28, -16);

                    var outerRoute = System.Array.ConvertAll(new[] { new Vector3(side * 24, .05f, -17),
                        new Vector3(side * 26, .05f, 1), new Vector3(side * 22, .05f, 18) }, point => rotation * point);
                    Spawn(EnemyRole.Skirmisher, side * 24, -22, 1, patrol: outerRoute);
                    Spawn(EnemyRole.Rifleman, side * 25, 16, 1);
                    Spawn(alternateSquad ? EnemyRole.Skirmisher : EnemyRole.Flanker, -side * 8, 18, 1);
                    Spawn(EnemyRole.Rifleman, -side * 27, 14, 1);
                    Spawn(EnemyRole.Skirmisher, -side * 25, -22, 1);
                    Spawn(EnemyRole.Rifleman, side * 18, 10, 1);
                    Spawn(EnemyRole.Rifleman, side * 16, -24, 1);
                    if (expeditionDepth >= 6) Spawn(EnemyRole.Flanker, side * 29, 0, 1);

                    Spawn(EnemyRole.Shield, -side * 15, -4, 2);
                    Spawn(EnemyRole.Rifleman, 10, 14, 2);
                    Spawn(EnemyRole.Skirmisher, -12, -17, 2);
                    Spawn(EnemyRole.Flanker, side * 24, 23, 2);
                    Spawn(EnemyRole.Rifleman, -side * 27, 21, 2);
                    Spawn(EnemyRole.Skirmisher, side * 26, -12, 2);
                    Spawn(EnemyRole.Rifleman, -side * 24, -27, 2);
                    if (expeditionDepth >= 5) Spawn(EnemyRole.Rifleman, 8, -13, 2);
                    if (expeditionDepth >= 6) Spawn(EnemyRole.Flanker, -side * 30, -5, 2);
                    break;
                case RoomTemplate.DesertRidge:
                    const float lookoutHeight = 2.4f;
                    float lookoutX = 9 * side;
                    Block("Sandstone Lookout", new Vector3(lookoutX, lookoutHeight / 2, 3), new Vector3(8, lookoutHeight, 6));
                    RampTo(new Vector3(lookoutX, 0, -3.8f), lookoutHeight, 7.6f, 4.2f, false);
                    RampTo(new Vector3(lookoutX, 0, 9.8f), lookoutHeight, 7.6f, 4.2f, true);
                    Block("Lookout Cover", new Vector3(5.6f * side, 2.86f, 3), new Vector3(.48f, .92f, 3.6f));
                    Rock(new Vector3(-9 * side, 0, -8), new Vector3(6, 1.65f, 3.5f), 22);
                    Rock(new Vector3(-7 * side, 0, 10), new Vector3(5, 1.55f, 3.6f), -19);
                    var overlook = new[] { rotation * new Vector3(8 * side, 2.45f, 1.5f), rotation * new Vector3(10 * side, 2.45f, 4.6f) };
                    Spawn(EnemyRole.Sniper, lookoutX, 3, y: 2.45f, patrol: overlook);
                    Spawn(EnemyRole.Rifleman, -10 * side, -4);
                    Spawn(EnemyRole.Flanker, -11 * side, 7);
                    Spawn(EnemyRole.Shield, -4 * side, 1);
                    Spawn(EnemyRole.Skirmisher, 4 * side, -12);
                    Spawn(EnemyRole.Rifleman, 13 * side, 10);
                    if (expeditionDepth >= 6) Spawn(EnemyRole.Flanker, -9 * side, -13);
                    break;
                case RoomTemplate.JungleBridge:
                    room.CombatHint = "수관으로 올라가거나 다리 아래 엄폐로 우회";
                    float bridgeX = side * 9;
                    float deck = node.index == 3 ? 4.45f : 3.8f;
                    Block("Canopy Crossing", new Vector3(bridgeX, deck - .25f, 0), new Vector3(6, .5f, 14));
                    RampTo(new Vector3(bridgeX, 0, -11.7f), deck, 9.6f, 5.4f, false);
                    RampTo(new Vector3(bridgeX, 0, 11.7f), deck, 9.6f, 5.4f, true);
                    foreach (int edge in new[] { -1, 1 })
                    {
                        Block("Canopy Parapet", new Vector3(bridgeX + edge * 2.75f, deck + .38f, 0), new Vector3(.44f, .76f, 10));
                        float pier = deck - .5f;
                        Block("Bridge Pier", new Vector3(bridgeX + edge * 2.55f, pier / 2, edge * 4), new Vector3(1.05f, pier, 1.1f));
                    }
                    var upper = new[] { rotation * new Vector3(bridgeX, deck + .05f, -4.5f), rotation * new Vector3(bridgeX, deck + .05f, 4.5f) };
                    Block("Canopy Bypass Cover", new Vector3(bridgeX - 1.45f, .75f, -4.8f), new Vector3(1.2f, 1.5f, 3.2f));
                    Block("Canopy Bypass Cover", new Vector3(bridgeX + 1.45f, .75f, 4.8f), new Vector3(1.2f, 1.5f, 3.2f));
                    Spawn(EnemyRole.Sniper, bridgeX, 4.5f, y: deck + .05f, patrol: upper);
                    Spawn(EnemyRole.Rifleman, bridgeX, -4.5f, y: deck + .05f, patrol: upper);
                    Spawn(EnemyRole.Flanker, -side * 10, 1);
                    Spawn(EnemyRole.Skirmisher, -side * 12, 11);
                    Spawn(EnemyRole.Rifleman, -side * 8, -10);
                    break;
                case RoomTemplate.JungleFork:
                case RoomTemplate.JungleGrove:
                case RoomTemplate.JungleShrine:
                    bool shrine = node.template == RoomTemplate.JungleShrine;
                    bool fork = node.template == RoomTemplate.JungleFork;
                    if (node.template == RoomTemplate.JungleGrove && node.index == 5)
                    {
                        Block("Tumbled Temple Wall", new Vector3(-4, 1.65f, -2), new Vector3(2.1f, 3.3f, 10));
                        Block("Tumbled Temple Wall", new Vector3(4, 1.65f, 3), new Vector3(2.1f, 3.3f, 10));
                    }
                    else
                        Block(fork ? "Fork Monolith" : shrine ? "Shrine Altar" : "Root Covered Ruin",
                            new Vector3(0, shrine ? 1.3f : 2.1f, 0), fork ? new Vector3(5, 4.2f, 6) : new Vector3(8, shrine ? 2.6f : 4.2f, 8));
                    foreach (int edge in new[] { -1, 1 })
                    {
                        Vector3 at = rotation * new Vector3(edge * 8, .02f, edge * 6);
                        Scenery("CavePlant", null, at, new Vector3(4, 3.2f, 4), edge * 48, parent);
                        Block("Low Lateral Wall", new Vector3(edge * 11, .70f, -edge * 5.5f), new Vector3(1.4f, 1.4f, 6));
                    }
                    var rootTrail = System.Array.ConvertAll(new[] { new Vector3(-12, .05f, -12),
                        new Vector3(-12, .05f, 4), new Vector3(11, .05f, 11), new Vector3(11, .05f, -4) }, point => rotation * point);
                    Spawn(EnemyRole.Flanker, -10, -11, patrol: rootTrail);
                    Spawn(fork && alternateSquad ? EnemyRole.Skirmisher : EnemyRole.Flanker, 10, 11, patrol: rootTrail);
                    Spawn(shrine ? EnemyRole.Shield : EnemyRole.Rifleman, 6, -5);
                    Spawn(EnemyRole.Skirmisher, -7, 6);
                    if (shrine || expeditionDepth >= 8) Spawn(EnemyRole.Rifleman, -9, -2);
                    break;
                case RoomTemplate.AshPass:
                    // 엇갈린 암반 뒤에 엄폐하면서도 양 끝과 옆길 문턱은 돌아갈 수 있다.
                    Rock(new Vector3(side * 5, 0, -6), new Vector3(11.5f, 4.7f, 5), 12);
                    Rock(new Vector3(-side * 5, 0, 7), new Vector3(11.5f, 5.4f, 5), -15);
                    Spawn(EnemyRole.Shield, 0, 4);
                    Spawn(EnemyRole.Skirmisher, -side * 6, -10);
                    Spawn(EnemyRole.Rifleman, side * 6, 11);
                    Spawn(alternateSquad ? EnemyRole.Rifleman : EnemyRole.Flanker, -side * 7, 13);
                    break;
                case RoomTemplate.AshBastion:
                    room.CombatHint = "암반 뒤로 이동해 사격 진지 측면으로 접근";
                    Block("Basalt Battery", new Vector3(0, .9f, 3.5f), new Vector3(12, 1.8f, 6));
                    RampTo(new Vector3(0, 0, 9.15f), 1.8f, 5.5f, 4.5f, true);
                    RampTo(new Vector3(side * 8.75f, 0, 3.5f), 1.8f, 5.5f, 3.6f, false, -side * 90);
                    Rock(new Vector3(side * 10, 0, -7), new Vector3(6, 3.8f, 4), -17);
                    Rock(new Vector3(-side * 11, 0, 6), new Vector3(7, 3.4f, 4), 20);
                    Block("Battery Side Cover", new Vector3(side * 12.3f, .76f, -2), new Vector3(4.5f, 1.52f, 1.1f));
                    var battery = new[] { rotation * new Vector3(-3.5f, 1.85f, 4), rotation * new Vector3(3.5f, 1.85f, 4) };
                    Spawn(EnemyRole.Sniper, -2, 4, y: 1.85f, patrol: battery);
                    Spawn(EnemyRole.Flanker, -side * 10, -6);
                    Spawn(EnemyRole.Shield, -side * 8, -2);
                    Spawn(EnemyRole.Rifleman, -9, 12);
                    Spawn(alternateSquad ? EnemyRole.Rifleman : EnemyRole.Skirmisher, 9, 12);
                    break;
            }
            room.tacticalSpawns = spawns.ToArray();
        }

        void RockBoundary(Vector3 center, float width, float height, bool horizontal, bool door, Transform parent, bool ash)
        {
            Vector3 tangent = horizontal ? Vector3.right : Vector3.forward;
            float span = door ? (width - 6) / 2 : width;
            int pieces = Mathf.CeilToInt(span / 9);
            float stride = span / pieces;
            for (int section = 0; section < (door ? 2 : 1); section++)
            {
                float start = door && section == 1 ? 3 : -width / 2;
                Vector3 edge = center + tangent * (start + span * .5f);
                Proxy("Rock Boundary Collider", edge + Vector3.up * (height / 2),
                    horizontal ? new Vector3(span, height, 1.05f) : new Vector3(1.05f, height, span), parent);
                float baseHeight = ash ? 1.8f : .63f;
                var material = SceneryMaterial(palette.stone,
                    ash ? new Color(.23f, .17f, .19f) : new Color(.52f, .34f, .20f), smoothness: .11f);
                Cube("Rock Boundary Base", edge + Vector3.up * (baseHeight / 2),
                    horizontal ? new Vector3(span, baseHeight, 1.02f) : new Vector3(1.02f, baseHeight, span), material, parent, false);
                for (int i = 0; i < pieces; i++)
                {
                    float lift = ((Layout.seed + i * 7 + section * 13) & 7) * (ash ? .31f : .17f);
                    float depth = ash ? 2.9f : 1.95f;
                    RegionRock(parent, center - parent.position + tangent * (start + (i + .5f) * stride),
                        new Vector3(stride + .45f, height + lift, depth), horizontal ? 0 : 90, ash);
                }
            }
        }
    }
}
