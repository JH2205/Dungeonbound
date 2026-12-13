using System.Collections.Generic;
using UnityEngine;

namespace FPSGame
{
    public enum DungeonSound
    {
        StepStoneA, StepStoneB, StepBone, StepHeavy, Jump, Land, Dodge, Stance, Equip, Dry, ReloadOut, ReloadIn,
        Armor, StoneHit, BonesFall, Hurt, Hit, WeakHit, SnipeWarning, BossAim, BossCharge, BossFuse, BossWave, BossBlast, BossLob,
        BossPhase, BossIntro, Gate, Chest, Supply, Gold, Upgrade, Relic, RoomClear, MenuOpen, MenuClose, Denied, Defeat,
        Result, PortalTransit, PortalHum, HubLoop, DungeonLoop, BossLoop,
        FinalBossLoop, EnemyArrival, PortalOpened, BossFall, DesertLoop, JungleLoop, QuarryLoop
    }

    public enum DungeonSoundscape { Hub, Dungeon, Boss, Silent }

    // UI와 가까운 소리, 공간 효과음, 배경음을 각각 관리한다.
    public sealed class DungeonAudio : MonoBehaviour
    {
        const int WorldVoices = 12;
        static readonly string[] names =
        {
            "step_stone_a", "step_stone_b", "step_bone", "step_heavy", "jump", "land", "dodge", "stance", "equip", "dry", "reload_out", "reload_in",
            "armor", "stone_hit", "bones_fall", "hurt", "hit", "weak_hit", "snipe_warning", "boss_aim", "boss_charge", "boss_fuse",
            "boss_wave", "boss_blast", "boss_lob", "boss_phase", "boss_intro", "gate", "chest", "supply", "gold", "upgrade", "relic",
            "room_clear", "menu_open", "menu_close", "denied", "defeat", "result", "portal_transit", "portal_hum",
            "hub_loop", "dungeon_loop", "boss_loop", "final_boss_loop", "enemy_arrival", "portal_opened", "boss_fall",
            "desert_loop", "jungle_loop", "quarry_loop"
        };
        readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        readonly AudioSource[] world = new AudioSource[WorldVoices];
        readonly AudioSource[] music = new AudioSource[2];
        readonly double[] busyUntil = new double[WorldVoices];
        readonly float[] worldVolume = new float[WorldVoices];
        readonly List<(AudioSource source, float volume)> effectLoops = new();
        float lastEffectsVolume = -1;
        AudioSource local;
        RogueliteGame game;
        AudioSource entranceHum;
        int musicIndex;
        DungeonSound? selectedTrack;
        float lastNearHurt = float.NegativeInfinity, lastStoneHit = float.NegativeInfinity;
        public static DungeonAudio Current => RogueliteGame.Instance?.Sound;
        public DungeonSoundscape Soundscape { get; private set; } = DungeonSoundscape.Silent;
        public AudioClip Clip(DungeonSound cue) => clips.TryGetValue(names[(int)cue], out var clip) ? clip : null;

        void Awake()
        {
            game = GetComponent<RogueliteGame>();
            foreach (var clip in Resources.LoadAll<AudioClip>("DungeonAudio")) clips.Add(clip.name, clip);
            local = Source("Player and menu audio", transform, 0, 85);
            for (int i = 0; i < WorldVoices; i++) world[i] = Source("World audio " + (i + 1), transform, 1, 145);
            for (int i = 0; i < music.Length; i++)
            {
                music[i] = Source("Dungeon music " + (i + 1), transform, 0, 110);
                music[i].loop = true;
                music[i].volume = 0;
            }
        }

        void Start()
        {
            foreach (var item in RogueInteractable.All)
            {
                if (item.kind != InteractionKind.DungeonEntrance) continue;
                entranceHum = StartLoop(item.transform, DungeonSound.PortalHum, .22f, 19);
                break;
            }
        }

