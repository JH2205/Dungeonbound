using System;
using System.Collections;
using System.Linq;
using FPSGame;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

public partial class AdvancedDungeonTestRunner
{
    IEnumerator TestSealedPassageAndPickupReload()
    {
        Game.SeedOverride = 101;
        Game.DepthOverride = 1;
        Game.BeginExpedition();
        yield return WaitGenerated();
        Check(Game.IsPlaying && Game.generator.NavigationVerified, "The ruins connect after fitting their doorway and roof");
        Check(!Game.mainLight.enabled, "Enclosed ruins skip the outdoor directional shadows");
        var antechamber = Game.rooms[^2];
        var arena = Game.generator.Boss;
        var incoming = antechamber.entrances.OrderBy(door => Vector3.Dot(
            door.position - antechamber.transform.position, arena.facing * Vector3.forward)).First();
        Vector3 outward = -incoming.forward;
        Vector3 origin = incoming.position + incoming.forward * .7f;
        Physics.SyncTransforms();
        Check(Physics.Raycast(origin + Vector3.up * 5.2f, outward, out var top, 6, ~0, QueryTriggerInteraction.Ignore)
            && top.collider.name == "Door Lintel",
            "The former sky gap is covered by the lintel over the incoming tunnel");
        Check(Physics.Raycast(origin + Vector3.up * 1.6f + incoming.right * 3.45f, outward, out _, 6, ~0, QueryTriggerInteraction.Ignore)
            && !Physics.Raycast(origin + Vector3.up * 1.6f, outward, out _, 6, ~0, QueryTriggerInteraction.Ignore),
            "The sides of the passage are sealed and its walking lane stays clear");
        var seal = arena.transform.Find("Arena Entry Seal");
        Check(seal.gameObject.activeInHierarchy && seal.GetComponentInChildren<Collider>().enabled && !arena.CanEnter,
            "The boss seal remains physically closed before the approach is cleared");

        Move(antechamber.transform.position + Vector3.up * .06f, Quaternion.LookRotation(outward).eulerAngles.y);
        yield return null;
        Capture("ruins-doorway-closed", 1280, 720);
        Check(Game.rooms.Any(room => room != antechamber && room.GetComponentsInChildren<MeshRenderer>()
            .Any(renderer => renderer.enabled && renderer.forceRenderingOff))
            && antechamber.GetComponentsInChildren<MeshRenderer>().Any(renderer => renderer.enabled && !renderer.forceRenderingOff),
            "Ruins visibility skips remote geometry and keeps the player's room rendered");

        var gun = Game.weapons.GetCurrentWeapon();
        gun.currentClip = 5;
        gun.currentReserve = 12;
        Keys(Key.R);
        yield return new WaitForSecondsRealtime(.25f);
        Keys();
        Check(gun.IsReloading(), "Keyboard R starts the reload animation before the supply pickup");
        var crate = Game.generator.Supply(Game.player.transform.position + Vector3.up * .65f, antechamber.transform);
        int expectedReserve = Mathf.Min(gun.maxReserveAmmo, 12 + Mathf.RoundToInt(gun.maxReserveAmmo * crate.ammoValue));
        float deadline = Time.realtimeSinceStartup + .65f;
        while (crate != null && Time.realtimeSinceStartup < deadline) yield return null;
        Check(crate == null && gun.IsReloading() && gun.currentClip == 5 && gun.currentReserve == expectedReserve
            && Game.weapons.ammoText.text == "RELOADING...",
            "Collecting an actual supply cube keeps reload feedback and applies only the spare rounds immediately");
        deadline = Time.realtimeSinceStartup + 3;
        while (gun.IsReloading() && Time.realtimeSinceStartup < deadline) yield return null;
        Check(!gun.IsReloading() && gun.currentClip == gun.magazineSize && gun.currentReserve == expectedReserve,
            "The completed reload receives the cube's magazine without spending spare rounds");
        Game.ReturnToHub();
        Check(Game.mainLight.enabled, "Returning outdoors restores the directional light");

        Move(Game.hubSpawn.position);
        Keys(Key.W, Key.LeftShift);
        yield return new WaitForSecondsRealtime(.23f);
        Check(Game.player.IsSprinting, "Shift still sprints while moving");
        Keys();
        Move(Game.hubSpawn.position);
        yield return new WaitForSecondsRealtime(.1f);
        Keys(Key.Q);
        yield return new WaitForSecondsRealtime(.14f);
        Check(!Game.player.IsDodging, "Q no longer performs the dodge");
        Keys(Key.LeftCtrl);
        yield return new WaitForSecondsRealtime(.14f);
        Check(Game.player.IsCrouching && !Game.player.IsDodging, "Left Ctrl still crouches");
        Keys();
        yield return new WaitForSecondsRealtime(.10f);
        Keys(Key.C);
        yield return new WaitForSecondsRealtime(.14f);
        Keys();
        Check(Game.player.IsDodging, "C performs the real dodge through the input binding");
        Move(Game.hubSpawn.position);
        yield return new WaitForSecondsRealtime(.7f);
        mouse.MakeCurrent();
        InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Back));
        yield return new WaitForSecondsRealtime(.14f);
        Mouse(false);
        Check(Game.player.IsDodging, "The mouse back button performs the same dodge");
    }

    IEnumerator PrepareBossArena(int seed, BossKind? selected = null)
    {
        Game.ReturnToHub();
        Game.SeedOverride = seed;
        Game.BossOverride = selected;
        Game.BeginExpedition();
        yield return WaitGenerated();
        Game.BossOverride = null;
        Check(Game.IsPlaying, "The arena test generated a playable expedition");
        yield return ReachBossArena();
    }

    IEnumerator ReachBossArena()
    {
        yield return Enter(0);
        Freeze();
        var graph = Game.generator.Layout.nodes.Select(n => n.neighbors).ToArray(); Kill();
        foreach (int next in DungeonLayout.Route(graph, 0, Game.rooms.Length - 2).Skip(1))
        {
            yield return Enter(next);
            yield return ClearTestRoom(Game.rooms[next]);
        }
        yield return new WaitForSecondsRealtime(.2f);
    }

    PickupItem CheckAntechamberCrate(DungeonRoom room)
    {
        var crate = room.GetComponentsInChildren<PickupItem>().Single();
        var trigger = crate.GetComponent<BoxCollider>();
        Check(!room.Started && crate.type == PickupItem.PickupType.BossSupply && crate.lifetime == 0
            && crate.bobbingAmount == 0 && crate.rotationSpeed == 0 && trigger.isTrigger
            && crate.GetComponentInChildren<TMPro.TextMeshPro>().text == "보급",
            "The labelled, stationary crate is already present before the antechamber is visited and does not expire");
        return crate;
    }

    IEnumerator TestAntechamberSupply()
    {
        Game.SeedOverride = 101;
        Game.DepthOverride = 3;
        Game.BeginExpedition();
        yield return WaitGenerated();
        var antechamber = Game.rooms[^2];
        var crate = CheckAntechamberCrate(antechamber);
        yield return Enter(0);
        Freeze();
        var rifleman = Game.rooms[0].Residents.First(enemy => enemy.role == EnemyRole.Rifleman);
        Check(Game.Depth == 3 && Game.rooms[0].Residents.Length == 4 && Mathf.Abs(rifleman.maxHealth - 50 * ExpeditionBalance.EnemyHealth(3)) < .1f,
            "Depth three fields another entry guard and scales the rifleman's health");
        yield return ReachBossArena();
        Check(antechamber.Started && antechamber.GetComponentsInChildren<PickupItem>().Single() == crate,
            "Entering the antechamber does not pop in an extra pickup");

        var player = Game.player;
        var weapon = Game.weapons.GetCurrentWeapon();
        Move(antechamber.transform.position + Vector3.up * .06f);
        yield return new WaitForSecondsRealtime(.15f);
        Keys(Key.C);
        yield return new WaitForSecondsRealtime(.13f);
        Keys();
        var slide = Game.Sound.Clip(DungeonSound.Dodge);
        Check(player.IsDodging && slide.length <= player.dodgeDuration && slide.length > .2f
            && Mathf.Abs(player.CurrentStamina - (player.maxStamina - player.dodgeStaminaCost)) < .5f,
            "A real slide still uses its normal stamina and the replacement cue fits the movement");

        player.TakeDamage(30);
        foreach (var gun in Game.weapons.weapons)
        {
            gun.currentClip = 5;
            gun.currentReserve = 0;
        }
        player.ResetForExpedition(crate.transform.position + Vector3.up * .06f, 0, false);
        yield return new WaitForSecondsRealtime(.16f);
        Check(crate == null && player.currentHealth == player.maxHealth && player.CurrentStamina == player.maxStamina
            && Game.weapons.weapons.All(gun => gun.currentClip == gun.magazineSize && gun.currentReserve == gun.maxReserveAmmo),
            "The antechamber crate fills health, stamina, all magazines and spare ammunition");
        Game.EnterRoom(antechamber.roomIndex);
        Check(antechamber.GetComponentsInChildren<PickupItem>().Length == 0,
            "An empty supply spot stays empty on the same expedition");

        var arena = Game.generator.Boss;
        arena.BeginIntro(); arena.CompleteIntro();
        Move(arena.playerStart.position, arena.facing.eulerAngles.y);
        yield return new WaitForSecondsRealtime(.12f);
        Keys(Key.C);
        yield return new WaitForSecondsRealtime(.13f);
        Keys();
        player.TakeDamage(37);
        foreach (var gun in Game.weapons.weapons)
        {
            gun.currentClip = 4;
            gun.currentReserve = 9;
        }
        Keys(Key.R);
        yield return new WaitForSecondsRealtime(.19f);
        Keys();
        Check(weapon.IsReloading() && player.currentHealth < player.maxHealth && player.CurrentStamina < player.maxStamina,
            "The in-fight refill test starts with a real reload and depleted vitals");
        arena.Health.TakeDamage(arena.Health.Maximum * .32f);
        var cube = arena.GetComponentsInChildren<PickupItem>().Single();
        Check(cube.type == PickupItem.PickupType.BossSupply && cube.lifetime == 45, "Crossing 70 percent drops a full supply cube");
        player.ResetForExpedition(cube.transform.position + Vector3.down * .55f, 0, false);
        float deadline = Time.realtimeSinceStartup + .5f;
        while (cube != null && Time.realtimeSinceStartup < deadline) yield return null;
        Check(cube == null && weapon.IsReloading() && player.currentHealth == player.maxHealth && player.CurrentStamina == player.maxStamina
            && Game.weapons.weapons.All(gun => gun.currentReserve == gun.maxReserveAmmo),
            "The combat cube fills both vitals and reserves without interrupting the reload");
        deadline = Time.realtimeSinceStartup + 3;
        while (weapon.IsReloading() && Time.realtimeSinceStartup < deadline) yield return null;
        Check(!weapon.IsReloading() && Game.weapons.weapons.All(gun => gun.currentClip == gun.magazineSize && gun.currentReserve == gun.maxReserveAmmo),
            "The active magazine finishes full without consuming any of the supplied reserves");
        arena.Health.TakeDamage(arena.Health.Maximum * .36f);
        Check(arena.GetComponentsInChildren<PickupItem>().Single().type == PickupItem.PickupType.BossSupply,
            "Crossing 35 percent drops a second full supply cube");
        Game.ReturnToHub();
    }

    IEnumerator OpenDepthMenu()
    {
        var entrance = RogueInteractable.All.Single(item => item.kind == InteractionKind.DungeonEntrance);
        Move(entrance.transform.position - entrance.transform.forward * 3 + Vector3.up * .06f, entrance.transform.eulerAngles.y);
        yield return new WaitForSecondsRealtime(.18f);
        Keys(Key.E); yield return new WaitForSecondsRealtime(.13f); Keys(); yield return null;
        Check(Game.State == ExpeditionState.Hub && Game.ui.OpenPanel == "depth" && Game.OverlayOpen,
            "E at the hub entrance opens the depth selection menu before generating a dungeon");
    }

    Button[] DepthMenuButtons() => GameObject.Find("Depth Choices").GetComponentsInChildren<Button>();

    IEnumerator TestDepthSelection()
    {
        yield return OpenDepthMenu();
        var buttons = DepthMenuButtons();
        Check(buttons.Length == 10 && buttons[0].interactable && buttons.Skip(1).All(button => !button.interactable),
            "A fresh save shows ten depths with only depth one selectable");
        string[] roster = { "미믹", "문지기", "망루 사수", "포대장", "아귀", "쌍둥이 용병", "묘지기", "비룡", "주조 거인", "티라노사우루스" };
        Check(buttons.Select((button, index) => button.GetComponentsInChildren<TMPro.TMP_Text>()
            .Any(label => label.text.EndsWith(roster[index], StringComparison.Ordinal))).All(found => found),
            "The ten depth rows show the updated boss roster, in order");
        string[] regions = { "철문성 지하", "마른 강", "밀림 사원", "현무암 채석장" };
        Check(new[] { 1, 4, 7, 9 }.Select(depth => DungeonLayout.Create(101, depth).RegionName).SequenceEqual(regions),
            "All four regions have their new display names");
        var signs = Game.hubGeometry.GetComponentsInChildren<TMPro.TextMeshPro>().Select(label => label.text).ToArray();
        Check(new[] { DungeonNames.Hub, DungeonNames.Armory, DungeonNames.Workshop, DungeonNames.Entrance }
            .All(name => signs.Contains(name)), "The authored hub signs agree with the UI labels");
        Capture("depth-selection-initial", 1280, 720);
        buttons[1].onClick.Invoke();
        Check(!Game.Generating && Game.State == ExpeditionState.Hub, "A direct call for a locked depth cannot start the expedition");
        Keys(Key.Escape); yield return new WaitForSecondsRealtime(.13f); Keys(); yield return null;
        Check(!Game.OverlayOpen && !Game.Generating, "Escape closes depth selection and keeps the player in the hub");
        yield return OpenDepthMenu();

        Game.SeedOverride = 101;
        DepthMenuButtons()[0].onClick.Invoke();
        yield return WaitGenerated();
        Check(Game.IsPlaying && Game.Depth == 1 && Game.generator.Boss.kind == BossKind.Mimic,
            "Choosing depth one starts a new run with its fixed Mimic boss");
        yield return null;
        var hud = GameObject.Find("Roguelite HUD").transform;
        var roomName = hud.Find("Room Announcement/Room Name").GetComponent<TMPro.TMP_Text>();
        var roomHint = hud.Find("Room Announcement/Room Hint").GetComponent<TMPro.TMP_Text>();
        var earnedGold = hud.Find("Expedition Gold").GetComponentInChildren<TMPro.TMP_Text>();
        Check(roomName.gameObject.activeInHierarchy && roomName.text == "진입실" && roomName.fontSize >= 32
            && roomHint.text.Contains(DungeonNames.Ruins) && roomHint.text.Contains("깊이 1 / 10"),
            "The entrance and its region appear in a large centered room announcement");
        Check(earnedGold.gameObject.activeInHierarchy && earnedGold.text == "획득 골드  +0",
            "The expedition begins with only the earned-gold counter in the upper-left");
        int bank = Game.Progress.gold;
        Game.AddGold(7);
        yield return null;
        Check(earnedGold.text == "획득 골드  +7" && Game.Progress.gold == bank,
            "Earned gold updates without changing the bank balance");
        Capture("arrival-room-hud", 1280, 720);
        yield return new WaitForSecondsRealtime(3.25f);
        Check(!roomName.gameObject.activeInHierarchy && earnedGold.gameObject.activeInHierarchy,
            "The centered room name fades from the HUD while earned gold remains visible");
        yield return ReachBossArena();
        Check(Game.UnlockedDepth == 1 && ProgressionSave.Load().highestClearedDepth == 0,
            "Clearing ordinary rooms does not unlock the next depth");
        var boss = Game.generator.Boss;
        boss.BeginIntro(); boss.CompleteIntro();
        Check(boss.State == BossEncounterState.Fighting && Game.UnlockedDepth == 1, "Entering the boss fight alone unlocks no depth");
        FinishBossForValidation(boss.Health);
        yield return null; yield return null;
        Check(Game.UnlockedDepth == 2 && ProgressionSave.Load().highestClearedDepth == 1,
            "Defeating the boss saves the next unlocked depth before using the return portal");
        float limit = Time.realtimeSinceStartup + 5;
        while (!Game.CanChooseExit && Time.realtimeSinceStartup < limit) yield return null;
        Game.BankGoldAndReturnToHub();
        yield return null;

        yield return OpenDepthMenu();
        buttons = DepthMenuButtons();
        Check(buttons.Take(2).All(button => button.interactable) && buttons.Skip(2).All(button => !button.interactable),
            "Returning to the hub offers the cleared and newly unlocked depths");
        Capture("depth-selection-unlocked", 1024, 768);
        Game.SeedOverride = 773;
        buttons[1].onClick.Invoke();
        yield return WaitGenerated();
        Check(Game.IsPlaying && Game.Depth == 2 && Game.generator.Boss.kind == BossKind.Enforcer
            && Game.RunGold == 0 && Game.ActiveRelic == ExpeditionReward.None,
            "Starting directly at depth two creates a fresh run with the fixed Enforcer");
        Game.player.TakeDamage(100000);
        Check(Game.State == ExpeditionState.Dead && Game.UnlockedDepth == 2,
            "Dying before the depth-two clear preserves the unlocked depth without opening depth three");
        Game.ReturnToHub();
        SceneManager.LoadScene("HubDungeon");
        yield return new WaitForSecondsRealtime(.85f);
        Pair();
        yield return OpenDepthMenu();
        buttons = DepthMenuButtons();
        Check(Game.UnlockedDepth == 2 && buttons[1].interactable && !buttons[2].interactable,
            "Reloading the game restores the available depths from the save file");
        Game.ui.CancelPanel();
        Check(Game.ResetProgress() && Game.UnlockedDepth == 1 && ProgressionSave.Load().highestClearedDepth == 0,
            "Starting a new game resets the depth unlocks");
    }

    IEnumerator PrepareBoss(BossKind kind, int seed = 101)
    {
        yield return PrepareBossArena(seed, kind);
        Check(Game.generator.Boss.kind == kind, "The seeded expedition selects its matching arena and boss: " + kind);
    }
    IEnumerator TestBossEdition()
    {
        int goldBeforeLock = Game.Progress.gold;
        var locked = new System.IO.FileStream(ProgressionSave.FilePath, System.IO.FileMode.Open, System.IO.FileAccess.Read, System.IO.FileShare.Read);
        var release = new System.Threading.Thread(() => { System.Threading.Thread.Sleep(40); locked.Dispose(); }); release.Start();
        Game.AddGold(1); release.Join();
        Check(ProgressionSave.Load().gold == goldBeforeLock + 1, "Saving retries an actual short-lived Windows file lock and preserves the new balance");
        Check(JsonUtility.FromJson<ProgressionData>(System.IO.File.ReadAllText(ProgressionSave.FilePath + ".bak")).gold == goldBeforeLock, "Atomic save retry retains the previous balance as its backup");
        for (int seed = 1; seed <= 400; seed++)
        {
            int depth = (seed - 1) % DungeonLayout.MaxDepth + 1;
            var layout = DungeonLayout.Create(seed, depth); var boss = layout.nodes.Last(); var c = boss.worldCenter;
            foreach (var node in layout.nodes.Take(layout.nodes.Length - 1))
            {
                Vector2 normal = (Vector2)node.cell * DungeonLayout.CellSize;
                if (Mathf.Abs(c.x-normal.x) < boss.Size.x/2+node.Size.x/2+7.9f && Mathf.Abs(c.y-normal.y) < boss.Size.y/2+node.Size.y/2+7.9f) throw new Exception("Boss arena overlaps at seed " + seed);
            }
            if (layout.bossKind != (int)DungeonLayout.BossAtDepth(depth)) throw new Exception("Arena assigned to the wrong depth");
        }
        Check(true, "400 seeds across all ten depths keep each fixed boss arena outside all normal rooms");
        yield return PrepareBoss(BossKind.Enforcer);
        var encounter = Game.generator.Boss;
        Check(encounter.Actor == null && encounter.SpawnCount == 0 && encounter.stageGate.activeSelf && encounter.innerSeal.activeSelf, "No boss is preplaced before the entrance cinematic");
        Check(Game.generator.BossSurface.agentTypeID == 1981401 && Game.generator.BossSurface.navMeshData != null, "Large bosses use a separately baked four-metre-high NavMesh agent type");
        Check(encounter.CanEnter && Game.rooms.Last().AliveCount == 0 && !Game.rooms.Last().Cleared, "An empty boss room cannot auto-clear and becomes available from the cleared route");
        var pedestal = Object.FindObjectsByType<RogueInteractable>(FindObjectsSortMode.None).Single(i => i.kind == InteractionKind.BossGate);
        Move(pedestal.transform.position - encounter.facing * Vector3.forward * 3.5f + Vector3.up * (-.94f), encounter.facing.eulerAngles.y);
        yield return new WaitForSecondsRealtime(.2f);
        Check(pedestal.transform == encounter.pedestal && encounter.sealCrest != null && encounter.revealLights.Length == 2,
            "The entry shrine, guiding approach and stage lighting are present in the generated dungeon");
        Check(Vector3.Distance(encounter.fightStart.position, encounter.playerStart.position) < 36,
            "The player and boss start close enough to engage without crossing the full arena");
        Capture("boss-antechamber");
        float hp = Game.player.currentHealth, stamina = Game.player.CurrentStamina;
        var cam = Game.player.playerCamera.GetComponent<Camera>(); Vector3 local = cam.transform.localPosition; Quaternion rotation = cam.transform.localRotation; float fov = cam.fieldOfView;
        var renderer = Game.weapons.GetCurrentWeapon().GetComponentsInChildren<Renderer>().First(r => r.enabled);
        Keys(Key.E); yield return new WaitForSecondsRealtime(.3f); Keys();
        Check(Game.CinematicActive && Time.timeScale == 1 && !Game.CanShoot && !renderer.enabled, "Cinematic input lock runs independently of pause and hides the first-person gun");
        Check(Game.Sound.Soundscape == DungeonSoundscape.Boss && PlayingTrack(DungeonSound.BossLoop) != null,
            "The boss entrance switches to the ordinary combat background track");
        Game.player.TakeDamage(100); Keys(Key.W, Key.LeftShift, Key.C); Mouse(true); yield return new WaitForSecondsRealtime(.2f); Keys(); Mouse(false);
        Check(Game.player.currentHealth == hp && Mathf.Abs(Game.player.CurrentStamina - stamina) < .01f, "Cinematic blocks incoming damage, running and dodge stamina costs");
        Game.ui.ShowPause(); float elapsed = encounter.IntroElapsed; yield return new WaitForSecondsRealtime(.4f);
        Check(encounter.IntroElapsed == elapsed && Game.CinematicActive, "ESC pause freezes the entrance without releasing its input lock");
        Game.CloseOverlay(); yield return new WaitForSecondsRealtime(.5f);
        Check(encounter.Actor != null && encounter.SpawnCount == 1 && !encounter.Health.Vulnerable, "The boss is instantiated once behind the opaque gate during the cue");
        Check(encounter.NameReveal == 0, "The boss name stays hidden while the character is concealed by the stage gate");
        if (encounter.IntroElapsed < 1.27f) Capture("boss-threshold");
        encounter.Health.TakeDamage(100); Check(encounter.Health.Current == encounter.Health.Maximum, "Boss cannot be damaged during entrance");
        yield return new WaitForSecondsRealtime(2.05f);
        Check(Vector3.Distance(encounter.Actor.transform.position, encounter.stageSpawn.position) > 8, "The boss actually walks out of the opened gate during the entrance");
        CheckBossWeaponGrip(encounter.Actor, "during the entrance walk");
        Check(encounter.NameReveal > .9f && encounter.revealLights.All(l => l.intensity > 5), "The stage lighting and boss title rise with the reveal");
        Capture("boss-enforcer-intro");
        float limit = Time.realtimeSinceStartup + 6;
        while (Game.CinematicActive && Time.realtimeSinceStartup < limit) yield return null;
        Check(encounter.State == BossEncounterState.Fighting && encounter.SpawnCount == 1 && !Game.CinematicActive && encounter.Health.Vulnerable, "Natural cinematic completion starts one vulnerable boss and releases player control");
        Check(Vector3.Distance(cam.transform.localPosition,local) < .03f && Quaternion.Angle(cam.transform.localRotation,rotation) < .5f && Mathf.Abs(cam.fieldOfView-fov)<.1f && renderer.enabled, "Camera position, orientation, FOV and the original gun rendering return after the cinematic");
        Check(Vector3.Dot(cam.transform.forward, encounter.facing * Vector3.forward) > .99f, "Restored gameplay view faces the boss rather than the sealed entrance");
        yield return null;
        var mapPlot = GameObject.Find("Roguelite HUD").transform.Find("Dungeon Map/Map Plot");
        var bossMarker = (RectTransform)mapPlot.Find("Map Geometry/Map Room " + encounter.room.roomIndex);
        var playerDot = (RectTransform)mapPlot.Find("Map Player");
        Check(playerDot.gameObject.activeInHierarchy && bossMarker.rect.Contains(playerDot.anchoredPosition - bossMarker.anchoredPosition),
            "The red dot follows the actual arena position into the single boss map tile after the cinematic");
        Capture("boss-enforcer-fight");
        Game.player.maxHealth = 10000; Game.player.currentHealth = 10000;
        float damageBefore = encounter.Health.Current;
        foreach (var weapon in Game.weapons.weapons)
        {
            Game.Progress.ownedWeapons[Array.IndexOf(Game.weapons.weapons, weapon)] = true;
            Game.weapons.EquipImmediately(Array.IndexOf(Game.weapons.weapons, weapon));
            // 카메라 정면에 보스를 배치해 네 무기의 실제 레이캐스트 피격 확인
            encounter.Actor.StopFight(); encounter.Actor.agent.Warp(Game.player.transform.position + Game.player.transform.forward * 8);
            weapon.spreadAngle = 0; weapon.ResetAmmo(); yield return new WaitForSecondsRealtime(.2f); float individual = encounter.Health.Current; weapon.Fire(); yield return null;
            Check(encounter.Health.Current < individual, "Actual gun slot " + Array.IndexOf(Game.weapons.weapons, weapon) + " damages the boss");
        }
        Check(encounter.Health.Current < damageBefore - 100, "All four existing guns damage the boss through the shared damage contract");
        Check(Game.Sound.GetComponentsInChildren<AudioSource>().Any(source => source.spatialBlend == 1
            && source.clip == Game.Sound.Clip(DungeonSound.Armor)
            && Vector3.Distance(source.transform.position, encounter.Actor.transform.position) < 4),
            "Hitting a boss plays a separate heavy armor impact at its position");
        encounter.Health.TakeDamage(encounter.Health.Maximum * .65f);
        Check(encounter.Actor.PhaseTwo && Object.FindObjectsByType<PickupItem>(FindObjectsSortMode.None).Count(p => p.transform.IsChildOf(encounter.transform)) == 2, "Boss enters phase two and each 70/35-percent supply threshold fires once");
        int balance = Game.Progress.gold;
        int carried = Game.RunGold;
        FinishBossForValidation(encounter.Health); yield return null; yield return null;
        int reward = ExpeditionBalance.BossGold(Game.Depth);
        Check(encounter.State == BossEncounterState.Victory && Game.Progress.gold == balance && Game.RunGold == carried + reward
            && Game.rooms.Last().Cleared, "Boss defeat adds the reward to the run while leaving banked gold alone");
        yield return null; Check(Game.RunGold == carried + reward && encounter.Pool.ActiveShots == 0 && encounter.Pool.ActiveZones == 0,
            "Victory cannot pay twice and clears pooled hazards");
        Game.player.maxHealth = 100;

        foreach (BossKind kind in new[] { BossKind.Enforcer, BossKind.Marksman, BossKind.Bombardier })
        {
            yield return PrepareBoss(kind, 773);
            encounter = Game.generator.Boss; encounter.BeginIntro();
            Keys(Key.Space); yield return new WaitForSecondsRealtime(.5f); Keys(); yield return null;
            Check(encounter.State == BossEncounterState.Fighting && encounter.SpawnCount == 1, kind + " supports an early held-Space skip without duplicate spawning");
            Check(encounter.Actor.GetComponent<EnemyAI>() == null && encounter.Actor.agent.agentTypeID == 1981401, kind + " runs a separate boss brain and correct navigation type");
            Check(encounter.Actor.AudioReady, kind + " initializes spatial gun audio even though the ordinary weapon controller is disabled");
            Game.player.maxHealth = 10000; Game.player.currentHealth = 10000;
            int peakShots = 0, peakZones = 0; bool danger = false, reposition = false; Vector3 start = encounter.Actor.transform.position;
            var patterns = new System.Collections.Generic.HashSet<BossPattern>();
            limit = Time.realtimeSinceStartup + 38;
            while (encounter.Actor.AttacksCompleted < 3 && Time.realtimeSinceStartup < limit)
            {
                peakShots = Mathf.Max(peakShots,encounter.Pool.ActiveShots); peakZones = Mathf.Max(peakZones,encounter.Pool.ActiveZones);
                danger |= peakShots > 0 || peakZones > 0;
                reposition |= Vector3.Distance(start, encounter.Actor.transform.position)>1;
                if (encounter.Actor.CurrentPattern != BossPattern.None) patterns.Add(encounter.Actor.CurrentPattern);
                if (encounter.Pool.ActiveZones > 0 || encounter.Actor.ActionName.Contains("저격")) CaptureOnce(kind.ToString(), encounter.Actor.AttacksCompleted);
                yield return null;
            }
            Check(encounter.Actor.FirstWarningTime >= .4f && encounter.Actor.FirstWarningTime < 1.45f, kind + " quickly starts a telegraph after a distinct grace period");
            Check(encounter.Actor.AttacksCompleted >= 3 && danger && reposition && patterns.Count >= 3, kind + " cycles distinct telegraphed attacks while physically repositioning");
            Check(peakShots <= 40 && peakZones <= 3 && encounter.transform.GetComponentsInChildren<LineRenderer>(true).Length <= 5, kind + " keeps attacks within fixed pool and danger-zone limits");
            CheckBossWeaponGrip(encounter.Actor, "in combat");
            CaptureBossWeaponGrip(encounter.Actor);
            Capture("boss-" + kind.ToString().ToLowerInvariant() + "-combat");
            var signature = kind == BossKind.Enforcer ? BossPattern.CrushCombo : kind == BossKind.Marksman ? BossPattern.DoubleSnipe : BossPattern.TwinShockwave;
            encounter.Health.TakeDamage(encounter.Health.Maximum * .55f);
            limit = Time.realtimeSinceStartup + 10;
            while (encounter.Actor.CurrentPattern != signature && Time.realtimeSinceStartup < limit) yield return null;
            Check(encounter.Actor.CurrentPattern == signature, kind + " performs its unique second-phase attack as soon as the previous attack is over");
            int completed = encounter.Actor.AttacksCompleted;
            Vector3 signatureStart = encounter.Actor.transform.position;
            while (encounter.Actor.AttacksCompleted == completed && Time.realtimeSinceStartup < limit) yield return null;
            Check(encounter.Actor.AttacksCompleted > completed, kind + " completes its second-phase sequence");
            if (kind == BossKind.Enforcer)
                Check(Vector3.Distance(signatureStart, encounter.Actor.transform.position) > 3, "The Enforcer travels along its previewed charge path during the combo");
            var battleWorld = Game.generator.World;
            Game.player.maxHealth = 100; Game.ReturnToHub();
            Check(!Game.CinematicActive && encounter.Actor == null && encounter.Pool.ActiveShots == 0 && encounter.Pool.ActiveZones == 0, kind + " cleans up actors and hazards on return to hub");
            yield return null;
            Check(battleWorld == null, kind + " leaves no active arena after leaving the fight");
        }

        yield return PrepareBoss(BossKind.Marksman);
        encounter = Game.generator.Boss; encounter.BeginIntro(); yield return new WaitForSecondsRealtime(1.8f);
        var actor = encounter.Actor; encounter.CompleteIntro();
        Check(encounter.Actor == actor && encounter.SpawnCount == 1, "Skipping after the spawn cue preserves the same boss instance");
        encounter.Actor.StopFight(); encounter.Pool.Clear();
        float budgetBefore = Game.player.currentHealth; int budgetId = encounter.Pool.NextAttack(); encounter.Pool.SetDamageBudget(budgetId, 30);
        for (int i = 0; i < 10; i++) encounter.Pool.Hurt(6,budgetId);
        Check(Game.player.currentHealth == budgetBefore - 30, "A fan attack can hit multiple pellets but never exceeds its shared damage budget");
        Game.player.RestoreHealth(1000);
        var playerAim = Game.player.AimPoint; float projectileBefore = Game.player.currentHealth;
        encounter.Pool.Shoot(playerAim + encounter.facing * Vector3.forward * 5, encounter.facing * Vector3.back, 65, 9, encounter.Pool.NextAttack());
        yield return new WaitForSecondsRealtime(.2f);
        Check(Game.player.currentHealth == projectileBefore - 9, "A fast pooled boss projectile hits the actual player capsule through a swept collision test");
        Game.player.RestoreHealth(1000);
        // 실제 충격파 판정: 지상 피격, 같은 공격 재피격 방지, 점프 회피
        var ground = Game.player.transform.position; ground.y = encounter.transform.position.y;
        float before = Game.player.currentHealth; int attack = encounter.Pool.NextAttack();
        encounter.Pool.Strip(ground, encounter.facing * Vector3.forward, 10, 1.9f, .30f, 22, attack);
        yield return new WaitForSecondsRealtime(.41f);
        Check(Game.player.currentHealth == before - 22, "A player inside a marked barrage strip takes damage when the warning ends");
        var outside = ground + encounter.facing * Vector3.right * 3.1f + Vector3.up * .06f;
        Move(outside, encounter.facing.eulerAngles.y);
        yield return new WaitForSecondsRealtime(.18f);
        before = Game.player.currentHealth;
        encounter.Pool.Strip(ground, encounter.facing * Vector3.forward, 10, 1.9f, .30f, 22, encounter.Pool.NextAttack());
        yield return new WaitForSecondsRealtime(.41f);
        Check(Game.player.currentHealth == before, "Moving sideways outside the marked barrage strip avoids damage");
        Move(encounter.playerStart.position);
        yield return new WaitForSecondsRealtime(.18f);
        before = Game.player.currentHealth; attack = encounter.Pool.NextAttack();
        encounter.Pool.Danger(ground, 3, .4f, 18, attack, true); yield return new WaitForSecondsRealtime(.5f);
        Check(Game.player.currentHealth == before-18, "A grounded player is hit once by a passing shockwave");
        Move(encounter.playerStart.position); yield return new WaitForSecondsRealtime(.15f); Keys(Key.Space); yield return new WaitForSecondsRealtime(.18f); Keys();
        before = Game.player.currentHealth; encounter.Pool.Danger(ground, 3, .25f, 18, encounter.Pool.NextAttack(), true); yield return new WaitForSecondsRealtime(.3f);
        Check(Game.player.currentHealth == before, "Real Rigidbody jumping clears the low shockwave collision band");
        balance = Game.Progress.gold; FinishBossForValidation(encounter.Health); Game.player.TakeDamage(100000); yield return null; yield return null;
        Check(encounter.State == BossEncounterState.Failed && Game.State == ExpeditionState.Dead && Game.Progress.gold == balance
            && Game.RunGold == 0 && !Game.returnPortal.activeSelf, "Same-frame player and boss death resolves as failure without a victory payout");
        Game.ReturnToHub();
        yield return PrepareBoss(BossKind.Bombardier);
        encounter = Game.generator.Boss; encounter.BeginIntro(); yield return new WaitForSecondsRealtime(1);
        Game.ReturnToHub(); yield return null;
        Check(!Game.CinematicActive && Game.State == ExpeditionState.Hub && encounter.Actor == null && Time.timeScale == 1 && Game.weapons.GetCurrentWeapon().GetComponentsInChildren<Renderer>().Any(r => r.enabled), "Returning to hub during a cinematic restores camera, gun, time and control");
        Game.ui.ShowResetConfirmation(); Game.ui.ActionButtons[0].onClick.Invoke();
        yield return TestFixedBossAtDepthOne();
        yield return TestTenBossExpedition();
    }

    IEnumerator TestFixedBossAtDepthOne()
    {
        var randomState = UnityEngine.Random.state;
        UnityEngine.Random.InitState(2205);
        try
        {
            yield return PrepareBossArena(0);
            var abandoned = Game.generator.Boss;
            abandoned.BeginIntro();
            yield return new WaitForSecondsRealtime(.1f);
            Game.ReturnToHub();
            Check(Game.Progress.seenBosses == 0 && ProgressionSave.Load().seenBosses == 0,
                "Leaving the entrance cinematic before combat leaves the encounter history empty");

            var seeds = new System.Collections.Generic.HashSet<int>();
            for (int run = 0; run < 3; run++)
            {
                yield return PrepareBossArena(0, run == 1 ? BossKind.Enforcer : null);
                seeds.Add(Game.CurrentSeed);
                var encounter = Game.generator.Boss;
                Check(Game.Depth == 1 && Game.Progress.completedRuns == 0 && encounter.CanEnter && encounter.kind == BossKind.Mimic,
                    "Ordinary expedition " + (run + 1) + " always reaches the Mimic at depth one");
                encounter.BeginIntro();
                encounter.CompleteIntro();
                Check(encounter.State == BossEncounterState.Fighting && encounter.SpawnCount == 1,
                    "Ordinary expedition " + (run + 1) + " starts its chosen boss without a test override");
                Game.ReturnToHub();

                if (run == 0)
                {
                    int expected = DungeonLayout.BossBit(BossKind.Mimic);
                    SceneManager.LoadScene("HubDungeon");
                    yield return new WaitForSecondsRealtime(.85f);
                    Pair();
                    Check(Game.Progress.seenBosses == expected && Game.Progress.lastBoss == expected,
                        "The recorded Mimic encounter survives scene reload even without a victory");
                }
            }
            Check(seeds.Count == 3, "Depth-one retries use different map seeds with the same boss");
            Game.ui.ShowResetConfirmation(); Game.ui.ActionButtons[0].onClick.Invoke();
            Check(Game.Progress.seenBosses == 0 && ProgressionSave.Load().lastBoss == 0,
                "Starting a new game clears the boss encounter history");
        }
        finally { UnityEngine.Random.state = randomState; }
    }
    void CheckBossWeaponGrip(BossBrain boss, string moment)
    {
        var weapon = boss.weapon;
        var grip = weapon.transform.parent;
        var gun = weapon.transform.Find("AssetGun").gameObject;
        var vertices = RogueWeaponAssets.Vertices(gun, weapon.transform);
        var handle = weapon.transform.InverseTransformPoint(grip.position);
        Check(grip.parent.name == "handslot.r" && Vector3.Distance(grip.position, grip.parent.position) < .001f
            && vertices.Min(vertex => Vector3.Distance(vertex, handle)) < .04f,
            boss.Encounter.kind + " keeps the model's handle at the right hand " + moment);
        Vector3 tip = RogueWeaponAssets.TipAlong(gun, weapon.transform, Vector3.forward);
        Check(Vector3.Distance(weapon.muzzlePoint.position, weapon.transform.TransformPoint(tip)) < .02f
            && weapon.muzzleFlashLight.transform.IsChildOf(weapon.muzzlePoint),
            boss.Encounter.kind + " keeps its muzzle and flash on the barrel " + moment);
    }

    void CaptureBossWeaponGrip(BossBrain boss)
    {
        var camera = Game.player.playerCamera;
        var position = camera.position;
        var rotation = camera.rotation;
        var lens = camera.GetComponent<Camera>();
        float fov = lens.fieldOfView;
        var actor = boss.transform;
        Vector3 view = actor.position + actor.right * 3.2f + actor.forward * 4.6f + Vector3.up * 2.05f;
        Vector3 focus = actor.position + Vector3.up * 1.65f;
        camera.SetPositionAndRotation(view, Quaternion.LookRotation(focus - view));
        lens.fieldOfView = 41;
        Capture("boss-grip-" + boss.Encounter.kind.ToString().ToLowerInvariant(), 960, 660);
        camera.SetPositionAndRotation(position, rotation);
        lens.fieldOfView = fov;
    }

    readonly System.Collections.Generic.HashSet<string> bossCaptures = new System.Collections.Generic.HashSet<string>();
    void CaptureOnce(string kind, int pattern) { string key = kind + "-pattern-" + pattern; if (bossCaptures.Add(key)) Capture("boss-" + key); }
}
