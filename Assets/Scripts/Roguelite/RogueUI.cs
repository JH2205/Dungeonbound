using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using TMPro;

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
        const float BottomHudMargin = 27;
        const string DepthSelection = "depth";
        Canvas canvas;
        RectTransform panel, depthGrid;
        Button closeButton, shopTab;
        Button[] depthButtons;
        TextMeshProUGUI[] depthStatuses;
        TextMeshProUGUI shopTabLabel;
        int modificationWeapon;
        TextMeshProUGUI location, objective, wallet, vitality, prompt, toast, panelTitle, panelInfo;
        Slider staminaBar;
        TextMeshProUGUI[] buttonLabels;
        float toastUntil;
        (bool hub, int depth, DungeonRegion region) lastLocation;
        (int current, float maximum) lastHealth = (-1, -1);
        (bool hub, int unlock, DungeonRoom room, bool cleared, int remaining, int wave, int runGold,
            ExpeditionReward relic, bool dodgeRound) lastObjective;
        int lastWallet = -1;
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
            BuildMapHUD(rect);
            gameManager.healthSlider = BuildMeter(rect, "Health Gauge", BottomHudMargin + 40, new Color(.28f, .76f, .58f));
            vitality = Label(rect, "", new Vector2(34, BottomHudMargin + 63), new Vector2(450, 35), 19, Vector2.zero);
            vitality.name = "Health Label";
            var staminaText = Label(rect, "스태미너", new Vector2(34, BottomHudMargin + 17), new Vector2(260, 22), 19, Vector2.zero);
            staminaText.name = "Stamina Label";
            staminaBar = BuildMeter(rect, "Stamina Gauge", BottomHudMargin, new Color(.35f, .65f, .95f));
            weapons.ammoText = Label(rect, "", new Vector2(-34, BottomHudMargin + 45), new Vector2(300, 45), 30, new Vector2(1, 0), TextAlignmentOptions.Right);
            weapons.weaponNameText = Label(rect, "", new Vector2(-34, BottomHudMargin + 4), new Vector2(300, 30), 18, new Vector2(1, 0), TextAlignmentOptions.Right);
            prompt = Label(rect, "", new Vector2(0, 160), new Vector2(950, 36), 23, new Vector2(.5f, 0), TextAlignmentOptions.Center);
            prompt.color = gold;
            toast = Label(rect, "", new Vector2(0, -133), new Vector2(1300, 50), 21, new Vector2(.5f, 1), TextAlignmentOptions.Center);
            toast.name = "Notification";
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
            BuildDepthGrid();
            var closeRect = Box(panel, new Vector2(-46, 38), new Vector2(180, 46), new Vector2(1, 0), new Color(.23f, .25f, .28f));
            closeRect.GetComponent<Image>().raycastTarget = true;
            var close = closeRect.gameObject.AddComponent<Button>(); close.targetGraphic = closeRect.GetComponent<Image>(); closeButton = close;
            Label(closeRect, "닫기 · ESC", Vector2.zero, new Vector2(180, 46), 19, new Vector2(.5f, .5f), TextAlignmentOptions.Center);
            close.onClick.AddListener(CancelPanel);
            var tab = Box(panel, new Vector2(46, 38), new Vector2(207, 46), Vector2.zero, new Color(.19f, .31f, .38f));
            tab.name = "Weapon Modification Tab";
            var tabImage = tab.GetComponent<Image>();
            tabImage.raycastTarget = true;
            shopTab = tab.gameObject.AddComponent<Button>();
            shopTab.targetGraphic = tabImage;
            shopTabLabel = Label(tab, "", Vector2.zero, tab.sizeDelta, 19, new Vector2(.5f, .5f), TextAlignmentOptions.Center);
            shopTab.onClick.AddListener(() => { if (OpenPanel == "shop") ShowModificationList(); else ShowShop(); });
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
            var locationState = (hub, Game.Depth, Game.generator.Region);
            if (locationState != lastLocation)
            {
                lastLocation = locationState;
                location.text = hub ? "잔불 거점" : (Game.generator.Layout?.RegionName ?? "흑철 유적")
                    + "  /  깊이 " + Game.Depth + " / " + DungeonLayout.MaxDepth;
            }
            if (lastWallet != Game.Progress.gold)
            {
                lastWallet = Game.Progress.gold;
                wallet.text = lastWallet + "  GOLD";
            }
            var player = Game.player;
            var health = (current: Mathf.CeilToInt(player.currentHealth), maximum: player.maxHealth);
            if (health != lastHealth)
            {
                lastHealth = health;
                vitality.text = "체력  " + health.current + " / " + health.maximum;
            }
            staminaBar.value = player.CurrentStamina / Mathf.Max(1, player.maxStamina);
            UpdateObjective(hub);
            if (Time.unscaledTime > toastUntil && toast.text.Length != 0) toast.text = "";
            if (OpenPanel == "shop" || OpenPanel == "upgrades" || OpenPanel == "modList" || OpenPanel == "modWeapon") RefreshPanel();
        }

        void UpdateObjective(bool hub)
        {
            DungeonRoom room = !hub && Game.ActiveRoomIndex >= 0 ? Game.rooms[Game.ActiveRoomIndex] : null;
            var status = (hub, Game.UnlockedDepth, room, room != null && room.Cleared, room != null ? room.AliveCount : 0,
                room != null ? room.WaveNumber : 0, Game.RunGold, Game.ActiveRelic, Game.DodgeRoundReady);
            if (status == lastObjective) return;
            lastObjective = status;
            if (hub)
                objective.text = "입장 가능 · 깊이 " + (Game.UnlockedDepth == 1 ? "1" : "1~" + Game.UnlockedDepth)
                    + "\n무기 상점 · 영구 강화 · 유적 입구";
            else if (room != null)
            {
                string roomStatus = room.template switch
                {
                    RoomTemplate.Arrival => "탐험 시작방 · 앞 통로를 지나면 전투가 시작됩니다.",
                    RoomTemplate.Antechamber => "봉인의 전실 · 보급 후 봉인을 보고 E",
                    RoomTemplate.BossArena => room.Cleared ? room.displayName + " · 이동 포탈을 이용하세요" : room.displayName,
                    _ when room.rewardRoom && room.Cleared => room.displayName + " · 상자에서 보상 하나 선택",
                    _ => room.displayName + "  ·  " + room.Objective
                };
                string text = roomStatus + "\n미정산 골드  +" + Game.RunGold + "  ·  보스 포탈에서 정산";
                if (Game.ActiveRelic != ExpeditionReward.None)
                    text += "\n유물 · " + ExpeditionRewards.Title(Game.ActiveRelic) + (Game.DodgeRoundReady ? "   강화탄 준비" : "");
                objective.text = text;
            }
        }

        public void SetPrompt(string value) { if (prompt != null) prompt.text = value; }
        public void Notify(string message) { if (toast != null) { toast.text = message; toastUntil = Time.unscaledTime + 6; } }
        void Show(string mode, string title, string description)
        {
            OpenPanel = mode;
            panel.sizeDelta = new Vector2(820, mode == "result" ? 480 : 620);
            closeButton.gameObject.SetActive(true);
            closeButton.interactable = true;
            shopTab.gameObject.SetActive(mode == "shop" || mode == "modList" || mode == "modWeapon");
            shopTabLabel.text = mode == "shop" ? "무기 개조" : "무기 상점";
            panel.parent.gameObject.SetActive(true);
            panelTitle.text = title;
            panelInfo.text = description;
            bool selectingDepth = mode == DepthSelection;
            depthGrid.gameObject.SetActive(selectingDepth);
            foreach (var button in ActionButtons) { button.gameObject.SetActive(!selectingDepth); button.interactable = true; }
            Game.SetOverlay(true);
            if (selectingDepth || mode == "shop" || mode == "upgrades" || mode == "pause" || mode == "reset")
                Game.Sound.Play(DungeonSound.MenuOpen, .39f);
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        }
        public void HidePanel() { OpenPanel = ""; if (panel != null) panel.parent.gameObject.SetActive(false); }

        void BuildDepthGrid()
        {
            depthGrid = Box(panel, new Vector2(46, -181), new Vector2(728, 340), new Vector2(0, 1), Color.clear);
            depthGrid.name = "Depth Choices";
            depthButtons = new Button[DungeonLayout.MaxDepth];
            depthStatuses = new TextMeshProUGUI[DungeonLayout.MaxDepth];
            for (int i = 0; i < depthButtons.Length; i++)
            {
                int depth = i + 1;
                var row = Box(depthGrid, new Vector2(i % 2 * 374, -(i / 2) * 70), new Vector2(354, 60),
                    new Vector2(0, 1), new Color(.125f, .183f, .238f));
                row.name = "Depth " + depth;
                var image = row.GetComponent<Image>();
                image.raycastTarget = true;
                var button = row.gameObject.AddComponent<Button>();
                button.targetGraphic = image;
                var colors = button.colors;
                colors.highlightedColor = new Color(.82f, .91f, 1);
                colors.selectedColor = new Color(.85f, .92f, 1);
                colors.disabledColor = new Color(.56f, .62f, .69f, .78f);
                button.colors = colors;
                button.onClick.AddListener(() =>
                {
                    if (OpenPanel == DepthSelection) Game.BeginExpedition(depth);
                });
                string boss = BossEncounter.NameFor(DungeonLayout.BossAtDepth(depth));
                Label(row, "깊이 " + depth + "  ·  " + boss, new Vector2(16, 0), new Vector2(247, 58), 19,
                    new Vector2(0, .5f));
                depthStatuses[i] = Label(row, "", new Vector2(-16, 0), new Vector2(72, 58), 17,
                    new Vector2(1, .5f), TextAlignmentOptions.Right);
                depthButtons[i] = button;
            }
        }

        public void ShowDepthSelection()
        {
            if (Game.State != ExpeditionState.Hub || Game.Generating || Game.OverlayOpen) return;
            int unlocked = Game.UnlockedDepth;
            Show(DepthSelection, "탐험 깊이 선택", unlocked == DungeonLayout.MaxDepth
                ? "입장할 깊이를 선택하세요." : "보스를 쓰러뜨리면 다음 깊이가 열립니다.");
            for (int i = 0; i < depthButtons.Length; i++)
            {
                int depth = i + 1;
                bool available = depth <= unlocked;
                bool cleared = depth <= Game.Progress.highestClearedDepth;
                depthButtons[i].interactable = available;
                depthStatuses[i].text = cleared ? "클리어" : available ? "입장" : "잠김";
                depthStatuses[i].color = cleared ? new Color(.48f, .83f, .71f) : available ? gold : muted;
            }
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(depthButtons[unlocked - 1].gameObject);
        }

        public void ShowShop() { Show("shop", "떠돌이의 무기 상점", "구매한 무기는 영구 해금됩니다. 1~4키와 휠로 교체할 수 있습니다."); RefreshPanel(); }
        void ShowModificationList()
        {
            Show("modList", "무기 개조", "보유한 무기에 개조 하나를 장착할 수 있습니다.");
            RefreshPanel();
        }

        void ShowModificationWeapon(int weapon)
        {
            modificationWeapon = weapon;
            Show("modWeapon", RogueliteGame.WeaponNames[weapon] + " 개조", "");
            RefreshPanel();
        }

        public void ShowUpgrades() { Show("upgrades", "유물 작업대", "영구 강화는 사망 후에도 유지됩니다. 각 항목은 최대 5단계입니다."); RefreshPanel(); }
        public void ShowTreasure()
        {
            Game.Sound.Play(DungeonSound.Chest, .57f);
            Show("treasure", "오래된 보상 상자", "세 보상 중 하나를 선택하세요. 새 유물은 현재 유물을 교체합니다.");
            for (int i = 0; i < ActionButtons.Length; i++)
            {
                bool available = i < Game.TreasureChoices.Length;
                ActionButtons[i].gameObject.SetActive(available);
                if (!available) continue;
                var reward = Game.TreasureChoices[i];
                buttonLabels[i].text = ExpeditionRewards.Title(reward) + "\n" + ExpeditionRewards.Description(reward, Game.Depth);
            }
        }
        public void ShowExpeditionResult(ExpeditionResult result)
        {
            Notify("");
            bool deeper = result.Depth < DungeonLayout.MaxDepth;
            Show("result", deeper ? "깊이 " + result.Depth + " 클리어" : "흑철 유적 완주", result.Boss + " 격파\n이 깊이에서 획득한 골드  +" + result.Gold
                + "      클리어 시간  " + result.ClearTime);
            if (deeper)
                buttonLabels[0].text = "깊이 " + (result.Depth + 1) + "로 계속 탐험\n체력·탄약·유물과 미정산 골드를 가지고 내려갑니다.";
            buttonLabels[deeper ? 1 : 0].text = "거점으로 귀환 · +" + Game.RunGold + "골드 정산\n유적 입구에서 해금한 깊이 선택";
            ActionButtons[1].gameObject.SetActive(deeper);
            ActionButtons[2].gameObject.SetActive(false);
        }
        public void ShowSettlementError()
        {
            panelInfo.text = "골드를 저장하지 못했습니다. 잠시 후 귀환을 다시 선택해 주세요.";
        }
        public void ShowPause()
        {
            Show("pause", "잠시 쉬어가기", Game.LastResult);
            buttonLabels[0].text = "계속하기";
            buttonLabels[1].text = "거점으로 귀환\n이번 탐험에서 번 " + Game.RunGold + "골드 포기";
            ActionButtons[1].gameObject.SetActive(Game.IsPlaying);
            buttonLabels[2].text = "처음부터 시작\n골드·해금 무기·영구 강화를 초기화합니다.";
        }
        public void ShowDeath()
        {
            Show("death", "탐험 종료", Game.LastResult + "\n해금한 깊이는 거점에서 다시 선택할 수 있습니다.");
            buttonLabels[0].text = "거점으로 돌아가기     R / ENTER";
            buttonLabels[1].text = "처음부터 시작 · 진행 초기화";
            ActionButtons[2].gameObject.SetActive(false);
        }
        public void ShowResetConfirmation()
        {
            Show("reset", "처음부터 시작할까요?", "골드, 구매한 무기, 영구 강화, 깊이 해금 기록이 초기화됩니다.\n100골드와 권총을 가지고 거점에서 다시 시작합니다.");
            buttonLabels[0].text = "진행을 초기화하고 새 게임 시작";
            buttonLabels[1].text = "취소 · 현재 진행 유지";
            ActionButtons[2].gameObject.SetActive(false);
        }
        public void CancelPanel()
        {
            if (Game.Generating) return;
            if (OpenPanel == "modWeapon") { ShowModificationList(); return; }
            if (OpenPanel == "modList") { ShowShop(); return; }
            if (OpenPanel != "reset" && Game.State != ExpeditionState.Dead) Game.Sound.Play(DungeonSound.MenuClose, .34f);
            if (OpenPanel == "reset") { if (Game.State == ExpeditionState.Dead) ShowDeath(); else ShowPause(); }
            else if (Game.State == ExpeditionState.Dead) Game.ReturnToHub();
            else Game.CloseOverlay();
        }
        public void ShowLoading()
        {
            Show("loading", "유적을 구성하는 중", "방과 통로를 연결하고 이동 경로를 확인하고 있습니다.");
            foreach (var button in ActionButtons) button.gameObject.SetActive(false);
            closeButton.interactable = false;
        }
        Slider BuildMeter(RectTransform parent, string name, float height, Color color)
        {
            Vector2 size = new Vector2(260, 13);
            var track = Box(parent, new Vector2(34, height), size, Vector2.zero, new Color(.1f, .13f, .17f, .9f));
            track.name = name;
            var fill = Box(track, Vector2.zero, size, new Vector2(0, .5f), color);
            fill.anchorMin = Vector2.zero;
            fill.anchorMax = Vector2.one;
            fill.offsetMin = fill.offsetMax = Vector2.zero;
            var slider = track.gameObject.AddComponent<Slider>();
            slider.fillRect = fill;
            slider.minValue = 0;
            slider.maxValue = 1;
            slider.value = 1;
            slider.interactable = false;
            return slider;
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
            else if (OpenPanel == "modList")
            {
                for (int i = 0; i < ActionButtons.Length; i++)
                {
                    int weapon = i + 1;
                    bool owned = Game.OwnsWeapon(weapon);
                    buttonLabels[i].text = RogueliteGame.WeaponNames[weapon] + "\n"
                        + (owned ? "장착 중 · " + WeaponModifications.Title(Game.ActiveModification(weapon)) : "무기 해금 후 개조 가능");
                    ActionButtons[i].interactable = owned;
                }
            }
            else if (OpenPanel == "modWeapon")
            {
                panelInfo.text = "보유 " + Game.Progress.gold + "골드 · 구매 후 거점에서 자유롭게 교체할 수 있습니다.";
                for (int i = 0; i < ActionButtons.Length; i++)
                {
                    var mod = WeaponModifications.Option(modificationWeapon, i);
                    bool equipped = mod == Game.ActiveModification(modificationWeapon);
                    bool owned = Game.OwnsModification(modificationWeapon, mod);
                    int price = WeaponModifications.Price(mod);
                    buttonLabels[i].text = WeaponModifications.Title(mod) + "     "
                        + (equipped ? "장착 중" : owned ? "장착" : price + "골드 · 구매 및 장착")
                        + "\n" + WeaponModifications.Description(mod);
                    ActionButtons[i].interactable = !equipped && (owned || Game.Progress.gold >= price);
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
            else if (OpenPanel == "modList") ShowModificationWeapon(index + 1);
            else if (OpenPanel == "modWeapon") Game.EquipModification(modificationWeapon, WeaponModifications.Option(modificationWeapon, index));
            else if (OpenPanel == "upgrades") Game.BuyUpgrade(index);
            else if (OpenPanel == "treasure") Game.ClaimTreasure(index);
            else if (OpenPanel == "result")
            {
                if (index == 0 && Game.Depth < DungeonLayout.MaxDepth) Game.ContinueExpedition();
                else Game.BankGoldAndReturnToHub();
            }
            else if (OpenPanel == "death") { if (index == 0) Game.ReturnToHub(); else ShowResetConfirmation(); }
            else if (OpenPanel == "reset") { if (index == 0) Game.ResetProgress(); else CancelPanel(); }
            else if (OpenPanel == "pause") { if (index == 0) CancelPanel(); else if (index == 1) Game.ReturnToHub(); else ShowResetConfirmation(); }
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
