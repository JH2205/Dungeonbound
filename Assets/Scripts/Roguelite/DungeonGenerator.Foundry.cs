using System;
using System.Collections.Generic;
using UnityEngine;

namespace FPSGame
{
    public partial class DungeonGenerator
    {
        DungeonRoom BuildFoundryRoom(DungeonNode node)
        {
            var root = Marker(node.Title, Center(node), BossGeometry.transform);
            var room = root.gameObject.AddComponent<DungeonRoom>();
            room.roomIndex = node.index;
            room.displayName = node.Title;
            room.template = RoomTemplate.BossArena;
            room.roomSize = node.Size;
            room.connections = node.neighbors;
            room.gates = Array.Empty<GameObject>();

            var rotation = Quaternion.LookRotation(new Vector3(node.forward.x, 0, node.forward.y));
            var encounter = root.gameObject.AddComponent<BossEncounter>();
            Boss = encounter;
            room.bossEncounter = encounter;
            encounter.generator = this;
            encounter.room = room;
            encounter.kind = node.fossil ? BossKind.Tyrannosaur : BossKind.Colossus;
            encounter.facing = rotation;
            float edge = node.Size.x * .5f;
            Floor(root.position, node.Size.x, node.Size.y, root);

            var frame = Marker("Foundry Architecture", root.position, root);
            frame.rotation = rotation;
            var basalt = node.fossil ? new Color(.42f, .30f, .27f) : new Color(.26f, .22f, .20f);
            var trim = node.fossil ? new Color(.73f, .58f, .40f) : new Color(.48f, .34f, .24f);
            FoundryBlock(frame, "Foundry Boundary", new Vector3(-edge, 4, 0), new Vector3(1, 8, edge * 2), basalt);
            FoundryBlock(frame, "Foundry Boundary", new Vector3(edge, 4, 0), new Vector3(1, 8, edge * 2), basalt);
            FoundryBlock(frame, "Foundry Rear Wall", new Vector3(0, 4, edge), new Vector3(edge * 2, 8, 1), basalt);
            foreach (int side in new[] { -1, 1 })
                FoundryBlock(frame, "Foundry Entrance Wall", new Vector3(side * (edge + 4) / 2, 4, -edge),
                    new Vector3(edge - 4, 8, 1), basalt);
            FoundryBlock(frame, "Foundry Door Lintel", new Vector3(0, 7, -edge), new Vector3(8.2f, 2, 1), trim);
            for (int i = 0; i < 12; i++)
            {
                float degrees = i * 30 + 15;
                Vector3 radial = Quaternion.Euler(0, degrees, 0) * Vector3.forward;
                Vector3 foot = radial * 42;
                FoundryRock(frame, foot, new Vector3(4.4f, i % 3 == 0 ? 9.2f : 5.9f, 4.0f), degrees, basalt, true);
                FoundryBlock(frame, "Rim Masonry", foot + Vector3.up * .32f, new Vector3(10.2f, .64f, 2.3f), trim, 0, false);
                if (i % 2 == 0)
                    AccentLight(frame, foot + Vector3.up * 4.1f - radial * 1.9f, 22, 3.4f, new Color(1, .49f, .23f));
            }

            if (node.fossil) DressFossilArena(frame);
            else foreach (int side in new[] { -1, 1 })
            {
                BuildFoundryFurnace(frame, new Vector3(side * 30, 0, 49), 180, basalt, trim);
                BuildFoundryFurnace(frame, new Vector3(side * 49, 0, -27), -90 * side, basalt, trim);
            }
            FoundryRing(frame, 10, .55f, new Color(.42f, .30f, .23f));
            FoundryRing(frame, 22, .33f, new Color(.36f, .26f, .20f));
            FoundryRing(frame, 34, .42f, new Color(.44f, .36f, .27f));
            var pillars = new List<FoundryPillar>();
            // 중앙 진입로와 양옆 통로를 비우고, 안쪽과 바깥쪽 사이에 엄폐 위치를 둔다.
            var pillarPoints = node.fossil ? new[]
            {
                new Vector3(-18, 0, -19), new Vector3(18, 0, -19), new Vector3(-19, 0, 13),
                new Vector3(19, 0, 13), new Vector3(-33, 0, -1), new Vector3(33, 0, -1),
                new Vector3(0, 0, -2)
            } : Array.ConvertAll(new[] { 45f, -45f, 135f, -135f, 90f, -90f },
                angle => Quaternion.Euler(0, angle, 0) * Vector3.forward * 27);
            foreach (Vector3 position in pillarPoints)
            {
                float angle = Mathf.Atan2(position.x, position.z) * Mathf.Rad2Deg;
                var post = Marker("Foundry Cover", frame.TransformPoint(position), frame);
                post.rotation = frame.rotation * Quaternion.Euler(0, angle, 0);
                var pillar = post.gameObject.AddComponent<FoundryPillar>();
                pillar.intact = Marker("Intact Pillar", post.position, post).gameObject;
                var pillarRoot = pillar.intact.transform;
                pillarRoot.localRotation = Quaternion.identity;
                FoundryBlock(pillarRoot, "Pillar Foot", Vector3.up * .44f, new Vector3(5, .88f, 3.6f), trim);
                FoundryRock(pillarRoot, Vector3.up * .82f, new Vector3(3.5f, 5.55f, 2.8f), 7, basalt, true);
                FoundryBlock(pillarRoot, "Iron Collar", Vector3.up * 3.15f, new Vector3(3.7f, .31f, 3), trim, 7, false);
                pillar.rubble = Marker("Pillar Rubble", post.position, post).gameObject;
                pillar.rubble.transform.localRotation = Quaternion.identity;
                FoundryRock(pillar.rubble.transform, new Vector3(-1.5f, 0, .35f), new Vector3(2.3f, .62f, 1.12f), -58, basalt);
                FoundryRock(pillar.rubble.transform, new Vector3(1.75f, 0, -.65f), new Vector3(1.9f, .47f, 1.36f), 32, trim);
                pillar.rubble.SetActive(false);
                pillars.Add(pillar);
            }

            encounter.foundryPillars = pillars.ToArray();
            encounter.revealLights = new[] {
                AccentLight(frame, new Vector3(-8, 9, -10), 29, 1.15f, encounter.AccentColor),
                AccentLight(frame, new Vector3(9, 10, 7), 32, 1.15f, encounter.AccentColor),
                AccentLight(frame, new Vector3(0, 19, -1), 48, 2.6f, new Color(.88f, .91f, 1))
            };
            room.walkPoint = Marker("Foundry Walk Point", encounter.Local(new Vector3(0, .05f, -39)), root);
            room.entrances = new[] { Marker("Foundry Entrance", encounter.Local(new Vector3(0, .05f, -48)), root) };
            encounter.stageSpawn = Marker("Boss Reveal Start", node.fossil ? encounter.Local(new Vector3(0, .04f, 47.75f)) : root.position, root);
            encounter.fightStart = Marker("Boss Fight Start", node.fossil ? encounter.Local(new Vector3(0, .04f, 19)) : root.position, root);
            encounter.playerStart = Marker("Arena Start", encounter.Local(new Vector3(0, .06f, node.fossil ? -26 : -22)), root);
            if (node.fossil) encounter.stageGate = BuildFossilBarricade(frame, basalt, trim);
            encounter.innerSeal = BuildBossGate("Foundry Entry Seal", encounter.Local(new Vector3(0, 0, -edge)), rotation, 8, root);
            DressBossGate(encounter.Local(new Vector3(0, 0, -edge)), rotation, 8, root, false);
            var ante = Layout.nodes[node.neighbors[0]];
            BuildBossPedestal(Center(ante) + rotation * new Vector3(0, 0, 4.15f), rotation, BossGeometry.transform);
            return room;
        }

