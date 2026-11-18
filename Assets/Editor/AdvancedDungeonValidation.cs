using System;
using System.IO;
using System.Linq;
using System.Collections;
using System.Collections.Generic;
using FPSGame;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

// 여러 지도와 실제 플레이에서 이동, 전술, 진행 초기화를 점검
public static class AdvancedDungeonValidation
{
    static bool oldEnabled; static EnterPlayModeOptions oldOptions; static double deadline;
    public static readonly List<string> Checks = new List<string>();
    public static void Run()
    {
        Directory.CreateDirectory("Validation");
        Checks.Clear();
        var signatures = new HashSet<string>();
        for (int seed = 1; seed <= 400; seed++)
        {
            var plan = DungeonLayout.Create(seed); var nodes = plan.nodes; var links = nodes.Select(n => n.neighbors).ToArray();
            if (nodes.Select(n => n.cell).Distinct().Count() != nodes.Length || nodes.Any(n => n.neighbors.Any(i => DungeonLayout.Manhattan(n.cell, nodes[i].cell) != 1))) throw new Exception("Overlapping or nonadjacent map at seed " + seed);
            if (Enumerable.Range(0, nodes.Length).Any(i => DungeonLayout.Route(links, 0, i).Length == 0)) throw new Exception("Disconnected map " + seed);
            if (nodes.Sum(n => n.neighbors.Length) / 2 < nodes.Length || !nodes.Any(n => n.neighbors.Length >= 3)) throw new Exception("Missing cycle or branch " + seed);
            var route = DungeonLayout.Route(links, 0, nodes.Length - 1);
            if (!route.Any(i => nodes[i].template == RoomTemplate.Gallery) || !route.Any(i => nodes[i].template == RoomTemplate.WideHall)) throw new Exception("Main route lacks room variety " + seed);
            if (nodes.Count(n => n.template == RoomTemplate.Treasury) != 1 || nodes.Last().neighbors.Length != 1) throw new Exception("Invalid reward/exit " + seed);
            signatures.Add(plan.Signature);
        }
        Checks.Add("PASS: 400 seeds produce connected, non-overlapping cardinal room graphs");
        Checks.Add("PASS: All sampled maps contain a branch, a loop, one reward room and a reachable exit");
        Checks.Add("PASS: Every main route includes a wide hall and a two-floor gallery");
        if (signatures.Count < 380) throw new Exception("Insufficient map variation");
        Checks.Add("PASS: At least 380 distinct maps occur across 400 seeds");
        ProgressionSave.PathOverride = Path.GetFullPath("Validation/test-progress.json");
        foreach (string suffix in new[] { "", ".bak", ".tmp" }) if (File.Exists(ProgressionSave.FilePath + suffix)) File.Delete(ProgressionSave.FilePath + suffix);
        EditorSceneManager.OpenScene(RogueliteBuilder.ScenePath);
        oldEnabled = EditorSettings.enterPlayModeOptionsEnabled; oldOptions = EditorSettings.enterPlayModeOptions;
        EditorSettings.enterPlayModeOptionsEnabled = true; EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload;
        deadline = EditorApplication.timeSinceStartup + 600;
        EditorApplication.update += Watch; EditorApplication.playModeStateChanged += Entered; EditorApplication.isPlaying = true;
    }
    static void Watch() { if (EditorApplication.timeSinceStartup > deadline) Finish(false, "Advanced validation timeout"); }
    static void Entered(PlayModeStateChange state)
    {
        if (state != PlayModeStateChange.EnteredPlayMode) return;
        EditorApplication.playModeStateChanged -= Entered;
        new GameObject("Advanced Dungeon Test Runner").AddComponent<AdvancedDungeonTestRunner>().Begin();
    }
    public static void Finish(bool ok, string report)
    {
        Time.timeScale = 1; ProgressionSave.PathOverride = null;
        File.WriteAllText("Validation/advanced-results.txt", string.Join("\n", Checks) + "\n" + report);
        Debug.Log((ok ? "ADVANCED_VALIDATION_OK" : "ADVANCED_VALIDATION_FAILED") + "\n" + report);
        EditorApplication.update -= Watch; EditorApplication.isPlaying = false;
        EditorSettings.enterPlayModeOptionsEnabled = oldEnabled; EditorSettings.enterPlayModeOptions = oldOptions;
        EditorApplication.delayCall += () => EditorApplication.Exit(ok ? 0 : 1);
    }
}

