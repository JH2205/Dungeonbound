using System;
using System.IO;
using System.Linq;
using FPSGame;
using TMPro;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

// v1.1의 플레이어와 전투 코드를 가져와 거점과 던전 씬을 구성
public static partial class RogueliteBuilder
{
    public const string ScenePath = "Assets/Scenes/HubDungeon.unity";
    const string Generated = "Assets/RogueliteGenerated/";
    const string DungeonArt = "Assets/Art/KayKitDungeon/";
    const string SkeletonArt = "Assets/Art/KayKitSkeletons/";
    static Material dungeonMaterial, skeletonMaterial, stone, iron, gold, teal, ruby;
    static TMP_FontAsset font;

    [MenuItem("Tools/Roguelite/Build Hub and Dungeon")]
    public static void Build()
    {
        BossEditionBuilder.Build();
    }

    public static void BuildLegacy()
    {
        Directory.CreateDirectory(Generated);
        AssetDatabase.Refresh();
        PrepareSkeletonImports();
        dungeonMaterial = Textured("DungeonAtlas", DungeonArt + "dungeon_texture.png");
        skeletonMaterial = Textured("SkeletonAtlas", SkeletonArt + "skeleton_texture.png");
        stone = Material("DarkStone", new Color(.12f, .15f, .2f));
        iron = Material("Iron", new Color(.17f, .2f, .23f));
        gold = Material("Gold", new Color(.93f, .64f, .23f));
        teal = Material("PortalTeal", new Color(.14f, .8f, .77f), true);
        ruby = Material("GateRed", new Color(.85f, .16f, .2f), true);
        font = PrepareFont();
        var enemy = PrepareEnemy("Enemy", "Skeleton_Minion");
        var heavy = PrepareEnemy("HeavyEnemy", "Skeleton_Warrior");
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity");
        var player = Object.FindFirstObjectByType<PlayerController>();
        var manager = Object.FindFirstObjectByType<GameManager>();
        var weapons = player.GetComponent<WeaponManager>();
        foreach (var root in scene.GetRootGameObjects())
            if (root != player.transform.root.gameObject && root != manager.transform.root.gameObject) Object.DestroyImmediate(root);
        foreach (var spawner in Object.FindObjectsByType<EnemySpawner>(FindObjectsSortMode.None)) Object.DestroyImmediate(spawner);

        manager.scoreText = null; manager.gameOverPanel = null; manager.finalScoreText = null; manager.restartButton = null;
        var camera = player.playerCamera.GetComponent<Camera>();
        camera.fieldOfView = 65; camera.farClipPlane = 160;
        player.playerCamera.localPosition = new Vector3(0, 1.8f, 0);
        player.transform.position = new Vector3(0, .06f, -5);
        player.transform.rotation = Quaternion.identity;
        RogueWeaponAssets.ApplyPlayer(weapons);
        weapons.weapons[0].maxReserveAmmo = weapons.weapons[0].magazineSize * 4;

        var rootGame = new GameObject("Roguelite Game");
        var game = rootGame.AddComponent<RogueliteGame>();
        var ui = rootGame.AddComponent<RogueUI>();
        game.player = player; game.weapons = weapons; game.ui = ui;
        game.enemyPrefab = enemy; game.heavyEnemyPrefab = heavy;
        ui.font = font; ui.gameManager = manager; ui.weapons = weapons;
        var interaction = player.gameObject.AddComponent<RogueInteraction>(); interaction.view = player.playerCamera;
        var environment = new GameObject("Environment");
        var hub = new GameObject("Hub - Ember Refuge"); hub.transform.SetParent(environment.transform);
        BuildHub(hub.transform);
        game.hubGeometry = hub.transform;
        game.hubSpawn = Marker("Hub Spawn", new Vector3(0, .06f, -5), rootGame.transform);
        game.dungeonSpawn = Marker("Dungeon Spawn", new Vector3(100, .06f, -8), rootGame.transform);
        var dungeon = new GameObject("Dungeon - Iron Ruins"); dungeon.transform.SetParent(environment.transform);
        game.rooms = new DungeonRoom[4];
        for (int i = 0; i < 4; i++) game.rooms[i] = BuildRoom(i, new Vector3(100, 0, i * 36), dungeon.transform);
        for (int i = 0; i < 3; i++) BuildCorridor(new Vector3(100, 0, 18 + i * 36), dungeon.transform);
        game.returnPortal = Portal(DungeonNames.Passage, new Vector3(100, 0, 118), dungeon.transform, InteractionKind.Return, "하강 또는 귀환");
        game.returnPortal.SetActive(false);
        var light = new GameObject("Moonlight").AddComponent<Light>();
        light.type = LightType.Directional; light.intensity = 1.3f; light.color = new Color(.88f, .92f, 1);
        light.shadows = LightShadows.Soft; light.transform.rotation = Quaternion.Euler(48, -25, 0);
        game.mainLight = light;
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(.48f, .5f, .55f);
        RenderSettings.fog = false;
        var skyShader = Shader.Find("Skybox/Procedural");
        if (skyShader != null)
        {
            var sky = MaterialAsset("RogueSky", skyShader);
            sky.SetColor("_SkyTint", new Color(.35f, .4f, .58f)); sky.SetFloat("_Exposure", .8f);
            RenderSettings.skybox = sky;
        }

        var navigation = new GameObject("Dungeon Navigation").AddComponent<NavMeshSurface>();
        navigation.collectObjects = CollectObjects.All;
        navigation.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
        navigation.layerMask = 1;
        player.gameObject.SetActive(false);
        EditorSceneManager.SaveScene(scene, ScenePath);
        navigation.BuildNavMesh();
        if (navigation.navMeshData == null || NavMesh.CalculateTriangulation().indices.Length == 0) throw new Exception("Dungeon NavMesh bake failed.");
        string navPath = Generated + "DungeonNavMesh.asset";
        AssetDatabase.DeleteAsset(navPath);
        AssetDatabase.CreateAsset(navigation.navMeshData, navPath);
        player.gameObject.SetActive(true);
        PlayerSettings.productName = "FirstPersonShooter v1.2";
        PlayerSettings.companyName = "ParkJaehyun";
        PlayerSettings.bundleVersion = "1.2";
        EditorSettings.serializationMode = SerializationMode.ForceText;
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        EditorSceneManager.SaveScene(scene, ScenePath);
        AssetDatabase.SaveAssets();
        Directory.CreateDirectory("Validation");
        File.WriteAllText("Validation/build.txt", "Built HubDungeon from v1.1. Hub, shop, three upgrades, three combat rooms, one reward room. NavMesh triangles=" + NavMesh.CalculateTriangulation().indices.Length / 3);
        Debug.Log("ROGUELITE_BUILD_OK");
    }

