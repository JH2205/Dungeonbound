using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace FPSGame
{
    // 닫힌 유적에서 문 너머로 보이는 방과 복도만 그린다.
    sealed class RuinsVisibility
    {
        static readonly Rect Viewport = new Rect(0, 0, 1, 1);

        sealed class Sector
        {
            public Bounds volume;
            public Transform root;
            public Renderer[] renderers;
            public readonly List<(int other, Portal portal)> openings = new();
            public bool visible = true;
        }

        sealed class Portal
        {
            public Vector3 center, normal;
            public Vector3[] corners;
            public int stamp;
            public Rect rect;
            public bool inView;
        }

        readonly List<Sector> sectors = new();
        readonly Queue<int> queue = new();
        Rect[] windows;
        bool[] reached, keep;
        Camera playerCamera;
        int stamp;

        public RuinsVisibility(int roomCount)
        {
            for (int i = 0; i < roomCount; i++) sectors.Add(null);
        }

        public void Room(int index, Transform root, Vector2 size, float height)
        {
            sectors[index] = CreateSector(root, root.position, size.x, size.y, height);
        }

        public void Corridor(int a, int b, Transform root, Vector3 from, Vector3 to, Vector3 direction, float width, float height)
        {
            bool alongX = Mathf.Abs(direction.x) > .5f;
            float length = Vector3.Distance(from, to);
            int index = sectors.Count;
            sectors.Add(CreateSector(root, (from + to) * .5f, alongX ? length : width, alongX ? width : length, height));
            var side = Vector3.Cross(Vector3.up, direction);
            Connect(a, index, from, direction, side, width, height);
            Connect(index, b, to, direction, side, width, height);
        }

        static Sector CreateSector(Transform root, Vector3 floor, float width, float length, float height)
        {
            // 문턱에서는 양쪽을 함께 보이게 해 이동 중에 깜박이지 않게 한다.
            return new Sector { root = root, volume = new Bounds(floor + Vector3.up * (height * .5f),
                new Vector3(width + .40f, height + .45f, length + .40f)) };
        }

        void Connect(int a, int b, Vector3 center, Vector3 normal, Vector3 side, float width, float height)
        {
            Vector3 edge = side * (width * .5f + .09f);
            Vector3 low = center - Vector3.up * .08f, high = center + Vector3.up * (height + .08f);
            var portal = new Portal { center = center, normal = normal, corners = new[] { low - edge, low + edge, high - edge, high + edge } };
            sectors[a].openings.Add((b, portal));
            sectors[b].openings.Add((a, portal));
        }

        public void Start(Camera camera)
        {
            if (camera == null) return;
            playerCamera = camera;
            for (int i = 0; i < sectors.Count; i++)
            {
                var sector = sectors[i];
                var list = new List<Renderer>();
                foreach (var renderer in sector.root.GetComponentsInChildren<Renderer>(true))
                    if (renderer.enabled && !renderer.forceRenderingOff) list.Add(renderer);
                sector.renderers = list.ToArray();
            }

            windows = new Rect[sectors.Count];
            reached = new bool[sectors.Count];
            keep = new bool[sectors.Count];
            RenderPipelineManager.beginCameraRendering += BeforeRender;
        }

        public void Dispose()
        {
            if (windows == null) return;
            RenderPipelineManager.beginCameraRendering -= BeforeRender;
            foreach (var sector in sectors) SetVisible(sector, true);
            windows = null;
            playerCamera = null;
        }

        void BeforeRender(ScriptableRenderContext context, Camera camera)
        {
            if (camera != playerCamera)
            {
                foreach (var sector in sectors) SetVisible(sector, true);
                return;
            }

            System.Array.Clear(reached, 0, reached.Length);
            System.Array.Clear(keep, 0, keep.Length);
            stamp++;
            Vector3 eye = camera.transform.position;
            for (int i = 0; i < sectors.Count; i++)
                if (sectors[i].volume.Contains(eye)) Trace(i, Viewport);

            if (queue.Count == 0)
            {
                foreach (var sector in sectors) SetVisible(sector, true);
                return;
            }

            while (queue.Count != 0)
            {
                int index = queue.Dequeue();
                foreach (var (other, portal) in sectors[index].openings)
                {
                    // 인접 지형은 문 주변 그림자에도 영향을 줄 수 있다.
                    keep[other] = true;
                    if (!Project(camera, eye, portal)) continue;
                    var window = windows[index];
                    var seen = Rect.MinMaxRect(Mathf.Max(window.xMin, portal.rect.xMin), Mathf.Max(window.yMin, portal.rect.yMin),
                        Mathf.Min(window.xMax, portal.rect.xMax), Mathf.Min(window.yMax, portal.rect.yMax));
                    if (seen.width > 0 && seen.height > 0) Trace(other, seen);
                }
            }

            for (int i = 0; i < sectors.Count; i++) SetVisible(sectors[i], reached[i] || keep[i]);
        }

        void Trace(int index, Rect window)
        {
            if (reached[index])
            {
                var previous = windows[index];
                if (window.xMin >= previous.xMin && window.xMax <= previous.xMax
                    && window.yMin >= previous.yMin && window.yMax <= previous.yMax) return;
                window = Rect.MinMaxRect(Mathf.Min(window.xMin, previous.xMin), Mathf.Min(window.yMin, previous.yMin),
                    Mathf.Max(window.xMax, previous.xMax), Mathf.Max(window.yMax, previous.yMax));
            }
            reached[index] = true;
            windows[index] = window;
            queue.Enqueue(index);
        }

        bool Project(Camera camera, Vector3 eye, Portal portal)
        {
            if (portal.stamp == stamp) return portal.inView;
            portal.stamp = stamp;
            var min = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
            var max = new Vector2(float.NegativeInfinity, float.NegativeInfinity);
            int forward = 0;
            foreach (var corner in portal.corners)
            {
                Vector3 point = camera.WorldToViewportPoint(corner);
                if (point.z < camera.nearClipPlane) continue;
                min = Vector2.Min(min, point);
                max = Vector2.Max(max, point);
                forward++;
            }
            // 카메라가 문 평면에 닿으면 시야를 넓게 잡는다.
            if (forward < portal.corners.Length)
            {
                portal.rect = Viewport;
                return portal.inView = forward > 0 || Mathf.Abs(Vector3.Dot(eye - portal.center, portal.normal)) < .24f;
            }
            portal.rect = Rect.MinMaxRect(min.x - .015f, min.y - .015f, max.x + .015f, max.y + .015f);
            return portal.inView = portal.rect.Overlaps(Viewport);
        }

        static void SetVisible(Sector sector, bool visible)
        {
            if (sector.visible == visible) return;
            sector.visible = visible;
            foreach (var renderer in sector.renderers)
                if (renderer != null) renderer.forceRenderingOff = !visible;
        }
    }
}
