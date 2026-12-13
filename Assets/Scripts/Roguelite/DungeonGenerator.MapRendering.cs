using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace FPSGame
{
    public partial class DungeonGenerator
    {
        const float MasonryChunkSize = 12;
        const float RockChunkSize = 15;

        readonly Dictionary<(Transform parent, string label, int x, int z, Material first, Material second,
            (int layer, uint renderingLayers, ShadowCastingMode shadows, bool receiveShadows, LightProbeUsage lightProbes,
                ReflectionProbeUsage reflectionProbes, MotionVectorGenerationMode motion) settings),
            List<(MeshFilter filter, MeshRenderer renderer)>> mapChunks = new();
        readonly Dictionary<Transform, List<MeshFilter>> staticBatches = new();
        readonly Dictionary<(Material source, Color tint, bool baseColor, bool gltfColor, float? smoothness), Material> sceneryMaterials = new();
        readonly List<Mesh> hubMeshes = new();

        void CollectMasonry(GameObject source, Transform parent, Renderer[] renderers)
        {
            bool floor = source == palette.floor;
            string label = Region + (floor ? " Floor Chunk" : " Wall Chunk");
            foreach (var renderer in renderers)
                if (renderer is MeshRenderer meshRenderer)
                    QueueMapChunk(parent, meshRenderer, label, MasonryChunkSize, retainRendererBounds: Region != DungeonRegion.Jungle);
        }

        internal void BuildHubMasonry(Transform hub)
        {
            if (hub == null || hubMeshes.Count > 0) return;
            var floors = new HashSet<Mesh>();
            var walls = new HashSet<Mesh>();
            foreach (var filter in palette.floor.GetComponentsInChildren<MeshFilter>()) floors.Add(filter.sharedMesh);
            foreach (var filter in palette.wall.GetComponentsInChildren<MeshFilter>()) walls.Add(filter.sharedMesh);

            foreach (var renderer in hub.GetComponentsInChildren<MeshRenderer>())
            {
                if (!renderer.TryGetComponent(out MeshFilter filter)) continue;
                if (floors.Contains(filter.sharedMesh) || walls.Contains(filter.sharedMesh))
                    QueueMapChunk(hub, renderer, "Hub Masonry", MasonryChunkSize, retainRendererBounds: true);
            }
            BuildMapChunks(hubMeshes);
        }

        // 방이나 벽을 통째로 합치면 시야 밖까지 그리므로 가까운 조각끼리만 묶는다.
        void QueueMapChunk(Transform parent, MeshRenderer renderer, string label, float size, bool retainRendererBounds = false)
        {
            if (!renderer.enabled || renderer.HasPropertyBlock() || renderer.isPartOfStaticBatch ||
                renderer.lightmapIndex >= 0 || renderer.probeAnchor != null ||
                !renderer.TryGetComponent(out MeshFilter filter)) return;

            Mesh mesh = filter.sharedMesh;
            if (mesh == null || !mesh.isReadable || mesh.subMeshCount < 1 || mesh.subMeshCount > 2) return;
            Material[] materials = renderer.sharedMaterials;
            if (materials.Length != mesh.subMeshCount) return;
            foreach (var material in materials)
                if (material == null || material.renderQueue > (int)RenderQueue.GeometryLast) return;

            if (retainRendererBounds)
            {
                if (!staticBatches.TryGetValue(parent, out var filters)) staticBatches.Add(parent, filters = new List<MeshFilter>());
                filters.Add(filter);
                return;
            }

            Vector3 point = parent.InverseTransformPoint(renderer.bounds.center);
            var settings = (renderer.gameObject.layer, renderer.renderingLayerMask, renderer.shadowCastingMode,
                renderer.receiveShadows, renderer.lightProbeUsage, renderer.reflectionProbeUsage, renderer.motionVectorGenerationMode);
            var key = (parent, label, Mathf.FloorToInt(point.x / size), Mathf.FloorToInt(point.z / size),
                materials[0], materials.Length == 2 ? materials[1] : null, settings);
            if (!mapChunks.TryGetValue(key, out var pieces)) mapChunks.Add(key, pieces = new List<(MeshFilter, MeshRenderer)>());
            pieces.Add((filter, renderer));
        }

        void BuildMapChunks(List<Mesh> ownedMeshes)
        {
            BuildStaticBatches(ownedMeshes);
            foreach (var pair in mapChunks)
            {
                var pieces = pair.Value;
                if (pieces.Count < 2) continue;
                var key = pair.Key;
                var root = new GameObject(key.label) { layer = key.settings.layer };
                root.transform.SetParent(key.parent, false);
                root.transform.position = pieces[0].renderer.bounds.center;
                Matrix4x4 worldToLocal = root.transform.worldToLocalMatrix;
                int vertexCount = 0;
                foreach (var piece in pieces) vertexCount += piece.filter.sharedMesh.vertexCount;
                var format = vertexCount * (key.second == null ? 1L : 2L) > ushort.MaxValue ? IndexFormat.UInt32 : IndexFormat.UInt16;
                var mesh = new Mesh { name = key.label, indexFormat = format };

                if (key.second == null)
                    CombineChunkSlot(mesh, pieces, 0, worldToLocal);
                else
                {
                    // 바위의 흙과 표면 재질을 각각 모아 하나의 렌더러에서 그린다.
                    var first = new Mesh { indexFormat = format };
                    var second = new Mesh { indexFormat = format };
                    CombineChunkSlot(first, pieces, 0, worldToLocal);
                    CombineChunkSlot(second, pieces, 1, worldToLocal);
                    mesh.CombineMeshes(new[] { new CombineInstance { mesh = first }, new CombineInstance { mesh = second } },
                        mergeSubMeshes: key.first == key.second, useMatrices: false);
                    ReleaseRenderingAsset(first);
                    ReleaseRenderingAsset(second);
                }

                mesh.UploadMeshData(true);
                ownedMeshes.Add(mesh);
                root.AddComponent<MeshFilter>().sharedMesh = mesh;
                var combined = root.AddComponent<MeshRenderer>();
                combined.sharedMaterials = key.second == null || key.first == key.second
                    ? new[] { key.first } : new[] { key.first, key.second };
                combined.renderingLayerMask = key.settings.renderingLayers;
                combined.shadowCastingMode = key.settings.shadows;
                combined.receiveShadows = key.settings.receiveShadows;
                combined.lightProbeUsage = key.settings.lightProbes;
                combined.reflectionProbeUsage = key.settings.reflectionProbes;
                combined.motionVectorGenerationMode = key.settings.motion;
                foreach (var piece in pieces) piece.renderer.enabled = false;
            }
            mapChunks.Clear();
        }

        void BuildStaticBatches(List<Mesh> ownedMeshes)
        {
            // 타일과 암석이 넓게 퍼진 곳에서는 Unity가 조각별 가시성을 판단하도록 둔다.
            foreach (var pair in staticBatches)
            {
                var filters = pair.Value;
                if (filters.Count < 2) continue;
                var objects = new GameObject[filters.Count];
                var meshes = new HashSet<Mesh>();
                for (int i = 0; i < filters.Count; i++)
                {
                    objects[i] = filters[i].gameObject;
                    meshes.Add(filters[i].sharedMesh);
                }
                StaticBatchingUtility.Combine(objects, pair.Key.gameObject);
                foreach (var filter in filters)
                    if (filter.sharedMesh != null && meshes.Add(filter.sharedMesh)) ownedMeshes.Add(filter.sharedMesh);
            }
            staticBatches.Clear();
        }

        static void CombineChunkSlot(Mesh target, List<(MeshFilter filter, MeshRenderer renderer)> pieces, int slot, Matrix4x4 worldToLocal)
        {
            var instances = new CombineInstance[pieces.Count];
            for (int i = 0; i < instances.Length; i++)
            {
                var filter = pieces[i].filter;
                instances[i] = new CombineInstance
                {
                    mesh = filter.sharedMesh,
                    subMeshIndex = slot,
                    transform = worldToLocal * filter.transform.localToWorldMatrix
                };
            }
            target.CombineMeshes(instances, true, true);
        }

        Material SceneryMaterial(Material source, Color tint, bool baseColor = true, bool gltfColor = false,
            float? smoothness = null, string label = null)
        {
            if (source == null) return source;
            baseColor &= source.HasProperty(BaseColor);
            gltfColor &= source.HasProperty(GltfColor);
            if (!source.HasProperty(Smoothness)) smoothness = null;
            if (!baseColor && !gltfColor && !smoothness.HasValue) return source;

            var key = (source, tint, baseColor, gltfColor, smoothness);
            if (sceneryMaterials.TryGetValue(key, out var existing)) return existing;
            var material = new Material(source) { name = label ?? source.name + " - Region" };
            if (baseColor) material.SetColor(BaseColor, tint);
            if (gltfColor) material.SetColor(GltfColor, tint);
            if (smoothness.HasValue) material.SetFloat(Smoothness, smoothness.Value);
            sceneryMaterials.Add(key, material);
            return material;
        }

        void ClearMapRendering()
        {
            mapChunks.Clear();
            staticBatches.Clear();
            foreach (var mesh in sceneryMeshes) ReleaseRenderingAsset(mesh);
            sceneryMeshes.Clear();
            foreach (var material in sceneryMaterials.Values) ReleaseRenderingAsset(material);
            sceneryMaterials.Clear();
            ReleaseRenderingAsset(routeSignFont);
            routeSignFont = null;
            ReleaseRenderingAsset(regionGround);
            regionGround = null;
        }

        void OnDestroy()
        {
            ruinsVisibility?.Dispose();
            ClearMapRendering();
            foreach (var mesh in hubMeshes) ReleaseRenderingAsset(mesh);
            hubMeshes.Clear();
        }

        static void ReleaseRenderingAsset(Object asset)
        {
            if (asset == null) return;
            if (Application.isPlaying) Destroy(asset); else DestroyImmediate(asset);
        }
    }
}
