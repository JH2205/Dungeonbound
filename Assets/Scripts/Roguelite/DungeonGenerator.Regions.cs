using UnityEngine;

namespace FPSGame
{
    public partial class DungeonGenerator
    {
        Texture2D regionGround;
        public DungeonRegion Region => Layout?.region ?? DungeonRegion.Ruins;
        Color RegionMasonry => Region switch
        {
            DungeonRegion.Desert => new Color(.62f, .41f, .24f),
            DungeonRegion.Jungle => new Color(.34f, .39f, .30f),
            _ => new Color(.41f, .25f, .23f)
        };

        void TintRegionProp(Renderer[] renderers)
        {
            var tint = Region switch
            {
                DungeonRegion.Desert => new Color(1, .70f, .46f),
                DungeonRegion.Jungle => new Color(.60f, .83f, .59f),
                _ => new Color(.75f, .48f, .43f)
            };
            Material material = SceneryMaterial(palette.atlas, tint, gltfColor: true, label: Region + " Masonry Atlas");
            foreach (var renderer in renderers) renderer.sharedMaterial = material;
        }

        void DressRegionRoom(DungeonRoom room, Light fill)
        {
            if (Region == DungeonRegion.Ruins) return;
            Transform parent = room.transform;
            var scene = new GameObject(Region + " Scenery").transform;
            scene.SetParent(parent, false);
            float halfX = room.roomSize.x * .5f, halfZ = room.roomSize.y * .5f;
            int variant = (Layout.seed ^ (room.roomIndex * 47)) & 3;
            bool jungle = Region == DungeonRegion.Jungle;
            bool ash = Region == DungeonRegion.Ash;
            if (room.template != RoomTemplate.BossArena)
            {
                fill.color = jungle ? new Color(.64f, .90f, .70f) : ash ? new Color(1, .59f, .35f) : new Color(1, .82f, .53f);
                fill.intensity = jungle ? 2.7f : 2.35f;
            }

            // 큰 실루엣은 모퉁이 바깥에 두어 하늘과 지역의 경계를 드러낸다.
            foreach (int x in new[] { -1, 1 })
                foreach (int z in new[] { -1, 1 })
                {
                    Vector3 outer = new Vector3(x * (halfX + 3.6f), -.12f, z * (halfZ + 4.5f));
                    float yaw = (x * 37f + z * 52f + variant * 35);
                    if (jungle)
                    {
                        TintFoliage(Scenery("RegionCanopy", null, outer, new Vector3(14, 14 + variant, 12), yaw, scene), variant);
                        TintFoliage(Scenery("RegionPalm", null, outer + new Vector3(-x * 3.4f, 0, z * 1.8f),
                            new Vector3(8, 10.5f, 8), -yaw, scene), variant + x + z);
                    }
                    else
                        RegionRock(scene, outer, new Vector3(10.6f, ash ? 15 : 10.2f + variant * 1.9f, 9), yaw, ash);

                    Vector3 edge = new Vector3(x * (halfX - 3.6f), .015f, z * (halfZ - 4.1f));
                    if (jungle)
                    {
                        Scenery("CavePlant", null, edge, new Vector3(2.7f, 2.3f, 2.4f), yaw, scene);
                        PlantPalm(room, scene, edge, new Vector3(5.4f, 7.2f, 4.5f), -yaw);
                    }
                    else
                    {
                        RegionRock(scene, edge, new Vector3(4.4f, ash ? 2.6f : 1.65f, 3.8f), yaw, ash);
                        if (!ash && x * z == ((variant & 1) == 0 ? 1 : -1))
                            PlantPalm(room, scene, edge + new Vector3(-x * 1.4f, 0, -z * 1.2f), new Vector3(5.6f, 7.8f, 4.7f), yaw);
                    }
                }

            if (room.template == RoomTemplate.Entry)
                room.displayName = jungle ? "사원 입구" : ash ? "채석장 입구" : "사암 관문";
        }

