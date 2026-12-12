using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FPSGame
{
    public partial class RogueUI
    {
        static readonly Color PanelInk = new Color32(18, 23, 31, 255);
        static readonly Color RowInk = new Color32(32, 41, 53, 255);
        static readonly Color Edge = new Color32(70, 81, 94, 255);
        static readonly Color EquippedTint = new Color32(139, 218, 183, 255);
        static readonly Color CopperEdge = new Color32(155, 111, 57, 255);
        readonly Dictionary<string, Sprite> interfaceSprites = new();
        Image hudWeaponArt;
        int lastHudWeapon = -1;

        Sprite InterfaceSprite(string asset, int inset = 0)
        {
            if (interfaceSprites.TryGetValue(asset, out var sprite)) return sprite;
            var texture = Resources.Load<Texture2D>("Interface/" + asset);
            if (texture != null)
                sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(.5f, .5f), 100, 0,
                    SpriteMeshType.FullRect, Vector4.one * inset);
            interfaceSprites.Add(asset, sprite);
            return sprite;
        }

        static void Stretch(RectTransform rect, float inset = 0)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.one * inset;
            rect.offsetMax = -Vector2.one * inset;
        }

        RectTransform Plate(Transform parent, Vector2 position, Vector2 size, Vector2 anchor, Color color, Color rim)
        {
            var body = Box(parent, position, size, anchor, color);
            var edge = Box(body, Vector2.zero, Vector2.zero, new Vector2(.5f, .5f), rim);
            Stretch(edge);
            var image = edge.GetComponent<Image>();
            image.sprite = InterfaceSprite("panel_border_grey_detail", 14);
            if (image.sprite != null) image.type = Image.Type.Sliced;
            else edge.gameObject.SetActive(false);
            return body;
        }

        Image Art(Transform parent, string asset, Vector2 position, Vector2 size, Vector2 anchor, Color tint)
        {
            var rect = Box(parent, position, size, anchor, tint);
            var image = rect.GetComponent<Image>();
            image.sprite = InterfaceSprite(asset);
            image.preserveAspect = true;
            image.enabled = image.sprite != null;
            return image;
        }

        Button MenuButton(RectTransform rect, UnityEngine.Events.UnityAction click)
        {
            var image = rect.GetComponent<Image>();
            image.raycastTarget = true;
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            var colors = button.colors;
            colors.colorMultiplier = 1.38f;
            colors.normalColor = new Color(.73f, .73f, .73f);
            colors.highlightedColor = new Color(.91f, .95f, 1);
            colors.selectedColor = new Color(.91f, .95f, 1);
            colors.pressedColor = new Color(.62f, .66f, .71f);
            colors.disabledColor = new Color(.59f, .59f, .59f, .86f);
            button.colors = colors;
            button.onClick.AddListener(click);
            return button;
        }

        void BuildHudPlates(RectTransform root)
        {
            Color line = new Color(.52f, .66f, .78f, .50f);
            Color baseInk = new Color(.055f, .075f, .105f, .84f);
            Plate(root, new Vector2(22, -17), new Vector2(480, 138), Vector2.up, baseInk, line);
            Box(root, new Vector2(36, -68), new Vector2(452, 1), Vector2.up, new Color(.37f, .46f, .54f, .55f));
            var goldTag = Plate(root, new Vector2(-23, -17), new Vector2(193, 54), Vector2.one, baseInk, line);
            Art(goldTag, "minimap_icon_jewel_yellow", new Vector2(15, 0), new Vector2(18, 18), new Vector2(0, .5f), Color.white);
            Plate(root, new Vector2(22, 16), new Vector2(286, 106), Vector2.zero, baseInk, line);
            var ammoPlate = Plate(root, new Vector2(-22, 16), new Vector2(252, 106), Vector2.right, baseInk, line);
            hudWeaponArt = Art(ammoPlate, WeaponArt[0], new Vector2(14, 21), new Vector2(103, 58), Vector2.zero, new Color(.76f, .82f, .88f, .95f));
        }

        void RefreshHudWeapon()
        {
            int index = System.Array.IndexOf(weapons.weapons, weapons.GetCurrentWeapon());
            if (index < 0 || index >= WeaponArt.Length || index == lastHudWeapon) return;
            lastHudWeapon = index;
            hudWeaponArt.sprite = InterfaceSprite(WeaponArt[index]);
            hudWeaponArt.enabled = hudWeaponArt.sprite != null;
        }

        void UpdatePrompt(string value)
        {
            value ??= "";
            bool show = value.Length != 0 && OpenPanel.Length == 0 && Game?.CinematicActive != true;
            if (prompt.text != value)
            {
                prompt.text = value;
                if (show)
                {
                    var plate = (RectTransform)prompt.transform.parent;
                    plate.sizeDelta = new Vector2(Mathf.Clamp(prompt.GetPreferredValues(value).x + 48, 210, 820), 47);
                }
            }
            if (prompt.transform.parent.gameObject.activeSelf != show) prompt.transform.parent.gameObject.SetActive(show);
        }

        void RefreshNotice()
        {
            bool show = toast.text.Length != 0 && Time.unscaledTime < toastUntil;
            bool inMenu = OpenPanel.Length != 0;
            toast.transform.parent.gameObject.SetActive(show && !inMenu && Game?.CinematicActive != true);
            menuNotice.text = inMenu && show ? toast.text : "";
        }

        void ReleaseInterfaceSprites()
        {
            foreach (var sprite in interfaceSprites.Values)
                if (sprite != null) Destroy(sprite);
        }
    }
}