    static void BuildHub(Transform root)
    {
        Floor(Vector3.zero, 32, 32, root);
        for (int side = -1; side <= 1; side += 2)
        {
            for (int i = 0; i < 8; i++)
            {
                PlaceFit("wall", new Vector3(side * 16, 0, -14 + 4 * i), new Vector3(4, 3.7f, .8f), 90, root);
                PlaceFit("wall", new Vector3(-14 + 4 * i, 0, side * 16), new Vector3(4, 3.7f, .8f), 0, root);
            }
            Proxy("Hub Boundary", new Vector3(side * 16, 2, 0), new Vector3(.8f, 4, 32), root);
            Proxy("Hub Boundary", new Vector3(0, 2, side * 16), new Vector3(32, 4, .8f), root);
        }
        Stall(new Vector3(-7, 0, 5), root, InteractionKind.Shop, DungeonNames.Armory, "가격 " + string.Join(" / ", RogueliteGame.WeaponPrices.Skip(1)) + "골드", "Skeleton_Rogue");
        Stall(new Vector3(7, 0, 5), root, InteractionKind.Upgrades, DungeonNames.Workshop, "체력 · 공격력 · 탄약 강화", "Skeleton_Mage");
        Portal(DungeonNames.Entrance, new Vector3(0, 0, 12), root, InteractionKind.DungeonEntrance, "깊이 선택");
        Sign(DungeonNames.Hub, new Vector3(0, 4.2f, 15), new Vector2(11, 1.2f), 6, root);
        for (int side = -1; side <= 1; side += 2)
        {
            PlaceFit("barrel_large", new Vector3(side * 12, 0, 8), new Vector3(1.4f, 1.7f, 1.4f), 0, root, true);
            PlaceFit("box_large", new Vector3(side * 12, 0, 5.5f), new Vector3(1.6f, 1.3f, 1.6f), 15, root, true);
            PlaceFit("banner_blue", new Vector3(side * 14.9f, 1.6f, 11), new Vector3(1.6f, 2, .12f), side * 90, root);
            WallTorch(new Vector3(side * 15.6f, 2.3f, -8), Vector3.left * side, root);
            WallTorch(new Vector3(side * 15.6f, 2.3f, 10), Vector3.left * side, root);
        }
        PlaceFit("table_small_decorated_A", new Vector3(-10, 0, -9), new Vector3(2.8f, 1.3f, 2), 0, root, true);
        PlaceFit("chair", new Vector3(-10, 0, -11), new Vector3(1, 1.5f, 1), 0, root, true);
        PlaceFit("chest_gold", new Vector3(10, 0, -9), new Vector3(2, 1.5f, 1.5f), 0, root, true);
    }

