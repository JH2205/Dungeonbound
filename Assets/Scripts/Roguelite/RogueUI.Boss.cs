using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace FPSGame
{
    public partial class RogueUI
    {
        RectTransform bossHUD, cinemaRoot, cinemaSkipFill;
        Image cinemaFade;
        Slider bossHP, crimsonHP, ivoryHP;
        RectTransform twinMeters;
        TextMeshProUGUI bossTitle, bossImmunity, cinemaName;
        GameObject[] regularHUD;
        bool regularHudVisible = true;
        void BuildBossHUD(RectTransform root)
        {
            var list = new System.Collections.Generic.List<GameObject>();
            foreach (Transform child in root)
                if (child != panel.parent && child != runGoldPlate && child != roomBanner && child != prompt.transform.parent && child != toast.transform.parent)
                    list.Add(child.gameObject);
            regularHUD = list.ToArray();
            bossHUD = Plate(root, new Vector2(0, -25), new Vector2(590, 59), new Vector2(.5f, 1), new Color(.045f, .052f, .071f, .87f),
                new Color(.70f, .54f, .41f, .72f));
            bossHUD.name = "Boss HUD";
            bossTitle = Label(bossHUD, "", new Vector2(0, -2), new Vector2(580, 31), 26, new Vector2(.5f, 1), TextAlignmentOptions.Center);
            bossTitle.name = "Boss Name";
            bossTitle.fontStyle = FontStyles.Bold;
            bossImmunity = Label(bossHUD, "무적", new Vector2(237, -4), new Vector2(70, 27), 20, new Vector2(.5f, 1), TextAlignmentOptions.Right);
            bossImmunity.name = "Boss Immunity";
            bossImmunity.color = new Color(.72f, .85f, 1);
            bossImmunity.gameObject.SetActive(false);
            bossHP = BossMeter(bossHUD, 0, 540, new Color(.8f, .15f, .15f));
            twinMeters = Box(bossHUD, Vector2.zero, new Vector2(590, 59), new Vector2(.5f, 1), Color.clear);
            crimsonHP = BossMeter(twinMeters, -136, 262, BossBrain.Crimson);
            ivoryHP = BossMeter(twinMeters, 136, 262, BossBrain.Ivory);
            bossHUD.gameObject.SetActive(false);
            cinemaRoot = Box(root, Vector2.zero, Vector2.zero, new Vector2(.5f,.5f), Color.clear);
            cinemaRoot.name = "Boss Cinematic"; cinemaRoot.anchorMin = Vector2.zero; cinemaRoot.anchorMax = Vector2.one; cinemaRoot.offsetMin = cinemaRoot.offsetMax = Vector2.zero;
            Box(cinemaRoot, Vector2.zero, new Vector2(1800, 95), new Vector2(.5f,1), Color.black);
            Box(cinemaRoot, Vector2.zero, new Vector2(1800, 120), new Vector2(.5f,0), Color.black);
            cinemaName = Label(cinemaRoot, "", new Vector2(0, 125), new Vector2(1200, 75), 48, new Vector2(.5f,0), TextAlignmentOptions.Center); cinemaName.color = gold;
            Label(cinemaRoot, "SPACE 길게 눌러 건너뛰기   ·   ESC 일시 정지", new Vector2(0, 34), new Vector2(1000, 35), 22, new Vector2(.5f,0), TextAlignmentOptions.Center);
            var skipBar = Box(cinemaRoot, new Vector2(0, 24), new Vector2(260, 3), new Vector2(.5f, 0), new Color(.2f, .24f, .29f, .9f));
            cinemaSkipFill = Box(skipBar, Vector2.zero, Vector2.zero, Vector2.zero, gold);
            cinemaSkipFill.anchorMin = Vector2.zero;
            cinemaSkipFill.offsetMin = cinemaSkipFill.offsetMax = Vector2.zero;
            skipBar.gameObject.SetActive(false);
            var fade = Box(cinemaRoot, Vector2.zero, Vector2.zero, new Vector2(.5f,.5f), Color.clear);
            fade.anchorMin = Vector2.zero; fade.anchorMax = Vector2.one; fade.offsetMin = fade.offsetMax = Vector2.zero; cinemaFade = fade.GetComponent<Image>();
            cinemaRoot.gameObject.SetActive(false);
            // 메뉴는 컷신 위에서 동작
            panel.parent.SetAsLastSibling();
        }

        Slider BossMeter(RectTransform parent, float x, float width, Color tint)
        {
            var back = Box(parent, new Vector2(x, -36), new Vector2(width, 13), new Vector2(.5f, 1), new Color(.15f, .07f, .07f));
            var fill = Box(back, Vector2.zero, new Vector2(width, 13), new Vector2(0, .5f), tint);
            fill.anchorMin = Vector2.zero; fill.anchorMax = Vector2.one; fill.offsetMin = fill.offsetMax = Vector2.zero;
            var meter = back.gameObject.AddComponent<Slider>();
            meter.fillRect = fill; meter.minValue = 0; meter.maxValue = 1; meter.interactable = false;
            return meter;
        }

        void SetRegularHudVisible(bool visible)
        {
            if (regularHUD == null || regularHudVisible == visible) return;
            regularHudVisible = visible;
            foreach (var item in regularHUD) if (item != null) item.SetActive(visible);
            RefreshRunGold();
            RefreshRoomBannerVisibility();
            UpdatePrompt(prompt.text);
            RefreshNotice();
        }

        void UpdateBossHUD()
        {
            var encounter = Game.generator != null ? Game.generator.Boss : null;
            bool intro = Game.CinematicActive && encounter != null;
            SetRegularHudVisible(!intro && OpenPanel.Length == 0);
            cinemaRoot.gameObject.SetActive(intro);
            if (intro)
            {
                cinemaName.text = encounter.BossName;
                cinemaName.alpha = encounter.NameReveal;
                cinemaFade.color = new Color(0, 0, 0, encounter.Fade);
                cinemaSkipFill.parent.gameObject.SetActive(encounter.SkipProgress > 0);
                cinemaSkipFill.anchorMax = new Vector2(encounter.SkipProgress, 1);
                cinemaSkipFill.offsetMax = Vector2.zero;
            }
            bool fighting = encounter != null && encounter.State == BossEncounterState.Fighting && Game.IsPlaying;
            bossHUD.gameObject.SetActive(fighting && OpenPanel.Length == 0);
            if (fighting && encounter.Health != null)
            {
                bool twins = encounter.SecondaryActor != null;
                bossHP.gameObject.SetActive(!twins);
                twinMeters.gameObject.SetActive(twins);
                float health = encounter.Health.Current / encounter.Health.Maximum;
                if (twins)
                {
                    var ivory = encounter.SecondaryActor.health;
                    crimsonHP.value = health;
                    ivoryHP.value = ivory.Current / ivory.Maximum;
                }
                else bossHP.value = health;
                if (bossTitle.text != encounter.BossName) bossTitle.text = encounter.BossName;
                bool immune = encounter.Actor.FinalStandInvulnerable;
                if (bossImmunity.gameObject.activeSelf != immune) bossImmunity.gameObject.SetActive(immune);
            }
        }
    }
}
