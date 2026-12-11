using UnityEngine;
using UnityEngine.InputSystem;

namespace FPSGame
{
    // 가까이 있고 바라보는 대상을 골라 상호작용
    public class RogueInteraction : MonoBehaviour
    {
        public Transform view;
        public RogueInteractable Target { get; private set; }
        void Update()
        {
            var game = RogueliteGame.Instance;
            if (game == null) return;
            if (game.Generating) { game.ui.SetPrompt(""); return; }
            var keyboard = Keyboard.current;
            if (game.State == ExpeditionState.Dead)
            {
                if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame) game.ui.CancelPanel();
                if (keyboard != null && (keyboard.rKey.wasPressedThisFrame || keyboard.enterKey.wasPressedThisFrame)) game.ReturnToHub();
                return;
            }
            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
            {
                if (game.OverlayOpen) game.ui.CancelPanel();
                else game.ui.ShowPause();
            }
            Target = null;
            if (game.OverlayOpen || game.CinematicActive) { game.ui.SetPrompt(""); return; }
            float nearest = 4.5f;
            foreach (var item in RogueInteractable.All)
            {
                if (!item.CanUse) continue;
                Vector3 point = item.transform.position + item.focusOffset;
                Vector3 delta = point - view.position;
                float distance = delta.magnitude;
                if (distance >= nearest || Vector3.Dot(view.forward, delta.normalized) < .5f) continue;
                if (Physics.Linecast(view.position, point, out var hit, ~0, QueryTriggerInteraction.Ignore)
                    && hit.transform != item.transform && !hit.transform.IsChildOf(item.transform)) continue;
                Target = item;
                nearest = distance;
            }
            string prompt = Target != null ? "[ E ]  " + Target.prompt : "";
            if (Target != null && Target.kind == InteractionKind.DungeonEntrance)
                prompt = "[ E ]  탐험 깊이 선택";
            game.ui.SetPrompt(prompt);
            if (Target != null && keyboard != null && keyboard.eKey.wasPressedThisFrame) Target.Use();
        }
    }
}