    static void Stall(Vector3 position, Transform root, InteractionKind kind, string title, string detail, string character)
    {
        var station = new GameObject(title); station.transform.SetParent(root); station.transform.position = position - Vector3.forward;
        var interaction = station.AddComponent<RogueInteractable>(); interaction.kind = kind;
        interaction.prompt = kind == InteractionKind.Shop ? "무기 구매 및 개조" : "영구 강화";
        interaction.focusOffset = Vector3.up * 1.4f;
        PlaceFit("table_medium", position, new Vector3(4, 1.2f, 1.5f), 0, root, true);
        PlaceFit("shelf_large", position + new Vector3(0, 0, 4), new Vector3(4, 3, 1), 0, root, true);
        PlaceFit("chest", position + new Vector3(-2.8f, 0, 1), new Vector3(1.5f, 1.1f, 1.2f), -20, root, true);
        var npc = PlaceCharacter(character, position + Vector3.forward * 2.3f, 2.1f, 180, root);
        var capsule = npc.AddComponent<CapsuleCollider>(); capsule.center = Vector3.up; capsule.height = 2; capsule.radius = .45f;
        Cube("Awning", position + new Vector3(0, 3.6f, 1.5f), new Vector3(5.8f, .18f, 4.6f), kind == InteractionKind.Shop ? teal : gold, root);
        for (int side = -1; side <= 1; side += 2) Cube("Post", position + new Vector3(side * 2.7f, 1.8f, 0), new Vector3(.15f, 3.6f, .15f), iron, root);
        Sign(title, position + new Vector3(0, 3.05f, -.8f), new Vector2(6, .6f), 4, root);
        Sign(detail, position + new Vector3(0, 2.45f, -.8f), new Vector2(6, .6f), 2.6f, root);
        Lamp(position + new Vector3(0, 2.7f, .3f), root);
    }

