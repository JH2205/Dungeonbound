using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

// 모델 크기와 애니메이션 이름을 확인하는 에디터 도구
public static class RogueAssetInspector
{
    public static void Inspect()
    {
        var report = new StringBuilder();
        foreach (string path in AssetDatabase.FindAssets("t:Model", new[] { "Assets/Art" }).Select(AssetDatabase.GUIDToAssetPath))
        {
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            var model = Object.Instantiate(source);
            var renderers = model.GetComponentsInChildren<Renderer>();
            if (renderers.Length > 0)
            {
                var bounds = renderers[0].bounds;
                foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
                report.AppendLine(path + " size=" + bounds.size + " min=" + bounds.min);
                report.AppendLine(" clips=" + string.Join(",", AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().Select(c => c.name)));
            }
            Object.DestroyImmediate(model);
        }
        Directory.CreateDirectory("Validation");
        File.WriteAllText("Validation/asset-inspection.txt", report.ToString());
        Debug.Log("ROGUE_ASSET_INSPECTION_OK");
    }
}
