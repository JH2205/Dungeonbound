using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;

namespace FPSGame
{
    public enum BossKind { Enforcer, Marksman, Bombardier }
    public enum BossEncounterState { Ready, Intro, Fighting, Victory, Failed, Cancelled }

    // 등장 연출, 전투 시작, 승패와 정리 작업을 한 곳에서 관리
    public class BossEncounter : MonoBehaviour
    {
        public DungeonGenerator generator;
        public DungeonRoom room;
        public BossKind kind;
        public Quaternion facing;
        public Transform stageSpawn, fightStart, playerStart;
        public GameObject stageGate, innerSeal, returnPortal;
        public BossEncounterState State { get; private set; } = BossEncounterState.Ready;
        public BossBrain Actor { get; private set; }
        public BossHealth Health => Actor != null ? Actor.health : null;
        public BossAttackPool Pool { get; private set; }
        public string BossName => new[] { "철갑 집행자", "황혼의 사수", "유적 포격수" }[(int)kind];
        public float Fade { get; private set; }
        public float IntroElapsed { get; private set; }
        public int SpawnCount { get; private set; }
        public bool CanEnter => State == BossEncounterState.Ready && Game != null && Game.IsPlaying && !Game.CinematicActive
            && Game.rooms[room.connections[0]].connections.Length > 0
            && System.Array.Exists(Game.rooms[room.connections[0]].connections, i => i != room.roomIndex && Game.rooms[i].Cleared)
            && Game.player.IsGrounded && !Game.player.IsDodging;
        public Vector3 Local(Vector3 p) => transform.position + facing * p;
        public RogueliteGame Game => RogueliteGame.Instance;
        Camera camera;
        Vector3 cameraPosition;
        Quaternion cameraRotation;
        float cameraFov, skipHeld;
        readonly Dictionary<Renderer, bool> weaponRenderers = new Dictionary<Renderer, bool>();
        bool cameraSaved, rewardPaid;

        public void Seal() { stageGate.SetActive(true); innerSeal.SetActive(true); }

        public void BeginIntro()
        {
            if (!CanEnter) return;
            State = BossEncounterState.Intro; IntroElapsed = 0; skipHeld = 0;
            Game.BeginCinematic();
            Game.player.FaceArena(facing.eulerAngles.y);
            foreach (var gate in Game.rooms[room.connections[0]].gates) gate.SetActive(true);
            camera = Game.player.playerCamera.GetComponent<Camera>();
            cameraPosition = camera.transform.localPosition; cameraRotation = camera.transform.localRotation; cameraFov = camera.fieldOfView; cameraSaved = true;
            foreach (var weapon in Game.weapons.weapons) foreach (var renderer in weapon.GetComponentsInChildren<Renderer>(true))
                if (!weaponRenderers.ContainsKey(renderer)) { weaponRenderers.Add(renderer, renderer.enabled); renderer.enabled = false; }
            foreach (var projectile in FindObjectsByType<Projectile>(FindObjectsSortMode.None)) Destroy(projectile.gameObject);
            innerSeal.SetActive(false);
            var body = Game.player.GetComponent<Rigidbody>(); body.linearVelocity = Vector3.zero; body.position = playerStart.position;
            Game.player.transform.position = playerStart.position;
            Game.EnterRoom(room.roomIndex); Physics.SyncTransforms();
            StartCoroutine(Entrance());
        }

        void SpawnActor()
        {
            if (Actor != null) return;
            var prefab = generator.palette.bosses[(int)kind];
            Actor = Instantiate(prefab, stageSpawn.position, facing * Quaternion.Euler(0, 180, 0), transform).GetComponent<BossBrain>();
            Actor.Initialize(this); SpawnCount++;
            Pool = gameObject.AddComponent<BossAttackPool>(); Pool.Initialize(this);
        }

