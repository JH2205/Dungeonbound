using System;
using System.Collections.Generic;
using System.Linq;
using FPSGame;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

public static partial class RogueliteBuilder
{
    const float EntranceSpring = 2.08f;
    const float EntranceRadius = 1.65f;

    static void BuildEntranceArt(Transform entrance)
    {
        var art = new GameObject("Entrance Portal Art").transform;
        art.SetParent(entrance, false);
        Vector3 position = art.position;
        for (int side = -1; side <= 1; side += 2)
        {
            PlaceFit("pillar_decorated", position + Vector3.right * side * 2.06f,
                new Vector3(.94f, EntranceSpring + .03f, 1.14f), 0, art, true);
            var strip = Cube("Brass Inlay", position + new Vector3(side * 1.76f, 1.16f, -.58f), new Vector3(.055f, 1.62f, .05f), gold, art);
            Object.DestroyImmediate(strip.GetComponent<Collider>());
        }

        var arch = new GameObject("Segmented Stone Arch", typeof(MeshFilter), typeof(MeshRenderer));
        arch.transform.SetParent(art, false);
        var archMesh = SaveEntranceArch();
        arch.GetComponent<MeshFilter>().sharedMesh = archMesh;
        arch.GetComponent<MeshRenderer>().sharedMaterials = new[] { stone, iron, gold };

        var step = Cube("Portal Threshold", position + new Vector3(0, .045f, -.3f), new Vector3(4.75f, .09f, 1.75f), stone, art);
        Object.DestroyImmediate(step.GetComponent<Collider>());
        var threshold = Cube("Inner Threshold", position + new Vector3(0, .105f, -.12f), new Vector3(3.42f, .10f, 1.12f), iron, art);
        Object.DestroyImmediate(threshold.GetComponent<Collider>());

        var shader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/Shaders/DungeonEntrance.shader");
        if (shader == null) throw new InvalidOperationException("Dungeon entrance shader is missing.");
        var material = MaterialAsset("DungeonEntrance", shader);
        var surface = GameObject.CreatePrimitive(PrimitiveType.Quad);
        surface.name = "Animated Portal Surface";
        surface.transform.SetParent(art, false);
        surface.transform.localPosition = new Vector3(0, 2.31f, .06f);
        surface.transform.localScale = new Vector3(5.2f, 4.9f, 1);
        material.SetVector("_Opening", new Vector4(EntranceRadius, EntranceSpring, .15f, 0));
        material.SetVector("_PlaneSize", new Vector4(5.2f, 4.9f, -.14f, 0));
        EditorUtility.SetDirty(material);
        var renderer = surface.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        Object.DestroyImmediate(surface.GetComponent<Collider>());

        var light = new GameObject("Portal Cast Light").AddComponent<Light>();
        light.transform.SetParent(art, false);
        light.transform.localPosition = new Vector3(0, 1.92f, -.72f);
        light.type = LightType.Point;
        light.range = 6.6f;
        light.intensity = 3.8f;
        light.color = new Color(.31f, .64f, 1);
        light.shadows = LightShadows.None;
        Sign(entrance.name, position + new Vector3(0, 5.03f, -.22f), new Vector2(8, .9f), 4, art);
        AssetDatabase.SaveAssetIfDirty(archMesh);
        AssetDatabase.SaveAssetIfDirty(material);
    }

