using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using TMPro;
using System.Linq;
using System.Collections.Generic;

namespace FPSGame
{
    // 거점 안내, 상점, 강화창, 탐험 보상과 사망 화면
    [DefaultExecutionOrder(-80)]
    public partial class RogueUI : MonoBehaviour
    {
        public TMP_FontAsset font;
        public GameManager gameManager;
        public WeaponManager weapons;
        public string OpenPanel { get; private set; } = "";
        public Button[] ActionButtons { get; private set; }
        Canvas canvas;
        RectTransform panel;
        RectTransform mapRoot;
        Button closeButton;
        readonly Dictionary<int, Image> mapNodes = new Dictionary<int, Image>();
        TextMeshProUGUI location, objective, wallet, vitality, staminaText, prompt, toast, panelTitle, panelInfo;
        Slider staminaBar;
        Image staminaFill;
        TextMeshProUGUI[] buttonLabels;
        float toastUntil;
        Color gold = new Color(.98f, .76f, .35f);
        Color muted = new Color(.64f, .73f, .8f);
        RogueliteGame Game => RogueliteGame.Instance;

        void Awake()
        {
            var root = new GameObject("Roguelite HUD", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 30;
            var scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1600, 900);
            scaler.matchWidthOrHeight = .5f;
            var rect = root.GetComponent<RectTransform>();
            location = Label(rect, "", new Vector2(34, -24), new Vector2(700, 42), 29, new Vector2(0, 1));
            location.color = gold;
            objective = Label(rect, "", new Vector2(36, -72), new Vector2(950, 84), 18, new Vector2(0, 1));
            objective.color = muted;
            wallet = Label(rect, "", new Vector2(-34, -25), new Vector2(340, 45), 29, new Vector2(1, 1), TextAlignmentOptions.Right);
            wallet.color = gold;
            mapRoot = Box(rect, new Vector2(-34, -91), new Vector2(280, 230), new Vector2(1, 1), new Color(.03f, .05f, .08f, .85f));
            mapRoot.name = "Dungeon Map"; mapRoot.gameObject.SetActive(false);
            var healthBack = Box(rect, new Vector2(34, 94), new Vector2(260, 13), new Vector2(0, 0), new Color(.1f, .13f, .17f, .9f));
            var fill = Box(healthBack, Vector2.zero, new Vector2(260, 13), new Vector2(0, .5f), new Color(.28f, .76f, .58f));
            fill.anchorMin = Vector2.zero; fill.anchorMax = Vector2.one; fill.offsetMin = fill.offsetMax = Vector2.zero;
            var slider = healthBack.gameObject.AddComponent<Slider>();
            slider.fillRect = fill;
            slider.minValue = 0; slider.maxValue = 1; slider.value = 1;
            slider.interactable = false;
            gameManager.healthSlider = slider;
            vitality = Label(rect, "", new Vector2(34, 117), new Vector2(450, 35), 19, Vector2.zero);
            staminaText = Label(rect, "", new Vector2(34, 69), new Vector2(600, 23), 15, Vector2.zero);
            var staminaBack = Box(rect, new Vector2(34, 51), new Vector2(260, 9), Vector2.zero, new Color(.1f, .13f, .17f, .9f));
            var staminaRect = Box(staminaBack, Vector2.zero, new Vector2(260, 9), new Vector2(0, .5f), new Color(.35f, .65f, .95f));
            staminaRect.anchorMin = Vector2.zero; staminaRect.anchorMax = Vector2.one; staminaRect.offsetMin = staminaRect.offsetMax = Vector2.zero;
            staminaFill = staminaRect.GetComponent<Image>();
            staminaBar = staminaBack.gameObject.AddComponent<Slider>(); staminaBar.fillRect = staminaRect;
            staminaBar.minValue = 0; staminaBar.maxValue = 1; staminaBar.value = 1; staminaBar.interactable = false;
            Label(rect, "WASD 이동   SHIFT 달리기   C/CTRL 앉기   ALT 회피   SPACE 점프   E 상호작용   ESC 메뉴", new Vector2(34, 16), new Vector2(1310, 28), 14, Vector2.zero).color = muted;
            var ammo = Label(rect, "", new Vector2(-34, 99), new Vector2(300, 45), 30, new Vector2(1, 0), TextAlignmentOptions.Right);
            weapons.ammoText = ammo;
            weapons.weaponNameText = Label(rect, "", new Vector2(-34, 58), new Vector2(300, 30), 18, new Vector2(1, 0), TextAlignmentOptions.Right);
            prompt = Label(rect, "", new Vector2(0, 160), new Vector2(950, 36), 23, new Vector2(.5f, 0), TextAlignmentOptions.Center);
            prompt.color = gold;
            toast = Label(rect, "", new Vector2(0, -133), new Vector2(1300, 50), 21, new Vector2(.5f, 1), TextAlignmentOptions.Center);
            Label(rect, "+", Vector2.zero, new Vector2(30, 30), 23, new Vector2(.5f, .5f), TextAlignmentOptions.Center).color = new Color(1, 1, 1, .8f);
            var flash = Box(rect, Vector2.zero, Vector2.zero, new Vector2(.5f, .5f), Color.clear);
            flash.anchorMin = Vector2.zero; flash.anchorMax = Vector2.one; flash.offsetMin = flash.offsetMax = Vector2.zero;
            gameManager.damageFlashImage = flash.GetComponent<Image>();
            var hit = Label(rect, "×", Vector2.zero, new Vector2(50, 50), 38, new Vector2(.5f, .5f), TextAlignmentOptions.Center);
            gameManager.hitmarkerCanvasGroup = hit.gameObject.AddComponent<CanvasGroup>();
            gameManager.hitmarkerCanvasGroup.alpha = 0;

            var shade = Box(rect, Vector2.zero, Vector2.zero, new Vector2(.5f, .5f), new Color(.015f, .025f, .04f, .82f));
            shade.name = "Menu Shade";
            shade.anchorMin = Vector2.zero; shade.anchorMax = Vector2.one; shade.offsetMin = shade.offsetMax = Vector2.zero;
            shade.GetComponent<Image>().raycastTarget = true;
            panel = Box(shade, Vector2.zero, new Vector2(820, 620), new Vector2(.5f, .5f), new Color(.055f, .083f, .12f, .99f));
            Box(panel, new Vector2(0, -3), new Vector2(820, 3), new Vector2(.5f, 1), gold);
            panelTitle = Label(panel, "", new Vector2(46, -40), new Vector2(720, 50), 32, new Vector2(0, 1));
            panelTitle.color = gold;
            panelInfo = Label(panel, "", new Vector2(46, -105), new Vector2(720, 82), 19, new Vector2(0, 1));
            panelInfo.color = muted;
            ActionButtons = new Button[3];
            buttonLabels = new TextMeshProUGUI[3];
            for (int i = 0; i < 3; i++)
            {
                int index = i;
                var row = Box(panel, new Vector2(46, -211 - i * 97), new Vector2(728, 82), new Vector2(0, 1), new Color(.12f, .18f, .23f));
                row.GetComponent<Image>().raycastTarget = true;
                var button = row.gameObject.AddComponent<Button>();
                button.targetGraphic = row.GetComponent<Image>();
                var colors = button.colors; colors.highlightedColor = new Color(.75f, .84f, .9f); colors.pressedColor = new Color(.6f, .7f, .75f); button.colors = colors;
                buttonLabels[i] = Label(row, "", new Vector2(22, 0), new Vector2(685, 77), 20, new Vector2(0, .5f));
                button.onClick.AddListener(() => Choose(index));
                ActionButtons[i] = button;
            }
            var closeRect = Box(panel, new Vector2(-46, 38), new Vector2(180, 46), new Vector2(1, 0), new Color(.23f, .25f, .28f));
            closeRect.GetComponent<Image>().raycastTarget = true;
            var close = closeRect.gameObject.AddComponent<Button>(); close.targetGraphic = closeRect.GetComponent<Image>(); closeButton = close;
            Label(closeRect, "닫기 · ESC", Vector2.zero, new Vector2(180, 46), 19, new Vector2(.5f, .5f), TextAlignmentOptions.Center);
            close.onClick.AddListener(CancelPanel);
            HidePanel();
            BuildBossHUD(rect);
            if (FindFirstObjectByType<EventSystem>() == null)
            {
                var events = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
                events.GetComponent<InputSystemUIInputModule>().AssignDefaultActions();
            }
        }