    static DungeonRoom BuildRoom(int index, Vector3 center, Transform parent)
    {
        var root = new GameObject(index == 2 ? "Reward Room" : "Combat Room " + (index == 3 ? 3 : index + 1));
        root.transform.SetParent(parent); root.transform.position = center;
        var room = root.AddComponent<DungeonRoom>(); room.roomIndex = index; room.rewardRoom = index == 2; room.combatNumber = index == 3 ? 3 : index + 1;
        var trigger = root.AddComponent<BoxCollider>(); trigger.isTrigger = true; trigger.center = new Vector3(0, 2, 0); trigger.size = new Vector3(24, 4, 20);
        Floor(center, 26, 26, root.transform);
        var ceiling = Cube("Ceiling", center + Vector3.up * 5.6f, new Vector3(27, .4f, 27), stone, root.transform); ceiling.layer = 2;
        for (int side = -1; side <= 1; side += 2)
        {
            for (int i = 0; i < 8; i++)
            {
                float along = -11.375f + i * 3.25f;
                PlaceFit("wall", center + new Vector3(side * 13, 0, along), new Vector3(3.25f, 5.6f, .8f), 90, root.transform);
                if (i != 3 && i != 4) PlaceFit("wall", center + new Vector3(along, 0, side * 13), new Vector3(3.25f, 5.6f, .8f), 0, root.transform);
            }
            Proxy("Side Wall", center + new Vector3(side * 13, 2.8f, 0), new Vector3(.8f, 5.6f, 26), root.transform);
            for (int edge = -1; edge <= 1; edge += 2)
            {
                Proxy("End Wall", center + new Vector3(edge * 8.125f, 2.8f, side * 13), new Vector3(9.75f, 5.6f, .8f), root.transform);
                PlaceFit("pillar_decorated", center + new Vector3(edge * 3.3f, 0, side * 13), new Vector3(.9f, 5.3f, .9f), 0, root.transform);
            }
            WallTorch(center + new Vector3(side * 12.6f, 2.5f, -7), Vector3.left * side, root.transform);
            WallTorch(center + new Vector3(side * 12.6f, 2.5f, 7), Vector3.left * side, root.transform);
        }
        if (index == 0) Proxy("Dungeon Back Wall", center + new Vector3(0, 2.8f, -13), new Vector3(6.5f, 5.6f, .8f), root.transform, stone);
        if (index == 3) Proxy("Dungeon End Wall", center + new Vector3(0, 2.8f, 13), new Vector3(6.5f, 5.6f, .8f), root.transform, stone);
        room.gates = new[] { Gate(center + Vector3.back * 12.8f, root.transform), Gate(center + Vector3.forward * 12.8f, root.transform) };
        room.spawnPoints = new[] { new Vector3(-7, 0, 5), new Vector3(7, 0, 5), new Vector3(-8, 0, 9), new Vector3(8, 0, 9), new Vector3(0, 0, 8), new Vector3(7, 0, -3) }
            .Select((position, i) => Marker("Enemy Spawn " + i, center + position, root.transform)).ToArray();
        if (room.rewardRoom)
        {
            var chest = PlaceFit("chest_gold", center + new Vector3(0, 0, 1), new Vector3(3, 2, 2), 0, root.transform, true);
            var item = chest.AddComponent<RogueInteractable>(); item.kind = InteractionKind.Treasure; item.prompt = "보상 상자 열기"; item.focusOffset = Vector3.up * 1.2f;
            PlaceFit("coin_stack_large", center + new Vector3(-2.5f, 0, 1), new Vector3(1.3f, .55f, 1.3f), 0, root.transform);
            PlaceFit("coin_stack_large", center + new Vector3(2.5f, 0, 1), new Vector3(1.3f, .55f, 1.3f), 0, root.transform);
            Sign("보상방", center + new Vector3(0, 3.8f, 5), new Vector2(8, 1), 5, root.transform);
            Lamp(center + new Vector3(0, 3.7f, 0), root.transform);
        }
        else
        {
            Sign("전투방 " + room.combatNumber, center + new Vector3(0, 4, 12.4f), new Vector2(8, .8f), 4, root.transform);
            for (int side = -1; side <= 1; side += 2)
            {
                if (index == 1)
                    PlaceFit("column", center + new Vector3(side * 5, 0, 1), new Vector3(2, 5, 2), 0, root.transform, true);
                else
                    PlaceFit("box_large", center + new Vector3(side * 5, 0, 0), new Vector3(3, 1.35f, 2), 0, root.transform, true);
                PlaceFit("barrel_large", center + new Vector3(side * 9, 0, -5), new Vector3(1.6f, 1.7f, 1.6f), 0, root.transform, true);
                PlaceFit("banner_red", center + new Vector3(side * 7, 2.4f, 12.4f), new Vector3(1.3f, 2, .12f), 0, root.transform);
            }
        }
        return room;
    }

