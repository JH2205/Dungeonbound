using System;
using System.IO;
using System.Linq;
using FPSGame;
using TMPro;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

// 거점은 저장하고 던전은 입장할 때마다 연결 규칙에 맞춰 생성
public static class AdvancedEditionBuilder
{
    const string Generated = "Assets/RogueliteGenerated/";
    [MenuItem("Tools/Roguelite/Build v1.3")]
    public static void Build()
    {
        RogueliteBuilder.BuildLegacy();
        var game = Object.FindFirstObjectByType<RogueliteGame>();
        var mount = Object.FindFirstObjectByType<WallTorchMount>();
        var palette = AssetDatabase.LoadAssetAtPath<DungeonPalette>(Generated + "DungeonPalette.asset");
        if (palette == null) { palette = ScriptableObject.CreateInstance<DungeonPalette>(); AssetDatabase.CreateAsset(palette, Generated + "DungeonPalette.asset"); }
        palette.floor = Model("floor_tile_large"); palette.wall = Model("wall"); palette.column = Model("column");
        palette.box = Model("box_large"); palette.barrel = Model("barrel_large"); palette.torch = Model("torch_mounted"); palette.chest = Model("chest_gold"); palette.coins = Model("coin_stack_large");
        palette.atlas = AssetDatabase.LoadAssetAtPath<Material>(Generated + "DungeonAtlas.mat"); palette.stone = AssetDatabase.LoadAssetAtPath<Material>(Generated + "DarkStone.mat");
        palette.iron = AssetDatabase.LoadAssetAtPath<Material>(Generated + "Iron.mat"); palette.seal = AssetDatabase.LoadAssetAtPath<Material>(Generated + "GateRed.mat"); palette.portal = AssetDatabase.LoadAssetAtPath<Material>(Generated + "PortalTeal.mat");
        palette.portalArch = AssetDatabase.LoadAssetAtPath<Mesh>(Generated + "DungeonEntranceArch.asset");
        palette.portalSurface = AssetDatabase.LoadAssetAtPath<Material>(Generated + "DungeonEntrance.mat");
        palette.portalTrim = AssetDatabase.LoadAssetAtPath<Material>(Generated + "Gold.mat");
        palette.enemyArrival = AssetDatabase.LoadAssetAtPath<Material>(Generated + "EnemyArrival.mat");
        palette.font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(Generated + "NotoKorean.asset");
        palette.torchPlateRatio = Vector3.Scale(mount.localPlateCenter, new Vector3(1 / .45f, 1 / 1.05f, 1 / .45f));
        palette.torchHeadRatio = Vector3.Scale(mount.localHeadCenter, new Vector3(1 / .45f, 1 / 1.05f, 1 / .45f));
        palette.rifleman = Enemy("Rifleman", "Skeleton_Warrior", "Ak47", EnemyRole.Rifleman);
        palette.skirmisher = Enemy("Skirmisher", "Skeleton_Rogue", "Smg", EnemyRole.Skirmisher);
        palette.sniper = Enemy("Sniper", "Skeleton_Mage", "Sniper", EnemyRole.Sniper);
        palette.flanker = Enemy("Flanker", "Skeleton_Minion", "Shotgun", EnemyRole.Flanker);
        foreach (string name in new[] { "Dungeon - Iron Ruins", "Dungeon Navigation" }) { var root = GameObject.Find(name); if (root != null) Object.DestroyImmediate(root); }
        game.rooms = Array.Empty<DungeonRoom>(); game.returnPortal = null; game.dungeonSpawn = null;
        var generator = game.GetComponent<DungeonGenerator>(); if (generator == null) generator = game.gameObject.AddComponent<DungeonGenerator>();
        generator.palette = palette; game.generator = generator;
        EditorUtility.SetDirty(palette);
        PlayerSettings.productName = "FirstPersonShooter v1.3"; PlayerSettings.bundleVersion = "1.3";
        AssetDatabase.SaveAssets();
        EditorSceneManager.SaveScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene(), RogueliteBuilder.ScenePath);
        Directory.CreateDirectory("Validation"); File.WriteAllText("Validation/build-v1.3.txt", "v1.3: graph dungeon generation, authored room templates, two-floor galleries, role-based enemy tactics, new game reset.");
        Debug.Log("ADVANCED_EDITION_BUILD_OK");
    }
    static GameObject Model(string name) => AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/KayKitDungeon/" + name + ".fbx");
    static GameObject Enemy(string name, string character, string gun, EnemyRole role)
    {
        var root = PrefabUtility.LoadPrefabContents("Assets/Prefabs/Enemy.prefab");
        foreach (var renderer in root.GetComponentsInChildren<Renderer>()) renderer.enabled = false;
        var ai = root.GetComponent<EnemyAI>(); ai.role = role; ai.dropChance = .4f;
        ai.enemyWeapon.transform.localPosition = new Vector3(.35f, 1.15f, .4f);
        RogueWeaponAssets.ApplyEnemy(ai, role == EnemyRole.Sniper || role == EnemyRole.Rifleman, gun);
        var model = RogueliteBuilder.PlaceCharacter(character, Vector3.zero, 2, 0, root.transform);
        var visual = root.AddComponent<DungeonEnemyVisual>(); visual.animator = model.GetComponentInChildren<Animator>(); visual.hasLocomotion = true; visual.directionalAnimation = true;
        visual.animator.runtimeAnimatorController = DirectionalController(character);
        var result = PrefabUtility.SaveAsPrefabAsset(root, Generated + name + "V13.prefab"); PrefabUtility.UnloadPrefabContents(root); return result;
    }
    static AnimatorController DirectionalController(string character)
    {
        string path = Generated + character + "Directional.controller";
        var existing = AssetDatabase.LoadAssetAtPath<AnimatorController>(path); if (existing != null) return existing;
        var controller = AnimatorController.CreateAnimatorControllerAtPath(path); controller.AddParameter("Motion", AnimatorControllerParameterType.Int);
        var machine = controller.layers[0].stateMachine;
        var clips = AssetDatabase.LoadAllAssetsAtPath("Assets/Art/KayKitSkeletons/" + character + ".fbx").OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview__")).ToArray();
        string[] names = { "1H_Ranged_Aiming", "Running_A", "Running_Strafe_Left", "Running_Strafe_Right", "Walking_Backwards" };
        for (int i = 0; i < names.Length; i++)
        {
            var state = machine.AddState(names[i]); state.motion = clips.FirstOrDefault(c => c.name == names[i]) ?? clips.First(c => c.name == "Idle");
            if (i == 0) machine.defaultState = state;
            var transition = machine.AddAnyStateTransition(state); transition.hasExitTime = false; transition.duration = .12f; transition.canTransitionToSelf = false; transition.AddCondition(AnimatorConditionMode.Equals, i, "Motion");
            EditorUtility.SetDirty(state); EditorUtility.SetDirty(transition);
        }
        EditorUtility.SetDirty(machine); EditorUtility.SetDirty(controller); AssetDatabase.SaveAssets(); return controller;
    }
}
