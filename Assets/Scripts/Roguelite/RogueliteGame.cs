using System.Collections;
using System.Linq;
using UnityEngine;

namespace FPSGame
{
    public enum ExpeditionState { Hub, Dungeon, Dead }

    // 거점과 던전 사이를 오가며 영구 성장과 이번 탐험의 상태를 관리
    [DefaultExecutionOrder(-100)]
    public class RogueliteGame : MonoBehaviour
    {
        public static RogueliteGame Instance { get; private set; }
        public PlayerController player;
        public WeaponManager weapons;
        public RogueUI ui;
        public DungeonAudio Sound { get; private set; }
        public DungeonRoom[] rooms;
        public GameObject enemyPrefab, heavyEnemyPrefab;
        public Transform hubSpawn, dungeonSpawn;
        public GameObject returnPortal;
        public Light mainLight;
        public DungeonGenerator generator;
        [Header("Enemy Simulation")]
        public bool manageEnemySimulation = true;
        public float enemyWakeDistance = 26;
        public float enemySleepDistance = 36;
        public float enemyRegionInterval = .25f;
        public bool Generating { get; private set; }
        public int CurrentSeed { get; private set; }
        public int SeedOverride { get; set; }
        bool scriptedExpedition;
        public ProgressionData Progress { get; private set; }
        public ExpeditionState State { get; private set; } = ExpeditionState.Hub;
        public bool OverlayOpen { get; private set; }
        public bool IsPlaying => State == ExpeditionState.Dungeon;
        public bool CinematicActive { get; private set; }
        public bool CanShoot => IsPlaying && !OverlayOpen && !CinematicActive;
        public void BeginCinematic()
        {
            CinematicActive = true; player.ClearControls();
            foreach (var room in rooms) foreach (var enemy in room.Residents) if (enemy != null) enemy.SetSimulationActive(false);
        }
        public void EndCinematic() { CinematicActive = false; player.ClearControls(); if (IsPlaying) RefreshEnemySimulation(); }
        public int ActiveRoomIndex { get; private set; } = -1;
        public int RunGold { get; private set; }
        public float TemporaryDamage { get; private set; } = 1;
        public bool TreasureClaimed { get; private set; }
        public ExpeditionReward ActiveRelic { get; private set; }
        public ExpeditionReward[] TreasureChoices { get; private set; } = System.Array.Empty<ExpeditionReward>();
        public bool DodgeRoundReady => IsPlaying && ActiveRelic == ExpeditionReward.DodgeRound && Time.time < dodgeRoundUntil;
        public float ReloadDurationMultiplier => IsPlaying && ActiveRelic == ExpeditionReward.FastReload ? .70f : 1;
        public ExpeditionResult? LastExpeditionResult { get; private set; }
        float dodgeRoundUntil, runStartedAt, bossClearedAt;
        AudioClip arrivalCue, victoryCue, bossFallCue;
        internal AudioClip ArrivalCue => arrivalCue != null ? arrivalCue : arrivalCue = ExpeditionAudio.CreateArrivalCue();
        internal AudioClip VictoryCue => victoryCue != null ? victoryCue : victoryCue = ExpeditionAudio.CreateVictoryCue();
        internal AudioClip BossFallCue => bossFallCue != null ? bossFallCue : bossFallCue = ExpeditionAudio.CreateBossFallCue();
        public int Rank => 1 + Mathf.Min(Progress.completedRuns, 4);
        public string LastResult { get; private set; } = "장비를 준비하고 유적으로 출발하세요.";
        public static readonly string[] WeaponNames = { "권총", "산탄총", "기관총", "저격총" };
        public static readonly int[] WeaponPrices = { 0, 80, 140, 200 };
        float[] baseDamage;
        int[] baseAmmo;
        float nextEnemyRegionCheck;

        void Update()
        {
            if (!manageEnemySimulation || !IsPlaying || Generating || OverlayOpen || CinematicActive || Time.time < nextEnemyRegionCheck) return;
            nextEnemyRegionCheck = Time.time + enemyRegionInterval;
            RefreshEnemySimulation();
        }

        public void RefreshEnemySimulation()
        {
            if (!IsPlaying || rooms == null || CinematicActive) return;
            Vector3 position = player.transform.position;
            foreach (var room in rooms)
            {
                if (room.AliveCount == 0) continue;
                float distance = room.DistanceFrom(position);
                bool active = room.roomIndex == ActiveRoomIndex || distance <= enemyWakeDistance || (room.SimulationActive && distance <= enemySleepDistance);
                room.SetSimulationActive(active);
            }
        }

