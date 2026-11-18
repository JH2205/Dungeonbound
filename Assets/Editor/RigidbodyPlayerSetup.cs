using System;
using System.IO;
using System.Linq;
using FPSGame;
using UnityEngine;
using UnityEngine.InputSystem;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;

// 원본 씬의 플레이어를 Rigidbody 구성으로 바꾸는 에디터 도구
public static class RigidbodyPlayerSetup
{
    public const string ScenePath = "Assets/Scenes/SampleScene.unity";
    [MenuItem("Tools/Rigidbody Player/Convert Original Player")]
    public static void Convert()
    {
        if(EditorApplication.isPlaying)throw new InvalidOperationException("Stop Play mode first.");
        EditorSettings.serializationMode=SerializationMode.ForceText;
        var scene=EditorSceneManager.OpenScene(ScenePath);
        var player=UnityEngine.Object.FindFirstObjectByType<PlayerController>();
        var old=player.GetComponent<CharacterController>();
        if(old==null){Debug.Log("Player is already converted.");return;}
        var center=old.center;float radius=old.radius,height=old.height;
        UnityEngine.Object.DestroyImmediate(old);
        var capsule=player.GetComponent<CapsuleCollider>();if(capsule==null)capsule=player.gameObject.AddComponent<CapsuleCollider>();
        capsule.center=center;capsule.radius=radius;capsule.height=height;capsule.direction=1;capsule.isTrigger=false;
        const string materialPath="Assets/Materials/PlayerMovement.physicMaterial";
        var material=AssetDatabase.LoadAssetAtPath<PhysicsMaterial>(materialPath);
        if(material==null){material=new PhysicsMaterial("PlayerMovement");AssetDatabase.CreateAsset(material,materialPath);}
        material.staticFriction=0;material.dynamicFriction=0;material.bounciness=0;material.frictionCombine=PhysicsMaterialCombine.Minimum;material.bounceCombine=PhysicsMaterialCombine.Minimum;
        capsule.sharedMaterial=material;EditorUtility.SetDirty(material);
        var body=player.GetComponent<Rigidbody>();if(body==null)body=player.gameObject.AddComponent<Rigidbody>();
        body.mass=80;body.useGravity=false;body.isKinematic=false;body.linearDamping=0;body.angularDamping=0;
        body.constraints=RigidbodyConstraints.FreezeRotationX|RigidbodyConstraints.FreezeRotationZ;
        body.interpolation=RigidbodyInterpolation.Interpolate;body.collisionDetectionMode=CollisionDetectionMode.ContinuousDynamic;
        var input=player.GetComponent<PlayerInput>();input.notificationBehavior=PlayerNotifications.SendMessages;input.defaultActionMap="Player";
        var serialized=new SerializedObject(player);serialized.FindProperty("playerInput").objectReferenceValue=input;serialized.ApplyModifiedPropertiesWithoutUndo();
        // 씬에 들어 있던 NavMesh를 별도 파일로 저장해 보존
        Directory.CreateDirectory("Assets/Navigation");AssetDatabase.Refresh();
        foreach(var surface in UnityEngine.Object.FindObjectsByType<NavMeshSurface>(FindObjectsSortMode.None))
        {
            if(surface.navMeshData==null)throw new InvalidOperationException("Original baked NavMesh is missing.");
            if(string.IsNullOrEmpty(AssetDatabase.GetAssetPath(surface.navMeshData)))
            {
                var data=UnityEngine.Object.Instantiate(surface.navMeshData);data.name=surface.name+"NavMesh";
                AssetDatabase.CreateAsset(data,"Assets/Navigation/"+data.name+".asset");surface.RemoveData();surface.navMeshData=data;surface.AddData();
            }
        }
        PlayerSettings.productName="FirstPersonShooter v1.1";
        PlayerSettings.bundleVersion="1.1";
        EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();Directory.CreateDirectory("Validation");
        File.WriteAllText("Validation/setup.txt","Converted original SampleScene player. Capsule center="+center+", radius="+radius+", height="+height+". Input System Send Messages -> callbacks -> FixedUpdate Rigidbody.linearVelocity. Original weapon/enemy/wave scripts are unchanged.\n");
        Debug.Log("RIGIDBODY_PLAYER_SETUP_OK");
    }
    public static void BuildAndRun(){Convert();RigidbodyPlayerValidation.Run();}
}