    static void BuildCorridor(Vector3 center, Transform parent)
    {
        Floor(center, 6.5f, 10, parent);
        Cube("Corridor Ceiling", center + Vector3.up * 5.6f, new Vector3(7.3f, .4f, 10), stone, parent).layer = 2;
        for (int side = -1; side <= 1; side += 2)
            Proxy("Corridor Wall", center + new Vector3(side * 3.25f, 2.8f, 0), new Vector3(.8f, 5.6f, 10), parent, stone);
        WallTorch(center + new Vector3(2.85f, 2.5f, 0), Vector3.left, parent);
    }

    static void Floor(Vector3 center, float width, float depth, Transform parent)
    {
        Proxy("Floor", center + Vector3.down * .25f, new Vector3(width, .5f, depth), parent);
        int nx = Mathf.CeilToInt(width / 4), nz = Mathf.CeilToInt(depth / 4);
        for (int x = 0; x < nx; x++) for (int z = 0; z < nz; z++)
            PlaceFit("floor_tile_large", center + new Vector3(-width / 2 + width / nx * (x + .5f), -.18f, -depth / 2 + depth / nz * (z + .5f)), new Vector3(width / nx, .18f, depth / nz), 0, parent);
    }

    static GameObject Gate(Vector3 position, Transform parent)
    {
        var root = new GameObject("Combat Gate"); root.transform.SetParent(parent); root.transform.position = position;
        var collider = root.AddComponent<BoxCollider>(); collider.center = new Vector3(0, 2.6f, 0); collider.size = new Vector3(6.5f, 5.2f, .4f);
        var obstacle = root.AddComponent<NavMeshObstacle>(); obstacle.shape = NavMeshObstacleShape.Box; obstacle.center = collider.center; obstacle.size = collider.size; obstacle.carving = true;
        for (int i = -4; i <= 4; i++) Cube("Bars", position + new Vector3(i * .7f, 2.5f, 0), new Vector3(.16f, 5, .2f), iron, root.transform);
        Cube("Seal", position + Vector3.up * 2.6f, new Vector3(6.5f, .18f, .28f), ruby, root.transform);
        foreach (var col in root.GetComponentsInChildren<Collider>()) if (col != collider) Object.DestroyImmediate(col);
        root.SetActive(false);
        return root;
    }

    static GameObject Portal(string title, Vector3 position, Transform parent, InteractionKind kind, string prompt)
    {
        var root = new GameObject(title); root.transform.SetParent(parent); root.transform.position = position;
        var interaction = root.AddComponent<RogueInteractable>(); interaction.kind = kind; interaction.prompt = prompt; interaction.focusOffset = Vector3.up * 1.8f;
        if (kind == InteractionKind.DungeonEntrance)
        {
            BuildEntranceArt(root.transform);
            return root;
        }

        for (int side = -1; side <= 1; side += 2)
            PlaceFit("pillar_decorated", position + Vector3.right * side * 2.2f, new Vector3(1, 4.2f, 1), 0, root.transform, true);
        Cube("Portal Lintel", position + Vector3.up * 4.1f, new Vector3(5.4f, .6f, 1), stone, root.transform);
        var glow = Cube("Portal Glow", position + new Vector3(0, 2, .6f), new Vector3(3.5f, 3.7f, .1f), teal, root.transform);
        Object.DestroyImmediate(glow.GetComponent<Collider>());
        Sign(title, position + new Vector3(0, 4.8f, -.2f), new Vector2(8, .9f), 4, root.transform);
        Lamp(position + new Vector3(0, 3, -.5f), root.transform, new Color(.2f, .85f, .8f));
        return root;
    }