        IEnumerator Entrance()
        {
            while (State == BossEncounterState.Intro && IntroElapsed < 4.3f)
            {
                if (Game.OverlayOpen) { yield return null; continue; }
                IntroElapsed += Time.deltaTime;
                float t = IntroElapsed;
                Fade = t < .25f ? 1 - t / .25f : t > 3.75f ? Mathf.Sin(Mathf.Clamp01((t - 3.75f) / .55f) * Mathf.PI) : 0;
                if (t >= .65f) SpawnActor();
                if (t >= 1.05f)
                {
                    stageGate.transform.position = Local(new Vector3(0, 3 + Mathf.SmoothStep(0, 7, Mathf.Clamp01((t - 1.05f) / .6f)), 40));
                    if (Actor != null && t >= 1.65f && Actor.agent.isOnNavMesh)
                    { Actor.agent.isStopped = false; Actor.agent.speed = 10; Actor.agent.SetDestination(fightStart.position); }
                }
                Vector3 from = Local(new Vector3(-10, 5, -19));
                Vector3 to = Local(new Vector3(-5, 3.1f, 18));
                float blend = Mathf.SmoothStep(0, 1, Mathf.Clamp01((t - .6f) / 2.8f));
                camera.transform.position = Vector3.Lerp(from, to, blend);
                Vector3 look = Actor != null ? Actor.transform.position + Vector3.up * 2 : fightStart.position + Vector3.up * 2;
                camera.transform.rotation = Quaternion.LookRotation(look - camera.transform.position); camera.fieldOfView = Mathf.Lerp(68, 55, blend);
                if (Keyboard.current != null && Keyboard.current.spaceKey.isPressed) skipHeld += Time.deltaTime; else skipHeld = 0;
                if (skipHeld >= .4f) { CompleteIntro(); yield break; }
                yield return null;
            }
            if (State == BossEncounterState.Intro) CompleteIntro();
        }

        // 일반 종료와 건너뛰기가 같은 경로를 사용
        public void CompleteIntro()
        {
            if (State != BossEncounterState.Intro) return;
            StopAllCoroutines(); SpawnActor();
            stageGate.SetActive(false); innerSeal.SetActive(true);
            Actor.agent.Warp(fightStart.position); Actor.agent.isStopped = true;
            Actor.transform.rotation = facing * Quaternion.Euler(0, 180, 0);
            RestoreView(); Fade = 0;
            State = BossEncounterState.Fighting; Game.EndCinematic(); Actor.BeginFight();
            Game.ui.Notify(BossName + " · 붉은 예고를 보고 엄폐하거나 회피하세요.");
        }

        void RestoreView()
        {
            if (cameraSaved && camera != null)
            { camera.transform.localPosition = cameraPosition; camera.transform.localRotation = cameraRotation; camera.fieldOfView = cameraFov; }
            cameraSaved = false;
            foreach (var pair in weaponRenderers) if (pair.Key != null) pair.Key.enabled = pair.Value;
            weaponRenderers.Clear();
        }

        void LateUpdate()
        {
            if (State != BossEncounterState.Fighting) return;
            if (Game.player.IsDead || Game.State == ExpeditionState.Dead)
            { State = BossEncounterState.Failed; StopCombat(); return; }
            if (Health == null || !Health.Dead) return;
            State = BossEncounterState.Victory; StopCombat();
            Actor.gameObject.SetActive(false); innerSeal.SetActive(false);
            foreach (var gate in Game.rooms[room.connections[0]].gates) gate.SetActive(false);
            if (!rewardPaid) { rewardPaid = true; room.MarkBossCleared(); }
        }

        public void DropSupply(int index) => generator.Supply(Local(new Vector3(index == 0 ? -12 : 12, .7f, -2)), transform);
        void StopCombat()
        {
            if (Actor != null) { Actor.StopFight(); Actor.health.Vulnerable = false; }
            if (Pool != null) Pool.Clear();
        }
        public void Cleanup()
        {
            StopAllCoroutines(); StopCombat(); RestoreView(); Fade = 0;
            if (Game != null && Game.CinematicActive) Game.EndCinematic();
            State = BossEncounterState.Cancelled;
            if (Actor != null) { Actor.gameObject.SetActive(false); Destroy(Actor.gameObject); Actor = null; }
        }
        void OnDestroy() { RestoreView(); }
    }
}