    static Mesh SaveEntranceArch()
    {
        const int segments = 11;
        const float outerRadius = 2.55f;
        var vertices = new List<Vector3>();
        var triangles = new[] { new List<int>(), new List<int>(), new List<int>() };

        void Face(int material, params Vector3[] points)
        {
            int first = vertices.Count;
            vertices.AddRange(points);
            for (int i = 1; i < points.Length - 1; i++)
            {
                triangles[material].Add(first);
                triangles[material].Add(first + i);
                triangles[material].Add(first + i + 1);
            }
        }

        for (int i = 0; i < segments; i++)
        {
            float start = i * Mathf.PI / segments + .011f;
            float end = (i + 1) * Mathf.PI / segments - .011f;
            Vector3 Point(float angle, float radius, float depth) => new Vector3(
                radius * Mathf.Cos(angle), EntranceSpring + radius * Mathf.Sin(angle), depth);

            // Ramp the inner stone edge down toward the recessed portal surface.
            Vector3 innerStart = Point(start, EntranceRadius - .015f, -.33f);
            Vector3 innerEnd = Point(end, EntranceRadius - .015f, -.33f);
            Vector3 faceInnerStart = Point(start, EntranceRadius + .15f, -.55f);
            Vector3 faceInnerEnd = Point(end, EntranceRadius + .15f, -.55f);
            Vector3 outerStart = Point(start, outerRadius, -.55f);
            Vector3 outerEnd = Point(end, outerRadius, -.55f);
            Vector3 backOuterStart = Point(start, outerRadius, .55f);
            Vector3 backOuterEnd = Point(end, outerRadius, .55f);
            Vector3 backInnerStart = Point(start, EntranceRadius - .015f, .55f);
            Vector3 backInnerEnd = Point(end, EntranceRadius - .015f, .55f);

            Face(i == segments / 2 ? 1 : 0, faceInnerStart, faceInnerEnd, outerEnd, outerStart);
            Face(1, innerStart, innerEnd, faceInnerEnd, faceInnerStart);
            Face(1, backInnerStart, backInnerEnd, innerEnd, innerStart);
            Face(0, outerStart, outerEnd, backOuterEnd, backOuterStart);
            Face(0, backInnerStart, backOuterStart, backOuterEnd, backInnerEnd);
            Face(0, innerStart, faceInnerStart, outerStart, backOuterStart, backInnerStart);
            Face(0, backInnerEnd, backOuterEnd, outerEnd, faceInnerEnd, innerEnd);

            float trim = EntranceRadius + .19f;
            Face(2, Point(start, trim, -.555f), Point(end, trim, -.555f),
                Point(end, trim + .045f, -.555f), Point(start, trim + .045f, -.555f));
        }

        string path = Generated + "DungeonEntranceArch.asset";
        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        bool isNew = mesh == null;
        if (isNew) mesh = new Mesh { name = "Dungeon Entrance Arch" };
        mesh.Clear();
        mesh.SetVertices(vertices);
        mesh.subMeshCount = triangles.Length;
        for (int i = 0; i < triangles.Length; i++) mesh.SetTriangles(triangles[i], i);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        if (isNew) AssetDatabase.CreateAsset(mesh, path);
        else EditorUtility.SetDirty(mesh);
        return mesh;
    }

    [MenuItem("Dungeonbound/Update Hub Portal")]
    public static void UpdateHubPortal()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        var scene = EditorSceneManager.OpenScene(ScenePath);
        var entrance = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<RogueInteractable>(true))
            .Single(item => item.kind == InteractionKind.DungeonEntrance).transform;
        foreach (string name in new[] { "Entrance Portal Art", "Portal Lintel", "Portal Glow", "pillar_decorated", entrance.name, "Warm Lantern" })
        {
            while (entrance.Find(name) is Transform oldArt) Object.DestroyImmediate(oldArt.gameObject);
        }

        dungeonMaterial = AssetDatabase.LoadAssetAtPath<Material>(Generated + "DungeonAtlas.mat");
        stone = AssetDatabase.LoadAssetAtPath<Material>(Generated + "DarkStone.mat");
        iron = AssetDatabase.LoadAssetAtPath<Material>(Generated + "Iron.mat");
        gold = AssetDatabase.LoadAssetAtPath<Material>(Generated + "Gold.mat");
        font = PrepareFont();
        BuildEntranceArt(entrance);
        if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save the hub scene.");
        Debug.Log("DUNGEONBOUND_HUB_PORTAL_OK");
    }
}