        void LateUpdate()
        {
            if (lastEffectsVolume != RogueOptions.Effects)
            {
                lastEffectsVolume = RogueOptions.Effects;
                local.volume = lastEffectsVolume;
                for (int i = 0; i < world.Length; i++) world[i].volume = worldVolume[i] * lastEffectsVolume;
                effectLoops.RemoveAll(loop => loop.source == null);
                foreach (var loop in effectLoops) loop.source.volume = loop.volume * lastEffectsVolume;
            }
            if (entranceHum != null)
            {
                bool inHub = game.State == ExpeditionState.Hub;
                if (inHub && !entranceHum.isPlaying) entranceHum.Play();
                else if (!inHub && entranceHum.isPlaying) entranceHum.Stop();
            }

            var encounter = game.generator != null ? game.generator.Boss : null;
            bool boss = encounter != null && (encounter.State == BossEncounterState.Intro || encounter.State == BossEncounterState.Fighting);
            DungeonSoundscape next = game.State == ExpeditionState.Hub ? DungeonSoundscape.Hub
                : game.State == ExpeditionState.Dead || (encounter != null && encounter.State == BossEncounterState.Victory)
                    ? DungeonSoundscape.Silent : boss ? DungeonSoundscape.Boss : DungeonSoundscape.Dungeon;
            Soundscape = next;
            DungeonSound? track = next switch
            {
                DungeonSoundscape.Hub => DungeonSound.HubLoop,
                DungeonSoundscape.Dungeon => DungeonLayout.RegionAtDepth(game.Depth) switch
                {
                    DungeonRegion.Desert => DungeonSound.DesertLoop,
                    DungeonRegion.Jungle => DungeonSound.JungleLoop,
                    DungeonRegion.Ash => DungeonSound.QuarryLoop,
                    _ => DungeonSound.DungeonLoop
                },
                DungeonSoundscape.Boss => game.Depth == DungeonLayout.MaxDepth ? DungeonSound.FinalBossLoop : DungeonSound.BossLoop,
                _ => null
            };
            if (track != selectedTrack)
            {
                selectedTrack = track;
                if (track.HasValue)
                {
                    musicIndex = 1 - musicIndex;
                    var source = music[musicIndex];
                    source.Stop();
                    source.clip = Clip(track.Value);
                    source.volume = 0;
                    if (source.clip != null) source.Play();
                }
            }
            float ducking = game.OverlayOpen ? .36f : game.CinematicActive ? .55f : 1;
            float volume = next switch
            {
                DungeonSoundscape.Hub => .26f,
                DungeonSoundscape.Dungeon => .25f,
                DungeonSoundscape.Boss => game.Depth == DungeonLayout.MaxDepth ? .30f : .29f,
                _ => 0
            };
            for (int i = 0; i < music.Length; i++)
            {
                var source = music[i];
                float target = i == musicIndex ? volume * ducking * RogueOptions.Music : 0;
                source.volume = Mathf.MoveTowards(source.volume, target, Time.unscaledDeltaTime * .31f);
                if ((i != musicIndex || !selectedTrack.HasValue) && source.volume <= 0 && source.isPlaying) source.Stop();
            }
        }

        public bool Play(DungeonSound cue, float volume)
        {
            AudioClip clip = Clip(cue);
            if (clip == null) return false;
            local.PlayOneShot(clip, volume);
            return true;
        }

        public AudioSource PlayAt(DungeonSound cue, Vector3 position, float volume, float range = 28, float pitch = 1, int priority = 145)
        {
            AudioClip clip = Clip(cue);
            if (clip == null || (ListenerPosition - position).sqrMagnitude > range * range) return null;
            double now = AudioSettings.dspTime;
            int slot = -1;
            for (int i = 0; i < world.Length; i++)
            {
                if (busyUntil[i] <= now) { slot = i; break; }
                if (world[i].priority > priority && (slot < 0 || world[i].priority > world[slot].priority
                    || world[i].priority == world[slot].priority && busyUntil[i] < busyUntil[slot])) slot = i;
            }
            if (slot < 0) return null;
            var source = world[slot];
            source.Stop();
            source.clip = clip;
            source.transform.position = position;
            source.maxDistance = range;
            worldVolume[slot] = volume;
            source.volume = volume * RogueOptions.Effects;
            source.pitch = pitch;
            source.priority = priority;
            busyUntil[slot] = now + clip.length / pitch;
            source.Play();
            return source;
        }

        Vector3 ListenerPosition => game.player.playerCamera.position;

        public void StopWorld()
        {
            for (int i = 0; i < world.Length; i++)
            {
                world[i].Stop();
                busyUntil[i] = 0;
            }
        }

        public AudioSource StartLoop(Transform parent, DungeonSound cue, float volume, float range)
        {
            AudioClip clip = Clip(cue);
            if (clip == null) return null;
            var source = Source("Portal ambience", parent, 1, 160);
            source.transform.localPosition = Vector3.up * 2;
            source.maxDistance = range;
            source.clip = clip;
            effectLoops.RemoveAll(loop => loop.source == null);
            effectLoops.Add((source, volume));
            source.volume = volume * RogueOptions.Effects;
            source.loop = true;
            source.Play();
            return source;
        }

        public void EnemyImpact(Vector3 position, bool weakPoint, bool armored)
        {
            DungeonSound cue = weakPoint ? DungeonSound.WeakHit : armored ? DungeonSound.Armor : DungeonSound.Hit;
            PlayAt(cue, position, weakPoint ? .86f : armored ? .79f : .72f, 95, 1, 100);
        }

        public void SurfaceImpact(Vector3 position)
        {
            if (Time.unscaledTime - lastStoneHit < .072f) return;
            var source = PlayAt(DungeonSound.StoneHit, position, .36f, 35, 1, 165);
            if (source != null) lastStoneHit = Time.unscaledTime;
        }

        public void Hurt()
        {
            if (Time.unscaledTime - lastNearHurt < .18f) return;
            lastNearHurt = Time.unscaledTime;
            Play(DungeonSound.Hurt, .57f);
        }

        static AudioSource Source(string name, Transform parent, float spatialBlend, int priority)
        {
            var child = new GameObject(name);
            child.transform.SetParent(parent, false);
            var source = child.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = spatialBlend;
            source.priority = priority;
            source.dopplerLevel = 0;
            source.minDistance = 3;
            source.rolloffMode = AudioRolloffMode.Linear;
            return source;
        }
    }
}