        GameObject BuildFossilBarricade(Transform frame, Color stone, Color trim)
        {
            var entrance = Marker("Fossil Breach", frame.TransformPoint(new Vector3(0, 0, 33.8f)), frame);
            entrance.localRotation = Quaternion.identity;
            for (int side = -1; side <= 1; side += 2)
            {
                FoundryRock(entrance, new Vector3(side * 7.0f, 0, 0), new Vector3(2.6f, 8.2f, 3.4f), side * 13, stone);
                FoundryBlock(entrance, "Breach Stone Band", new Vector3(side * 7.0f, 4.9f, 0), new Vector3(2.65f, .55f, 3.45f), trim, side * 13, false);
            }

            // 컷신 전용 벽. 엄폐물과 내비메시에는 영향을 주지 않는다.
            var wall = Marker("Breakable Fossil Barricade", entrance.position, entrance);
            wall.localRotation = Quaternion.identity;
            for (int row = 0; row < 4; row++)
                for (int column = 0; column < 4; column++)
                {
                    float x = (column - 1.5f) * 3.0f + (row % 2 == 0 ? -.18f : .18f);
                    Vector3 center = new Vector3(x, 1.40f + row * 2.52f, (column % 2 == 0 ? -.08f : .11f));
                    FoundryBlock(wall, "Barricade Fragment", center, new Vector3(2.94f, 2.48f, 1.86f),
                        Color.Lerp(stone * .83f, trim, .16f + ((row * 3 + column) % 5) * .10f), (column - row) * 2.3f, false);
                }
            return wall.gameObject;
        }