        void Awake()
        {
            Instance = this;
            Progress = ProgressionSave.Load();
            Sound = gameObject.AddComponent<DungeonAudio>();
        }

        IEnumerator Start()
        {
            // 각 무기의 초기화가 끝난 뒤 강화 수치를 적용
            yield return null;
            baseDamage = weapons.weapons.Select(w => w.damage).ToArray();
            baseAmmo = weapons.weapons.Select(w => w.maxReserveAmmo).ToArray();
            ReturnToHub(false);
        }

        void OnDestroy()
        {
            if (arrivalCue != null) Destroy(arrivalCue);
            if (victoryCue != null) Destroy(victoryCue);
            if (bossFallCue != null) Destroy(bossFallCue);
            if (Instance == this) Instance = null;
        }
        public bool OwnsWeapon(int index) => index >= 0 && index < 4 && Progress.ownedWeapons[index];
        public int UpgradeLevel(int index) => index == 0 ? Progress.healthLevel : index == 1 ? Progress.damageLevel : Progress.ammoLevel;
        public int UpgradePrice(int index) => (index == 1 ? 80 : 60) + UpgradeLevel(index) * 40;

        public bool BuyWeapon(int index)
        {
            if (State != ExpeditionState.Hub || index < 1 || index > 3) return false;
            if (OwnsWeapon(index)) { weapons.EquipImmediately(index); Sound.Play(DungeonSound.Equip, .43f); return true; }
            if (Progress.gold < WeaponPrices[index]) { Sound.Play(DungeonSound.Denied, .53f); ui.Notify("골드가 부족합니다."); return false; }
            Progress.gold -= WeaponPrices[index];
            Progress.ownedWeapons[index] = true;
            Save();
            weapons.EquipImmediately(index);
            Sound.Play(DungeonSound.Gold, .62f);
            ui.Notify(WeaponNames[index] + " 해금 완료. 다음 탐험에서도 사용할 수 있습니다.");
            return true;
        }

        public bool BuyUpgrade(int index)
        {
            if (State != ExpeditionState.Hub || index < 0 || index > 2 || UpgradeLevel(index) >= 5) return false;
            int price = UpgradePrice(index);
            if (Progress.gold < price) { Sound.Play(DungeonSound.Denied, .53f); ui.Notify("골드가 부족합니다."); return false; }
            Progress.gold -= price;
            if (index == 0) Progress.healthLevel++;
            else if (index == 1) Progress.damageLevel++;
            else Progress.ammoLevel++;
            Save();
            ApplyStats(true);
            Sound.Play(DungeonSound.Upgrade, .61f);
            ui.Notify("영구 강화가 적용되었습니다.");
            return true;
        }

        public void BeginExpedition()
        {
            if (State != ExpeditionState.Hub || baseDamage == null || Generating) return;
            Sound.Play(DungeonSound.PortalTransit, .68f);
            StartCoroutine(PrepareDungeon());
        }

        IEnumerator PrepareDungeon()
        {
            Generating = true;
            ui.ShowLoading();
            yield return null;
            ClearDungeonObjects();
            scriptedExpedition = SeedOverride != 0;
            int seed = scriptedExpedition ? SeedOverride : Random.Range(1, int.MaxValue);
            if (seed == CurrentSeed && !scriptedExpedition) seed = seed == int.MaxValue ? 1 : seed + 1;
            bool built = false;
            try
            {
                generator.Generate(seed, scriptedExpedition ? DungeonLayout.AllBossKinds : Progress.BossCandidates);
                rooms = generator.Rooms; dungeonSpawn = generator.Entry; returnPortal = generator.ReturnPortal;
                foreach (var room in rooms) room.PrepareEncounter(this);
                built = true;
            }
            catch (System.Exception error) { Debug.LogError(error); }
            if (!built)
            {
                ClearDungeonObjects(); generator.Clear(); rooms = System.Array.Empty<DungeonRoom>(); dungeonSpawn = null; returnPortal = null; ui.SetMap(null);
                Generating = false; CloseOverlay(); ui.Notify("유적을 만들지 못했습니다. 입구에서 다시 시도해 주세요."); yield break;
            }
            CurrentSeed = seed;
            rooms = generator.Rooms; dungeonSpawn = generator.Entry; returnPortal = generator.ReturnPortal;
            ui.SetMap(generator.Layout);
            RunGold = 0;
            TemporaryDamage = 1;
            ActiveRelic = ExpeditionReward.None;
            dodgeRoundUntil = 0;
            TreasureChoices = ExpeditionRewards.Choose(seed, OwnsWeapon(3));
            TreasureClaimed = false;
            ActiveRoomIndex = -1;
            State = ExpeditionState.Dungeon;
            runStartedAt = Time.time;
            bossClearedAt = -1;
            returnPortal.SetActive(false);
            ApplyStats(true);
            player.ResetForExpedition(dungeonSpawn.position, dungeonSpawn.eulerAngles.y);
            SetLighting(false);
            EnterRoom(0);
            RefreshEnemySimulation();
            Generating = false;
            CloseOverlay();
            ui.Notify("새로운 유적 · 지도의 갈림길에서 다음 방을 선택하세요.");
        }