        void Update()
        {
            if (Game == null || Game.Progress == null) return;
            UpdateBossHUD();
            bool hub = Game.State == ExpeditionState.Hub;
            location.text = hub ? "잔불 거점" : "흑철 유적  /  깊이 " + Game.Rank;
            wallet.text = Game.Progress.gold + "  GOLD";
            vitality.text = "체력  " + Mathf.CeilToInt(Game.player.currentHealth) + " / " + Game.player.maxHealth;
            var player = Game.player;
            staminaBar.value = player.CurrentStamina / Mathf.Max(1, player.maxStamina);
            staminaFill.color = player.CurrentStamina < player.dodgeStaminaCost ? new Color(.92f, .55f, .25f) : new Color(.35f, .65f, .95f);
            string movement = player.IsDodging ? " · 회피 중" : player.IsCrouching ? " · 앉음" : player.IsSprinting ? " · 달리기" : "";
            staminaText.text = "스태미너  " + Mathf.CeilToInt(player.CurrentStamina) + " / " + player.maxStamina + movement;
            if (hub) objective.text = "무기 상점 · 영구 강화 · 유적 입구\n거점에서 체력과 탄약이 보충됩니다.";
            else if (Game.ActiveRoomIndex >= 0)
            {
                var room = Game.rooms[Game.ActiveRoomIndex];
                objective.text = (room.template == RoomTemplate.Antechamber ? "봉인의 전실 · 보급 후 봉인을 보고 E" : room.template == RoomTemplate.BossArena ? "보스 투기장 · " + (room.Cleared ? "귀환문을 이용하세요" : "공격 예고를 보고 대응하세요") : room.rewardRoom ? "보상방 · 상자에서 보상 하나 선택" : room.displayName + "  ·  " + (room.Cleared ? "정리 완료" : "남은 적 " + room.AliveCount))
                    + "\n이번 탐험 +" + Game.RunGold + "골드  ·  사망해도 재화 보존";
                if (Game.ActiveRelic != ExpeditionReward.None)
                    objective.text += "\n유물 · " + ExpeditionRewards.Title(Game.ActiveRelic) + (Game.DodgeRoundReady ? "   강화탄 준비" : "");
            }
            mapRoot.gameObject.SetActive(!hub && !Game.Generating && !Game.CinematicActive && mapNodes.Count > 0);
            foreach (var pair in mapNodes)
                if (pair.Key < Game.rooms.Length) pair.Value.color = pair.Key == Game.ActiveRoomIndex ? gold : Game.rooms[pair.Key].Cleared ? new Color(.25f, .65f, .5f) : new Color(.25f, .33f, .4f);
            if (Time.unscaledTime > toastUntil) toast.text = "";
            if (OpenPanel == "shop" || OpenPanel == "upgrades") RefreshPanel();
        }

