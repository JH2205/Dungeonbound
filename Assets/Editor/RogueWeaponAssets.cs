using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using FPSGame;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

// 이전 에셋 버전의 총 모델을 전투 코드에 다시 연결
public static class RogueWeaponAssets
{
    const string Art = "Assets/Art/ToonShooter/";
    const string Generated = "Assets/RogueliteGenerated/";
    public static readonly string[] Models = { "Pistol", "Shotgun", "Smg", "Sniper" };

    [MenuItem("Tools/Roguelite/Restore Gun Assets")]
    public static void Restore()
    {
        if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play mode first.");
        var scene = EditorSceneManager.OpenScene(RogueliteBuilder.ScenePath);
        var weapons = Object.FindFirstObjectByType<WeaponManager>();
        ApplyPlayer(weapons);
        foreach (string name in new[] { "Enemy", "HeavyEnemy" })
        {
            string path = Generated + name + "Dungeon.prefab";
            var root = PrefabUtility.LoadPrefabContents(path);
            ApplyEnemy(root.GetComponent<EnemyAI>(), name == "HeavyEnemy");
            PrefabUtility.SaveAsPrefabAsset(root, path);
            PrefabUtility.UnloadPrefabContents(root);
        }
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        Debug.Log("ROGUE_WEAPON_ASSETS_RESTORED");
    }

    public static void ApplyPlayer(WeaponManager manager)
    {
        var report = new StringBuilder();
        for (int index = 0; index < manager.weapons.Length; index++)
        {
            var weapon = manager.weapons[index];
            var old = weapon.transform.Find("AssetGun");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            foreach (var renderer in weapon.GetComponentsInChildren<Renderer>(true)) renderer.enabled = false;
            var gun = Create(Models[index], weapon.transform);
            gun.name = "AssetGun";
            Vector3 target = manager.playerCamera.transform.InverseTransformPoint(weapon.transform.position);
            report.AppendLine(weapon.name + " original root=" + target.ToString("F3") + " holder=" + (weapon.weaponHolder != null ? weapon.weaponHolder.name : "null"));
            var camera = manager.playerCamera.transform;
            PositionPlayerGun(weapon, gun, camera, index);
            foreach (var renderer in gun.GetComponentsInChildren<Renderer>(true))
            { renderer.enabled = true; renderer.shadowCastingMode = ShadowCastingMode.Off; renderer.receiveShadows = false; }
            report.AppendLine(Models[index] + " muzzle=" + camera.InverseTransformPoint(weapon.muzzlePoint.position).ToString("F4") + " forward=" + camera.InverseTransformDirection(weapon.muzzlePoint.forward).ToString("F4"));
        }
        manager.startingWeaponIndex = 0;
        for (int index = 0; index < manager.weapons.Length; index++)
            manager.weapons[index].gameObject.SetActive(index == manager.startingWeaponIndex);
        manager.switchDuration = .22f;
        Directory.CreateDirectory("Validation");
        File.WriteAllText("Validation/weapon-assets-setup.txt", report.ToString());
    }

    static void PositionPlayerGun(WeaponController weapon, GameObject gun, Transform camera, int index)
    {
        Align(gun, weapon.transform, new[] { .62f, .88f, .76f, 1.06f }[index]);
        // 화면 오른쪽 아래의 총구가 조준점 쪽을 향하도록 배치한다.
        var targetTip = new Vector3(.23f, -.18f, new[] { .82f, .98f, .9f, 1.1f }[index]);
        Vector3 worldTarget = camera.TransformPoint(targetTip);
        Vector3 desiredDirection = (camera.TransformPoint(new Vector3(0, 0, 25)) - worldTarget).normalized;
        gun.transform.rotation = Quaternion.FromToRotation(weapon.transform.forward, desiredDirection) * gun.transform.rotation;
        var worldTip = weapon.transform.TransformPoint(TipAlong(gun, weapon.transform, weapon.transform.InverseTransformDirection(desiredDirection)));
        gun.transform.position += worldTarget - worldTip;
        SetMuzzle(weapon, gun, desiredDirection);
    }

    public static void ApplyEnemy(EnemyAI enemy, bool heavy, string modelOverride = null)
    {
        var weapon = enemy.enemyWeapon;
        var old = weapon.transform.Find("AssetGun");
        if (old != null) Object.DestroyImmediate(old.gameObject);
        foreach (var renderer in weapon.GetComponentsInChildren<Renderer>(true)) renderer.enabled = false;
        var gun = Create(modelOverride ?? (heavy ? "Ak47" : "Pistol"), weapon.transform);
        gun.name = "AssetGun";
        Align(gun, weapon.transform, heavy ? .85f : .52f);
        var center = new Bounds(Vertices(gun, weapon.transform)[0], Vector3.zero);
        foreach (var vertex in Vertices(gun, weapon.transform)) center.Encapsulate(vertex);
        gun.transform.localPosition += new Vector3(-center.center.x, -center.center.y, .18f - center.center.z);
        SetMuzzle(weapon, gun, weapon.transform.forward);
        foreach (var renderer in gun.GetComponentsInChildren<Renderer>(true)) renderer.enabled = true;
    }

