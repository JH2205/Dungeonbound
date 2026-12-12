using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FPSGame
{
    public partial class RogueUI
    {
        static readonly Vector2 MapAnchor = new Vector2(.5f, .5f);
        static readonly Vector2 BossLabelSize = new Vector2(29, 15);
        const float BossLabelGap = 8;
        static readonly Color UnvisitedRoom = new Color(.24f, .32f, .42f);
        static readonly Color ClearedRoom = new Color(.24f, .61f, .47f);
        static readonly Color PlayerDot = new Color(1, .23f, .30f);
        readonly Dictionary<int, Image> mapNodes = new Dictionary<int, Image>();
        RectTransform mapRoot, mapPlot, mapGeometry, mapPlayer;
        Texture2D mapDotTexture;
        Sprite mapDotSprite;
        Vector2 mapCenter, mapShift;
        float mapScale;
        int antechamberIndex, arenaIndex;

        void BuildMapHUD(RectTransform parent)
        {
            mapRoot = Plate(parent, new Vector2(-34, -91), new Vector2(280, 248), Vector2.one, new Color(.04f, .06f, .09f, .92f),
                new Color(.52f, .66f, .78f, .50f));
            mapRoot.name = "Dungeon Map";
            var title = Label(mapRoot, "지도", new Vector2(14, -7), new Vector2(128, 29), 17, Vector2.up);
            title.name = "Map Title";
            Label(mapRoot, "내 위치", new Vector2(-13, -7), new Vector2(55, 29), 14, Vector2.one, TextAlignmentOptions.Right).color = muted;
            Box(mapRoot, new Vector2(14, -39), new Vector2(252, 1), Vector2.up, new Color(.35f, .46f, .57f, .54f));

            const int diameter = 24;
            mapDotTexture = new Texture2D(diameter, diameter, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
            var pixels = new Color32[diameter * diameter];
            for (int y = 0; y < diameter; y++)
                for (int x = 0; x < diameter; x++)
                {
                    var offset = new Vector2(x + .5f - diameter / 2f, y + .5f - diameter / 2f);
                    byte alpha = (byte)Mathf.RoundToInt(255 * Mathf.Clamp01(diameter / 2f - offset.magnitude));
                    pixels[y * diameter + x] = new Color32(255, 255, 255, alpha);
                }
            mapDotTexture.SetPixels32(pixels);
            mapDotTexture.Apply(false, true);
            mapDotSprite = Sprite.Create(mapDotTexture, new Rect(0, 0, diameter, diameter), MapAnchor, 100, 0, SpriteMeshType.FullRect);
            Box(mapRoot, new Vector2(-62, -17), new Vector2(9, 9), Vector2.one, PlayerDot).GetComponent<Image>().sprite = mapDotSprite;

            mapPlot = new GameObject("Map Plot", typeof(RectTransform), typeof(RectMask2D)).GetComponent<RectTransform>();
            mapPlot.SetParent(mapRoot, false);
            mapPlot.anchorMin = Vector2.zero;
            mapPlot.anchorMax = Vector2.one;
            mapPlot.offsetMin = new Vector2(14, 13);
            mapPlot.offsetMax = new Vector2(-14, -48);
            mapGeometry = new GameObject("Map Geometry", typeof(RectTransform)).GetComponent<RectTransform>();
            mapGeometry.SetParent(mapPlot, false);
            mapGeometry.anchorMin = mapGeometry.anchorMax = MapAnchor;
            mapGeometry.anchoredPosition = Vector2.zero;
            mapGeometry.sizeDelta = Vector2.zero;

            mapPlayer = Box(mapPlot, Vector2.zero, new Vector2(13, 13), MapAnchor, new Color(.06f, .045f, .07f));
            mapPlayer.name = "Map Player";
            mapPlayer.GetComponent<Image>().sprite = mapDotSprite;
            Box(mapPlayer, Vector2.zero, new Vector2(9, 9), MapAnchor, PlayerDot).GetComponent<Image>().sprite = mapDotSprite;
            mapRoot.gameObject.SetActive(false);
        }

        public void SetMap(DungeonGenerator generator)
        {
            foreach (Transform child in mapGeometry)
            {
                child.gameObject.SetActive(false);
                Destroy(child.gameObject);
            }
            mapNodes.Clear();
            if (generator == null || generator.Layout == null)
            {
                mapRoot.gameObject.SetActive(false);
                return;
            }

            var nodes = generator.Layout.nodes;
            var centers = nodes.Select(generator.Center).ToArray();
            var min = new Vector2(nodes.Min(n => centers[n.index].x - n.Size.x / 2), nodes.Min(n => centers[n.index].z - n.Size.y / 2));
            var max = new Vector2(nodes.Max(n => centers[n.index].x + n.Size.x / 2), nodes.Max(n => centers[n.index].z + n.Size.y / 2));
            mapCenter = (min + max) / 2;
            antechamberIndex = System.Array.FindIndex(nodes, node => node.template == RoomTemplate.Antechamber);
            arenaIndex = generator.Layout.ExitIndex;
            Vector2 outward = nodes[arenaIndex].forward;
            // 투기장의 바깥 변에 보스 글자 자리를 남겨 둔다.
            Vector2 labelMargin = Vector2.Scale(new Vector2(Mathf.Abs(outward.x), Mathf.Abs(outward.y)), BossLabelSize + Vector2.one * BossLabelGap);
            mapShift = -Vector2.Scale(labelMargin, outward) / 2;
            Vector2 available = mapPlot.rect.size - Vector2.one * 24 - labelMargin;
            Vector2 span = max - min;
            mapScale = Mathf.Min(available.x / span.x, available.y / span.y);

            foreach (var node in nodes)
                foreach (int next in node.neighbors)
                {
                    if (next <= node.index) continue;
                    Vector2 from = PositionOnMap(centers[node.index]);
                    Vector2 to = PositionOnMap(centers[next]);
                    Vector2 direction = to - from;
                    var link = Box(mapGeometry, (from + to) / 2, new Vector2(direction.magnitude, 4), MapAnchor, new Color(.39f, .49f, .60f));
                    link.name = "Map Passage";
                    link.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg);
                }

            foreach (var node in nodes)
            {
                if (node.index == antechamberIndex) continue;
                float minimum = node.template == RoomTemplate.Arrival ? 12 : 19;
                Vector2 size = Vector2.Max(node.Size * mapScale, Vector2.one * minimum);
                var room = Box(mapGeometry, PositionOnMap(centers[node.index]), size, MapAnchor, UnvisitedRoom);
                room.name = "Map Room " + node.index;
                var encounter = generator.Rooms[node.index];
                string symbol = encounter.EliteReward ? "정" : node.template switch
                {
                    RoomTemplate.Arrival => "입",
                    RoomTemplate.Gallery => "2F",
                    RoomTemplate.FungalCave => "동",
                    RoomTemplate.FloodedCrypt => "묘",
                    RoomTemplate.Treasury => "보",
                    RoomTemplate.DesertBasin => "격전",
                    RoomTemplate.JungleBridge => "2F",
                    RoomTemplate.AshBastion => "진지",
                    _ => ""
                };
                if (node.index == arenaIndex)
                {
                    Vector2 anchor = MapAnchor + outward * .5f;
                    var label = Label(room, "보스", Vector2.zero, BossLabelSize, 13, anchor, TextAlignmentOptions.Center);
                    label.rectTransform.pivot = Vector2.one - anchor;
                    label.rectTransform.anchoredPosition = outward * BossLabelGap;
                    label.color = gold;
                    label.textWrappingMode = TextWrappingModes.NoWrap;
                }
                else if (symbol.Length > 0)
                {
                    var label = Label(room, symbol, new Vector2(0, -1), new Vector2(size.x, 15), 11, new Vector2(.5f, 1), TextAlignmentOptions.Center);
                    label.textWrappingMode = TextWrappingModes.NoWrap;
                }
                mapNodes[node.index] = room.GetComponent<Image>();
            }
        }

        // 방 번호와 별개로 플레이어의 실제 XZ 위치를 같은 축척에 표시한다.
        Vector2 PositionOnMap(Vector3 world) => (new Vector2(world.x, world.z) - mapCenter) * mapScale + mapShift;

        void LateUpdate()
        {
            var game = Game;
            bool show = game != null && game.IsPlaying && !game.Generating && !game.CinematicActive && OpenPanel.Length == 0 && mapNodes.Count > 0;
            if (mapRoot.gameObject.activeSelf != show) mapRoot.gameObject.SetActive(show);
            if (!show) return;

            int currentRoom = game.ActiveRoomIndex == antechamberIndex ? arenaIndex : game.ActiveRoomIndex;
            foreach (var pair in mapNodes)
                pair.Value.color = pair.Key == currentRoom ? gold : game.rooms[pair.Key].Cleared ? ClearedRoom : UnvisitedRoom;
            Vector2 position = PositionOnMap(game.player.transform.position);
            mapPlayer.anchoredPosition = position;
            bool playerInMap = mapPlot.rect.Contains(position);
            if (mapPlayer.gameObject.activeSelf != playerInMap) mapPlayer.gameObject.SetActive(playerInMap);
        }

        void OnDestroy()
        {
            ReleaseInterfaceSprites();
            if (mapDotSprite != null) Destroy(mapDotSprite);
            if (mapDotTexture != null) Destroy(mapDotTexture);
        }
    }
}
