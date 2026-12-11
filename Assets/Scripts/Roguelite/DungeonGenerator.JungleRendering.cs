using System.Collections.Generic;
using UnityEngine;

namespace FPSGame
{
    public partial class DungeonGenerator
    {
        const float MasonryChunkSize = 12;
        readonly Dictionary<(Transform room, GameObject source, int x, int z), List<MeshFilter>> jungleChunks =
            new Dictionary<(Transform, GameObject, int, int), List<MeshFilter>>();
        Material jungleAtlas;

        bool CollectJungleMasonry(GameObject source, Transform room, GameObject prop, Renderer[] renderers)
        {
            if (Region != DungeonRegion.Jungle || (source != palette.floor && source != palette.wall)) return false;
            if (jungleAtlas == null)
            {
                var tint = new Color(.60f, .83f, .59f);
                jungleAtlas = new Material(palette.atlas) { name = "Jungle Masonry Atlas" };
                if (jungleAtlas.HasProperty(BaseColor)) jungleAtlas.SetColor(BaseColor, tint);
                if (jungleAtlas.HasProperty(GltfColor)) jungleAtlas.SetColor(GltfColor, tint);
            }

            // 같은 방 안에서도 범위를 나눠 시야 컬링과 근처 조명을 유지한다.
            Vector3 offset = room.InverseTransformPoint(prop.transform.position);
            var key = (room, source, Mathf.FloorToInt(offset.x / MasonryChunkSize), Mathf.FloorToInt(offset.z / MasonryChunkSize));
            foreach (var renderer in renderers)
            {
                renderer.sharedMaterial = jungleAtlas;
                if (!(renderer is MeshRenderer) || renderer.sharedMaterials.Length != 1 ||
                    !renderer.TryGetComponent(out MeshFilter filter) || filter.sharedMesh == null ||
                    filter.sharedMesh.subMeshCount != 1 || !filter.sharedMesh.isReadable)
                    continue;
                if (!jungleChunks.TryGetValue(key, out var pieces)) jungleChunks.Add(key, pieces = new List<MeshFilter>());
                pieces.Add(filter);
            }
            return true;
        }

        void BuildJungleMasonry()
        {
            foreach (var pair in jungleChunks)
            {
                var pieces = pair.Value;
                if (pieces.Count < 2) continue;
                var parent = pair.Key.room;
                bool floor = pair.Key.source == palette.floor;
                var root = new GameObject(floor ? "Jungle Floor Chunk" : "Jungle Wall Chunk");
                root.transform.SetParent(parent, false);
                root.transform.position = pieces[0].transform.position;
                var local = root.transform.worldToLocalMatrix;
                var instances = new CombineInstance[pieces.Count];
                for (int i = 0; i < instances.Length; i++)
                    instances[i] = new CombineInstance { mesh = pieces[i].sharedMesh, transform = local * pieces[i].transform.localToWorldMatrix };
                var mesh = new Mesh { name = root.name };
                mesh.CombineMeshes(instances, true, true);
                mesh.UploadMeshData(true);
                sceneryMeshes.Add(mesh);
                root.AddComponent<MeshFilter>().sharedMesh = mesh;
                var combined = root.AddComponent<MeshRenderer>();
                var original = pieces[0].GetComponent<MeshRenderer>();
                combined.sharedMaterial = jungleAtlas;
                combined.shadowCastingMode = original.shadowCastingMode;
                combined.receiveShadows = original.receiveShadows;
                combined.lightProbeUsage = original.lightProbeUsage;
                combined.reflectionProbeUsage = original.reflectionProbeUsage;
                foreach (var piece in pieces) piece.GetComponent<MeshRenderer>().enabled = false;
            }
            jungleChunks.Clear();
        }

        void ClearJungleMasonry()
        {
            jungleChunks.Clear();
            if (jungleAtlas == null) return;
            if (Application.isPlaying) Destroy(jungleAtlas); else DestroyImmediate(jungleAtlas);
            jungleAtlas = null;
        }
    }
}
