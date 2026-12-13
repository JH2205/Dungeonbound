using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;

namespace FPSGame
{
    public enum BossKind { Enforcer, Marksman, Bombardier, Wyvern, Colossus, Mimic, Anglerfish, Twins, Ghost, Tyrannosaur }
    public enum BossEncounterState { Ready, Intro, Fighting, Victory, Failed, Cancelled }

    // 등장 연출, 전투 시작, 승패와 정리 작업을 한 곳에서 관리
    public partial class BossEncounter : MonoBehaviour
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
        internal FoundryPillar[] foundryPillars;
        internal Transform floodSurface;
        internal bool UsesExpansionActor => (int)kind >= (int)BossKind.Mimic;
        internal bool HasOpenArena => kind == BossKind.Colossus || kind == BossKind.Tyrannosaur;
        public Color AccentColor => kind switch
        {
            BossKind.Enforcer => new Color(1f, .48f, .22f),
            BossKind.Marksman => new Color(.44f, .76f, 1f),
            BossKind.Wyvern => new Color(.38f, .86f, .76f),
            BossKind.Colossus => new Color(1, .52f, .18f),
            BossKind.Mimic => new Color(1, .7f, .22f),
            BossKind.Anglerfish => new Color(.21f, .91f, .78f),
            BossKind.Twins => new Color(1, .32f, .27f),
            BossKind.Ghost => new Color(.67f, .56f, 1f),
            BossKind.Tyrannosaur => new Color(1, .66f, .39f),
            _ => new Color(.70f, .43f, 1f)
        };
        public BossEncounterState State { get; private set; } = BossEncounterState.Ready;
        public BossBrain Actor { get; private set; }
        public BossBrain SecondaryActor { get; private set; }
        public BossHealth Health => Actor != null ? Actor.health : null;
        public BossAttackPool Pool { get; private set; }
        public string BossName => NameFor(kind);
        internal static string NameFor(BossKind kind) => kind switch
        {
            BossKind.Enforcer => "문지기",
            BossKind.Marksman => "망루 사수",
            BossKind.Wyvern => "비룡",
            BossKind.Colossus => "주조 거인",
            BossKind.Mimic => "미믹",
            BossKind.Anglerfish => "아귀",
            BossKind.Twins => "쌍둥이 용병",
            BossKind.Ghost => "묘지기",
            BossKind.Tyrannosaur => "티라노사우루스",
            _ => "포대장"
        };
        public float Fade { get; private set; }
        public float IntroElapsed { get; private set; }
        public float NameReveal
        {
            get
            {
                float start = HasOpenArena ? ArrivalImpactTime + .24f : 2.12f;
                return Mathf.SmoothStep(0, 1, Mathf.InverseLerp(start, start + .38f, IntroElapsed));
            }
        }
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
        float EntranceWalkExtension => kind == BossKind.Mimic ? .80f : 0;
        Camera introCamera;
        AudioSource gateAudio;
        bool approachCue, stageCue, stageWalkStarted;
        Vector3 stageClosed, entranceClosed;
        Vector3 cameraPosition;
        Quaternion cameraRotation;
        float cameraFov, skipHeld;
        readonly Dictionary<Renderer, bool> weaponRenderers = new Dictionary<Renderer, bool>();
        bool cameraSaved, rewardPaid;
        int supplyStage;
        bool whiteTurn;
        BossBrain firstTwinDown;

        public void Seal()
        {
            if (stageGate != null)
            {
                stageClosed = stageGate.transform.position;
                stageGate.SetActive(true);
            }
            entranceClosed = innerSeal.transform.position;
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
            GunfirePool.ClearActive();
            var body = Game.player.GetComponent<Rigidbody>(); body.linearVelocity = Vector3.zero; body.position = playerStart.position;
            Game.player.transform.position = playerStart.position;
            Game.EnterRoom(room.roomIndex); Physics.SyncTransforms();
            StartCoroutine(Entrance());
        }

