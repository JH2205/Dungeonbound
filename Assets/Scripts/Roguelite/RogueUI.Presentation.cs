using System.Collections.Generic;
using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FPSGame
{
    public partial class RogueUI
    {
        const float MaxNoticeWidth = 680;
        static readonly Color PanelInk = new Color32(18, 23, 31, 255);
        static readonly Color RowInk = new Color32(32, 41, 53, 255);
        static readonly Color Edge = new Color32(70, 81, 94, 255);
        static readonly Color EquippedTint = new Color32(139, 218, 183, 255);
        static readonly Color CopperEdge = new Color32(155, 111, 57, 255);
        readonly Dictionary<string, Sprite> interfaceSprites = new();
        Image hudWeaponArt;
        RectTransform runGoldPlate, roomBanner;
        TextMeshProUGUI runGoldLabel, roomTitle, roomHint;
        DungeonRoom announcedRoom;
        float roomBannerUntil;
        int lastHudWeapon = -1, lastRunGold = -1;
        RectTransform optionsRoot, damageDirection;
        Button optionsButton;
        CanvasGroup damageDirectionAlpha;
        Vector3 damageHeading;
        float damageDirectionUntil;

        void BuildOptions()
        {
            var openButton = Plate(panel, new Vector2(46, 82), new Vector2(174, 48), Vector2.zero, RowInk, Edge);
            openButton.name = "Open Settings";
            optionsButton = MenuButton(openButton, () => Show("settings", "설정", "변경한 설정은 바로 적용됩니다."));
            Label(openButton, "설정", Vector2.zero, openButton.sizeDelta, 24, new Vector2(.5f, .5f), TextAlignmentOptions.Center);
            openButton.gameObject.SetActive(false);

            optionsRoot = Box(panel, new Vector2(46, -157), new Vector2(728, 357), Vector2.up, Color.clear);
            BuildOption("Music Volume", "배경음", 0, 0, 1, RogueOptions.Music, RogueOptions.SetMusic);
            BuildOption("Effects Volume", "효과음", 1, 0, 1, RogueOptions.Effects, RogueOptions.SetEffects);
            BuildOption("Mouse Sensitivity", "마우스 감도", 2, .25f, 2, RogueOptions.Sensitivity, RogueOptions.SetSensitivity);
            BuildOption("Camera Motion", "화면 흔들림", 3, 0, 1, RogueOptions.Motion, RogueOptions.SetMotion);
            optionsRoot.gameObject.SetActive(false);
        }

        void BuildOption(string name, string caption, int row, float min, float max, float initial, Action<float> set)
        {
            var container = Plate(optionsRoot, new Vector2(0, -row * 88), new Vector2(728, 74), Vector2.up, RowInk, Edge);
            var label = Label(container, caption, new Vector2(20, 0), new Vector2(194, 55), 24, new Vector2(0, .5f));
            label.fontStyle = FontStyles.Bold;
            var valueText = Label(container, $"{Mathf.RoundToInt(initial * 100)}%", new Vector2(-19, 0), new Vector2(84, 50),
                23, new Vector2(1, .5f), TextAlignmentOptions.Right);
            valueText.color = gold;
            var rail = Box(container, new Vector2(221, 0), new Vector2(391, 34), new Vector2(0, .5f), PanelInk);
            rail.name = name;
            var background = rail.GetComponent<Image>();
            background.raycastTarget = true;
            var area = Box(rail, Vector2.zero, Vector2.zero, new Vector2(.5f, .5f), Color.clear);
            Stretch(area, 7);
            var fill = Box(area, Vector2.zero, Vector2.zero, new Vector2(0, .5f), new Color(.55f, .39f, .19f));
            Stretch(fill);
            var handle = Box(area, Vector2.zero, new Vector2(15, 26), new Vector2(.5f, .5f), gold);
            var slider = rail.gameObject.AddComponent<Slider>();
            slider.targetGraphic = background;
            slider.fillRect = fill;
            slider.handleRect = handle;
            slider.minValue = min;
            slider.maxValue = max;
            slider.SetValueWithoutNotify(initial);
            slider.onValueChanged.AddListener(value =>
            {
                set(value);
                valueText.text = $"{Mathf.RoundToInt(value * 100)}%";
            });
        }

        void BuildDamageDirection(RectTransform root)
        {
            damageDirection = Box(root, Vector2.zero, new Vector2(32, 16), new Vector2(.5f, .5f), Color.clear);
            damageDirection.name = "Damage Direction";
            damageDirectionAlpha = damageDirection.gameObject.AddComponent<CanvasGroup>();
            var tint = new Color(1, .25f, .19f);
            Box(damageDirection, new Vector2(-6, 0), new Vector2(17, 4), new Vector2(.5f, .5f), tint).localRotation = Quaternion.Euler(0, 0, 34);
            Box(damageDirection, new Vector2(6, 0), new Vector2(17, 4), new Vector2(.5f, .5f), tint).localRotation = Quaternion.Euler(0, 0, -34);
            damageDirectionAlpha.alpha = 0;
        }

        public void ShowDamageDirection(Vector3 heading)
        {
            damageHeading = heading;
            damageDirectionUntil = Time.unscaledTime + .65f;
            UpdateDamageDirection();
        }

        public void ClearDamageDirection()
        {
            damageDirectionUntil = 0;
            if (damageDirectionAlpha != null) damageDirectionAlpha.alpha = 0;
        }

        void UpdateDamageDirection()
        {
            float opacity = regularHudVisible ? Mathf.Clamp01((damageDirectionUntil - Time.unscaledTime) * 3.3f) : 0;
            if (damageDirectionAlpha.alpha != opacity) damageDirectionAlpha.alpha = opacity;
            if (opacity <= 0) return;
            var facing = Game.player.transform;
            float angle = Mathf.Atan2(Vector3.Dot(facing.right, damageHeading), Vector3.Dot(facing.forward, damageHeading));
            damageDirection.anchoredPosition = new Vector2(Mathf.Sin(angle) * 137, Mathf.Cos(angle) * 105);
            damageDirection.localRotation = Quaternion.Euler(0, 0, -angle * Mathf.Rad2Deg);
        }

        static void FitSingleLine(TextMeshProUGUI label, float minimumSize)
        {
            label.fontSizeMax = label.fontSize;
            label.fontSizeMin = minimumSize;
            label.enableAutoSizing = true;
            label.textWrappingMode = TextWrappingModes.NoWrap;
        }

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
            runGoldPlate = Plate(root, new Vector2(22, -17), new Vector2(237, 54), Vector2.up, baseInk, line);
            runGoldPlate.name = "Expedition Gold";
            Art(runGoldPlate, "minimap_icon_jewel_yellow", new Vector2(15, 0), new Vector2(18, 18), new Vector2(0, .5f), Color.white);
            runGoldLabel = Label(runGoldPlate, "", new Vector2(43, 0), new Vector2(180, 48), 23, new Vector2(0, .5f));
            FitSingleLine(runGoldLabel, 17);
            runGoldLabel.color = gold;
            runGoldPlate.gameObject.SetActive(false);
            var goldTag = Plate(root, new Vector2(-23, -17), new Vector2(193, 54), Vector2.one, baseInk, line);
            Art(goldTag, "minimap_icon_jewel_yellow", new Vector2(15, 0), new Vector2(18, 18), new Vector2(0, .5f), Color.white);
            Plate(root, new Vector2(22, 16), new Vector2(286, 106), Vector2.zero, baseInk, line);
            var ammoPlate = Plate(root, new Vector2(-22, 16), new Vector2(252, 106), Vector2.right, baseInk, line);
            hudWeaponArt = Art(ammoPlate, WeaponArt[0], new Vector2(14, 21), new Vector2(103, 58), Vector2.zero, new Color(.76f, .82f, .88f, .95f));
        }

        void RefreshRunGold()
        {
            bool visible = regularHudVisible && Game?.IsPlaying == true && !Game.Generating;
            if (visible && lastRunGold != Game.RunGold)
            {
                lastRunGold = Game.RunGold;
                runGoldLabel.text = $"획득 골드  +{lastRunGold:N0}";
            }
            if (runGoldPlate.gameObject.activeSelf != visible) runGoldPlate.gameObject.SetActive(visible);
        }

        void BuildRoomBanner(RectTransform root)
        {
            Vector2 top = new Vector2(.5f, 1);
            roomBanner = Plate(root, new Vector2(0, -107), new Vector2(680, 88), top, PanelInk, CopperEdge);
            roomBanner.name = "Room Announcement";
            roomTitle = Label(roomBanner, "", new Vector2(0, -5), new Vector2(634, 47), 38, top, TextAlignmentOptions.Center);
            roomTitle.name = "Room Name";
            roomTitle.fontStyle = FontStyles.Bold;
            roomTitle.color = gold;
            FitSingleLine(roomTitle, 29);
            roomHint = Label(roomBanner, "", new Vector2(0, -52), new Vector2(632, 31), 24, top, TextAlignmentOptions.Center);
            roomHint.name = "Room Hint";
            roomHint.color = muted;
            FitSingleLine(roomHint, 20);
            roomBanner.gameObject.SetActive(false);
        }

        void UpdateRoomBanner()
        {
            if (!Game.IsPlaying || Game.Generating)
            {
                announcedRoom = null;
                roomBannerUntil = 0;
            }
            else if (Game.ActiveRoomIndex >= 0 && Game.ActiveRoomIndex < Game.rooms.Length)
            {
                var room = Game.rooms[Game.ActiveRoomIndex];
                if (room != announcedRoom)
                {
                    announcedRoom = room;
                    roomBannerUntil = room.template == RoomTemplate.BossArena ? 0 : Time.unscaledTime + 3.2f;
                    roomTitle.text = room.displayName;
                    roomHint.text = room.template switch
                    {
                        RoomTemplate.Arrival => $"{Game.generator.Layout.RegionName}  ·  깊이 {Game.Depth} / {DungeonLayout.MaxDepth}  ·  통로를 지나 전투 시작",
                        RoomTemplate.Antechamber => "봉인 장치를 바라보고 E",
                        _ when room.rewardRoom && room.Cleared && !Game.TreasureClaimed => "상자를 열어 보상 하나 선택",
                        _ when room.roomIndex == Game.generator.RouteFork => "문 위 표식에서 보급과 보상 경로 확인",
                        _ => room.CombatHint ?? ""
                    };
                    int height = roomHint.text.Length == 0 ? 59 : 88;
                    roomBanner.sizeDelta = new Vector2(roomBanner.sizeDelta.x, height);
                    if (roomBanner.gameObject.activeSelf) RefreshNotice();
                }
            }
            RefreshRoomBannerVisibility();
        }

        void RefreshRoomBannerVisibility()
        {
            bool show = regularHudVisible && Game?.IsPlaying == true && !Game.Generating && Time.unscaledTime < roomBannerUntil;
            if (roomBanner.gameObject.activeSelf == show) return;
            roomBanner.gameObject.SetActive(show);
            RefreshNotice();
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
            bool show = value.Length != 0 && regularHudVisible;
            if (prompt.text != value)
            {
                prompt.text = value;
                if (show)
                {
                    var plate = (RectTransform)prompt.transform.parent;
                    plate.sizeDelta = new Vector2(Mathf.Clamp(prompt.GetPreferredValues(value).x + 52, 250, 820), 62);
                }
            }
            if (prompt.transform.parent.gameObject.activeSelf != show) prompt.transform.parent.gameObject.SetActive(show);
        }

        void RefreshNotice()
        {
            bool show = noticeMessage.Length != 0 && Time.unscaledTime < toastUntil && OpenPanel == noticePanel;
            var notice = (RectTransform)toast.transform.parent;
            notice.gameObject.SetActive(show && regularHudVisible);
            notice.anchoredPosition = roomBanner.gameObject.activeSelf
                ? new Vector2(0, roomBanner.anchoredPosition.y - roomBanner.sizeDelta.y - 10)
                : new Vector2(0, -108);
            menuNotice.text = OpenPanel.Length != 0 && show ? noticeMessage : "";
        }

        void SetToastText(string message)
        {
            var notice = (RectTransform)toast.transform.parent;
            float width = toast.GetPreferredValues(message).x;
            if (!message.Contains('\n') && width > MaxNoticeWidth - 44)
            {
                // 긴 알림은 단어 경계에서 두 줄로 나눠 끝 글자만 떨어지지 않게 한다.
                int middle = message.Length / 2;
                int split = message.LastIndexOf(' ', middle);
                int after = message.IndexOf(' ', middle);
                if (after >= 0 && (split < 0 || after - middle < middle - split)) split = after;
                if (split > 0 && split < message.Length - 1)
                {
                    message = message[..split] + "\n" + message[(split + 1)..];
                    width = toast.GetPreferredValues(message).x;
                }
            }
            toast.text = message;
            notice.sizeDelta = new Vector2(Mathf.Clamp(Mathf.Ceil(width) + 46, 196, MaxNoticeWidth),
                message.Contains('\n') ? 91 : 59);
        }

        void ReleaseInterfaceSprites()
        {
            foreach (var sprite in interfaceSprites.Values)
                if (sprite != null) Destroy(sprite);
        }
    }
}