public partial class AdvancedDungeonTestRunner : MonoBehaviour
{
    readonly List<string> errors = new List<string>();
    Keyboard keyboard; Mouse mouse;
    InputSettings.BackgroundBehavior oldBackground;
    InputSettings.EditorInputBehaviorInPlayMode oldEditorInput;
    bool oldRun;
    RogueliteGame Game => RogueliteGame.Instance;
    public void Begin()
    {
        DontDestroyOnLoad(gameObject); Application.logMessageReceived += Log;
        oldBackground = InputSystem.settings.backgroundBehavior; oldEditorInput = InputSystem.settings.editorInputBehaviorInPlayMode; oldRun = Application.runInBackground;
        InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView; Application.runInBackground = true;
        StartCoroutine(Guard(Test()));
    }
    void Log(string m, string stack, LogType type) { if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) errors.Add(m + "\n" + stack); }
    void Check(bool value, string message) { if (!value) throw new Exception("FAIL: " + message); AdvancedDungeonValidation.Checks.Add("PASS: " + message); }
    IEnumerator Guard(IEnumerator test)
    {
        var stack = new Stack<IEnumerator>(); stack.Push(test);
        while (stack.Count > 0)
        {
            object item;
            try { var current = stack.Peek(); if (!current.MoveNext()) { stack.Pop(); continue; } item = current.Current; }
            catch (Exception error) { Complete(false, error.ToString()); yield break; }
            if (item is IEnumerator nested) { stack.Push(nested); continue; }
            yield return item;
        }
        Complete(errors.Count == 0, "");
    }
    void Complete(bool ok, string extra)
    {
        Application.logMessageReceived -= Log;
        foreach (var device in new InputDevice[] { keyboard, mouse }) if (device != null && device.added) InputSystem.RemoveDevice(device);
        InputSystem.settings.backgroundBehavior = oldBackground; InputSystem.settings.editorInputBehaviorInPlayMode = oldEditorInput; Application.runInBackground = oldRun;
        AdvancedDungeonValidation.Finish(ok, extra + "\nRuntime errors: " + errors.Count + "\n" + string.Join("\n", errors));
    }
    void Keys(params Key[] keys) { keyboard.MakeCurrent(); InputSystem.QueueStateEvent(keyboard, new KeyboardState(keys)); }
    void Mouse(bool fire, Vector2 delta = default) { mouse.MakeCurrent(); InputSystem.QueueStateEvent(mouse, new MouseState { buttons = (ushort)(fire ? 1 : 0), delta = delta }); }
    void Pair()
    {
        var input = Game.player.GetComponent<PlayerInput>(); input.enabled = false;
        if (keyboard == null) keyboard = InputSystem.AddDevice<Keyboard>("AdvancedKeyboard");
        if (mouse == null) mouse = InputSystem.AddDevice<Mouse>("AdvancedMouse");
        keyboard.MakeCurrent(); mouse.MakeCurrent(); input.enabled = true; input.neverAutoSwitchControlSchemes = true; input.SwitchCurrentControlScheme("Keyboard&Mouse", keyboard, mouse);
    }
    void Move(Vector3 p, float yaw = 0) { Keys(); Mouse(false); Game.player.ResetForExpedition(p, yaw); }
    EnemyAI[] AllEnemies => Object.FindObjectsByType<EnemyAI>(FindObjectsSortMode.None).Where(e => !e.IsDead).ToArray();
    EnemyAI[] Enemies => AllEnemies.Where(e => e.Encounter == null || (Game.ActiveRoomIndex >= 0 && e.Encounter == Game.rooms[Game.ActiveRoomIndex])).ToArray();
    void Freeze() { foreach (var e in AllEnemies) { e.SetSimulationActive(true); e.enabled = false; var agent = e.GetComponent<NavMeshAgent>(); if (agent.isOnNavMesh) agent.isStopped = true; } }
    void Kill() { foreach (var e in Enemies) e.TakeDamage(10000); }
    IEnumerator WaitGenerated()
    {
        float limit = Time.realtimeSinceStartup + 45;
        while (Game.Generating && Time.realtimeSinceStartup < limit) yield return null;
    }
    IEnumerator Enter(int index)
    {
        Move(Game.rooms[index].walkPoint.position + Vector3.up * .04f);
        yield return new WaitForSecondsRealtime(.15f); Game.EnterRoom(index); Freeze();
    }
    void CheckEntrySpawns()
    {
        foreach (var room in Game.rooms.Where(r => !r.rewardRoom))
            foreach (int neighbor in room.connections)
            {
                var identities = room.Residents.Select(e => e.GetInstanceID()).OrderBy(i => i).ToArray();
                Vector3 outward = (Game.rooms[neighbor].transform.position - room.transform.position).normalized;
                float half = Mathf.Abs(outward.x) > .5f ? room.roomSize.x / 2 : room.roomSize.y / 2;
                Move(room.transform.position + outward * (half - 3) + Vector3.up * .06f, Quaternion.LookRotation(-outward).eulerAngles.y);
                room.Begin(Game); Freeze();
                if (room.AliveCount != room.tacticalSpawns.Count(s => s.minimumRank <= Game.Rank) || room.Residents.Any(e => Vector2.Distance(new Vector2(e.transform.position.x, e.transform.position.z), new Vector2(Game.player.transform.position.x, Game.player.transform.position.z)) < 8.9f)
                    || !identities.SequenceEqual(room.Residents.Select(e => e.GetInstanceID()).OrderBy(i => i)))
                    throw new Exception("Unsafe or recreated resident at seed " + Game.CurrentSeed + " room " + room.roomIndex + " entry " + neighbor);
            }
        Check(true, "Every combat-room entrance keeps the same preplaced enemies with safe spacing at seed " + Game.CurrentSeed);
    }

    IEnumerator TestMobility()
    {
        var player = Game.player; var capsule = player.GetComponent<CapsuleCollider>(); var body = player.GetComponent<Rigidbody>();
        Vector3 original = player.transform.position; float originalYaw = player.transform.eulerAngles.y;
        Vector3 lane = new Vector3(700, .06f, -100);
        var floor = GameObject.CreatePrimitive(PrimitiveType.Cube); floor.name = "Mobility Test Floor";
        floor.transform.position = lane + new Vector3(0, -.31f, 0); floor.transform.localScale = new Vector3(80, .5f, 240);
        Move(lane); yield return new WaitForSecondsRealtime(.2f);
        float standingHeight = capsule.height, standingEye = player.playerCamera.localPosition.y, foot = capsule.bounds.min.y;
        Keys(Key.C); yield return new WaitForSecondsRealtime(.3f);
        Check(player.IsCrouching && capsule.height < standingHeight - .5f && player.playerCamera.localPosition.y < standingEye - .6f, "C key lowers the real capsule and first-person camera");
        Check(Mathf.Abs(capsule.bounds.min.y - foot) < .08f, "Crouching preserves the player's feet on the floor");
        Check(!Physics.Raycast(player.transform.position + new Vector3(-3, 1.7f, 0), Vector3.right, out _, 6, ~0, QueryTriggerInteraction.Ignore)
            && Physics.Raycast(player.transform.position + new Vector3(-3, .65f, 0), Vector3.right, out var lowHit, 6, ~0, QueryTriggerInteraction.Ignore) && lowHit.rigidbody == body, "Crouched collision avoids a high shot while retaining a lower hitbox");
        Keys(Key.C, Key.W, Key.LeftShift); yield return new WaitForSecondsRealtime(.6f);
        Check(!player.IsSprinting && new Vector2(body.linearVelocity.x, body.linearVelocity.z).magnitude <= player.crouchSpeed + .2f && player.CurrentStamina > 99, "Crouch movement is slower and cannot sprint or drain stamina");
        var roof = GameObject.CreatePrimitive(PrimitiveType.Cube); roof.name = "Low Ceiling Test";
        roof.transform.position = player.transform.position + Vector3.up * 1.5f; roof.transform.localScale = new Vector3(4, .3f, 4); Physics.SyncTransforms();
        Keys(); yield return new WaitForSecondsRealtime(.25f);
        Check(player.IsCrouching && capsule.bounds.max.y <= roof.GetComponent<Collider>().bounds.min.y + .02f, "Releasing crouch under a low ceiling cannot force the player upright");
        Keys(Key.W); yield return new WaitForSecondsRealtime(1.2f); Keys();
        Check(!player.IsCrouching, "Player stands naturally after moving clear of the low ceiling");
        Object.Destroy(roof); yield return null;

        Move(lane); yield return new WaitForSecondsRealtime(.2f);
        Keys(Key.LeftShift); yield return new WaitForSecondsRealtime(.4f);
        Check(player.CurrentStamina > 99 && !player.IsSprinting, "Holding Shift while stationary does not consume stamina");
        Keys(Key.LeftShift, Key.W); yield return new WaitForSecondsRealtime(1);
        Check(player.IsSprinting && body.linearVelocity.z > player.walkSpeed + 2 && player.CurrentStamina > 79 && player.CurrentStamina < 85, "Running through the Input System consumes stamina at its configured rate");
        yield return new WaitForSecondsRealtime(5);
        Check(player.CurrentStamina < 1 && !player.IsSprinting && body.linearVelocity.z <= player.walkSpeed + .3f, "Exhaustion drops running to walking without speed flicker");
        Keys(); yield return new WaitForSecondsRealtime(.45f);
        Check(player.CurrentStamina < 1, "Stamina does not regenerate immediately after exhaustion");
        yield return new WaitForSecondsRealtime(1.2f);
        Check(player.CurrentStamina > 8 && player.CurrentStamina < 40, "Stamina recovers after its rest delay");

        Move(lane); yield return new WaitForSecondsRealtime(.2f);
        Keys(Key.W, Key.LeftAlt); yield return new WaitForSecondsRealtime(.1f);
        Check(player.IsDodging && capsule.height < standingHeight - .7f && Mathf.Abs(player.CurrentStamina - 65) < .5f, "Alt starts a low directional dodge and consumes exactly 35 stamina");
        var weapon = Game.weapons.GetCurrentWeapon(); int clip = weapon.currentClip;
        Check(!weapon.Fire() && weapon.currentClip == clip, "The weapon cannot fire during an active dodge");
        yield return new WaitForSecondsRealtime(.5f);
        Check(!player.IsDodging && player.transform.position.z - lane.z > 3.8f && player.transform.position.z - lane.z < 6.5f, "A dodge travels a short distance then returns to normal movement");
        Check(Mathf.Abs(player.CurrentStamina - 65) < .5f, "Holding Alt does not automatically repeat dodge or spend more stamina");
        Keys(); yield return new WaitForSecondsRealtime(.04f); Keys(Key.LeftAlt); yield return new WaitForSecondsRealtime(.08f);
        Check(!player.IsDodging && Mathf.Abs(player.CurrentStamina - 65) < .5f, "Recovery time blocks an immediate second dodge");

        Move(lane); yield return new WaitForSecondsRealtime(.2f); Keys(Key.D, Key.LeftAlt); yield return new WaitForSecondsRealtime(.22f);
        Check(player.IsDodging && player.transform.position.x - lane.x > 1.8f && Mathf.Abs(player.transform.position.z - lane.z) < .2f, "Directional input makes dodge move sideways instead of always forward");
        Keys(Key.D, Key.LeftAlt, Key.Space); yield return new WaitForSecondsRealtime(.08f);
        Check(player.transform.position.y < lane.y + .12f, "Jump input cannot stack an airborne launch onto a dodge");

        Move(lane); yield return new WaitForSecondsRealtime(.2f);
        var wall = GameObject.CreatePrimitive(PrimitiveType.Cube); wall.name = "Dodge Wall Test";
        wall.transform.position = lane + new Vector3(0, 1.5f, 2); wall.transform.localScale = new Vector3(4, 3, .12f); Physics.SyncTransforms();
        Keys(Key.W, Key.LeftAlt); yield return new WaitForSecondsRealtime(.4f);
        Check(!player.IsDodging && capsule.bounds.max.z <= wall.GetComponent<Collider>().bounds.min.z + .04f, "Dodge stops at a thin wall instead of tunneling through it");
        Object.Destroy(wall); yield return null;

        Move(lane); yield return new WaitForSecondsRealtime(.2f);
        for (int i = 0; i < 2; i++) { Keys(Key.LeftAlt); yield return new WaitForSecondsRealtime(.1f); Keys(); yield return new WaitForSecondsRealtime(1.1f); }
        Keys(Key.LeftAlt); yield return new WaitForSecondsRealtime(.08f);
        Check(!player.IsDodging && player.CurrentStamina < player.dodgeStaminaCost, "Insufficient stamina prevents another dodge even after recovery");

        Keys(); float beforePickup = player.CurrentStamina;
        player.currentHealth = player.maxHealth - 30; weapon.currentReserve = 0;
        var pickupPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/SupplyPickup.prefab");
        var supply = Object.Instantiate(pickupPrefab, player.transform.position + Vector3.up * .7f, Quaternion.identity);
        yield return new WaitForSecondsRealtime(.12f);
        Check(supply == null && player.CurrentStamina >= beforePickup + 34.9f, "Touching a real supply cube immediately restores 35 stamina");
        Check(player.currentHealth >= player.maxHealth - 15.1f && weapon.currentReserve > 0, "The same cube retains its health and ammunition recovery");
        supply = Object.Instantiate(pickupPrefab, player.transform.position + Vector3.up * .7f, Quaternion.identity);
        yield return new WaitForSecondsRealtime(.12f);
        Check(supply == null && player.CurrentStamina == player.maxStamina, "Supply cube stamina recovery is capped at the player's maximum");

        Move(lane); yield return new WaitForSecondsRealtime(.2f); Keys(Key.LeftAlt); yield return new WaitForSecondsRealtime(.1f);
        Game.ui.ShowPause(); Vector3 pausedPosition = player.transform.position; float pausedStamina = player.CurrentStamina;
        Keys(); yield return new WaitForSecondsRealtime(1.5f);
        Check(!player.IsDodging && Vector3.Distance(player.transform.position, pausedPosition) < .02f && Mathf.Abs(player.CurrentStamina - pausedStamina) < .01f, "Opening a menu cancels dodge and freezes stamina and movement");
        Game.CloseOverlay(); yield return new WaitForSecondsRealtime(.1f);
        Check(!player.IsDodging, "Closing a menu does not resume stale dodge input");

        Move(lane); yield return new WaitForSecondsRealtime(.2f); Keys(Key.LeftCtrl); yield return new WaitForSecondsRealtime(.2f);
        Check(player.IsCrouching, "Ctrl also reaches the crouch callback");
        Move(lane); yield return new WaitForSecondsRealtime(.2f);
        Check(!player.IsCrouching && !player.IsDodging && capsule.height == standingHeight && player.CurrentStamina == player.maxStamina, "Respawn resets posture, cooldown and stamina");
        Keys(Key.Space); yield return new WaitForSecondsRealtime(.12f); float upward = body.linearVelocity.y;
        Check(upward > 2 && player.transform.position.y > lane.y + .2f, "Normal grounded jumping still works after crouch and dodge changes");
        Keys(); yield return new WaitForSecondsRealtime(.04f); Keys(Key.Space); yield return new WaitForSecondsRealtime(.08f);
        Check(body.linearVelocity.y < upward, "Pressing jump again in the air does not create a double jump");
        Move(original, originalYaw); Object.Destroy(floor); yield return null;
    }

    [Serializable]
    class SimulationProfile
    {
        public int seed, totalEnemies, activeEnemiesNearEntry, sleepingEnemiesNearEntry;
        public float fullSimulationUpdatesPerFrame, regionalSimulationUpdatesPerFrame;
        public bool sleepingActorsKeepRenderersAndColliders, sleepingActorsRemainStationary, wakeKeepsIdentityAndPosition;
    }

    IEnumerator TestEnemySimulation()
    {
        var player = Game.player; Vector3 original = player.transform.position; float originalYaw = player.transform.eulerAngles.y, normalHealth = player.maxHealth;
        player.maxHealth = 1000; Move(original, originalYaw);
        Game.manageEnemySimulation = false;
        var all = AllEnemies;
        foreach (var enemy in all) { enemy.SetSimulationActive(true); enemy.enabled = true; }
        yield return null;
        int before = all.Sum(e => e.SimulationTicks);
        for (int i = 0; i < 30; i++) yield return null;
        float baseline = (all.Sum(e => e.SimulationTicks) - before) / 30f;
        Game.RefreshEnemySimulation();
        int active = all.Count(e => e.SimulationActive);
        Check(active > 0 && active < all.Length, "Regional simulation keeps nearby enemies active and sleeps distant rooms");
        var distantRoom = Game.rooms.Where(r => r.AliveCount > 0 && !r.Started).OrderByDescending(r => r.DistanceFrom(player.transform.position)).First();
        var sleeper = distantRoom.Residents.First(); Vector3 sleepingPosition = sleeper.transform.position;
        int sleepingTicks = sleeper.SimulationTicks, sleepingSightChecks = sleeper.SightChecks;
        bool dormantComponents = !sleeper.enabled && !sleeper.GetComponent<NavMeshAgent>().enabled && !sleeper.GetComponent<DungeonEnemyVisual>().enabled
            && !sleeper.enemyWeapon.enabled && sleeper.GetComponentsInChildren<Animator>().All(a => !a.enabled);
        Check(dormantComponents && sleeper.GetComponent<Collider>().enabled && sleeper.GetComponentsInChildren<Renderer>().Any(r => r.enabled), "Sleeping pauses AI, navigation, animation and weapon updates while retaining the visible hittable enemy");
        before = all.Sum(e => e.SimulationTicks);
        for (int i = 0; i < 30; i++) yield return null;
        float regional = (all.Sum(e => e.SimulationTicks) - before) / 30f;
        bool stationary = sleeper.SimulationTicks == sleepingTicks && sleeper.SightChecks == sleepingSightChecks && Vector3.Distance(sleeper.transform.position, sleepingPosition) < .01f;
        Check(stationary, "Sleeping enemies perform no AI ticks, sight queries or patrol movement");
        Check(regional < baseline * .8f, "Measured enemy Update calls per frame decrease with regional simulation");
        sleeper.TakeDamage(1);
        Check(sleeper.SimulationActive && sleeper.enabled && sleeper.GetComponent<NavMeshAgent>().enabled && sleeper.IsAlerted, "Damaging a sleeping enemy wakes it immediately so it can react");
        var identities = distantRoom.Residents.Select(e => e.GetInstanceID()).ToArray();
        var positions = distantRoom.Residents.Select(e => e.transform.position).ToArray();
        var entrance = distantRoom.entrances[0]; Move(entrance.position - entrance.forward * 12, entrance.eulerAngles.y);
        Game.RefreshEnemySimulation();
        bool same = identities.SequenceEqual(distantRoom.Residents.Select(e => e.GetInstanceID())) && distantRoom.Residents.Select((e, i) => Vector3.Distance(e.transform.position, positions[i])).All(d => d < .03f);
        Check(!distantRoom.Started && distantRoom.Residents.All(e => e.SimulationActive) && same, "Approaching from the corridor wakes the existing enemies before entry without spawning or teleporting them");
        var profile = new SimulationProfile { seed = Game.CurrentSeed, totalEnemies = all.Length, activeEnemiesNearEntry = active,
            sleepingEnemiesNearEntry = all.Length - active, fullSimulationUpdatesPerFrame = baseline, regionalSimulationUpdatesPerFrame = regional,
            sleepingActorsKeepRenderersAndColliders = dormantComponents, sleepingActorsRemainStationary = stationary, wakeKeepsIdentityAndPosition = same };
        File.WriteAllText("Validation/performance-results.json", JsonUtility.ToJson(profile, true));
        player.maxHealth = normalHealth; Move(original, originalYaw); Freeze();
    }
    IEnumerator Test()
    {
        yield return new WaitForSecondsRealtime(1); Pair(); yield return new WaitForSecondsRealtime(.2f);
        Check(Game.State == ExpeditionState.Hub && Game.Progress.gold == 100, "Fresh v1.4 starts at the hub with 100 gold");
        Game.AddGold(700); Game.BuyWeapon(1); Game.BuyUpgrade(0); Game.BuyUpgrade(1);
        int balance = Game.Progress.gold;
        Game.ui.ShowPause(); Game.ui.ActionButtons[2].onClick.Invoke();
        Check(Game.ui.OpenPanel == "reset" && Game.Progress.gold == balance, "New game first opens an explicit reset choice without changing data");
        yield return null; Capture("new-game-confirm"); Game.ui.ActionButtons[1].onClick.Invoke();
        Check(Game.Progress.gold == balance && Game.Progress.healthLevel == 1, "Canceling new game preserves progression");
        Game.ui.ShowResetConfirmation(); Game.ui.ActionButtons[0].onClick.Invoke();
        Check(Game.Progress.gold == 100 && Game.Progress.ownedWeapons.SequenceEqual(new[] { true, false, false, false }), "Confirmed new game resets money and weapon unlocks");
        Check(Game.Progress.healthLevel == 0 && Game.Progress.damageLevel == 0 && Game.player.maxHealth == 100 && Game.weapons.GetCurrentWeapon() == Game.weapons.weapons[0], "New game removes upgrades and equips the pistol");
        Check(ProgressionSave.Load().gold == 100 && JsonUtility.FromJson<ProgressionData>(File.ReadAllText(ProgressionSave.FilePath + ".bak")).healthLevel == 0, "Both primary save and backup use the new-game state");
        Game.AddGold(1000); for (int i = 1; i < 4; i++) Game.BuyWeapon(i); for (int i = 0; i < 3; i++) Game.BuyUpgrade(i); Game.weapons.EquipImmediately(0);
        Capture("hub-v1.3");
        Game.SeedOverride = 101; Game.BeginExpedition(); yield return WaitGenerated();
        Check(Game.IsPlaying && !Game.Generating, "A complete procedural dungeon is built at the entrance");
        Check(Game.generator.NavigationVerified, "All room connections and upper spawn positions pass NavMesh path checks");
        Check(Game.rooms.Length >= 8 && Game.rooms.Length <= 10 && Game.rooms.Count(r => r.rewardRoom) == 1, "Dungeon contains 8 to 10 rooms including the antechamber and boss arena");
        Check(Game.rooms.Any(r => r.roomSize.x >= 40) && Game.rooms.Any(r => r.template == RoomTemplate.Gallery), "Wide halls and a two-floor gallery are present");
        Check(Enemies.Length == 3 && Enemies.All(e => Vector2.Distance(new Vector2(e.transform.position.x, e.transform.position.z), new Vector2(Game.player.transform.position.x, Game.player.transform.position.z)) >= 8.9f), "Depth one starts with three enemies away from the entry position");
        Freeze(); yield return null;
        Check(Game.rooms.All(r => r.Populated) && Game.rooms.Where(r => !r.rewardRoom).All(r => r.AliveCount == r.tacticalSpawns.Count(s => s.minimumRank <= Game.Rank)), "All rooms already contain their enemies before the player visits them");
        var residentsBefore = Game.rooms.ToDictionary(r => r.roomIndex, r => r.Residents.Select(e => e.GetInstanceID()).OrderBy(i => i).ToArray());
        Check(Enemies.All(e => e.transform.Find("Spawn Notice") == null) && !Object.FindObjectsByType<TMPro.TextMeshProUGUI>(FindObjectsSortMode.None).Any(t => t.text.Contains("전투 준비")), "No spawn countdown, ring or room preparation message is created");
        Check(Enemies.All(e => e.ShotsFired == 0) && Object.FindObjectsByType<Projectile>(FindObjectsSortMode.None).Length == 0, "Enemies cannot shoot on their creation frame before acquiring and aiming");
        Capture("encounter-entry");
        yield return TestEnemySimulation();
        yield return TestMobility();
        var futureRoom = Game.rooms.First(r => r.roomIndex != 0 && !r.rewardRoom);
        var patrol = futureRoom.Residents.First(e => e.role != EnemyRole.Sniper);
        Vector3 patrolStart = patrol.transform.position; patrol.enabled = true;
        yield return new WaitForSecondsRealtime(2);
        Check(!futureRoom.Started && !patrol.IsAlerted && patrol.ShotsFired == 0 && Vector3.Distance(patrolStart, patrol.transform.position) > .5f, "Unvisited enemies patrol instead of spawning or freezing when the player arrives");
        Freeze();
        Check(Game.weapons.weapons.All(w => w.transform.Find("AssetGun") != null), "Existing gun assets remain attached to all four player weapons");
        string firstSignature = Game.generator.Layout.Signature;
        File.WriteAllText("Validation/layout-seed-101.json", JsonUtility.ToJson(Game.generator.Layout, true));
        yield return null; Capture("entry-map");
        var target = Enemies.First(); var agentTarget = target.GetComponent<NavMeshAgent>();
        agentTarget.Warp(Game.rooms[0].transform.position + new Vector3(0, 0, 3));
        Move(Game.rooms[0].transform.position + new Vector3(0, .06f, -5));
        float pitch = Quaternion.LookRotation(target.transform.position + Vector3.up - Game.player.playerCamera.position).eulerAngles.x; if (pitch > 180) pitch -= 360;
        Mouse(false, new Vector2(0, -pitch / Game.player.mouseSensitivity)); yield return new WaitForSecondsRealtime(.1f);
        balance = Game.Progress.gold; Mouse(true); yield return new WaitForSecondsRealtime(.7f); Mouse(false);
        Check(target.IsDead && Game.Progress.gold > balance, "Actual mouse fire kills an enemy and preserves gold");
        Kill(); Check(Game.rooms[0].Cleared && Game.rooms[0].gates.All(g => !g.activeSelf), "Clearing a generated room opens its connected doors");
        int gallery = Array.FindIndex(Game.rooms, r => r.template == RoomTemplate.Gallery);
        var graph = Game.generator.Layout.nodes.Select(n => n.neighbors).ToArray();
        foreach (int next in DungeonLayout.Route(graph, 0, gallery).Skip(1)) { yield return Enter(next); if (next != gallery) Kill(); }
        var galleryRoom = Game.rooms[gallery];
        Check(Game.ActiveRoomIndex == gallery, "Generated connections allow progression into the two-floor gallery");
        Check(residentsBefore[gallery].SequenceEqual(galleryRoom.Residents.Select(e => e.GetInstanceID()).OrderBy(i => i)), "Entering the gallery starts the encounter without creating or replacing enemies");
        Check(Enemies.Length == 6, "Depth-one gallery uses six enemies instead of four");
        var snipers = Enemies.Where(e => e.role == EnemyRole.Sniper).ToArray();
        Check(snipers.Length == 2 && snipers.All(e => e.transform.position.y > 3.3f), "Two snipers spawn on the upper balcony");
        Move(galleryRoom.transform.position + new Vector3(0, .06f, -12)); yield return new WaitForSecondsRealtime(.2f); Capture("gallery-ground");
        Keys(Key.C); yield return new WaitForSecondsRealtime(.3f); Capture("player-crouch");
        Keys(); yield return new WaitForSecondsRealtime(.3f); Keys(Key.D, Key.LeftAlt); yield return new WaitForSecondsRealtime(.12f); Capture("player-dodge");
        Move(galleryRoom.transform.position + new Vector3(0, .06f, -12));
        Move(galleryRoom.transform.position + new Vector3(15, .06f, -9.2f)); yield return new WaitForSecondsRealtime(.2f);
        Keys(Key.W); yield return new WaitForSecondsRealtime(4.2f); Keys(); yield return new WaitForSecondsRealtime(.2f);
        Check(Game.player.transform.position.y > 3.2f, "The actual Rigidbody player can walk up the gallery ramp");
        Move(galleryRoom.transform.position + new Vector3(14, 3.66f, 15), 180);
        Mouse(false, new Vector2(0, -20 / Game.player.mouseSensitivity)); yield return new WaitForSecondsRealtime(.1f); Capture("gallery-balcony");
        Move(galleryRoom.transform.position + new Vector3(0, .06f, -12)); yield return new WaitForSecondsRealtime(.2f);
        var sniper = snipers[0]; sniper.ReceiveAlert(Game.player.transform.position); sniper.enabled = true;
        float deadline = Time.time + 5;
        while (!sniper.IsTelegraphing && Time.time < deadline) yield return null;
        Check(sniper.IsTelegraphing, "Upper sniper displays a warning beam before firing"); Capture("sniper-warning");
        deadline = Time.time + 2;
        while (Object.FindObjectsByType<Projectile>(FindObjectsSortMode.None).Length == 0 && Time.time < deadline) yield return null;
        Check(Object.FindObjectsByType<Projectile>(FindObjectsSortMode.None).Any(p => p.transform.position.y > 3), "Sniper fires a real projectile from the upper floor");
        sniper.enabled = false;
        var blocker = GameObject.CreatePrimitive(PrimitiveType.Cube); blocker.transform.position = galleryRoom.transform.position + new Vector3(0, 4, 5); blocker.transform.localScale = new Vector3(36, 8, .5f); Physics.SyncTransforms();
        sniper.enabled = true; yield return new WaitForSecondsRealtime(3);
        Check(sniper.transform.position.y > 3 && sniper.ChosenDestination.y > 3, "Blocked sniper repositions on its balcony rather than chasing downstairs");
        sniper.enabled = false; Object.Destroy(blocker); yield return new WaitForSecondsRealtime(.1f);
        var skirmisher = Enemies.First(e => e.role == EnemyRole.Skirmisher);
        Move(galleryRoom.transform.position + new Vector3(9, .06f, -8));
        Vector3 initial = skirmisher.transform.position; skirmisher.HearGunfire(Game.player.transform.position); skirmisher.enabled = true;
        bool lateral = false, firedWhileMoving = false; deadline = Time.time + 3.2f;
        while (Time.time < deadline)
        {
            yield return null;
            var velocity = skirmisher.GetComponent<NavMeshAgent>().velocity;
            if (velocity.magnitude > 1 && Mathf.Abs(Vector3.Dot(velocity.normalized, (Game.player.transform.position - skirmisher.transform.position).normalized)) < .75f) lateral = true;
            if (velocity.magnitude > 1 && Object.FindObjectsByType<Projectile>(FindObjectsSortMode.None).Length > 0) firedWhileMoving = true;
        }
        Check(Vector3.Distance(initial, skirmisher.transform.position) > 1 && lateral, "Skirmisher moves sideways around the player");
        Check(firedWhileMoving, "Skirmisher keeps firing while moving"); Capture("skirmisher"); skirmisher.enabled = false;
        var flanker = Enemies.First(e => e.role == EnemyRole.Flanker); initial = flanker.transform.position; flanker.HearGunfire(Game.player.transform.position); flanker.enabled = true; yield return new WaitForSecondsRealtime(1.5f);
        Check(Vector3.Distance(initial, flanker.transform.position) > 1 && Vector3.Distance(flanker.ChosenDestination, Game.player.transform.position) > 3, "Flanker uses a side position rather than targeting the player position directly");
        flanker.enabled = false;
        float normalHealth = Game.player.maxHealth; Game.player.maxHealth = 1000;
        Move(galleryRoom.transform.position + new Vector3(0, .06f, -12));
        int shotsBeforeGroup = Enemies.Sum(e => e.ShotsFired), peakAttacks = 0;
        foreach (var enemy in Enemies) enemy.enabled = true;
        Game.ReportPlayerShot(Game.player.transform.position);
        deadline = Time.time + 8;
        while (Time.time < deadline) { peakAttacks = Mathf.Max(peakAttacks, galleryRoom.ActiveAttackCount); yield return null; }
        Check(peakAttacks > 0 && peakAttacks <= 2 && Enemies.Sum(e => e.ShotsFired) >= shotsBeforeGroup + 4, "Six active enemies coordinate real attacks without exceeding the depth-one attack limit");
        Freeze(); Game.player.maxHealth = normalHealth;
        Move(galleryRoom.transform.position + new Vector3(0, .06f, -12));
        var observer = Object.Instantiate(Game.generator.palette.sniper, galleryRoom.transform.position + new Vector3(0, .05f, -3), Quaternion.identity).GetComponent<EnemyAI>();
        observer.ConfigureTactics(EnemyRole.Sniper, galleryRoom.transform.position, galleryRoom.roomSize, galleryRoom.tacticalSpawns[2].positions);
        yield return new WaitForSecondsRealtime(1.1f);
        Check(!observer.IsAlerted && observer.ShotsFired == 0, "Unaware enemy does not track or shoot a player behind its field of view");
        observer.TakeDamage(1); yield return null;
        Check(observer.IsAlerted && !observer.IsDead && observer.ChosenDestination != Vector3.zero, "A hit immediately alerts an enemy and triggers movement instead of a helpless preparation state");
        Object.Destroy(observer.gameObject); yield return null;
        // 총구 앞의 엄폐물을 무시하고 계속 쏘지 않는지 확인
        var guard = Object.Instantiate(Game.generator.palette.rifleman, galleryRoom.transform.position + new Vector3(0, .05f, -3), Quaternion.Euler(0, 180, 0)).GetComponent<EnemyAI>();
        guard.ConfigureTactics(EnemyRole.Rifleman, galleryRoom.transform.position, galleryRoom.roomSize, galleryRoom.tacticalSpawns[2].positions);
        Move(galleryRoom.transform.position + new Vector3(0, .06f, -12));
        foreach (var projectile in Object.FindObjectsByType<Projectile>(FindObjectsSortMode.None)) Object.Destroy(projectile.gameObject);
        var muzzleCover = GameObject.CreatePrimitive(PrimitiveType.Cube);
        float coverFraction = (guard.enemyWeapon.muzzlePoint.position.z - (galleryRoom.transform.position.z - 5)) / (guard.enemyWeapon.muzzlePoint.position.z - Game.player.AimPoint.z);
        float coverHeight = Mathf.Lerp(guard.enemyWeapon.muzzlePoint.position.y, Game.player.AimPoint.y, Mathf.Clamp01(coverFraction)) + .08f;
        muzzleCover.transform.position = galleryRoom.transform.position + new Vector3(0, coverHeight / 2, -5);
        muzzleCover.transform.localScale = new Vector3(10, coverHeight, .4f); Physics.SyncTransforms();
        guard.HearGunfire(Game.player.transform.position);
        yield return new WaitForSecondsRealtime(4);
        Check(guard.ChosenDestination != Vector3.zero && Vector3.Distance(guard.ChosenDestination, Game.player.transform.position) > 3, "Rifleman selects another position when low cover blocks its muzzle");
        Object.Destroy(muzzleCover); Object.Destroy(guard.gameObject); yield return null;
        guard = Object.Instantiate(Game.generator.palette.rifleman, galleryRoom.transform.position + new Vector3(0, .05f, -3), Quaternion.Euler(0, 180, 0)).GetComponent<EnemyAI>();
        guard.ConfigureTactics(EnemyRole.Rifleman, galleryRoom.transform.position, galleryRoom.roomSize, galleryRoom.tacticalSpawns[2].positions);
        Move(galleryRoom.transform.position + new Vector3(0, .06f, -12));
        int beforeShots = guard.ShotsFired; float healthBefore = Game.player.currentHealth;
        float acquiredAt = Time.time; deadline = Time.time + 2.4f;
        while (guard.ShotsFired == beforeShots && Time.time < deadline) yield return null;
        Check(guard.ShotsFired > beforeShots && Time.time - acquiredAt >= .6f && Time.time - acquiredAt < 2.4f, "New rifleman reacts and shoots after aiming without a three-second preparation phase");
        yield return new WaitForSecondsRealtime(.9f);
        Check(guard.ShotsFired - beforeShots == 2, "Rifleman fires two spaced shots in its burst");
        yield return new WaitForSecondsRealtime(1.7f);
        Check(guard.ShotsFired - beforeShots == 2, "Rifleman rests rather than continually firing after its burst");
        Check(healthBefore - Game.player.currentHealth >= 17.9f, "Two actual rifle projectiles cause at least 18 damage at depth one");
        Object.Destroy(guard.gameObject); Kill(); yield return null;
        int sideRoom = galleryRoom.connections.FirstOrDefault(i => Mathf.Abs(Game.generator.Layout.nodes[i].cell.x - Game.generator.Layout.nodes[gallery].cell.x) == 1);
        if (galleryRoom.connections.Contains(sideRoom) && Game.generator.Layout.nodes[sideRoom].cell.x != Game.generator.Layout.nodes[gallery].cell.x)
        {
            Vector3 outward = (Game.rooms[sideRoom].transform.position - galleryRoom.transform.position).normalized;
            Move(galleryRoom.transform.position + outward * (galleryRoom.roomSize.x / 2 + .5f) + Vector3.up * .06f, Quaternion.LookRotation(-outward).eulerAngles.y);
            yield return new WaitForSecondsRealtime(.15f); Vector3 doorwayStart = Game.player.transform.position;
            Keys(Key.W); yield return new WaitForSecondsRealtime(1.4f); Keys(); yield return new WaitForSecondsRealtime(.1f);
            Check(Vector3.Dot(Game.player.transform.position - doorwayStart, -outward) > 7, "Actual Rigidbody player walks straight through the gallery side doorway without hitting a ramp");
            Capture("gallery-door-clearance");
        }
        balance = Game.Progress.gold; Game.player.TakeDamage(10000);
        Check(Game.State == ExpeditionState.Dead && ProgressionSave.Load().gold == balance, "Death preserves earned currency in the generated dungeon");
        Game.ReturnToHub(false); Check(Game.Progress.healthLevel == 1 && Game.Progress.ownedWeapons.All(x => x), "Returning from death preserves upgrades and equipment");
        Game.SeedOverride = 773; Game.BeginExpedition(); yield return WaitGenerated(); Freeze();
        Check(Game.generator.Layout.Signature != firstSignature && Game.generator.NavigationVerified, "A different seed creates a different navigable dungeon");
        File.WriteAllText("Validation/layout-seed-773.json", JsonUtility.ToJson(Game.generator.Layout, true)); Capture("second-map");
        Kill(); graph = Game.generator.Layout.nodes.Select(n => n.neighbors).ToArray();
        foreach (int next in DungeonLayout.Route(graph, 0, Game.rooms.Length - 1).Skip(1).Where(i => Game.rooms[i].template != RoomTemplate.BossArena)) { yield return Enter(next); Kill(); }
        var encounter = Game.generator.Boss; yield return new WaitForSecondsRealtime(.2f); encounter.BeginIntro(); encounter.CompleteIntro();
        Check(encounter.State == BossEncounterState.Fighting, "The antechamber leads into a boss encounter");
        encounter.Health.TakeDamage(10000); yield return null; yield return null;
        Check(Game.returnPortal.activeSelf, "The exit becomes usable after clearing its encounter through a valid route");
        Move(Game.returnPortal.transform.position - Game.returnPortal.transform.forward * 3 + Vector3.up * .06f, Game.returnPortal.transform.eulerAngles.y); yield return new WaitForSecondsRealtime(.15f);
        Keys(Key.E); yield return new WaitForSecondsRealtime(.1f); Keys(); yield return new WaitForSecondsRealtime(.2f);
        Check(Game.State == ExpeditionState.Hub && Game.Progress.completedRuns == 1, "E at the generated exit completes the expedition");
        balance = Game.Progress.gold; SceneManager.LoadScene("HubDungeon"); yield return new WaitForSecondsRealtime(1); Pair();
        Check(Game.Progress.gold == balance && Game.Progress.healthLevel == 1 && Game.Progress.completedRuns == 1, "Reloading restores permanent progress");
        Game.ui.ShowResetConfirmation(); Game.ui.ActionButtons[0].onClick.Invoke(); SceneManager.LoadScene("HubDungeon"); yield return new WaitForSecondsRealtime(1); Pair();
        Check(Game.Progress.gold == 100 && Game.Progress.healthLevel == 0 && Game.Progress.completedRuns == 0 && !Game.OwnsWeapon(1), "New-game reset remains fresh after reloading");
        foreach (int seed in new[] { 202, 509, 1907, 4096 })
        {
            Game.SeedOverride = seed; Game.BeginExpedition(); yield return WaitGenerated(); Freeze();
            Check(Game.IsPlaying && Game.generator.NavigationVerified, "All door approaches and elevated paths remain clear at seed " + seed);
            CheckEntrySpawns();
            Game.ReturnToHub(false);
        }
        Game.Progress.completedRuns = 4; Game.SeedOverride = 101; Game.BeginExpedition(); yield return WaitGenerated(); Freeze();
        Check(Enemies.Length == 5 && Game.rooms[0].AttackLimit == 3, "Depth five adds two enemies while limiting simultaneous attacks to three");
        Check(Enemies.First(e => e.role == EnemyRole.Rifleman).enemyWeapon.damage > 12, "Higher depth increases enemy damage as well as density");
        Game.ReturnToHub(false); Game.ui.ShowResetConfirmation(); Game.ui.ActionButtons[0].onClick.Invoke();
        yield return TestBossEdition();
        Check(errors.Count == 0, "No runtime errors in reset, generation, elevation, tactics, bosses and save scenarios");
    }

    static void Capture(string name)
    {
        var camera = RogueliteGame.Instance.player.playerCamera.GetComponent<Camera>(); var canvas = Object.FindFirstObjectByType<Canvas>();
        var mode = canvas.renderMode; var oldCamera = canvas.worldCamera; canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = camera; canvas.planeDistance = .15f;
        var target = new RenderTexture(1600, 900, 24); camera.targetTexture = target; Canvas.ForceUpdateCanvases(); camera.Render();
        var previous = RenderTexture.active; RenderTexture.active = target; var image = new Texture2D(1600, 900, TextureFormat.RGB24, false);
        image.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0); image.Apply(); File.WriteAllBytes("Validation/" + name + ".png", image.EncodeToPNG());
        RenderTexture.active = previous; camera.targetTexture = null; canvas.renderMode = mode; canvas.worldCamera = oldCamera; Object.Destroy(image); Object.Destroy(target);
    }
}