        internal void RecordBossEncounter(BossKind kind)
        {
            if (scriptedExpedition) return;
            // 전투를 시작한 보스만 기록. 미리 골라 둔 보스는 중도 귀환해도 남겨 둔다.
            int bit = 1 << (int)kind;
            if ((Progress.BossCandidates & bit) == 0) return;
            if (Progress.seenBosses == DungeonLayout.AllBossKinds) Progress.seenBosses = 0;
            Progress.seenBosses |= bit;
            Progress.lastBoss = bit;
            Save();
        }

        public void EnterRoom(int index)
        {
            if (!IsPlaying || index < 0 || index >= rooms.Length) return;
            if (rooms[index].Started) { ActiveRoomIndex = index; return; }
            if (index > 0 && !rooms[index].connections.Any(i => rooms[i].Cleared)) return;
            ActiveRoomIndex = index;
            rooms[index].Begin(this);
            RefreshEnemySimulation();
        }

        public void ReportPlayerShot(Vector3 origin)
        {
            if (!IsPlaying) return;
            foreach (var room in rooms) room.HearGunfire(origin);
        }

        public void AwardKill(int score)
        {
            if (!IsPlaying) return;
            AddGold(score >= 300 ? 25 : 12);
        }

        // 획득 즉시 저장하므로 사망해도 이번 탐험의 돈이 남음
        public void AddGold(int amount)
        {
            if (amount <= 0) return;
            int gained = Mathf.Min(amount, 10000000 - Progress.gold);
            Progress.gold += gained;
            if (IsPlaying) RunGold += gained;
            Save();
        }

        public void OnRoomCleared(DungeonRoom room)
        {
            if (room.template == RoomTemplate.BossArena)
            {
                bossClearedAt = Time.time;
                AddGold(200);
                ui.Notify("보스 격파 · 200골드를 획득했습니다.");
                return;
            }
            AddGold(20 + room.combatNumber * 10);
            Sound.Play(DungeonSound.RoomClear, .53f);
            ui.Notify("전투 완료 · 문이 열렸습니다. 방 보상을 획득했습니다.");
        }

        public bool ClaimTreasure(int choice)
        {
            if (!IsPlaying || ActiveRoomIndex < 0 || !rooms[ActiveRoomIndex].rewardRoom || TreasureClaimed
                || choice < 0 || choice >= TreasureChoices.Length) return false;
            ExpeditionReward reward = TreasureChoices[choice];
            TreasureClaimed = true;
            switch (reward)
            {
                case ExpeditionReward.Gold: AddGold(60); break;
                case ExpeditionReward.Supply: ApplyStats(true); break;
                case ExpeditionReward.Damage:
                    ActiveRelic = reward;
                    TemporaryDamage = 1.25f;
                    ApplyStats(false);
                    break;
                default: ActiveRelic = reward; break;
            }
            CloseOverlay();
            Sound.Play(reward == ExpeditionReward.Gold ? DungeonSound.Gold
                : reward == ExpeditionReward.Supply ? DungeonSound.Supply : DungeonSound.Relic, .68f);
            ui.Notify(ExpeditionRewards.Title(reward) + " 획득 · " + ExpeditionRewards.Description(reward));
            return true;
        }

        internal void ArmDodgeRound()
        {
            if (IsPlaying && ActiveRelic == ExpeditionReward.DodgeRound) dodgeRoundUntil = Time.time + 2.5f;
        }

        internal float ConsumeShotBonus()
        {
            if (!DodgeRoundReady) return 1;
            dodgeRoundUntil = 0;
            return 1.45f;
        }

        internal float WeakPointMultiplier(WeaponController weapon) => IsPlaying && ActiveRelic == ExpeditionReward.SniperWeakPoint
            && weapons.weapons.Length > 3 && weapon == weapons.weapons[3] ? 1.60f : 1;