    static GameObject PrepareEnemy(string original, string model)
    {
        var root = PrefabUtility.LoadPrefabContents("Assets/Prefabs/" + original + ".prefab");
        var ai = root.GetComponent<EnemyAI>();
        foreach (var renderer in root.GetComponentsInChildren<Renderer>())
            if (ai.enemyWeapon == null || !renderer.transform.IsChildOf(ai.enemyWeapon.transform)) renderer.enabled = false;
        var visual = PlaceCharacter(model, Vector3.zero, 2, 0, root.transform);
        ai.dropChance = .3f;
        ai.enemyWeapon.transform.localPosition = new Vector3(.35f, 1.15f, .4f);
        RogueWeaponAssets.ApplyEnemy(ai, original == "HeavyEnemy");
        var link = root.AddComponent<DungeonEnemyVisual>();
        link.animator = visual.GetComponentInChildren<Animator>();
        link.hasLocomotion = link.animator != null && link.animator.runtimeAnimatorController != null;
        string path = Generated + original + "Dungeon.prefab";
        var result = PrefabUtility.SaveAsPrefabAsset(root, path);
        PrefabUtility.UnloadPrefabContents(root);
        return result;
    }

    public static GameObject PlaceCharacter(string name, Vector3 position, float height, float yaw, Transform parent)
    {
        string path = SkeletonArt + name + ".fbx";
        var source = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (source == null) throw new Exception("Missing model " + path);
        var root = new GameObject(name); root.transform.SetParent(parent); root.transform.position = position;
        var model = (GameObject)PrefabUtility.InstantiatePrefab(source); model.transform.SetParent(root.transform, false);
        foreach (var renderer in model.GetComponentsInChildren<Renderer>()) renderer.sharedMaterial = skeletonMaterial;
        var bounds = Bounds(model);
        model.transform.localScale *= height / bounds.size.y;
        bounds = Bounds(model);
        model.transform.position += new Vector3(position.x - bounds.center.x, position.y - bounds.min.y, position.z - bounds.center.z);
        root.transform.rotation = Quaternion.Euler(0, yaw, 0);
        var clips = AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview__")).ToArray();
        if (clips.Length > 0)
        {
            string controllerPath = Generated + name + ".controller";
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(controllerPath);
            if (controller == null || controller.layers.Length == 0)
            {
                if (controller != null) AssetDatabase.DeleteAsset(controllerPath);
                controller = AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
                controller.AddParameter("Walking", AnimatorControllerParameterType.Bool);
                var stateMachine = controller.layers[0].stateMachine;
                var idle = stateMachine.AddState("Idle"); idle.motion = clips.FirstOrDefault(c => c.name.ToLower().Contains("idle")) ?? clips[0];
                var walk = stateMachine.AddState("Walk"); walk.motion = clips.FirstOrDefault(c => c.name.ToLower().Contains("walk")) ?? idle.motion;
                stateMachine.defaultState = idle;
                var toWalk = idle.AddTransition(walk); toWalk.hasExitTime = false; toWalk.duration = .15f; toWalk.AddCondition(AnimatorConditionMode.If, 0, "Walking");
                var toIdle = walk.AddTransition(idle); toIdle.hasExitTime = false; toIdle.duration = .15f; toIdle.AddCondition(AnimatorConditionMode.IfNot, 0, "Walking");
                foreach (var item in new Object[] { controller, stateMachine, idle, walk, toWalk, toIdle }) EditorUtility.SetDirty(item);
                AssetDatabase.SaveAssets();
            }
            var animator = model.GetComponent<Animator>();
            if (animator == null) animator = model.AddComponent<Animator>();
            animator.runtimeAnimatorController = controller; animator.applyRootMotion = false;
        }
        return root;
    }

