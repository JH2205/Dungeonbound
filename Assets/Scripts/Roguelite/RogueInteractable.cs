using System.Collections.Generic;
using UnityEngine;

namespace FPSGame
{
    public enum InteractionKind { Shop, Upgrades, DungeonEntrance, Treasure, Return, BossGate }

    // 상점, 강화소, 입구, 보상 상자처럼 E키로 사용하는 대상
    public class RogueInteractable : MonoBehaviour
    {
        public static readonly List<RogueInteractable> All = new List<RogueInteractable>();
        public InteractionKind kind;
        public string prompt;
        public BossEncounter boss;
        public Vector3 focusOffset = Vector3.up;
        public bool CanUse
        {
            get
            {
                var game = RogueliteGame.Instance;
                if (game == null || game.CinematicActive) return false;
                if (kind == InteractionKind.BossGate) return boss != null && boss.CanEnter;
                if (kind == InteractionKind.Shop || kind == InteractionKind.Upgrades || kind == InteractionKind.DungeonEntrance)
                    return game.State == ExpeditionState.Hub;
                if (kind == InteractionKind.Treasure) return game.IsPlaying && game.ActiveRoomIndex >= 0 && game.rooms[game.ActiveRoomIndex].rewardRoom && !game.TreasureClaimed;
                return game.IsPlaying && game.rooms.Length > 0 && game.rooms[game.rooms.Length - 1].Cleared
                    && (!TryGetComponent<ReturnPortalVisual>(out var portal) || portal.IsReady);
            }
        }
        void OnEnable() { if (!All.Contains(this)) All.Add(this); }
        void OnDisable() { All.Remove(this); }
        public void Use()
        {
            if (!CanUse) return;
            var game = RogueliteGame.Instance;
            if (kind == InteractionKind.Shop) game.ui.ShowShop();
            else if (kind == InteractionKind.Upgrades) game.ui.ShowUpgrades();
            else if (kind == InteractionKind.DungeonEntrance) game.BeginExpedition();
            else if (kind == InteractionKind.Treasure) game.ui.ShowTreasure();
            else if (kind == InteractionKind.BossGate) boss.BeginIntro();
            else game.ReturnToHub(true);
        }
    }
}
