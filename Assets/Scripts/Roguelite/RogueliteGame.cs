using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace FPSGame
{
    public enum ExpeditionState { Hub, Dungeon, Dead }

    // 거점과 던전 사이를 오가며 영구 성장과 이번 탐험의 상태를 관리
    [DefaultExecutionOrder(-100)]
    public partial class RogueliteGame : MonoBehaviour
    {
        public static RogueliteGame Instance { get; private set; }
        public PlayerController player;
        public WeaponManager weapons;
        public RogueUI ui;
        public DungeonAudio Sound { get; private set; }
        public DungeonRoom[] rooms;
        public GameObject enemyPrefab, heavyEnemyPrefab;
        public Transform hubSpawn, dungeonSpawn;
        public Transform hubGeometry;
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
        public int DepthOverride { get; set; }
        public BossKind? BossOverride { get; set; }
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
        public ExpeditionReward WeaponRelic { get; private set; }
        public ExpeditionReward SurvivalRelic { get; private set; }
        public ExpeditionReward ActiveRelic => WeaponRelic != ExpeditionReward.None ? WeaponRelic : SurvivalRelic;
        public ExpeditionReward[] TreasureChoices { get; private set; } = System.Array.Empty<ExpeditionReward>();
        public bool DodgeRoundReady => IsPlaying && WeaponRelic == ExpeditionReward.DodgeRound && Time.time < dodgeRoundUntil;
        public float ReloadDurationMultiplier => IsPlaying && WeaponRelic == ExpeditionReward.FastReload ? .70f : 1;
        public float DamageTakenMultiplier => IsPlaying && SurvivalRelic == ExpeditionReward.GuardCharm ? .88f : 1;
        public ExpeditionResult? LastExpeditionResult { get; private set; }
        float dodgeRoundUntil, depthStartedAt;
        int goldBeforeDepth, expeditionMagazineBonus;
        internal AudioClip ArrivalCue => Sound.Clip(DungeonSound.EnemyArrival);
        internal AudioClip VictoryCue => Sound.Clip(DungeonSound.PortalOpened);
        internal AudioClip BossFallCue => Sound.Clip(DungeonSound.BossFall);
        public int Depth { get; private set; } = 1;
        public int UnlockedDepth => Mathf.Min(Progress.highestClearedDepth + 1, DungeonLayout.MaxDepth);
        public bool CanChooseExit => IsPlaying && !Generating && generator.Boss?.State == BossEncounterState.Victory
            && returnPortal != null && returnPortal.GetComponent<ReturnPortalVisual>().IsReady;
        public string LastResult { get; private set; } = "장비를 준비하고 유적으로 출발하세요.";
        public static readonly string[] WeaponNames = { "권총", "산탄총", "기관총", "저격총" };
        internal const int AmmoRoundsPerLevel = 2;
        public static readonly int[] WeaponPrices = { 0, 280, 520, 780 };
        float[] baseDamage;
        int[] reserveMagazines;
        float nextEnemyRegionCheck;
        Camera arrivalCamera;
        bool arrivalViewRendered;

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
            reserveMagazines = weapons.weapons.Select(w => w.maxReserveAmmo / Mathf.Max(1, w.magazineSize)).ToArray();
            baseMagazines = weapons.weapons.Select(w => w.magazineSize).ToArray();
            generator.BuildHubMasonry(hubGeometry);
            ReturnToHub();
        }

        void OnDestroy()
        {
            RenderPipelineManager.endCameraRendering -= OnArrivalViewRendered;
            if (Instance == this) Instance = null;
        }
        public bool OwnsWeapon(int index) => index >= 0 && index < 4 && Progress.ownedWeapons[index];
        public int UpgradeLevel(int index) => index == 0 ? Progress.healthLevel : index == 1 ? Progress.damageLevel : Progress.ammoLevel;
        public int UpgradePrice(int index) => ExpeditionBalance.UpgradePrice(index, UpgradeLevel(index));

        public bool BuyWeapon(int index)
        {
            if (State != ExpeditionState.Hub || index < 1 || index > 3) return false;
            if (OwnsWeapon(index)) { weapons.EquipImmediately(index); return true; }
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
            int depth = SeedOverride != 0 ? Mathf.Clamp(DepthOverride, 1, DungeonLayout.MaxDepth) : 1;
            DepthOverride = 0;
            StartExpedition(depth);
        }

        public void BeginExpedition(int depth)
        {
            if (State != ExpeditionState.Hub || baseDamage == null || Generating || depth < 1 || depth > UnlockedDepth) return;
            StartExpedition(depth);
        }

        void StartExpedition(int depth)
        {
            Sound.Play(DungeonSound.PortalTransit, .68f);
            StartCoroutine(PrepareDungeon(depth, false));
        }

        public void ShowExitChoice()
        {
            if (!CanChooseExit || !LastExpeditionResult.HasValue) return;
            Sound.Play(DungeonSound.Result, .67f);
            ui.ShowExpeditionResult(LastExpeditionResult.Value);
        }

        public void ContinueExpedition()
        {
            if (!CanChooseExit || Depth >= DungeonLayout.MaxDepth) return;
            Sound.Play(DungeonSound.PortalTransit, .68f);
            StartCoroutine(PrepareDungeon(Depth + 1, true));
        }

        IEnumerator PrepareDungeon(int depth, bool continuing)
        {
            Generating = true;
            ui.ShowLoading();
            yield return null;
            if (continuing) ClearExpedition();
            scriptedExpedition = SeedOverride != 0;
            int seed = scriptedExpedition ? SeedOverride : Random.Range(1, int.MaxValue);
            if (seed == CurrentSeed && !scriptedExpedition) seed = seed == int.MaxValue ? 1 : seed + 1;
            bool built = false;
            Depth = depth;
            try
            {
                generator.Generate(seed, Depth, scriptedExpedition ? BossOverride : null);
                rooms = generator.Rooms; dungeonSpawn = generator.Entry; returnPortal = generator.ReturnPortal;
                foreach (var room in rooms) room.PrepareEncounter(this);
                built = true;
            }
            catch (System.Exception error) { Debug.LogError(error); }
            if (!built)
            {
                Generating = false;
                ReturnToHub();
                ui.Notify("유적을 만들지 못해 거점으로 돌아왔습니다. 기존 보유 골드는 유지됩니다.");
                yield break;
            }
            CurrentSeed = seed;
            ui.SetMap(generator);
            if (!continuing) RunGold = 0;
            goldBeforeDepth = RunGold;
            dodgeRoundUntil = dodgeChokeUntil = 0;
            TreasureChoices = ExpeditionRewards.Choose(seed, OwnsWeapon(3));
            TreasureClaimed = false;
            State = ExpeditionState.Dungeon;
            returnPortal.SetActive(false);
            ApplyStats(!continuing);
            player.ResetForExpedition(dungeonSpawn.position, dungeonSpawn.eulerAngles.y, !continuing);
            SetLighting(false);
            ActiveRoomIndex = generator.Layout.ArrivalIndex;
            rooms[ActiveRoomIndex].Begin(this);
            yield return WaitForArrivalView();
            Generating = false;
            ui.Notify("");
            CloseOverlay();
        }

        IEnumerator WaitForArrivalView()
        {
            arrivalCamera = player.playerCamera.GetComponent<Camera>();
            arrivalViewRendered = false;
            RenderPipelineManager.endCameraRendering += OnArrivalViewRendered;
            try
            {
                // 로딩 화면 뒤에서 도착 시점을 먼저 그린다. 창이 숨겨져 있어도 시작방은 열려야 한다.
                float deadline = Time.realtimeSinceStartup + .5f;
                do { yield return null; }
                while (arrivalCamera != null && !arrivalViewRendered && Time.realtimeSinceStartup < deadline);
            }
            finally
            {
                RenderPipelineManager.endCameraRendering -= OnArrivalViewRendered;
                arrivalCamera = null;
            }
        }

        void OnArrivalViewRendered(ScriptableRenderContext context, Camera camera)
        {
            if (camera == arrivalCamera) arrivalViewRendered = true;
        }

        internal void RecordBossEncounter(BossKind kind)
        {
            if (scriptedExpedition) return;
            int bit = DungeonLayout.BossBit(kind);
            if ((Progress.seenBosses & bit) != 0 && Progress.lastBoss == bit) return;
            Progress.seenBosses |= bit;
            Progress.lastBoss = bit;
            Save();
        }

        public void EnterRoom(int index)
        {
            if (!IsPlaying || Generating || index < 0 || index >= rooms.Length) return;
            if (rooms[index].Started) { ActiveRoomIndex = index; return; }
            if (!rooms[index].connections.Any(i => rooms[i].Cleared)) return;
            if (index == 0) depthStartedAt = Time.time;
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
            AddGold(ExpeditionBalance.KillGold(Depth, score >= 300));
            if (SurvivalRelic == ExpeditionReward.StaminaOnKill) player.RestoreStamina(12);
        }

        // 던전에서 번 골드는 보스 포탈에서 정산하기 전까지 탐험에만 남는다.
        public void AddGold(int amount)
        {
            if (amount <= 0 || State == ExpeditionState.Dead) return;
            int gained = Mathf.Min(amount, ProgressionData.GoldLimit - Progress.gold - RunGold);
            if (gained <= 0) return;
            if (IsPlaying) { RunGold += gained; return; }
            Progress.gold += gained;
            Save();
        }

        public void OnRoomCleared(DungeonRoom room)
        {
            if (!IsPlaying) return;
            if (room.template == RoomTemplate.BossArena)
            {
                int gold = ExpeditionBalance.BossGold(Depth);
                int before = RunGold;
                if (Progress.completedRuns < int.MaxValue) Progress.completedRuns++;
                bool depthCleared = Depth == Progress.highestClearedDepth + 1;
                if (depthCleared) Progress.highestClearedDepth = Depth;
                AddGold(gold);
                Save();
                LastExpeditionResult = new ExpeditionResult(Depth, RunGold - goldBeforeDepth,
                    Mathf.Max(0, Time.time - depthStartedAt), generator.Boss.BossName);
                string next = depthCleared && Depth < DungeonLayout.MaxDepth
                    ? " · 깊이 " + UnlockedDepth + " 해금" : " · 이동문에서 정산할 수 있습니다.";
                ui.Notify("보스 격파 · +" + (RunGold - before) + "골드" + next);
                return;
            }
            AddGold(ExpeditionBalance.RoomGold(Depth, room.template) + (room.EliteReward ? 30 : 0));
            Sound.Play(DungeonSound.RoomClear, .53f);
            bool resupply = room.roomIndex == generator.SupplyRoute;
            if (resupply)
            {
                Vector3 position = room.entrances[0].position + Vector3.up * .60f;
                var pickup = generator.Supply(position, room.transform);
                pickup.name = "Route Supply";
                pickup.healthValue = 30;
                pickup.ammoValue = .35f;
                pickup.staminaValue = 45;
                pickup.lifetime = 0;
            }
            ui.Notify(resupply ? "전투 완료 · 보급품 지급" : room.EliteReward ? "정예 격파 · 상자가 열렸습니다. 정예 보상 30골드 추가"
                : "전투 완료 · 문이 열렸습니다. 방 보상을 획득했습니다.");
        }

        public bool ClaimTreasure(int choice)
        {
            if (!IsPlaying || ActiveRoomIndex < 0 || !rooms[ActiveRoomIndex].rewardRoom || !rooms[ActiveRoomIndex].Cleared || TreasureClaimed
                || choice < 0 || choice >= TreasureChoices.Length) return false;
            ExpeditionReward reward = TreasureChoices[choice];
            TreasureClaimed = true;
            switch (reward)
            {
                case ExpeditionReward.Gold: AddGold(ExpeditionBalance.ChestGold(Depth)); break;
                case ExpeditionReward.Supply: ApplyStats(true); break;
                case ExpeditionReward.Magazine:
                    expeditionMagazineBonus += AmmoRoundsPerLevel;
                    ApplyStats(false, loadNewCapacity: true);
                    break;
                case ExpeditionReward.StaminaOnKill:
                case ExpeditionReward.GuardCharm:
                    SurvivalRelic = reward;
                    break;
                default:
                    WeaponRelic = reward;
                    TemporaryDamage = reward == ExpeditionReward.Damage ? 1.25f : 1;
                    dodgeRoundUntil = 0;
                    ApplyStats(false);
                    break;
            }
            CloseOverlay();
            Sound.Play(reward == ExpeditionReward.Gold ? DungeonSound.Gold
                : reward == ExpeditionReward.Supply ? DungeonSound.Supply : DungeonSound.Relic, .68f);
            ui.Notify(ExpeditionRewards.Title(reward) + " 획득 · " + ExpeditionRewards.Description(reward, Depth));
            return true;
        }

        internal void ArmDodgeRound()
        {
            if (!IsPlaying) return;
            if (WeaponRelic == ExpeditionReward.DodgeRound) dodgeRoundUntil = Time.time + 2.5f;
            if (ActiveModification(1) == WeaponModification.DodgeChoke) dodgeChokeUntil = Time.time + 2.5f;
        }

        internal float ConsumeShotBonus(WeaponModification mod)
        {
            float bonus = DodgeRoundReady ? .45f : 0;
            dodgeRoundUntil = 0;
            if (mod == WeaponModification.DodgeChoke && Time.time < dodgeChokeUntil)
            {
                bonus += .35f;
                dodgeChokeUntil = 0;
            }
            return 1 + bonus;
        }

        internal float WeakPointMultiplier(WeaponController weapon, WeaponModification mod)
        {
            float optic = mod == WeaponModification.PrecisionOptic ? .35f : 0;
            float relic = IsPlaying && WeaponRelic == ExpeditionReward.SniperWeakPoint && weapon == weapons.weapons[3] ? .60f : 0;
            return 1 + optic + relic;
        }

        public void PlayerDied()
        {
            if (!IsPlaying) return;
            if (Progress.deaths < int.MaxValue) Progress.deaths++;
            State = ExpeditionState.Dead;
            int lost = RunGold;
            RunGold = 0;
            Save();
            Sound.Play(DungeonSound.Defeat, .68f);
            LastResult = $"깊이 {Depth}에서 쓰러졌습니다" + (lost > 0 ? $" · 미정산 골드 {lost:N0} 손실" : ".");
            SetOverlay(true);
            ui.ShowDeath();
        }

        public void BankGoldAndReturnToHub()
        {
            if (!CanChooseExit) return;
            int balance = Progress.gold;
            Progress.gold += RunGold;
            if (RunGold > 0 && !ProgressionSave.Write(Progress))
            {
                Progress.gold = balance;
                ui.ShowSettlementError();
                return;
            }
            string result = Depth == DungeonLayout.MaxDepth ? "탐험 완주" : "거점 귀환";
            LastResult = RunGold > 0 ? $"{result} · {RunGold:N0}골드 정산" : result;
            EnterHub();
        }

        public void ReturnToHub()
        {
            if (Generating) return;
            if (IsPlaying) LastResult = RunGold > 0 ? $"거점 귀환 · 미정산 골드 {RunGold:N0} 포기" : "거점으로 돌아왔습니다.";
            EnterHub();
        }

        void EnterHub()
        {
            State = ExpeditionState.Hub;
            Depth = 1;
            RunGold = 0;
            ActiveRoomIndex = -1;
            TreasureClaimed = false;
            TreasureChoices = System.Array.Empty<ExpeditionReward>();
            TemporaryDamage = 1;
            WeaponRelic = SurvivalRelic = ExpeditionReward.None;
            expeditionMagazineBonus = 0;
            dodgeRoundUntil = dodgeChokeUntil = 0;
            CloseOverlay();
            ClearExpedition();
            ApplyStats(true);
            player.ResetForExpedition(hubSpawn.position, hubSpawn.eulerAngles.y);
            SetLighting(true);
            ui.Notify(LastResult);
        }

        void ApplyStats(bool refill, bool loadNewCapacity = false)
        {
            if (baseDamage == null) return;
            player.maxHealth = 100 + Progress.healthLevel * 20;
            if (refill) player.currentHealth = player.maxHealth;
            for (int i = 0; i < weapons.weapons.Length; i++)
            {
                var weapon = weapons.weapons[i];
                ApplyAmmoCapacity(i, loadNewCapacity);
                weapon.damage = baseDamage[i] * (1 + Progress.damageLevel * .1f) * TemporaryDamage;
                if (refill) weapon.ResetAmmo();
            }
            GameManager.Instance.UpdateHealthUI(player.currentHealth, player.maxHealth);
            weapons.UpdateAmmoUI();
        }

        void ClearExpedition()
        {
            // 귀환하는 프레임에 던전 지형과 충돌체를 먼저 내린다.
            GunfirePool.ClearActive();
            if (generator != null) generator.Clear();
            rooms = System.Array.Empty<DungeonRoom>();
            dungeonSpawn = null;
            returnPortal = null;
            ui.SetMap(null);
            Sound.StopWorld();
            foreach (var enemy in FindObjectsByType<EnemyAI>(FindObjectsSortMode.None))
            { enemy.gameObject.SetActive(false); Destroy(enemy.gameObject); }
            foreach (var item in FindObjectsByType<PickupItem>(FindObjectsSortMode.None))
            { item.gameObject.SetActive(false); Destroy(item.gameObject); }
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
            State = ExpeditionState.Hub; Depth = 1; RunGold = 0; TemporaryDamage = 1; TreasureClaimed = false;
            LastResult = "새 게임 · 100골드와 권총으로 시작합니다.";
            ReturnToHub();
            weapons.EquipImmediately(0);
            return true;
        }
        public void Save() { if (!ProgressionSave.Write(Progress)) ui.Notify("진행을 저장하지 못했습니다. 저장 경로를 확인해 주세요."); }

        void SetLighting(bool hub)
        {
            DungeonRegion region = hub ? DungeonRegion.Ruins : generator.Region;
            RenderSettings.fog = region != DungeonRegion.Ruins;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogStartDistance = region == DungeonRegion.Jungle ? 26 : 46;
            RenderSettings.fogEndDistance = region == DungeonRegion.Jungle ? 125 : 158;
            RenderSettings.fogColor = region switch
            {
                DungeonRegion.Desert => new Color(.69f, .47f, .30f),
                DungeonRegion.Jungle => new Color(.20f, .36f, .29f),
                _ => new Color(.43f, .31f, .29f)
            };
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = hub ? new Color(.48f, .5f, .55f) : region switch
            {
                DungeonRegion.Desert => new Color(.62f, .51f, .37f),
                DungeonRegion.Jungle => new Color(.38f, .51f, .43f),
                DungeonRegion.Ash => new Color(.41f, .32f, .33f),
                _ => new Color(.38f, .43f, .52f)
            };
            if (mainLight != null)
            {
                // 지붕이 막힌 유적은 횃불과 방 조명만 쓰고 바깥 달빛의 그림자 패스를 생략한다.
                mainLight.enabled = hub || region != DungeonRegion.Ruins || generator.Boss?.HasOpenArena == true;
                mainLight.intensity = hub ? 1.3f : region == DungeonRegion.Desert ? 1.38f : .90f;
            }
        }
    }
}