        public void PlayerDied()
        {
            if (!IsPlaying) return;
            Progress.deaths++;
            Save();
            State = ExpeditionState.Dead;
            Sound.Play(DungeonSound.Defeat, .68f);
            LastResult = "탐험 중 쓰러졌습니다. 획득한 " + RunGold + "골드는 모두 보존되었습니다.";
            SetOverlay(true);
            ui.ShowDeath();
        }

        public void ReturnToHub(bool finished)
        {
            ExpeditionResult? result = null;
            if (finished && IsPlaying && rooms[rooms.Length - 1].Cleared)
            {
                result = new ExpeditionResult(Rank, RunGold, Mathf.Max(0, bossClearedAt - runStartedAt), generator.Boss.BossName);
                LastExpeditionResult = result;
                Progress.completedRuns++;
                LastResult = "유적 탐험 완료 · " + RunGold + "골드를 획득했습니다.";
                Save();
            }
            else if (IsPlaying) LastResult = "탐험에서 귀환했습니다. " + RunGold + "골드를 보존했습니다.";
            State = ExpeditionState.Hub;
            ActiveRoomIndex = -1;
            TemporaryDamage = 1;
            ActiveRelic = ExpeditionReward.None;
            dodgeRoundUntil = 0;
            CloseOverlay();
            ClearDungeonObjects();
            foreach (var room in rooms) room.ResetRoom();
            if (returnPortal != null) returnPortal.SetActive(false);
            ApplyStats(true);
            player.ResetForExpedition(hubSpawn.position, hubSpawn.eulerAngles.y);
            SetLighting(true);
            if (result.HasValue)
            {
                Sound.Play(DungeonSound.Result, .67f);
                ui.ShowExpeditionResult(result.Value);
            }
            else ui.Notify(LastResult);
        }

        void ApplyStats(bool refill)
        {
            if (baseDamage == null) return;
            player.maxHealth = 100 + Progress.healthLevel * 20;
            if (refill) player.currentHealth = player.maxHealth;
            for (int i = 0; i < weapons.weapons.Length; i++)
            {
                var weapon = weapons.weapons[i];
                weapon.damage = baseDamage[i] * (1 + Progress.damageLevel * .1f) * TemporaryDamage;
                weapon.maxReserveAmmo = Mathf.RoundToInt(baseAmmo[i] * (1 + Progress.ammoLevel * .2f));
                if (refill) weapon.ResetAmmo();
            }
            GameManager.Instance.UpdateHealthUI(player.currentHealth, player.maxHealth);
            weapons.UpdateAmmoUI();
        }

        void ClearDungeonObjects()
        {
            if (generator != null && generator.Boss != null) generator.Boss.Cleanup();
            foreach (var enemy in FindObjectsByType<EnemyAI>(FindObjectsSortMode.None))
            { enemy.gameObject.SetActive(false); Destroy(enemy.gameObject); }
            foreach (var bullet in FindObjectsByType<Projectile>(FindObjectsSortMode.None)) Destroy(bullet.gameObject);
            foreach (var item in FindObjectsByType<PickupItem>(FindObjectsSortMode.None)) Destroy(item.gameObject);
        }

        public void SetOverlay(bool open)
        {
            OverlayOpen = open;
            Time.timeScale = open ? 0 : 1;
            player.ClearControls();
            Cursor.lockState = open ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = open;
        }

        public void CloseOverlay() { SetOverlay(false); ui.HidePanel(); }
        public bool ResetProgress()
        {
            if (Generating) return false;
            var fresh = new ProgressionData();
            if (!ProgressionSave.Reset(fresh)) { ui.Notify("진행을 초기화하지 못했습니다."); return false; }
            Progress = fresh;
            LastExpeditionResult = null;
            State = ExpeditionState.Hub; RunGold = 0; TemporaryDamage = 1; TreasureClaimed = false;
            LastResult = "새 게임 · 100골드와 권총으로 시작합니다.";
            ReturnToHub(false);
            weapons.EquipImmediately(0);
            if (generator != null) generator.Clear();
            rooms = System.Array.Empty<DungeonRoom>(); returnPortal = null; dungeonSpawn = null;
            ui.SetMap(null);
            return true;
        }
        public void Save() { if (!ProgressionSave.Write(Progress)) ui.Notify("진행을 저장하지 못했습니다. 저장 경로를 확인해 주세요."); }

        void SetLighting(bool hub)
        {
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = hub ? new Color(.48f, .5f, .55f) : new Color(.38f, .43f, .52f);
            if (mainLight != null) mainLight.intensity = hub ? 1.3f : .8f;
        }
    }
}
