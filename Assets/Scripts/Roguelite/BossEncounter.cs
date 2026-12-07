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
        public Transform pedestal, sealCrest;
        public Light plinthLight;
        public Light[] revealLights;
        public Color AccentColor => kind switch
        {
            BossKind.Enforcer => new Color(1f, .48f, .22f),
            BossKind.Marksman => new Color(.44f, .76f, 1f),
            _ => new Color(.70f, .43f, 1f)
        };
        public BossEncounterState State { get; private set; } = BossEncounterState.Ready;
        public BossBrain Actor { get; private set; }
        public BossHealth Health => Actor != null ? Actor.health : null;
        public BossAttackPool Pool { get; private set; }
        public string BossName => kind switch
        {
            BossKind.Enforcer => "철갑 집행자",
            BossKind.Marksman => "황혼의 사수",
            _ => "유적 포격수"
        };
        public float Fade { get; private set; }
        public float IntroElapsed { get; private set; }
        public float NameReveal => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(2.12f, 2.5f, IntroElapsed));
        public float SkipProgress => Mathf.Clamp01(skipHeld / .4f);
        public int SpawnCount { get; private set; }
        public bool CanEnter => State == BossEncounterState.Ready && Game != null && Game.IsPlaying && !Game.CinematicActive
            && Game.rooms[room.connections[0]].connections.Length > 0
            && System.Array.Exists(Game.rooms[room.connections[0]].connections, i => i != room.roomIndex && Game.rooms[i].Cleared)
            && Game.player.IsGrounded && !Game.player.IsDodging;
        public Vector3 Local(Vector3 p) => transform.position + facing * p;
        public RogueliteGame Game => RogueliteGame.Instance;
        const float IntroLength = 5.23f;
        const float StageLift = 1.24f;
        const float StageWalk = 1.91f;
        Camera introCamera;
        AudioSource gateAudio;
        AudioClip gateClip;
        bool approachCue, stageCue, stageWalkStarted;
        Vector3 stageClosed, entranceClosed;
        Vector3 cameraPosition;
        Quaternion cameraRotation;
        float cameraFov, skipHeld;
        readonly Dictionary<Renderer, bool> weaponRenderers = new Dictionary<Renderer, bool>();
        bool cameraSaved, rewardPaid;

        public void Seal()
        {
            stageClosed = stageGate.transform.position;
            entranceClosed = innerSeal.transform.position;
            stageGate.SetActive(true);
            innerSeal.SetActive(true);
        }

        public void BeginIntro()
        {
            if (!CanEnter) return;
            State = BossEncounterState.Intro; IntroElapsed = 0; skipHeld = 0;
            Game.BeginCinematic();
            Game.player.FaceArena(facing.eulerAngles.y);
            foreach (var gate in Game.rooms[room.connections[0]].gates) gate.SetActive(true);
            introCamera = Game.player.playerCamera.GetComponent<Camera>();
            cameraPosition = introCamera.transform.localPosition;
            cameraRotation = introCamera.transform.localRotation;
            cameraFov = introCamera.fieldOfView;
            cameraSaved = true;
            foreach (var light in revealLights) light.color = AccentColor;
            PrepareEntranceAudio();
            foreach (var weapon in Game.weapons.weapons) foreach (var renderer in weapon.GetComponentsInChildren<Renderer>(true))
                if (!weaponRenderers.ContainsKey(renderer)) { weaponRenderers.Add(renderer, renderer.enabled); renderer.enabled = false; }
            foreach (var projectile in FindObjectsByType<Projectile>(FindObjectsSortMode.None)) Destroy(projectile.gameObject);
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
            while (State == BossEncounterState.Intro && IntroElapsed < IntroLength)
            {
                if (Game.OverlayOpen)
                {
                    gateAudio.Pause();
                    yield return null;
                    continue;
                }
                gateAudio.UnPause();
                IntroElapsed += Time.deltaTime;
                float time = IntroElapsed;
                if (time >= .72f) SpawnActor();
                AnimateGates(time);
                FrameEntrance(time);
                if (Keyboard.current != null && Keyboard.current.spaceKey.isPressed) skipHeld += Time.deltaTime;
                else skipHeld = 0;
                if (SkipProgress >= 1) { CompleteIntro(); yield break; }
                yield return null;
            }
            if (State == BossEncounterState.Intro) CompleteIntro();
        }

        void AnimateGates(float time)
        {
            float openEntrance = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.47f, 1.15f, time));
            float closeEntrance = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(2.07f, 2.67f, time));
            innerSeal.transform.position = entranceClosed + Vector3.up * (6.24f * openEntrance * (1 - closeEntrance));
            if (!approachCue && time >= .47f) { approachCue = true; PlayGateCue(.94f, .46f); }
            if (!stageCue && time >= StageLift)
            {
                stageCue = true;
                PlayGateCue(.75f, .70f);
                Game.Sound.Play(DungeonSound.BossIntro, .53f);
            }
            float rise = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(StageLift, StageWalk, time));
            stageGate.transform.position = stageClosed + Vector3.up * (6.24f * rise);
            foreach (var light in revealLights) light.intensity = Mathf.Lerp(1.15f, 6.6f, rise);
            if (stageWalkStarted || time < StageWalk || Actor == null || !Actor.agent.isOnNavMesh) return;
            stageWalkStarted = true;
            Actor.agent.isStopped = false;
            Actor.agent.speed = 14;
            Actor.agent.SetDestination(fightStart.position);
        }

        void FrameEntrance(float time)
        {
            // A short fade masks the cut back to the player's eyes after the reveal.
            if (time >= 4.85f)
            {
                RestoreCameraPose();
                Fade = 1 - Mathf.InverseLerp(4.85f, IntroLength, time);
                return;
            }
            float transition = time < .26f ? 1 - time / .26f : 0;
            Fade = Mathf.Max(transition, Mathf.InverseLerp(4.55f, 4.85f, time));
            if (time < .72f)
            {
                float push = Mathf.SmoothStep(0, 1, time / .72f);
                View(pedestal.position + facing * new Vector3(-2.25f + push * .9f, 1.3f, -5.0f + push), sealCrest.position, 57);
                return;
            }
            if (time < 1.27f)
            {
                float push = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.72f, 1.27f, time));
                View(Local(new Vector3(0, 2.35f, -46 + push * 6.4f)), Local(new Vector3(0, 3.1f, -12)), 62);
                return;
            }
            float reveal = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(StageLift, 4.55f, time));
            Vector3 actor = Actor != null ? Actor.transform.position : stageSpawn.position;
            Vector3 focus = actor + Vector3.up * 1.85f;
            // Keep the shot on the arena side of the lintel until the boss clears the door.
            Vector3 anchor = Vector3.Lerp(stageClosed - facing * Vector3.forward * 2.1f, actor, RevealTracking(time));
            Vector3 offset = Vector3.Lerp(new Vector3(-8.7f, 4.5f, -8.5f), new Vector3(-4.35f, 2.4f, -6.45f), reveal);
            View(anchor + facing * offset, focus, Mathf.Lerp(61, 49, reveal));
        }

        static float RevealTracking(float time) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(1.85f, 2.97f, time));

        void View(Vector3 position, Vector3 focus, float fov)
        {
            introCamera.transform.SetPositionAndRotation(position, Quaternion.LookRotation(focus - position));
            introCamera.fieldOfView = fov;
        }

        // 일반 종료와 건너뛰기가 같은 경로를 사용
        public void CompleteIntro()
        {
            if (State != BossEncounterState.Intro) return;
            StopAllCoroutines();
            SpawnActor();
            stageGate.SetActive(false);
            innerSeal.transform.position = entranceClosed;
            innerSeal.SetActive(true);
            foreach (var light in revealLights) light.intensity = 3.5f;
            Actor.agent.Warp(fightStart.position);
            Actor.agent.isStopped = true;
            Actor.agent.ResetPath();
            Actor.transform.rotation = facing * Quaternion.Euler(0, 180, 0);
            RestoreView();
            Fade = 0;
            skipHeld = 0;
            State = BossEncounterState.Fighting;
            Game.RecordBossEncounter(kind);
            Game.EndCinematic();
            Actor.BeginFight();
        }

        void RestoreCameraPose()
        {
            if (!cameraSaved || introCamera == null) return;
            introCamera.transform.SetLocalPositionAndRotation(cameraPosition, cameraRotation);
            introCamera.fieldOfView = cameraFov;
        }

        void RestoreView()
        {
            RestoreCameraPose();
            cameraSaved = false;
            foreach (var pair in weaponRenderers) if (pair.Key != null) pair.Key.enabled = pair.Value;
            weaponRenderers.Clear();
            if (gateAudio != null) gateAudio.Stop();
        }

        void PrepareEntranceAudio()
        {
            gateAudio = gameObject.AddComponent<AudioSource>();
            gateAudio.playOnAwake = false;
            gateAudio.spatialBlend = 0;
            const int rate = 22050;
            var samples = new float[Mathf.RoundToInt(rate * .93f)];
            for (int i = 0; i < samples.Length; i++)
            {
                float t = (float)i / rate;
                float envelope = Mathf.Min(t * 12, 1) * Mathf.Pow(1 - t / .93f, 1.75f);
                float rumble = Mathf.Sin(2 * Mathf.PI * (57 * t - 12 * t * t));
                float metal = Mathf.Sin(2 * Mathf.PI * 161 * t) * Mathf.Sin(2 * Mathf.PI * 18 * t);
                float strike = Mathf.Exp(-27 * t) * Mathf.Sin(2 * Mathf.PI * 323 * t);
                samples[i] = (.53f * rumble + .18f * metal) * envelope + strike * .11f;
            }
            gateClip = AudioClip.Create("Ancient gate mechanism", samples.Length, 1, rate, false);
            gateClip.SetData(samples, 0);
        }

        void PlayGateCue(float pitch, float volume)
        {
            gateAudio.pitch = pitch;
            gateAudio.PlayOneShot(gateClip, volume);
        }

        void LateUpdate()
        {
            if (State == BossEncounterState.Ready || State == BossEncounterState.Intro)
            {
                float time = Time.time;
                sealCrest.localPosition = new Vector3(0, .91f + Mathf.Sin(time * 2.35f) * .14f, 0);
                sealCrest.localRotation = Quaternion.Euler(28, time * 61, 34);
                plinthLight.intensity = 3.1f + Mathf.Sin(time * 2.35f) * .7f;
            }
            if (State != BossEncounterState.Fighting) return;
            if (Game.player.IsDead || Game.State == ExpeditionState.Dead)
            { State = BossEncounterState.Failed; StopCombat(); return; }
            if (Health == null || !Health.Dead) return;
            State = BossEncounterState.Victory; StopCombat();
            innerSeal.SetActive(false);
            foreach (var gate in Game.rooms[room.connections[0]].gates) gate.SetActive(false);
            if (!rewardPaid) { rewardPaid = true; room.MarkBossCleared(); }
            StartCoroutine(VictorySequence());
        }

        IEnumerator VictorySequence()
        {
            var actor = Actor;
            if (actor.agent.enabled) actor.agent.enabled = false;
            foreach (var collider in actor.GetComponentsInChildren<Collider>()) collider.enabled = false;
            var body = actor.transform;
            Vector3 start = body.position;
            Quaternion initial = body.rotation;
            Quaternion fallen = initial * Quaternion.Euler(-30, 0, 72);
            var weaponAudio = actor.weapon != null ? actor.weapon.audioSource : null;
            float volume = weaponAudio != null ? weaponAudio.volume : 0;
            var visual = returnPortal.GetComponent<ReturnPortalVisual>();
            if (gateAudio != null)
            {
                gateAudio.pitch = 1;
                gateAudio.PlayOneShot(Game.BossFallCue, .65f);
            }
            const float fallDuration = .86f;
            for (float elapsed = 0; elapsed < fallDuration; elapsed += Time.deltaTime)
            {
                float fall = Mathf.SmoothStep(0, 1, elapsed / fallDuration);
                body.SetPositionAndRotation(start + Vector3.down * (.95f * fall), Quaternion.Slerp(initial, fallen, fall));
                if (weaponAudio != null) weaponAudio.volume = volume * (1 - fall);
                if (elapsed >= .43f && !visual.isActiveAndEnabled) visual.Open(Game.VictoryCue);
                yield return null;
            }
            if (weaponAudio != null) weaponAudio.Stop();
            actor.gameObject.SetActive(false);
            if (!visual.isActiveAndEnabled) visual.Open(Game.VictoryCue);
            while (!visual.IsReady) yield return null;
            Game.ui.Notify("귀환 포탈이 열렸습니다 · E키로 거점에 돌아갈 수 있습니다.");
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
        void OnDestroy()
        {
            RestoreView();
            if (gateClip != null) Destroy(gateClip);
        }
    }
}