        void PlantPalm(DungeonRoom room, Transform parent, Vector3 offset, Vector3 size, float yaw)
        {
            var palm = Scenery("RegionPalm", null, offset, size, yaw, parent);
            if (palm == null) return;
            TintFoliage(palm, Mathf.RoundToInt(yaw) & 3);
            if (!HasSpawnClearance(room, palm.transform.position, new Vector2(1.1f, 1.1f))) return;
            var trunk = palm.AddComponent<CapsuleCollider>();
            trunk.radius = .32f;
            trunk.height = size.y * .66f;
            trunk.center = Vector3.up * trunk.height * .5f;
        }

        void TintFoliage(GameObject tree, int variant)
        {
            if (tree == null) return;
            var tint = Color.Lerp(new Color(.22f, .47f, .14f), new Color(.44f, .65f, .21f), (variant & 3) / 3f);
            foreach (var renderer in tree.GetComponentsInChildren<Renderer>())
            {
                var materials = renderer.sharedMaterials;
                for (int i = 0; i < materials.Length; i++)
                    if (materials[i].name.StartsWith("leafsGreen", System.StringComparison.OrdinalIgnoreCase))
                        materials[i] = SceneryMaterial(materials[i], tint, baseColor: false, gltfColor: true);
                renderer.sharedMaterials = materials;
            }
        }

        GameObject RegionRock(Transform parent, Vector3 offset, Vector3 size, float yaw, bool ash)
        {
            var rock = Scenery("RegionSandstone", null, offset, size, yaw, parent);
            if (rock == null) return null;
            if (ash) AddSceneryMeshColliders(rock);
            Color tint = ash ? new Color(.52f, .36f, .38f) : new Color(1, .66f, .37f);
            foreach (var renderer in rock.GetComponentsInChildren<MeshRenderer>())
            {
                var materials = renderer.sharedMaterials;
                for (int i = 0; i < materials.Length; i++)
                    materials[i] = SceneryMaterial(materials[i], tint, gltfColor: true);
                renderer.sharedMaterials = materials;
                QueueMapChunk(parent, renderer, Region + " Rock Chunk", RockChunkSize, retainRendererBounds: ash);
            }
            return rock;
        }

        static bool HasSpawnClearance(DungeonRoom room, Vector3 center, Vector2 halfSize)
        {
            return !System.Array.Exists(room.tacticalSpawns, spawn =>
            {
                Vector3 offset = spawn.transform.position - center;
                return Mathf.Abs(offset.x) < halfSize.x && Mathf.Abs(offset.z) < halfSize.y;
            });
        }

        void DressRegionGround(GameObject floor, float width, float depth)
        {
            bool desert = Region == DungeonRegion.Desert;
            if (regionGround == null)
            {
                const int size = 128;
                regionGround = new Texture2D(size, size, TextureFormat.RGBA32, true)
                {
                    name = desert ? "Sand ripples" : "Ash and basalt",
                    wrapMode = TextureWrapMode.Repeat,
                    anisoLevel = 6
                };
                var pixels = new Color32[size * size];
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                    {
                        float u = x * (2 * Mathf.PI / size);
                        float v = y * (2 * Mathf.PI / size);
                        float grain = ((x * 449 ^ y * 887 ^ x * y * 67) & 31) / 31f - .5f;
                        float detail = desert
                            ? Mathf.Sin(v * 3 + u + .8f * Mathf.Sin(u * 2 - v)) * 15 + Mathf.Sin(v + u * 2) * 9
                            : Mathf.Sin(u * 3 + v * 2) * Mathf.Cos(v * 4 - u) * 23 + Mathf.Sin(u + v * 3) * 10;
                        byte shade = (byte)(216 + detail + grain * 24);
                        pixels[y * size + x] = new Color32(shade, shade, shade, 255);
                    }
                regionGround.SetPixels32(pixels);
                regionGround.Apply(true, true);
            }
            var properties = new MaterialPropertyBlock();
            properties.SetColor(BaseColor, desert ? new Color(.60f, .39f, .21f) : new Color(.33f, .23f, .23f));
            properties.SetFloat(Smoothness, .10f);
            properties.SetTexture("_BaseMap", regionGround);
            properties.SetVector("_BaseMap_ST", new Vector4(width / 9, depth / 9, 0, 0));
            floor.GetComponent<Renderer>().SetPropertyBlock(properties);
        }
    }
}