    static GameObject PlaceFit(string name, Vector3 position, Vector3 size, float yaw, Transform parent, bool solid = false)
    {
        var source = AssetDatabase.LoadAssetAtPath<GameObject>(DungeonArt + name + ".fbx");
        if (source == null) throw new Exception("Missing dungeon model " + name);
        var root = new GameObject(name); root.transform.SetParent(parent); root.transform.position = position;
        var model = (GameObject)PrefabUtility.InstantiatePrefab(source); model.transform.SetParent(root.transform, false);
        foreach (var renderer in model.GetComponentsInChildren<Renderer>()) renderer.sharedMaterial = dungeonMaterial;
        var bounds = Bounds(model);
        model.transform.localScale = Vector3.Scale(model.transform.localScale, new Vector3(size.x / Mathf.Max(.001f, bounds.size.x), size.y / Mathf.Max(.001f, bounds.size.y), size.z / Mathf.Max(.001f, bounds.size.z)));
        bounds = Bounds(model);
        model.transform.position += new Vector3(position.x - bounds.center.x, position.y - bounds.min.y, position.z - bounds.center.z);
        root.transform.rotation = Quaternion.Euler(0, yaw, 0);
        if (solid) { var collider = root.AddComponent<BoxCollider>(); collider.center = new Vector3(0, size.y / 2, 0); collider.size = size; }
        return root;
    }