        public void SetPrompt(string value) { if (prompt != null) prompt.text = value; }
        public void Notify(string message) { if (toast != null) { toast.text = message; toastUntil = Time.unscaledTime + 6; } }
        void Show(string mode, string title, string description)
        {
            OpenPanel = mode;
            panel.sizeDelta = new Vector2(820, mode == "result" ? 336 : 620);
            closeButton.gameObject.SetActive(mode != "result");
            closeButton.interactable = true;
            panel.parent.gameObject.SetActive(true);
            panelTitle.text = title;
            panelInfo.text = description;
            foreach (var button in ActionButtons) { button.gameObject.SetActive(true); button.interactable = true; }
            Game.SetOverlay(true);
            if (mode == "shop" || mode == "upgrades" || mode == "pause" || mode == "reset")
                Game.Sound.Play(DungeonSound.MenuOpen, .39f);
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        }
        public void HidePanel() { OpenPanel = ""; if (panel != null) panel.parent.gameObject.SetActive(false); }
        public void ShowShop() { Show("shop", "떠돌이의 무기 상점", "구매한 무기는 영구 해금됩니다. 1~4키와 휠로 교체할 수 있습니다."); RefreshPanel(); }
        public void ShowUpgrades() { Show("upgrades", "유물 작업대", "영구 강화는 사망 후에도 유지됩니다. 각 항목은 최대 5단계입니다."); RefreshPanel(); }
        public void ShowTreasure()
        {
            Game.Sound.Play(DungeonSound.Chest, .57f);
            Show("treasure", "오래된 보상 상자", "세 보상 중 하나를 선택하세요. 유물은 이번 탐험 동안 적용됩니다.");
            for (int i = 0; i < ActionButtons.Length; i++)
            {
                bool available = i < Game.TreasureChoices.Length;
                ActionButtons[i].gameObject.SetActive(available);
                if (!available) continue;
                var reward = Game.TreasureChoices[i];
                buttonLabels[i].text = ExpeditionRewards.Title(reward) + "\n" + ExpeditionRewards.Description(reward);
            }
        }
        public void ShowExpeditionResult(ExpeditionResult result)
        {
            Notify("");
            Show("result", "유적 탐험 완료", "깊이 " + result.Depth + "   ·   " + result.Boss + " 격파\n획득 골드  +" + result.Gold + "      클리어 시간  " + result.ClearTime);
            buttonLabels[0].text = "거점에서 계속     ESC";
            ActionButtons[1].gameObject.SetActive(false);
            ActionButtons[2].gameObject.SetActive(false);
        }
        public void ShowPause()
        {
            Show("pause", "잠시 쉬어가기", Game.LastResult);
            buttonLabels[0].text = "계속하기";
            buttonLabels[1].text = "거점으로 귀환\n현재 골드와 영구 성장은 보존됩니다.";
            ActionButtons[1].gameObject.SetActive(Game.IsPlaying);
            buttonLabels[2].text = "처음부터 시작\n골드·해금 무기·영구 강화를 초기화합니다.";
        }
        public void ShowDeath()
        {
            Show("death", "탐험 종료", Game.LastResult + "\n거점에서 장비와 영구 강화를 준비해 다시 도전하세요.");
            buttonLabels[0].text = "거점으로 돌아가기     R / ENTER";
            buttonLabels[1].text = "처음부터 시작 · 진행 초기화";
            ActionButtons[2].gameObject.SetActive(false);
        }
        public void ShowResetConfirmation()
        {
            Show("reset", "처음부터 시작할까요?", "현재 골드, 구매한 무기와 영구 강화가 초기화됩니다.\n100골드와 권총을 가지고 거점에서 다시 시작합니다.");
            buttonLabels[0].text = "진행을 초기화하고 새 게임 시작";
            buttonLabels[1].text = "취소 · 현재 진행 유지";
            ActionButtons[2].gameObject.SetActive(false);
        }
        public void CancelPanel()
        {
            if (Game.Generating) return;
            if (OpenPanel != "reset" && Game.State != ExpeditionState.Dead) Game.Sound.Play(DungeonSound.MenuClose, .34f);
            if (OpenPanel == "reset") { if (Game.State == ExpeditionState.Dead) ShowDeath(); else ShowPause(); }
            else if (Game.State == ExpeditionState.Dead) Game.ReturnToHub(false);
            else Game.CloseOverlay();
        }
        public void ShowLoading()
        {
            Show("loading", "유적을 구성하는 중", "방과 통로를 연결하고 이동 경로를 확인하고 있습니다.");
            foreach (var button in ActionButtons) button.gameObject.SetActive(false);
            closeButton.interactable = false;
        }
        public void SetMap(DungeonLayout layout)
        {
            foreach (Transform child in mapRoot) { child.gameObject.SetActive(false); Destroy(child.gameObject); }
            mapNodes.Clear();
            if (layout == null) { mapRoot.gameObject.SetActive(false); return; }
            Label(mapRoot, "유적 지도 · 금색은 현재 방", new Vector2(14, -8), new Vector2(250, 28), 14, new Vector2(0, 1));
            float minX = layout.nodes.Min(n => n.cell.x), maxX = layout.nodes.Max(n => n.cell.x), minY = layout.nodes.Min(n => n.cell.y), maxY = layout.nodes.Max(n => n.cell.y);
            float step = Mathf.Min(46, 190 / Mathf.Max(1, Mathf.Max(maxX - minX, maxY - minY)));
            System.Func<DungeonNode, Vector2> point = n => new Vector2((n.cell.x - (minX + maxX) / 2) * step, (n.cell.y - (minY + maxY) / 2) * step - 8);
            foreach (var node in layout.nodes) foreach (int next in node.neighbors.Where(i => i > node.index))
            {
                Vector2 a = point(node), b = point(layout.nodes[next]), delta = b - a;
                var edge = Box(mapRoot, (a + b) / 2, new Vector2(delta.magnitude, 3), new Vector2(.5f, .5f), new Color(.35f, .4f, .47f));
                edge.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg);
            }
            foreach (var node in layout.nodes)
            {
                var box = Box(mapRoot, point(node), new Vector2(27, 27), new Vector2(.5f, .5f), muted);
                string title = node.index == 0 ? "입" : node.exit ? "왕" : node.template == RoomTemplate.Antechamber ? "전" : node.template == RoomTemplate.Treasury ? "보" : node.template == RoomTemplate.Gallery ? "2F" : "";
                Label(box, title, Vector2.zero, new Vector2(27, 27), 12, new Vector2(.5f, .5f), TextAlignmentOptions.Center);
                mapNodes[node.index] = box.GetComponent<Image>();
            }
        }
        void RefreshPanel()
        {
            if (OpenPanel == "shop")
            {
                panelInfo.text = "보유 " + Game.Progress.gold + "골드  ·  구매한 무기는 사망 후에도 유지됩니다.";
                for (int i = 0; i < 3; i++)
                {
                    int weapon = i + 1;
                    bool owned = Game.OwnsWeapon(weapon);
                    buttonLabels[i].text = RogueliteGame.WeaponNames[weapon] + "     " + (owned ? "보유 중 · 장착" : RogueliteGame.WeaponPrices[weapon] + "골드 · 구매")
                        + "\n" + (weapon == 1 ? "근거리 산탄 사격" : weapon == 2 ? "빠른 연속 사격" : "높은 단발 피해 · 우클릭 줌");
                    ActionButtons[i].interactable = owned || Game.Progress.gold >= RogueliteGame.WeaponPrices[weapon];
                }
            }
            else if (OpenPanel == "upgrades")
            {
                panelInfo.text = "보유 " + Game.Progress.gold + "골드  ·  강화는 다음 탐험에도 그대로 적용됩니다.";
                string[] names = { "튼튼한 체력", "총기 숙련", "넉넉한 탄약" };
                string[] effects = { "단계당 최대 체력 +20", "단계당 기본 공격력 +10%", "단계당 최대 예비 탄약 +20%" };
                for (int i = 0; i < 3; i++)
                {
                    int level = Game.UpgradeLevel(i);
                    buttonLabels[i].text = names[i] + "  " + level + "/5     " + (level >= 5 ? "최대 강화" : Game.UpgradePrice(i) + "골드") + "\n" + effects[i];
                    ActionButtons[i].interactable = level < 5 && Game.Progress.gold >= Game.UpgradePrice(i);
                }
            }
        }
        void Choose(int index)
        {
            if (OpenPanel == "shop") Game.BuyWeapon(index + 1);
            else if (OpenPanel == "upgrades") Game.BuyUpgrade(index);
            else if (OpenPanel == "treasure") Game.ClaimTreasure(index);
            else if (OpenPanel == "result") CancelPanel();
            else if (OpenPanel == "death") { if (index == 0) Game.ReturnToHub(false); else ShowResetConfirmation(); }
            else if (OpenPanel == "reset") { if (index == 0) Game.ResetProgress(); else CancelPanel(); }
            else if (OpenPanel == "pause") { if (index == 0) CancelPanel(); else if (index == 1) Game.ReturnToHub(false); else ShowResetConfirmation(); }
        }
        RectTransform Box(Transform parent, Vector2 position, Vector2 size, Vector2 anchor, Color color)
        {
            var go = new GameObject("Panel", typeof(RectTransform), typeof(Image));
            var rect = go.GetComponent<RectTransform>(); rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = anchor; rect.pivot = anchor;
            rect.anchoredPosition = position; rect.sizeDelta = size;
            var image = go.GetComponent<Image>(); image.color = color; image.raycastTarget = false;
            return rect;
        }
        TextMeshProUGUI Label(Transform parent, string value, Vector2 position, Vector2 size, float fontSize, Vector2 anchor, TextAlignmentOptions alignment = TextAlignmentOptions.MidlineLeft)
        {
            var go = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
            var rect = go.GetComponent<RectTransform>(); rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = anchor; rect.pivot = anchor;
            rect.anchoredPosition = position; rect.sizeDelta = size;
            var text = go.GetComponent<TextMeshProUGUI>();
            text.font = font; text.fontSize = fontSize; text.text = value; text.color = new Color(.9f, .94f, .96f);
            text.alignment = alignment; text.raycastTarget = false;
            text.textWrappingMode = TextWrappingModes.Normal;
            return text;
        }
    }
}