        void SpawnActor()
        {
            if (Actor != null) return;
            if (kind == BossKind.Wyvern)
                Actor = BossBrain.SpawnWyvern(this);
            else if (kind == BossKind.Colossus)
                Actor = BossBrain.SpawnColossus(this);
            else if (UsesExpansionActor)
            {
                Actor = BossBrain.SpawnExpansion(this, false);
                if (kind == BossKind.Twins)
                {
                    SecondaryActor = BossBrain.SpawnExpansion(this, true);
                    SecondaryActor.Initialize(this);
                }
            }
            else
            {
                var prefab = generator.palette.bosses[(int)kind];
                Actor = Instantiate(prefab, stageSpawn.position, facing * Quaternion.Euler(0, 180, 0), transform).GetComponent<BossBrain>();
            }
            Actor.Initialize(this); SpawnCount++;
            Pool = gameObject.AddComponent<BossAttackPool>(); Pool.Initialize(this);
        }

        IEnumerator Entrance()
        {
            while (State == BossEncounterState.Intro && IntroElapsed < IntroLength + EntranceWalkExtension)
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
            if (HasOpenArena)
            {
                AnimateArrival(time);
                return;
            }
            float rise = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(StageLift, StageWalk, time));
            if (stageGate != null) stageGate.transform.position = stageClosed + Vector3.up * (6.24f * rise);
            foreach (var light in revealLights) light.intensity = Mathf.Lerp(1.15f, 6.6f, rise);
            if (Actor == null || time < StageWalk) return;
            if (UsesExpansionActor)
            {
                float progress = Mathf.InverseLerp(StageWalk, 4.45f + EntranceWalkExtension, time);
                Actor.PresentExpansion(progress);
                if (SecondaryActor != null) SecondaryActor.PresentExpansion(progress);
                return;
            }
            if (kind == BossKind.Wyvern)
            {
                Actor.FlyThroughGate(Mathf.InverseLerp(StageWalk, 4.55f, time));
                return;
            }
            if (stageWalkStarted || !Actor.agent.isOnNavMesh) return;
            stageWalkStarted = true;
            Actor.agent.isStopped = false;
            Actor.agent.speed = 14;
            Actor.agent.SetDestination(fightStart.position);
        }

        void FrameEntrance(float time)
        {
            // A short fade masks the cut back to the player's eyes after the reveal.
            float revealEnd = 4.55f + EntranceWalkExtension;
            float fadeCut = 4.85f + EntranceWalkExtension;
            if (time >= fadeCut)
            {
                RestoreCameraPose();
                Fade = 1 - Mathf.InverseLerp(fadeCut, IntroLength + EntranceWalkExtension, time);
                return;
            }
            float transition = time < .26f ? 1 - time / .26f : 0;
            Fade = Mathf.Max(transition, Mathf.InverseLerp(revealEnd, fadeCut, time));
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
            float reveal = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(StageLift, revealEnd, time));
            if (HasOpenArena)
            {
                FrameArrival(time, reveal);
                return;
            }
            if (kind == BossKind.Anglerfish)
            {
                Vector3 view = Vector3.Lerp(new Vector3(-8.2f, 3.05f, 24), new Vector3(-6.4f, 4.1f, 5.6f), reveal);
                Vector3 sluiceFocus = Vector3.Lerp(new Vector3(0, 2.9f, 40), new Vector3(0, 2.95f, 18), reveal);
                View(Local(view), Local(sluiceFocus), Mathf.Lerp(58, 54, reveal));
                return;
            }
            if (UsesExpansionActor)
            {
                Vector3 target = Actor != null ? Actor.transform.position : fightStart.position;
                if (SecondaryActor != null) target = (target + SecondaryActor.transform.position) * .5f;
                Vector3 view = Vector3.Lerp(new Vector3(-9, 5, -16), new Vector3(-5, 3.4f, -12), reveal);
                View(target + facing * view, target + Vector3.up * 2, 57);
                return;
            }
            Vector3 actor = Actor != null ? Actor.transform.position : stageSpawn.position;
            Vector3 focus = actor + Vector3.up * (kind == BossKind.Wyvern ? .65f : 1.85f);
            // Keep the shot on the arena side of the lintel until the boss clears the door.
            Vector3 anchor = Vector3.Lerp(stageClosed - facing * Vector3.forward * 2.1f, actor, RevealTracking(time));
            Vector3 offset = Vector3.Lerp(new Vector3(-8.7f, 4.5f, -8.5f), new Vector3(-4.35f, 2.4f, -6.45f), reveal);
            if (kind == BossKind.Wyvern) offset = Vector3.Lerp(offset, new Vector3(-7.6f, 2.8f, -11), reveal);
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
            if (stageGate != null) stageGate.SetActive(false);
            innerSeal.transform.position = entranceClosed;
            innerSeal.SetActive(true);
            foreach (var light in revealLights) light.intensity = 3.5f;
            if (kind == BossKind.Wyvern) Actor.FlyThroughGate(1);
            else if (kind == BossKind.Colossus) Actor.PresentColossusAwakening(1, 1, true);
            else if (kind == BossKind.Tyrannosaur) Actor.PresentRexBreach(1, false);
            else if (UsesExpansionActor)
            {
                Actor.PresentExpansion(1);
                if (SecondaryActor != null) SecondaryActor.PresentExpansion(1);
            }
            else
            {
                Actor.agent.Warp(fightStart.position);
                Actor.agent.isStopped = true;
                Actor.agent.ResetPath();
            }
            Actor.transform.rotation = facing * Quaternion.Euler(0, 180, 0);
            ClearArrivalDust();
            RestoreView();
            Fade = 0;
            skipHeld = 0;
            State = BossEncounterState.Fighting;
            Game.RecordBossEncounter(kind);
            Game.EndCinematic();
            Actor.BeginFight();
            if (SecondaryActor != null) SecondaryActor.BeginFight();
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
        }

        void PlayGateCue(float pitch, float volume)
        {
            gateAudio.pitch = pitch;
            gateAudio.PlayOneShot(Game.Sound.Clip(DungeonSound.Gate), volume * RogueOptions.Effects);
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
            if (Health == null) return;
            if (SecondaryActor != null && Health.Dead != SecondaryActor.health.Dead && firstTwinDown == null)
            {
                BossBrain defeated = Health.Dead ? Actor : SecondaryActor;
                firstTwinDown = defeated;
                defeated.StopFight();
                defeated.PlayExpansionDeath();
                foreach (var collider in defeated.GetComponentsInChildren<Collider>()) collider.enabled = false;
                Game.Sound.PlayAt(DungeonSound.BossPhase, defeated.transform.position, .65f, 52);
                StartCoroutine(RetireTwin(defeated));
            }
            if (!Health.Dead || (SecondaryActor != null && !SecondaryActor.health.Dead)) return;
            State = BossEncounterState.Victory; StopCombat();
            innerSeal.SetActive(false);
            foreach (var gate in Game.rooms[room.connections[0]].gates) gate.SetActive(false);
            if (!rewardPaid) { rewardPaid = true; room.MarkBossCleared(); }
            if (SecondaryActor != null && firstTwinDown == null)
            {
                SecondaryActor.PlayExpansionDeath();
                foreach (var collider in SecondaryActor.GetComponentsInChildren<Collider>()) collider.enabled = false;
                StartCoroutine(RetireTwin(SecondaryActor));
            }
            StartCoroutine(VictorySequence(firstTwinDown == Actor ? SecondaryActor : Actor));
        }

        IEnumerator RetireTwin(BossBrain defeated)
        {
            yield return new WaitForSeconds(1);
            defeated.gameObject.SetActive(false);
        }

        internal bool BothTwinsAlive => SecondaryActor != null && !Health.Dead && !SecondaryActor.health.Dead;
        internal bool MayAttackAsTwin(bool white) => !BothTwinsAlive || white == whiteTurn;
        internal void FinishTwinAttack(bool white) => whiteTurn = !white;

        internal void OnBossDamaged()
        {
            float remaining = Health.Current;
            float maximum = Health.Maximum;
            if (SecondaryActor != null)
            {
                remaining += SecondaryActor.health.Current;
                maximum += SecondaryActor.health.Maximum;
                if (Health.Dead != SecondaryActor.health.Dead)
                    (Health.Dead ? SecondaryActor : Actor).EnrageTwin();
            }
            else if (kind == BossKind.Tyrannosaur && Actor.PhaseTwo) Actor.EnrageRex();
            while (supplyStage < 2 && remaining / maximum <= (supplyStage == 0 ? .7f : .35f))
                DropSupply(supplyStage++);
        }

        IEnumerator VictorySequence(BossBrain actor)
        {
            actor.PlayExpansionDeath();
            if (actor.agent != null && actor.agent.enabled) actor.agent.enabled = false;
            foreach (var collider in actor.GetComponentsInChildren<Collider>()) collider.enabled = false;
            var body = actor.transform;
            Vector3 start = body.position;
            Quaternion initial = body.rotation;
            Quaternion fallen = initial * (kind == BossKind.Colossus ? Quaternion.Euler(17, 0, 9)
                : kind == BossKind.Tyrannosaur || kind == BossKind.Twins ? Quaternion.identity : Quaternion.Euler(-30, 0, 72));
            var weaponAudio = actor.weapon != null ? actor.weapon.audioSource : null;
            float volume = weaponAudio != null ? weaponAudio.volume : 0;
            var visual = returnPortal.GetComponent<ReturnPortalVisual>();
            if (gateAudio != null)
            {
                gateAudio.pitch = 1;
                gateAudio.PlayOneShot(Game.BossFallCue, .65f * RogueOptions.Effects);
            }
            float fallDuration = HasOpenArena ? 1.4f : kind == BossKind.Wyvern ? 1.15f : .86f;
            float drop = kind == BossKind.Colossus ? 7 : kind == BossKind.Wyvern ? actor.WyvernFallDistance : kind == BossKind.Twins ? 0 : .95f;
            float portalIgnitionTime = Mathf.Max(.43f, fallDuration - .70f);
            for (float elapsed = 0; elapsed < fallDuration; elapsed += Time.deltaTime)
            {
                float fall = Mathf.SmoothStep(0, 1, elapsed / fallDuration);
                body.SetPositionAndRotation(start + Vector3.down * (drop * fall), Quaternion.Slerp(initial, fallen, fall));
                if (weaponAudio != null) weaponAudio.volume = volume * (1 - fall);
                if (elapsed >= portalIgnitionTime && !visual.isActiveAndEnabled) visual.Open(Game.VictoryCue);
                yield return null;
            }
            if (weaponAudio != null) weaponAudio.Stop();
            actor.gameObject.SetActive(false);
            if (!visual.isActiveAndEnabled) visual.Open(Game.VictoryCue);
            while (!visual.IsReady) yield return null;
            Game.ui.Notify(Game.Depth == DungeonLayout.MaxDepth ? BossName + " 격파 · 이동문에서 정산 후 귀환"
                : "이동문이 열렸습니다. 계속 내려가거나 초소로 돌아갈 수 있습니다.");
        }

        public void DropSupply(int index) => generator.Supply(Local(new Vector3(index == 0 ? -12 : 12, .7f, -2)), transform, PickupItem.PickupType.BossSupply);
        void StopCombat()
        {
            if (Actor != null) { Actor.StopFight(); Actor.health.Vulnerable = false; }
            if (SecondaryActor != null) { SecondaryActor.StopFight(); SecondaryActor.health.Vulnerable = false; }
            if (Pool != null) Pool.Clear();
        }
        public void Cleanup()
        {
            StopAllCoroutines(); StopCombat(); RestoreView(); Fade = 0;
            ClearArrivalDust();
            if (kind == BossKind.Tyrannosaur && stageGate != null) stageGate.SetActive(false);
            if (Game != null && Game.CinematicActive) Game.EndCinematic();
            State = BossEncounterState.Cancelled;
            if (Actor != null) { Actor.gameObject.SetActive(false); Destroy(Actor.gameObject); Actor = null; }
            if (SecondaryActor != null) { SecondaryActor.gameObject.SetActive(false); Destroy(SecondaryActor.gameObject); SecondaryActor = null; }
        }
        void OnDestroy()
        {
            ClearArrivalDust();
            RestoreView();
        }
    }
}
