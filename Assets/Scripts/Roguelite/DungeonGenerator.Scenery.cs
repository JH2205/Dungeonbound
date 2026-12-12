using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace FPSGame
{
    public partial class DungeonGenerator
    {
        const string SceneryPath = "DungeonScenery/";
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        static readonly int GltfColor = Shader.PropertyToID("baseColorFactor");
        static readonly int Smoothness = Shader.PropertyToID("_Smoothness");
        readonly List<Mesh> sceneryMeshes = new List<Mesh>();

        TacticalSpawn AddTacticalSpawn(Transform parent, EnemyRole role, Vector3 position, Vector3[] points)
        {
            var marker = Marker(role.ToString(), parent.position + position, parent).gameObject.AddComponent<TacticalSpawn>();
            marker.role = role;
            marker.positions = points.Select((point, i) => Marker(role + " position " + i, parent.position + point, parent)).ToArray();
            return marker;
        }

        void BuildSceneryEncounter(DungeonNode node, DungeonRoom room, Light fill)
        {
            int side = ((Layout.seed ^ node.index) & 1) == 0 ? 1 : -1;
            var spawns = new List<TacticalSpawn>();
            if (node.template == RoomTemplate.FungalCave) BuildFungalCave(room.transform, side, fill, spawns);
            else BuildFloodedCrypt(room.transform, side, fill, spawns);

            if (expeditionDepth >= 3)
                spawns.Add(AddTacticalSpawn(room.transform, EnemyRole.Flanker, new Vector3(-3, .05f, -11), GroundPoints(room.roomSize)));
            if (expeditionDepth >= 6)
                spawns.Add(AddTacticalSpawn(room.transform, EnemyRole.Rifleman, new Vector3(3, .05f, 12), GroundPoints(room.roomSize)));
            room.tacticalSpawns = spawns.ToArray();
        }

        void BuildFungalCave(Transform parent, int turn, Light fill, List<TacticalSpawn> spawns)
        {
            fill.color = new Color(.65f, .86f, .74f);
            fill.intensity = 3.1f;
            var points = new[]
            {
                new Vector3(-12, .05f, -8), new Vector3(11, .05f, -9),
                new Vector3(-12, .05f, 9), new Vector3(12, .05f, 9), new Vector3(2, .05f, 8)
            };
            foreach (int side in new[] { -1, 1 })
            {
                Vector3 rock = new Vector3(side * 6.7f, 0, side * turn * 4.3f);
                CaveRock(parent, rock, new Vector3(4.4f, 2.7f, 4.4f), side * 23, true);
                CaveRock(parent, new Vector3(side * 12.8f, 0, -side * turn * 4.1f),
                    new Vector3(3.6f, 1.8f, 3.5f), side * 77, true);
                CaveRock(parent, new Vector3(side * 17.1f, 0, side * turn * 12.1f),
                    new Vector3(5.4f, 4.7f, 5.2f), side * 46, true);
                CaveRock(parent, new Vector3(side * 18.2f, 3.2f, -side * turn * 12.7f),
                    new Vector3(4.6f, 4.0f, 5.0f), side * -35, false);
                for (int i = -1; i <= 1; i++)
                {
                    float scale = 1 - Mathf.Abs(i) * .25f;
                    Vector3 patch = rock + new Vector3(-side * (2.47f + i * .29f), 0, i * 1.25f);
                    Scenery("CaveMushroom", null, patch, new Vector3(1.0f, 1.15f, .96f) * scale,
                        i * 43 + side * 32, parent);
                    Scenery("CavePlant", null, patch + new Vector3(-side * .55f, 0, .52f),
                        new Vector3(.9f, .7f, .85f) * scale, i * 43f, parent);
                }
                Scenery("CaveShelf", null, rock + new Vector3(-side * 2.13f, .86f, -.6f),
                    new Vector3(1.18f, .60f, 1.35f), side * 90, parent);
                Scenery("CaveMushroom", null, new Vector3(side * 3.4f, 0, -side * turn * 2),
                    new Vector3(.90f, .95f, .86f), side * -63, parent);
                AccentLight(parent, rock + new Vector3(-side * 2.5f, 1.1f, -.7f), 10, 3.8f, new Color(.38f, .87f, .65f));
            }
            spawns.Add(AddTacticalSpawn(parent, EnemyRole.Flanker, points[0], points));
            spawns.Add(AddTacticalSpawn(parent, EnemyRole.Skirmisher, points[1], points));
            spawns.Add(AddTacticalSpawn(parent, EnemyRole.Rifleman, points[2], points));
            spawns.Add(AddTacticalSpawn(parent, EnemyRole.Skirmisher, points[3], points));
        }

        void CaveRock(Transform parent, Vector3 position, Vector3 size, float yaw, bool solid)
        {
            var rock = Scenery("CaveBoulder", palette.column, position, size, yaw, parent, solid);
            var properties = new MaterialPropertyBlock();
            foreach (var renderer in rock.GetComponentsInChildren<Renderer>())
            {
                var materials = renderer.sharedMaterials;
                for (int i = 0; i < materials.Length; i++)
                {
                    bool moss = materials[i].name.IndexOf("grass", System.StringComparison.OrdinalIgnoreCase) >= 0;
                    var tint = moss ? new Color(.28f, .43f, .30f) : new Color(.39f, .34f, .30f);
                    properties.SetColor(GltfColor, tint);
                    properties.SetColor(BaseColor, tint);
                    properties.SetFloat(Smoothness, .20f);
                    renderer.SetPropertyBlock(properties, i);
                }
            }
        }

        void BuildFloodedCrypt(Transform parent, int side, Light fill, List<TacticalSpawn> spawns)
        {
            fill.color = new Color(.59f, .72f, .87f);
            fill.intensity = 3.2f;
            Vector3 center = parent.position;
            foreach (int x in new[] { -1, 1 })
                foreach (int z in new[] { -1, 1 })
                {
                    Vector3 basin = center + new Vector3(x * 10.2f, .024f, z * 9.75f);
                    var water = Cube("Shallow Basin", basin, new Vector3(12, .025f, 11), palette.stone, parent, false);
                    TintScenery(water, new Color(.075f, .30f, .33f), .91f);
                    for (int i = -1; i <= 1; i++)
                    {
                        var ripple = Cube("Basin Ripple", basin + new Vector3(i * 2.85f, .016f, z * i * 1.7f),
                            new Vector3(2.2f + i * .35f, .006f, .075f), palette.stone, parent, false);
                        TintScenery(ripple, new Color(.19f, .46f, .47f), .95f);
                    }
                    var rim = Cube("Stone Basin Rim", basin + new Vector3(-x * 5.94f, .065f, 0),
                        new Vector3(.23f, .13f, 11.2f), palette.stone, parent, false);
                    TintScenery(rim, new Color(.41f, .47f, .48f), .36f);
                }

            float altarX = side * 10;
            BuildCryptAltar(parent, altarX);
            BuildTomb(parent, new Vector3(altarX, 1.60f, 11.7f), 0, .61f, false);
            Scenery("CryptUrnSquare", null, new Vector3(altarX - 2.35f, 1.60f, 11.5f),
                new Vector3(.56f, .84f, .56f), 28, parent);
            AccentLight(parent, new Vector3(altarX, 3.45f, 8.9f), 19, 4, new Color(.6f, .63f, 1));
            AccentLight(parent, new Vector3(-side * 11, 2.2f, -7), 13, 3.5f, new Color(.33f, .83f, .88f));

            foreach (int x in new[] { -1, 1 })
            {
                var tomb = new Vector3(x * 10.8f, 0, -7.2f);
                BuildTomb(parent, tomb, x * 17, 1, true);
                Scenery("CryptUrn", null, tomb + new Vector3(-x * 2.65f, 0, -1.1f),
                    new Vector3(.86f, 1.18f, .87f), x * 20, parent);
                BuildTomb(parent, new Vector3(-side * 11, 0, x * 2.7f + 8), 90 + x * 12, .82f, true);
            }

            var ground = new[]
            {
                new Vector3(-side * 9, .05f, 3), new Vector3(side * 8, .05f, -9.5f),
                new Vector3(-side * 12, .05f, -4), new Vector3(0, .05f, 11)
            };
            var high = new[]
            {
                new Vector3(altarX, 1.65f, 8.2f), new Vector3(altarX - 1.8f, 1.65f, 9),
                new Vector3(altarX + 1.8f, 1.65f, 9)
            };
            spawns.Add(AddTacticalSpawn(parent, EnemyRole.Sniper, high[0], high));
            spawns.Add(AddTacticalSpawn(parent, EnemyRole.Flanker, ground[0], ground));
            spawns.Add(AddTacticalSpawn(parent, EnemyRole.Rifleman, ground[1], ground));
        }

        void BuildCryptAltar(Transform parent, float x)
        {
            // 경사로와 제단을 이어진 메시 하나로 만들어 접합부에서도 이동 경로가 이어진다.
            const float halfWidth = 3.65f, groundZ = -3, deckZ = 5.75f, endZ = 13.25f, height = 1.60f;
            var points = new[]
            {
                new Vector3(-halfWidth, 0, groundZ), new Vector3(halfWidth, 0, groundZ),
                new Vector3(-halfWidth, height, deckZ), new Vector3(halfWidth, height, deckZ),
                new Vector3(-halfWidth, height, endZ), new Vector3(halfWidth, height, endZ),
                new Vector3(-halfWidth, 0, endZ), new Vector3(halfWidth, 0, endZ)
            };
            var faces = new[]
            {
                0, 2, 1, 1, 2, 3, 2, 4, 3, 3, 4, 5,
                0, 6, 2, 2, 6, 4, 1, 3, 7, 3, 5, 7,
                4, 6, 5, 5, 6, 7, 0, 1, 6, 1, 7, 6
            };
            var vertices = faces.Select(i => points[i]).ToArray();
            var mesh = new Mesh { name = "Crypt Altar Ramp", vertices = vertices };
            mesh.uv = vertices.Select(point => new Vector2(point.x, point.z + point.y)).ToArray();
            mesh.triangles = Enumerable.Range(0, vertices.Length).ToArray();
            mesh.RecalculateNormals();
            sceneryMeshes.Add(mesh);

            var altar = new GameObject("Elevated Crypt Altar", typeof(MeshFilter), typeof(MeshRenderer), typeof(MeshCollider));
            altar.transform.SetParent(parent, false);
            altar.transform.localPosition = Vector3.right * x;
            altar.GetComponent<MeshFilter>().sharedMesh = mesh;
            altar.GetComponent<MeshCollider>().sharedMesh = mesh;
            altar.GetComponent<MeshRenderer>().sharedMaterial = palette.stone;
            TintScenery(altar, new Color(.38f, .42f, .44f), .26f);
        }

        void BuildTomb(Transform parent, Vector3 offset, float yaw, float scale, bool solid)
        {
            var frame = Marker("Stone Sarcophagus", parent.position + offset, parent);
            frame.rotation = Quaternion.Euler(0, yaw, 0);
            var baseStone = Cube("Sarcophagus Base", frame.TransformPoint(Vector3.up * (.48f * scale)),
                new Vector3(3.1f, .96f, 1.57f) * scale, palette.stone, frame, solid);
            baseStone.transform.rotation = frame.rotation;
            TintScenery(baseStone, new Color(.34f, .43f, .43f), .30f);
            var lid = Cube("Sarcophagus Lid", frame.TransformPoint(Vector3.up * (.96f * scale)),
                new Vector3(3.3f, .18f, 1.78f) * scale, palette.stone, frame, false);
            lid.transform.rotation = frame.rotation;
            TintScenery(lid, new Color(.48f, .55f, .53f), .36f);
        }

        GameObject Scenery(string asset, GameObject fallback, Vector3 offset, Vector3 size, float yaw, Transform parent, bool solid = false)
        {
            var model = Resources.Load<GameObject>(SceneryPath + asset);
            var source = model != null ? model : fallback;
            if (source == null) return null;
            var prop = Prop(source, parent.position + offset, size, yaw, parent, solid, model != null);
            prop.name = asset;
            return prop;
        }

        static void AddSceneryMeshColliders(GameObject scenery)
        {
            if (scenery == null) return;
            foreach (var filter in scenery.GetComponentsInChildren<MeshFilter>())
            {
                if (filter.sharedMesh == null) continue;
                // 렌더링용 정적 배칭 전에 원본 메시를 충돌체에 연결한다.
                filter.gameObject.AddComponent<MeshCollider>().sharedMesh = filter.sharedMesh;
            }
        }

        static void TintScenery(GameObject item, Color tint, float smoothness)
        {
            var properties = new MaterialPropertyBlock();
            properties.SetColor(BaseColor, tint);
            properties.SetFloat(Smoothness, smoothness);
            item.GetComponent<Renderer>().SetPropertyBlock(properties);
        }
    }
}