    static Bounds Bounds(GameObject root)
    {
        var renderers = root.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) throw new Exception("Model has no renderer: " + root.name);
        var bounds = renderers[0].bounds;
        foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
        return bounds;
    }

    static void PrepareSkeletonImports()
    {
        foreach (string path in Directory.GetFiles(SkeletonArt, "*.fbx"))
        {
            var importer = (ModelImporter)AssetImporter.GetAtPath(path.Replace('\\', '/'));
            var clips = importer.clipAnimations.Length > 0 ? importer.clipAnimations : importer.defaultClipAnimations;
            bool changed = importer.avatarSetup != ModelImporterAvatarSetup.CreateFromThisModel;
            importer.animationType = ModelImporterAnimationType.Generic;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            foreach (var clip in clips)
            {
                string name = clip.name.ToLower();
                if ((name.Contains("idle") || name.Contains("walking") || name.Contains("running")) && !clip.loopTime)
                { clip.loopTime = true; changed = true; }
            }
            if (changed) { importer.clipAnimations = clips; importer.SaveAndReimport(); }
        }
    }
    static GameObject Cube(string name, Vector3 position, Vector3 size, Material material, Transform parent)
    {
        var obj = GameObject.CreatePrimitive(PrimitiveType.Cube); obj.name = name; obj.transform.SetParent(parent);
        obj.transform.position = position; obj.transform.localScale = size; obj.GetComponent<Renderer>().sharedMaterial = material;
        return obj;
    }
    static GameObject Proxy(string name, Vector3 position, Vector3 size, Transform parent, Material visible = null)
    {
        var obj = Cube(name, position, size, visible ?? stone, parent);
        if (visible == null) obj.GetComponent<Renderer>().enabled = false;
        return obj;
    }
    static void Lamp(Vector3 position, Transform parent, Color? tint = null)
    {
        var light = new GameObject("Warm Lantern").AddComponent<Light>(); light.transform.SetParent(parent); light.transform.position = position;
        light.type = LightType.Point; light.range = 13; light.intensity = 5; light.color = tint ?? new Color(1, .68f, .32f); light.shadows = LightShadows.None;
    }

    static void WallTorch(Vector3 wallPoint, Vector3 inward, Transform parent)
    {
        // 원본의 고정판은 -Z 끝에 있고, 횃불 머리는 +Z 쪽으로 돌출됨
        float yaw = Quaternion.LookRotation(inward, Vector3.up).eulerAngles.y;
        Vector3 position = wallPoint + inward * .225f - Vector3.up * .5f;
        var model = PlaceFit("torch_mounted", position, new Vector3(.45f, 1.05f, .45f), yaw, parent);
        model.name = "Wall Torch";
        var mount = model.AddComponent<WallTorchMount>(); mount.wallPoint = wallPoint; mount.inwardNormal = inward;
        var vertices = model.GetComponentsInChildren<MeshFilter>().SelectMany(f => f.sharedMesh.vertices.Select(v => model.transform.InverseTransformPoint(f.transform.TransformPoint(v)))).ToArray();
        float back = vertices.Min(v => v.z);
        var plate = vertices.Where(v => v.z <= back + .001f).ToArray();
        mount.localPlateCenter = plate.Aggregate(Vector3.zero, (a, b) => a + b) / plate.Length;
        float top = vertices.Max(v => v.y);
        var head = vertices.Where(v => v.y > top - .25f).ToArray();
        mount.localHeadCenter = head.Aggregate(Vector3.zero, (a, b) => a + b) / head.Length;
        model.transform.position += wallPoint + inward * .005f - model.transform.TransformPoint(mount.localPlateCenter);
        Lamp(model.transform.TransformPoint(mount.localHeadCenter) + inward * .12f, model.transform);
    }
    static Transform Marker(string name, Vector3 position, Transform parent)
    {
        var marker = new GameObject(name).transform; marker.SetParent(parent); marker.position = position; return marker;
    }
    static void Sign(string value, Vector3 position, Vector2 size, float fontSize, Transform parent)
    {
        var text = new GameObject(value).AddComponent<TextMeshPro>(); text.transform.SetParent(parent); text.transform.position = position;
        text.font = font; text.text = value; text.fontSize = fontSize; text.alignment = TextAlignmentOptions.Center; text.color = new Color(1, .84f, .5f);
        text.rectTransform.sizeDelta = size;
    }
    static TMP_FontAsset PrepareFont()
    {
        string path = Generated + "NotoKorean.asset";
        var asset = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
        if (asset != null && asset.material != null && asset.atlasTextures.Length > 0 && asset.atlasTextures[0] != null) return asset;
        if (asset != null) AssetDatabase.DeleteAsset(path);
        var source = AssetDatabase.LoadAssetAtPath<Font>("Assets/Fonts/NotoSansCJKkr-Regular.otf");
        asset = TMP_FontAsset.CreateFontAsset(source, 40, 5, UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA, 1024, 1024);
        asset.atlasPopulationMode = AtlasPopulationMode.Dynamic;
        asset.isMultiAtlasTexturesEnabled = true;
        var fontMaterial = asset.material;
        var textures = asset.atlasTextures;
        AssetDatabase.CreateAsset(asset, path);
        AssetDatabase.AddObjectToAsset(fontMaterial, asset);
        foreach (var texture in textures) AssetDatabase.AddObjectToAsset(texture, asset);
        asset.material = fontMaterial;
        asset.atlasTextures = textures;
        EditorUtility.SetDirty(asset);
        AssetDatabase.SaveAssets();
        return asset;
    }
    static Material Textured(string name, string texture)
    {
        var material = Material(name, Color.white);
        material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(texture));
        return material;
    }
    static Material Material(string name, Color color, bool glow = false)
    {
        var material = MaterialAsset(name, Shader.Find("Universal Render Pipeline/Lit"));
        material.SetColor("_BaseColor", color); material.SetFloat("_Smoothness", .15f);
        if (glow) { material.EnableKeyword("_EMISSION"); material.SetColor("_EmissionColor", color * 1.4f); }
        return material;
    }
    static Material MaterialAsset(string name, Shader shader)
    {
        string path = Generated + name + ".mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null) { material = new Material(shader); AssetDatabase.CreateAsset(material, path); }
        return material;
    }
}
