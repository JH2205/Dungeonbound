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
    IEnumerator WaitForSpawns(DungeonRoom room)
    {
        float limit = Time.realtimeSinceStartup + 3;
        while (room.Spawning && Time.realtimeSinceStartup < limit) yield return null;
        if (room.Spawning) throw new Exception("Room arrival did not complete: " + room.name);
    }

    IEnumerator Enter(int index)
    {
        var room = Game.rooms[index];
        Move(room.walkPoint.position + Vector3.up * .04f);
        yield return new WaitForSecondsRealtime(.15f);
        Game.EnterRoom(index);
        yield return WaitForSpawns(room);
        Freeze();
    }

    IEnumerator CheckEntrySpawns()
    {
        var templates = new HashSet<RoomTemplate>();
        foreach (var room in Game.rooms.Where(r => r.tacticalSpawns.Length > 0))
        {
            if (!room.Started && room.Residents.Length != 0) throw new Exception("An unvisited room holds actors: " + room.name);
            var entry = room.entrances[0];
            Move(entry.position + Vector3.up * .01f, entry.eulerAngles.y);
            room.Begin(Game);
            yield return WaitForSpawns(room);
            Freeze();
            if (room.AliveCount != room.tacticalSpawns.Count(s => s.minimumRank <= Game.Rank)
                || room.Residents.Any(e => room.entrances.Any(door => Vector2.Distance(
                    new Vector2(e.Anchor.x, e.Anchor.z), new Vector2(door.position.x, door.position.z)) < 8.99f)))
                throw new Exception("Unsafe arrival position at seed " + Game.CurrentSeed + " room " + room.roomIndex);

            if (!templates.Add(room.template)) continue;
            var enemies = room.Residents;
            var center = room.transform.position;
            switch (room.template)
            {
                case RoomTemplate.WideHall:
                    var skirmishers = enemies.Where(e => e.role == EnemyRole.Skirmisher).ToArray();
                    Check(skirmishers.Count(e => e.Anchor.x < center.x) == 2 && skirmishers.Count(e => e.Anchor.x > center.x) == 2,
                        "The wide hall fields two mobile shooters on each side");
                    break;
                case RoomTemplate.PillarCourt:
                    Check(enemies.Count(e => e.role == EnemyRole.Flanker) == 3 && enemies.Count(e => e.role == EnemyRole.Rifleman) == 2,
                        "The pillar court fields a close-range group backed by two riflemen");
                    break;
                case RoomTemplate.FlankCourt:
                    Check(enemies.Count(e => e.role == EnemyRole.Flanker) == 2 && enemies.Count(e => e.role == EnemyRole.Skirmisher) == 1,
                        "The split gallery fields two flankers and a mobile shooter");
                    break;
                case RoomTemplate.Gallery:
                    Check(enemies.Count(e => e.role == EnemyRole.Sniper && e.Anchor.y >= 3.3f) == 2
                        && enemies.Count(e => e.role == EnemyRole.Rifleman && e.Anchor.y < 1f) == 2,
                        "The two-floor gallery pairs balcony snipers with ground-floor riflemen");
                    break;
            }
        }
        Check(true, "Every generated battle room uses safe spawn positions away from all its entrances at seed " + Game.CurrentSeed);
    }

    IEnumerator TestRoomArrival(int index, Key movement)
    {
        var room = Game.rooms[index];
        Vector3 inward = (room.transform.position - Game.rooms[0].transform.position).normalized;
        var entry = room.entrances.Single(door => Vector3.Dot(door.forward, inward) > .9f);
        float approachDistance = movement == Key.LeftAlt ? 3.8f : 4.55f;
        Move(entry.position - entry.forward * approachDistance + Vector3.up * .01f, entry.eulerAngles.y);
        yield return new WaitForSecondsRealtime(.20f);
        Check(!room.Started && room.AliveCount == 0 && room.GetComponentsInChildren<EnemyArrivalEffect>().Length == 0,
            "Waiting immediately outside a room creates no enemies, colliders or spawn effect");
        Check(!Physics.Raycast(Game.player.playerCamera.position, entry.forward, 3, 1, QueryTriggerInteraction.Ignore),
            "The cleared route into the next room is physically open before crossing");
        Keys(Key.W, movement);
        float limit = Time.realtimeSinceStartup + 3;
        while (!room.Started && Time.realtimeSinceStartup < limit) yield return null;
        bool fastEntry = movement == Key.LeftAlt ? Game.player.CurrentStamina < Game.player.maxStamina - 25 : Game.player.IsSprinting;
        Keys();
        Check(Game.ActiveRoomIndex == index && room.Spawning && room.Residents.Length == 0 && room.gates.All(gate => gate.activeSelf),
            "Crossing the doorway triggers arrival and locks the room before any enemy exists");
        float firstAttackDelay = room.FirstAttackAllowedAt - Time.time;
        Check(fastEntry && firstAttackDelay > 1.1f,
            "A real " + (movement == Key.LeftAlt ? "dodge" : "sprint") + " entry leaves the player time before the room's first possible attack"
            + (!fastEntry || firstAttackDelay <= 1.1f ? $" (stamina {Game.player.CurrentStamina:F1}, delay {firstAttackDelay:F2}s)" : ""));
        Check(room.GetComponentsInChildren<EnemyArrivalEffect>().Length == room.AliveCount,
            "Each spawn site shows a rune and energy column before the actor materializes");
        Check(room.GetComponentsInChildren<EnemyArrivalEffect>().All(effect => effect.TryGetComponent<AudioSource>(out var source)
            && source.spatialBlend == 1 && source.clip != null), "Arrival sounds come from the exact spawn sites in three-dimensional space");
        Vector3 blocked = default;
        if (movement == Key.LeftAlt)
        {
            blocked = room.GetComponentsInChildren<EnemyArrivalEffect>()[0].transform.position;
            Move(blocked + Vector3.up * .08f, entry.eulerAngles.y);
        }
        yield return new WaitForSecondsRealtime(.18f);
        if (movement == Key.LeftShift) Capture("room-enemy-arrival");
        yield return WaitForSpawns(room);
        Check(room.Residents.Length > 0 && room.Residents.All(enemy => enemy.ShotsFired == 0),
            "Spawned actors have their normal aiming window before any shot");
        if (movement == Key.LeftAlt)
            Check(room.Residents.All(enemy => Vector2.Distance(new Vector2(enemy.Anchor.x, enemy.Anchor.z), new Vector2(blocked.x, blocked.z)) >= 2.98f),
                "Standing inside a marked spawn forces a second, safely separated arrival cue");
        Freeze();
        Capture("room-after-arrival");
        var ids = room.Residents.Select(enemy => enemy.GetInstanceID()).ToArray();
        Game.EnterRoom(index);
        Check(room.Residents.Select(enemy => enemy.GetInstanceID()).SequenceEqual(ids), "A repeat entry event does not recreate the wave");
        Kill();
        yield return new WaitForSecondsRealtime(.5f);
        Game.EnterRoom(index);
        Check(room.Cleared && room.AliveCount == 0 && !room.Spawning && room.GetComponentsInChildren<EnemyArrivalEffect>().Length == 0,
            "A cleared room opens its doors, cleans up the spawn effect and never respawns its enemies");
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

    IEnumerator Test()
    {
        yield return new WaitForSecondsRealtime(1); Pair(); yield return new WaitForSecondsRealtime(.2f);
        Check(Game.State == ExpeditionState.Hub && Game.Progress.gold == 100, "Fresh v1.4 starts at the hub with 100 gold");
        CheckDungeonAudio();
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
        yield return null;
        Check(Game.Sound.Soundscape == DungeonSoundscape.Dungeon, "Dungeon entry switches to the ruins ambience");
        Check(Game.generator.NavigationVerified, "All room connections and upper spawn positions pass NavMesh path checks");
        Check(Game.rooms.Length >= 8 && Game.rooms.Length <= 10 && Game.rooms.Count(r => r.rewardRoom) == 1, "Dungeon contains 8 to 10 rooms including the antechamber and boss arena");
        Check(Game.rooms.Any(r => r.roomSize.x >= 40) && Game.rooms.Any(r => r.template == RoomTemplate.Gallery), "Wide halls and a two-floor gallery are present");
        Check(Game.rooms[0].Spawning && AllEnemies.Length == 0 && Game.rooms.Skip(1).All(r => !r.Started && r.AliveCount == 0),
            "Generating a dungeon places no enemy actors and only starts the arrival sequence in the starting room");
        yield return new WaitForSecondsRealtime(.18f);
        Capture("encounter-entry");
        yield return WaitForSpawns(Game.rooms[0]);
        Freeze();
        Check(Enemies.Length == 3 && Enemies.All(e => Vector2.Distance(new Vector2(e.Anchor.x, e.Anchor.z), new Vector2(Game.dungeonSpawn.position.x, Game.dungeonSpawn.position.z)) >= 8.99f), "Depth one materializes three enemies away from the player spawn");
        Check(Enemies.All(e => e.ShotsFired == 0) && Object.FindObjectsByType<Projectile>(FindObjectsSortMode.None).Length == 0, "Enemies cannot shoot on their creation frame before acquiring and aiming");
        yield return TestMobility();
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
        yield return TestRoomArrival(Game.rooms[0].connections.Single(), Key.LeftShift);
        int gallery = Array.FindIndex(Game.rooms, r => r.template == RoomTemplate.Gallery);
        var graph = Game.generator.Layout.nodes.Select(n => n.neighbors).ToArray();
        foreach (int next in DungeonLayout.Route(graph, 0, gallery).Skip(1)) { yield return Enter(next); if (next != gallery) Kill(); }
        var galleryRoom = Game.rooms[gallery];
        Check(Game.ActiveRoomIndex == gallery, "Generated connections allow progression into the two-floor gallery");
        Check(galleryRoom.Started && !galleryRoom.Spawning, "Entering the gallery completes its enemy arrival sequence");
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
        Game.SeedOverride = 773; Game.BeginExpedition(); yield return WaitGenerated(); yield return WaitForSpawns(Game.rooms[0]); Freeze();
        Check(Game.generator.Layout.Signature != firstSignature && Game.generator.NavigationVerified, "A different seed creates a different navigable dungeon");
        File.WriteAllText("Validation/layout-seed-773.json", JsonUtility.ToJson(Game.generator.Layout, true)); Capture("second-map");
        Kill(); graph = Game.generator.Layout.nodes.Select(n => n.neighbors).ToArray();
        yield return TestRoomArrival(Game.rooms[0].connections.Single(), Key.LeftAlt);
        foreach (int next in DungeonLayout.Route(graph, 0, Game.rooms.Length - 1).Skip(1).Where(i => Game.rooms[i].template != RoomTemplate.BossArena)) { yield return Enter(next); Kill(); }
        var encounter = Game.generator.Boss; yield return new WaitForSecondsRealtime(.2f); encounter.BeginIntro(); encounter.CompleteIntro();
        Check(encounter.State == BossEncounterState.Fighting, "The antechamber leads into a boss encounter");
        encounter.Health.TakeDamage(10000); yield return null; yield return null;
        var portalVisual = Game.returnPortal.GetComponent<ReturnPortalVisual>();
        var portal = Game.returnPortal.GetComponent<RogueInteractable>();
        Check(encounter.State == BossEncounterState.Victory && encounter.Actor.gameObject.activeSelf && !portal.CanUse,
            "Boss victory stops combat and starts the falling animation before the portal can be used");
        float portalDeadline = Time.realtimeSinceStartup + 4;
        while (portalVisual.Opening < .18f && Time.realtimeSinceStartup < portalDeadline) yield return null;
        Check(Game.returnPortal.activeSelf && portalVisual.Opening > 0 && portalVisual.Opening < 1 && !portal.CanUse,
            "The return portal lights up gradually and interaction waits for the animation");
        Move(Game.returnPortal.transform.position - Game.returnPortal.transform.forward * 6 + Vector3.up * .06f, Game.returnPortal.transform.eulerAngles.y);
        Capture("return-portal-ignition");
        while (!portal.CanUse && Time.realtimeSinceStartup < portalDeadline) yield return null;
        Check(portalVisual.IsReady && !encounter.Actor.gameObject.activeSelf, "The boss fall finishes and the exit becomes usable");
        var portalSurface = Game.returnPortal.transform.Find("Animated Return Portal");
        Check(portalSurface != null && portalSurface.GetComponent<MeshRenderer>().sharedMaterial == Game.generator.palette.portalSurface
            && Game.returnPortal.transform.Find("Stone Portal Arch").GetComponent<MeshFilter>().sharedMesh == Game.generator.palette.portalArch,
            "The return portal uses the same animated surface and stone arch as the hub entrance");
        Move(Game.returnPortal.transform.position - Game.returnPortal.transform.forward * 3 + Vector3.up * .06f, Game.returnPortal.transform.eulerAngles.y); yield return new WaitForSecondsRealtime(.15f);
        Capture("return-portal-open");
        Keys(Key.E); yield return new WaitForSecondsRealtime(.1f); Keys(); yield return new WaitForSecondsRealtime(.2f);
        Check(Game.State == ExpeditionState.Hub && Game.Progress.completedRuns == 1, "E at the generated exit completes the expedition");
        Check(Game.Sound.Soundscape == DungeonSoundscape.Hub, "Returning through the portal brings back the hub ambience");
        var result = Game.LastExpeditionResult;
        Check(Game.ui.OpenPanel == "result" && result.HasValue && result.Value.Depth == 1 && result.Value.Gold == Game.RunGold
            && result.Value.Seconds > 0 && result.Value.Boss == encounter.BossName, "Returning to the hub shows the completed run's depth, boss, gold and clear time");
        Capture("expedition-result");
        Game.ui.ActionButtons[0].onClick.Invoke();
        Check(!Game.OverlayOpen && Game.State == ExpeditionState.Hub, "The victory summary closes cleanly back into the hub");
        balance = Game.Progress.gold; SceneManager.LoadScene("HubDungeon"); yield return new WaitForSecondsRealtime(1); Pair();
        Check(Game.Progress.gold == balance && Game.Progress.healthLevel == 1 && Game.Progress.completedRuns == 1, "Reloading restores permanent progress");
        Game.ui.ShowResetConfirmation(); Game.ui.ActionButtons[0].onClick.Invoke(); SceneManager.LoadScene("HubDungeon"); yield return new WaitForSecondsRealtime(1); Pair();
        Check(Game.Progress.gold == 100 && Game.Progress.healthLevel == 0 && Game.Progress.completedRuns == 0 && !Game.OwnsWeapon(1), "New-game reset remains fresh after reloading");
        foreach (int seed in new[] { 202, 509, 1907, 4096 })
        {
            Game.SeedOverride = seed; Game.BeginExpedition(); yield return WaitGenerated(); yield return WaitForSpawns(Game.rooms[0]); Freeze();
            Check(Game.IsPlaying && Game.generator.NavigationVerified, "All door approaches and elevated paths remain clear at seed " + seed);
            yield return CheckEntrySpawns();
            Game.ReturnToHub(false);
        }
        Game.Progress.completedRuns = 4; Game.SeedOverride = 101; Game.BeginExpedition(); yield return WaitGenerated(); yield return WaitForSpawns(Game.rooms[0]); Freeze();
        Check(Enemies.Length == 5 && Game.rooms[0].AttackLimit == 3, "Depth five adds two enemies while limiting simultaneous attacks to three");
        Check(Enemies.First(e => e.role == EnemyRole.Rifleman).enemyWeapon.damage > 12, "Higher depth increases enemy damage as well as density");
        Game.ReturnToHub(false); Game.ui.ShowResetConfirmation(); Game.ui.ActionButtons[0].onClick.Invoke();
        yield return TestExpeditionRewards();
        yield return TestBossEdition();
        Check(errors.Count == 0, "No runtime errors in reset, generation, elevation, tactics, bosses and save scenarios");
    }

    void CheckDungeonAudio()
    {
        var sound = Game.Sound;
        var cues = ((DungeonSound[])Enum.GetValues(typeof(DungeonSound))).Select(sound.Clip).ToArray();
        Check(cues.All(clip => clip != null && clip.length > .075f) && cues.Distinct().Count() == cues.Length,
            "Every audio cue has its own imported clip");
        Check(cues.All(clip =>
        {
            var frames = new float[Mathf.Min(clip.samples, 4096) * clip.channels];
            return clip.GetData(frames, 0) && frames.Any(sample => Mathf.Abs(sample) > .015f);
        }), "Unity decodes audible samples from every sound and music asset");
        var entrance = RogueInteractable.All.Single(item => item.kind == InteractionKind.DungeonEntrance);
        Check(entrance.GetComponentsInChildren<AudioSource>().Any(source =>
            source.spatialBlend == 1 && source.loop && source.clip == sound.Clip(DungeonSound.PortalHum)),
            "The hub portal plays a looping positional hum");
        Check(sound.Soundscape == DungeonSoundscape.Hub && sound.GetComponentsInChildren<AudioSource>().Any(source =>
            source.loop && source.spatialBlend == 0 && source.clip == sound.Clip(DungeonSound.HubLoop) && source.volume > 0),
            "The hub uses its own crossfaded background track");
        var point = Game.player.playerCamera.position + Vector3.forward * 4;
        var warning = sound.PlayAt(DungeonSound.SnipeWarning, point, .1f, 32, .9f, 62);
        Check(warning != null && warning.spatialBlend == 1 && warning.transform.position == point
            && warning.clip == sound.Clip(DungeonSound.SnipeWarning) && warning.pitch == .9f,
            "A warning uses the spatial voice at the caller's position");
        Check(sound.PlayAt(DungeonSound.StepBone, point + Vector3.forward * 100, .6f, 16) == null,
            "Distant footstep sounds are culled before allocating a world voice");
        warning.Stop();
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