        void BuildFoundryFurnace(Transform parent, Vector3 point, float facing, Color stone, Color trim)
        {
            var frame = Marker("Ruined Furnace", parent.TransformPoint(point), parent);
            frame.localRotation = Quaternion.Euler(0, facing, 0);
            FoundryBlock(frame, "Furnace Body", Vector3.up * 4, new Vector3(9.6f, 8, 3.2f), stone);
            FoundryRock(frame, new Vector3(-2.4f, 7.3f, -.22f), new Vector3(4.1f, 2.7f, 3.0f), 18, stone);
            var crown = FoundryBlock(frame, "Furnace Arch Crown", new Vector3(0, 4.62f, 1.95f), new Vector3(5.05f, .70f, .65f), trim, 0, false);
            QueueMapChunk(frame, crown.GetComponent<MeshRenderer>(), "Foundry Furnace Chunk", MasonryChunkSize);
            FoundryBlock(frame, "Recessed Furnace Mouth", new Vector3(0, 2.7f, 1.62f), new Vector3(5.1f, 3.4f, .16f),
                new Color(.10f, .076f, .06f), 0, false);
            foreach (int side in new[] { -1, 1 })
            {
                var jamb = FoundryBlock(frame, "Furnace Jamb", new Vector3(side * 2.75f, 2.65f, 1.95f),
                    new Vector3(.7f, 3.75f, .65f), trim, 0, false);
                QueueMapChunk(frame, jamb.GetComponent<MeshRenderer>(), "Foundry Furnace Chunk", MasonryChunkSize);
            }
            for (int bar = -2; bar <= 2; bar++)
            {
                var grate = FoundryBlock(frame, "Furnace Grate", new Vector3(bar * .85f, 2.34f, 1.92f),
                    new Vector3(.18f, 2.3f, .20f), new Color(.21f, .14f, .10f), 0, false);
                QueueMapChunk(frame, grate.GetComponent<MeshRenderer>(), "Foundry Furnace Chunk", MasonryChunkSize);
            }
            AccentLight(frame, new Vector3(0, 2.15f, 2.8f), 19, 4.5f, new Color(1, .37f, .10f));
        }

        internal GameObject FoundryRock(Transform parent, Vector3 foot, Vector3 size, float yaw, Color tint, bool solid = false)
        {
            var model = Resources.Load<GameObject>(SceneryPath + "CaveBoulder");
            var rock = Prop(model != null ? model : palette.column, parent.TransformPoint(foot), size, 0, parent, solid);
            rock.name = "Foundry Basalt";
            rock.transform.localRotation = Quaternion.Euler(0, yaw, 0);
            Material material = SceneryMaterial(palette.stone, tint, smoothness: .16f);
            foreach (var renderer in rock.GetComponentsInChildren<Renderer>())
            {
                var materials = renderer.sharedMaterials;
                for (int i = 0; i < materials.Length; i++) materials[i] = material;
                renderer.sharedMaterials = materials;
            }
            return rock;
        }

        internal GameObject FoundryBlock(Transform parent, string name, Vector3 local, Vector3 size, Color tint,
            float yaw = 0, bool solid = true)
        {
            Material material = SceneryMaterial(palette.stone, tint, smoothness: .19f);
            var item = Cube(name, parent.TransformPoint(local), size, material, parent, solid);
            item.transform.localRotation = Quaternion.Euler(0, yaw, 0);
            return item;
        }

        void FoundryRing(Transform parent, float radius, float width, Color color)
        {
            const int segments = 96;
            var vertices = new Vector3[segments * 2];
            var indices = new int[segments * 6];
            for (int i = 0; i < segments; i++)
            {
                Vector3 outward = Quaternion.Euler(0, i * (360f / segments), 0) * Vector3.forward;
                int a = i * 2, b = ((i + 1) % segments) * 2;
                vertices[a] = outward * radius + Vector3.up * .032f;
                vertices[a + 1] = outward * (radius + width) + Vector3.up * .032f;
                int t = i * 6;
                indices[t] = a; indices[t + 1] = a + 1; indices[t + 2] = b;
                indices[t + 3] = a + 1; indices[t + 4] = b + 1; indices[t + 5] = b;
            }
            var mesh = new Mesh { name = "Foundry Floor Inlay", vertices = vertices, triangles = indices };
            mesh.RecalculateNormals();
            sceneryMeshes.Add(mesh);
            var ring = new GameObject("Foundry Inlay", typeof(MeshFilter), typeof(MeshRenderer));
            ring.transform.SetParent(parent, false);
            ring.GetComponent<MeshFilter>().sharedMesh = mesh;
            ring.GetComponent<MeshRenderer>().sharedMaterial = SceneryMaterial(palette.stone, color, smoothness: .3f);
        }
    }

    public class FoundryPillar : MonoBehaviour
    {
        internal GameObject intact, rubble;
        public bool Collapsed => !intact.activeSelf;

        internal void Collapse(DungeonAudio sound)
        {
            if (Collapsed) return;
            intact.SetActive(false);
            rubble.SetActive(true);
            sound.PlayAt(DungeonSound.BossBlast, transform.position + Vector3.up, .85f, 74, .62f, 63);
        }
    }
}