    static GameObject Create(string name, Transform parent)
    {
        var source = AssetDatabase.LoadAssetAtPath<GameObject>(Art + name + ".glb");
        if (source == null) throw new InvalidOperationException("Missing gun model: " + name);
        var gun = (GameObject)PrefabUtility.InstantiatePrefab(source);
        gun.transform.SetParent(parent, false);
        gun.transform.localPosition = Vector3.zero;
        gun.transform.localRotation = Quaternion.Euler(0, 270, 0);
        RemapMaterials(gun);
        return gun;
    }

    static void Align(GameObject gun, Transform space, float length)
    {
        Vector3 axis = BarrelAxis(gun, space);
        gun.transform.localRotation = Quaternion.FromToRotation(axis, Vector3.forward) * gun.transform.localRotation;
        var vertices = Vertices(gun, space);
        float size = vertices.Max(v => v.z) - vertices.Min(v => v.z);
        gun.transform.localScale *= length / size;
    }

    public static Vector3 Tip(List<Vector3> vertices)
    {
        float front = vertices.Max(v => v.z), back = vertices.Min(v => v.z);
        float band = Mathf.Clamp((front - back) * .006f, .002f, .006f);
        var face = vertices.Where(v => v.z >= front - band).ToArray();
        return new Vector3(face.Average(v => v.x), face.Average(v => v.y), front);
    }

    public static Vector3 TipAlong(GameObject gun, Transform space, Vector3 axis)
    {
        var vertices = Vertices(gun, space);
        float front = vertices.Max(v => Vector3.Dot(v, axis)), back = vertices.Min(v => Vector3.Dot(v, axis));
        var face = vertices.Where(v => Vector3.Dot(v, axis) >= front - Mathf.Clamp((front - back) * .006f, .002f, .006f)).ToArray();
        return face.Aggregate(Vector3.zero, (a, b) => a + b) / face.Length;
    }

    static void SetMuzzle(WeaponController weapon, GameObject gun, Vector3 direction)
    {
        Vector3 axis = weapon.transform.InverseTransformDirection(direction).normalized;
        weapon.muzzlePoint.position = weapon.transform.TransformPoint(TipAlong(gun, weapon.transform, axis)) + direction * .003f;
        weapon.muzzlePoint.rotation = Quaternion.LookRotation(direction, weapon.transform.up);
        if (weapon.muzzleFlashLight != null)
        {
            weapon.muzzleFlashLight.transform.SetParent(weapon.muzzlePoint, false);
            weapon.muzzleFlashLight.transform.localPosition = Vector3.zero;
        }
        if (weapon.muzzleFlashParticles != null)
        {
            weapon.muzzleFlashParticles.transform.SetParent(weapon.muzzlePoint, false);
            weapon.muzzleFlashParticles.transform.localPosition = Vector3.zero;
        }
    }

    public static List<Vector3> Vertices(GameObject gun, Transform space)
    {
        var vertices = new List<Vector3>();
        foreach (var filter in gun.GetComponentsInChildren<MeshFilter>(true))
            vertices.AddRange(filter.sharedMesh.vertices.Select(v => space.InverseTransformPoint(filter.transform.TransformPoint(v))));
        if (vertices.Count == 0) throw new InvalidOperationException("No gun geometry: " + gun.name);
        return vertices;
    }

    // 총열의 긴 모서리를 기준으로 방향을 잡아 손잡이의 기울기는 제외
    public static Vector3 BarrelAxis(GameObject gun, Transform space)
    {
        var edges = new List<Vector3>();
        foreach (var filter in gun.GetComponentsInChildren<MeshFilter>(true))
        {
            var vertices = filter.sharedMesh.vertices; var triangles = filter.sharedMesh.triangles;
            for (int t = 0; t < triangles.Length; t += 3) for (int k = 0; k < 3; k++)
            {
                var a = space.InverseTransformPoint(filter.transform.TransformPoint(vertices[triangles[t + k]]));
                var b = space.InverseTransformPoint(filter.transform.TransformPoint(vertices[triangles[t + (k + 1) % 3]]));
                if ((b - a).sqrMagnitude > 1e-10f) edges.Add(b - a);
            }
        }
        float cutoff = edges.Max(e => e.magnitude) * .35f;
        var candidates = edges.Where(e => e.magnitude > cutoff).ToArray();
        float best = -1; var axis = Vector3.forward;
        foreach (var candidate in candidates)
        {
            var direction = candidate.normalized;
            float score = candidates.Where(e => Mathf.Abs(Vector3.Dot(direction, e.normalized)) > .9997f).Sum(e => e.magnitude);
            if (score > best) { best = score; axis = direction; }
        }
        if (axis.z < 0) axis = -axis;
        return axis;
    }

    static void RemapMaterials(GameObject gun)
    {
        foreach (var renderer in gun.GetComponentsInChildren<Renderer>(true))
        {
            var materials = renderer.sharedMaterials;
            for (int i = 0; i < materials.Length; i++)
            {
                var source = materials[i];
                var color = source.HasProperty("baseColorFactor") ? source.GetColor("baseColorFactor") : source.HasProperty("_BaseColor") ? source.GetColor("_BaseColor") : Color.gray;
                string path = Generated + "Gun_" + ColorUtility.ToHtmlStringRGBA(color) + ".mat";
                var material = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (material == null)
                {
                    material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                    material.SetColor("_BaseColor", color); material.SetFloat("_Smoothness", .12f);
                    AssetDatabase.CreateAsset(material, path);
                }
                materials[i] = material;
            }
            renderer.sharedMaterials = materials;
        }
    }
}
