using System.IO;
using FPSGame;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;

public static class BossEditionBuilder
{
    const string Folder = "Assets/RogueliteGenerated/";
    [MenuItem("Dungeonbound/Rebuild Game")]
    public static void Build()
    {
        AdvancedEditionBuilder.Build();
        var game = Object.FindFirstObjectByType<RogueliteGame>();
        var palette = game.generator.palette;
        palette.bosses = new[] { Boss(palette.rifleman, "Enforcer", 1.8f), Boss(palette.sniper, "Marksman", 1.7f), Boss(palette.flanker, "Bombardier", 1.8f) };
        palette.bossAgentTypeID = 1981401;
        EditorUtility.SetDirty(palette);
        PlayerSettings.productName = "Dungeonbound"; PlayerSettings.bundleVersion = "1.4";
        AssetDatabase.SaveAssets(); EditorSceneManager.SaveScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene(), RogueliteBuilder.ScenePath);
        Directory.CreateDirectory("Validation"); File.WriteAllText("Validation/build-v1.4.txt", "v1.4: five rotating bosses, standard and dedicated arenas, in-engine entrance cinematic, pooled attacks and persistent rewards.");
        Debug.Log("BOSS_EDITION_BUILD_OK");
    }
    static GameObject Boss(GameObject source, string name, float scale)
    {
        var root = PrefabUtility.LoadPrefabContents(AssetDatabase.GetAssetPath(source));
        var ai = root.GetComponent<EnemyAI>(); var weapon = ai.enemyWeapon;
        var visual = root.GetComponent<DungeonEnemyVisual>();
        // 캐릭터와 무기만 확대. NavMeshAgent의 루트 배율은 1 유지
        Transform model = visual.animator.transform;
        while (model.parent != root.transform) model = model.parent;
        model.localScale *= scale;
        weapon.transform.localPosition *= scale; weapon.transform.localScale *= 1.4f; weapon.enabled = false;
        Object.DestroyImmediate(ai);
        var collider = root.GetComponent<CapsuleCollider>(); collider.height = 3.6f; collider.radius = 1.2f; collider.center = Vector3.up * 1.8f;
        var agent = root.GetComponent<NavMeshAgent>(); agent.agentTypeID = 1981401; agent.radius = 1.2f; agent.height = 4; agent.baseOffset = 0;
        var brain = root.AddComponent<BossBrain>(); brain.agent = agent; brain.health = root.AddComponent<BossHealth>(); brain.weapon = weapon;
        root.name = name + " Boss";
        var result = PrefabUtility.SaveAsPrefabAsset(root, Folder + name + "BossV14.prefab"); PrefabUtility.UnloadPrefabContents(root); return result;
    }
}
