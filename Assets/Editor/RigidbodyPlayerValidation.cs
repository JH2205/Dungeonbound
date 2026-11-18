using System;
using System.IO;
using System.Linq;
using System.Collections;
using System.Collections.Generic;
using FPSGame;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEditor;
using UnityEditor.SceneManagement;

// 플레이 모드에서 이동과 전투를 자동 점검하고 결과를 파일로 저장
public static class RigidbodyPlayerValidation
{
    static bool oldEnabled;static EnterPlayModeOptions oldOptions;static double deadline;
    public static void Run()
    {
        Directory.CreateDirectory("Validation");
        EditorSceneManager.OpenScene(RigidbodyPlayerSetup.ScenePath);
        oldEnabled=EditorSettings.enterPlayModeOptionsEnabled;oldOptions=EditorSettings.enterPlayModeOptions;
        EditorSettings.enterPlayModeOptionsEnabled=true;EditorSettings.enterPlayModeOptions=EnterPlayModeOptions.DisableDomainReload;
        deadline=EditorApplication.timeSinceStartup+200;EditorApplication.update+=Watch;EditorApplication.playModeStateChanged+=Entered;EditorApplication.isPlaying=true;
    }
    static void Watch(){if(EditorApplication.timeSinceStartup>deadline)Finish(false,"Rigidbody player validation timeout");}
    static void Entered(PlayModeStateChange state)
    {
        if(state!=PlayModeStateChange.EnteredPlayMode)return;EditorApplication.playModeStateChanged-=Entered;
        new GameObject("RigidbodyPlayerTests").AddComponent<RigidbodyPlayerTestRunner>().Begin();
    }
    public static void Finish(bool ok,string report)
    {
        Time.timeScale=1;Directory.CreateDirectory("Validation");File.WriteAllText("Validation/results.txt",report);
        Debug.Log((ok?"RIGIDBODY_PLAYER_VALIDATION_OK":"RIGIDBODY_PLAYER_VALIDATION_FAILED")+"\n"+report);
        EditorApplication.update-=Watch;EditorApplication.isPlaying=false;EditorSettings.enterPlayModeOptionsEnabled=oldEnabled;EditorSettings.enterPlayModeOptions=oldOptions;
        EditorApplication.delayCall+=()=>EditorApplication.Exit(ok?0:1);
    }
}
// 가상 키보드와 마우스, 패드 입력으로 실제 동작을 확인
public class RigidbodyPlayerTestRunner:MonoBehaviour
{
    readonly List<string> checks=new List<string>(),errors=new List<string>();
    Keyboard keyboard;Mouse mouse;Gamepad pad;PlayerController player;Rigidbody body;CapsuleCollider capsule;PlayerInput input;
    InputSettings.BackgroundBehavior oldBackground;
    InputSettings.EditorInputBehaviorInPlayMode oldEditorInput;
    bool oldRunInBackground;
    public void Begin(){DontDestroyOnLoad(gameObject);Application.logMessageReceived+=Log;StartCoroutine(Guard(Test()));}
    void Log(string m,string stack,LogType type){if(type==LogType.Exception||type==LogType.Error||type==LogType.Assert)errors.Add(m+"\n"+stack);}
    void Check(bool condition,string message){if(!condition)throw new Exception("FAIL: "+message);checks.Add("PASS: "+message);}
    IEnumerator Guard(IEnumerator test)
    {
        while(true)
        {
            object item;
            try{if(!test.MoveNext())break;item=test.Current;}
            catch(Exception e){Complete(false,e.ToString());yield break;}
            yield return item;
        }
        Complete(errors.Count==0,"");
    }
    void Complete(bool ok,string extra)
    {
        Application.logMessageReceived-=Log;
        foreach(var device in new InputDevice[]{keyboard,mouse,pad})if(device!=null&&device.added)InputSystem.RemoveDevice(device);
        InputSystem.settings.backgroundBehavior=oldBackground;
        InputSystem.settings.editorInputBehaviorInPlayMode=oldEditorInput;
        Application.runInBackground=oldRunInBackground;
        RigidbodyPlayerValidation.Finish(ok,string.Join("\n",checks)+"\n"+extra+"\nRuntime errors: "+errors.Count+"\n"+string.Join("\n",errors));
    }
    void Keys(params Key[] keys){keyboard.MakeCurrent();InputSystem.QueueStateEvent(keyboard,new KeyboardState(keys));}
    void MouseButtons(bool fire){mouse.MakeCurrent();InputSystem.QueueStateEvent(mouse,new MouseState{buttons=(ushort)(fire?1:0)});}
    void ResetPosition(float x=0,float z=0,float feet=.03f)
    {
        Keys();MouseButtons(false);body.linearVelocity=Vector3.zero;
        body.position=new Vector3(x,capsule.height*.5f-capsule.center.y+feet,z);Physics.SyncTransforms();
    }
    float HorizontalSpeed()=>new Vector2(body.linearVelocity.x,body.linearVelocity.z).magnitude;
    float Feet()=>body.position.y+capsule.center.y-capsule.height*.5f;
    IEnumerator Test()
    {
        yield return new WaitForSecondsRealtime(.5f);
        oldBackground=InputSystem.settings.backgroundBehavior;oldEditorInput=InputSystem.settings.editorInputBehaviorInPlayMode;oldRunInBackground=Application.runInBackground;
        Application.runInBackground=true;
        InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
        InputSystem.settings.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        player=FindFirstObjectByType<PlayerController>();body=player.GetComponent<Rigidbody>();capsule=player.GetComponent<CapsuleCollider>();input=player.GetComponent<PlayerInput>();
        var manager=player.GetComponent<WeaponManager>();var spawner=FindFirstObjectByType<EnemySpawner>();spawner.enabled=false;
        Check(player.GetComponent<CharacterController>()==null,"Player no longer uses CharacterController");
        Check(body!=null&&capsule!=null&&!body.isKinematic&&!body.useGravity,"Dynamic Rigidbody and CapsuleCollider replace the movement component");
        Check(body.interpolation==RigidbodyInterpolation.Interpolate&&body.collisionDetectionMode==CollisionDetectionMode.ContinuousDynamic,"Interpolation and continuous collision are configured");
        Check(input.notificationBehavior==PlayerNotifications.SendMessages&&input.actions.FindAction("Player/Move")!=null,"Input Actions use PlayerInput Send Messages");
        Check(NavMesh.CalculateTriangulation().indices.Length>0,"Original baked NavMesh remains available");
        // Batch mode can start without hardware devices. Re-enable after adding test devices
        // so PlayerInput creates its InputUser through the normal OnEnable pairing path.
        input.enabled=false;
        keyboard=InputSystem.AddDevice<Keyboard>("RigidbodyTestKeyboard");mouse=InputSystem.AddDevice<Mouse>("RigidbodyTestMouse");pad=InputSystem.AddDevice<Gamepad>("RigidbodyTestGamepad");
        input.enabled=true;
        input.neverAutoSwitchControlSchemes=true;input.SwitchCurrentControlScheme("Keyboard&Mouse",keyboard,mouse);
        ResetPosition();yield return new WaitForSeconds(.4f);
        Check(player.IsGrounded&&Mathf.Abs(Feet())<.06f,"Ground probe detects the floor and gravity settles the capsule");
        var start=body.position;Keys(Key.W);yield return new WaitForSeconds(.6f);
        Check(player.MoveInput.y>.9f,"Actual keyboard input reaches OnMove callback (key="+keyboard.wKey.isPressed+", action="+input.actions.FindAction("Player/Move").ReadValue<Vector2>()+", map="+input.currentActionMap+", focused="+Application.isFocused+")");
        Check(body.position.z-start.z>2.5f&&Mathf.Abs(HorizontalSpeed()-player.walkSpeed)<.15f,"W moves forward at the configured walk speed");
        Keys();yield return new WaitForSeconds(.3f);
        Check(player.MoveInput==Vector2.zero&&HorizontalSpeed()<.05f,"Releasing the key cancels input and stops movement");
        ResetPosition();yield return new WaitForSeconds(.2f);Keys(Key.W,Key.D);yield return new WaitForSeconds(.6f);
        Check(HorizontalSpeed()<=player.walkSpeed+.1f&&body.position.x>1&&body.position.z>1,"Diagonal movement is normalized");
        ResetPosition();yield return new WaitForSeconds(.2f);Keys(Key.W,Key.LeftShift);yield return new WaitForSeconds(.6f);
        Check(player.SprintHeld&&Mathf.Abs(HorizontalSpeed()-player.sprintSpeed)<.15f,"OnSprint switches to sprint speed");
        Keys();yield return new WaitForSeconds(.25f);
        Check(!player.SprintHeld&&HorizontalSpeed()<.05f,"Releasing Shift clears the sprint callback state");
        ResetPosition();yield return new WaitForSeconds(.3f);
        var wall=GameObject.CreatePrimitive(PrimitiveType.Cube);wall.name="ValidationWall";wall.transform.position=new Vector3(0,1.5f,4);wall.transform.localScale=new Vector3(6,3,.3f);Physics.SyncTransforms();
        Keys(Key.W,Key.LeftShift);yield return new WaitForSeconds(.9f);
        Check(capsule.bounds.max.z<=wall.GetComponent<Collider>().bounds.min.z+.04f,"Sprint collision does not pass through a wall");
        Check(Mathf.Abs(Feet())<.08f&&Mathf.Abs(Mathf.DeltaAngle(0,player.transform.eulerAngles.x))<.1f,"Wall contact does not lift or topple the player");
        Keys();Destroy(wall);ResetPosition();yield return new WaitForSeconds(.3f);
        float baseY=body.position.y,peak=baseY;Keys(Key.Space);
        float jumpEnd=Time.time+1.6f;bool ascended=false;
        while(Time.time<jumpEnd){peak=Mathf.Max(peak,body.position.y);ascended|=body.linearVelocity.y>3;yield return null;}
        Check(ascended&&peak-baseY>1.5f&&peak-baseY<2.1f,"OnJump produces the expected jump height");
        Check(player.IsGrounded&&Mathf.Abs(body.position.y-baseY)<.08f,"Gravity lands the player; holding jump does not repeat it");
        Keys();yield return new WaitForSeconds(.1f);Keys(Key.Space);yield return new WaitForSeconds(.15f);Keys();yield return new WaitForSeconds(.04f);Keys(Key.Space);
        yield return new WaitForSeconds(.7f);Check(body.position.y-baseY<2.1f,"A second airborne press does not create a double jump");
        Keys();yield return new WaitForSeconds(.8f);
        // Queue a jump shortly before landing to exercise the buffered input path.
        body.position+=Vector3.up*.7f;body.linearVelocity=Vector3.down*2;Physics.SyncTransforms();
        float bufferDeadline=Time.time+2;
        while(!(Feet()<.22f&&body.linearVelocity.y<0)&&Time.time<bufferDeadline)yield return null;
        Keys(Key.Space);yield return new WaitForSeconds(.16f);
        Check(body.linearVelocity.y>2&&Feet()>.15f,"A buffered jump is accepted at landing");
        Keys();yield return new WaitForSeconds(1.5f);ResetPosition();yield return new WaitForSeconds(.3f);
        // A short raised platform provides a real ledge for coyote time.
        var platform=GameObject.CreatePrimitive(PrimitiveType.Cube);platform.name="ValidationPlatform";platform.transform.position=new Vector3(5,2,0);platform.transform.localScale=new Vector3(3,1,3);
        ResetPosition(5,0,2.53f);yield return new WaitForSeconds(.4f);Keys(Key.D);
        float ledgeDeadline=Time.time+2;while(player.IsGrounded&&Time.time<ledgeDeadline)yield return null;
        Keys(Key.D,Key.Space);yield return new WaitForSeconds(.08f);
        Check(body.linearVelocity.y>3,"Coyote time accepts a jump just after leaving a ledge");
        Keys();Destroy(platform);ResetPosition();yield return new WaitForSeconds(.3f);
        float yawBefore=player.playerCamera.eulerAngles.y;InputSystem.QueueDeltaStateEvent(mouse.delta,new Vector2(100,-40));yield return null;yield return null;
        Check(Mathf.Abs(Mathf.DeltaAngle(yawBefore,player.playerCamera.eulerAngles.y))>5,"OnLook receives mouse delta and rotates the view");
        var look=player.playerCamera.rotation;yield return new WaitForSeconds(.25f);
        Check(Quaternion.Angle(look,player.playerCamera.rotation)<.1f,"Mouse look does not drift without new pointer input");
        InputSystem.QueueDeltaStateEvent(mouse.delta,new Vector2(0,2000));yield return null;yield return null;
        Check(Mathf.Abs(Mathf.DeltaAngle(0,player.playerCamera.eulerAngles.x))<=80.1f,"Camera pitch remains within its limits");
        // Restore the view through input, not direct manipulation of private yaw/pitch.
        InputSystem.QueueDeltaStateEvent(mouse.delta,new Vector2(-100,-2000));yield return null;yield return null;
        InputSystem.QueueDeltaStateEvent(mouse.delta,new Vector2(0,80/player.mouseSensitivity));yield return null;yield return null;
        input.SwitchCurrentControlScheme("Gamepad",pad);InputSystem.QueueStateEvent(pad,new GamepadState{leftStick=new Vector2(.3f,.4f)});yield return new WaitForSeconds(.5f);
        Check(player.MoveInput.magnitude>.2f&&player.MoveInput.magnitude<.7f&&HorizontalSpeed()<player.walkSpeed*.8f,"Gamepad analog movement preserves partial stick input");
        yawBefore=player.playerCamera.eulerAngles.y;InputSystem.QueueStateEvent(pad,new GamepadState{rightStick=new Vector2(.5f,0)});yield return new WaitForSeconds(.25f);
        Check(Mathf.Abs(Mathf.DeltaAngle(yawBefore,player.playerCamera.eulerAngles.y))>8,"Held gamepad look rotates continuously");
        InputSystem.QueueStateEvent(pad,new GamepadState());yield return null;input.SwitchCurrentControlScheme("Keyboard&Mouse",keyboard,mouse);
        // Aim at a stationary target using the actual camera direction after the look tests.
        ResetPosition();yield return new WaitForSeconds(.3f);
        var targetPos=player.playerCamera.position+player.playerCamera.forward*6;targetPos.y=0;
        var target=Instantiate(spawner.enemyPrefab,targetPos,Quaternion.identity).GetComponent<EnemyAI>();target.enabled=false;target.GetComponent<NavMeshAgent>().enabled=false;
        Physics.SyncTransforms();
        var aim=(target.GetComponent<Collider>().bounds.center-player.playerCamera.position).normalized;
        float aimYaw=Mathf.Atan2(aim.x,aim.z)*Mathf.Rad2Deg;
        float aimPitch=-Mathf.Asin(aim.y)*Mathf.Rad2Deg;
        InputSystem.QueueDeltaStateEvent(mouse.delta,new Vector2(Mathf.DeltaAngle(player.playerCamera.eulerAngles.y,aimYaw)/player.mouseSensitivity,-(aimPitch-Mathf.DeltaAngle(0,player.playerCamera.eulerAngles.x))/player.mouseSensitivity));
        yield return null;yield return null;
        int ammo=manager.GetCurrentWeapon().currentClip;MouseButtons(true);yield return new WaitForSeconds(.45f);MouseButtons(false);yield return new WaitForSeconds(.2f);
        Check(manager.GetCurrentWeapon().currentClip<ammo,"OnAttack fires the existing weapon and consumes ammo");
        int releasedClip=manager.GetCurrentWeapon().currentClip;yield return new WaitForSeconds(.3f);
        Check(manager.GetCurrentWeapon().currentClip==releasedClip,"Releasing fire stops the attack callback");
        Check(GameManager.Instance.scoreText.text!="SCORE: 0","Hits kill an enemy and award the original score");
        Keys(Key.R);yield return new WaitForSeconds(.08f);Keys();yield return new WaitForSeconds(1.8f);
        Check(manager.GetCurrentWeapon().currentClip==manager.GetCurrentWeapon().magazineSize,"Keyboard R still reloads through WeaponManager (clip="+manager.GetCurrentWeapon().currentClip+", reserve="+manager.GetCurrentWeapon().currentReserve+", reloading="+manager.GetCurrentWeapon().IsReloading()+", keyboard="+Keyboard.current.name+")");
        for(int i=1;i<4;i++)
        {
            Keys(new[]{Key.Digit1,Key.Digit2,Key.Digit3,Key.Digit4}[i]);yield return new WaitForSeconds(.08f);Keys();yield return new WaitForSeconds(.4f);
            var weapon=manager.GetCurrentWeapon();Check(weapon==manager.weapons[i],"Weapon "+i+" selection is preserved");
            int clip=weapon.currentClip;MouseButtons(true);yield return new WaitForSeconds(.09f);MouseButtons(false);yield return new WaitForSeconds(.1f);
            Check(weapon.currentClip<clip,"Weapon "+i+" fires through the input callback");
        }
        float fov=player.playerCamera.GetComponent<Camera>().fieldOfView;InputSystem.QueueStateEvent(mouse,new MouseState{buttons=2});yield return new WaitForSeconds(.4f);
        Check(player.playerCamera.GetComponent<Camera>().fieldOfView<fov-10,"Sniper zoom remains connected");MouseButtons(false);
        player.TakeDamage(50);foreach(var weapon in manager.weapons)weapon.currentReserve=0;
        var supplyPrefab=spawner.enemyPrefab.GetComponent<EnemyAI>().supplyPickupPrefab;
        var supply=Instantiate(supplyPrefab,capsule.bounds.center,Quaternion.identity);yield return new WaitForSeconds(.3f);
        Check(supply==null&&Mathf.Abs(player.currentHealth-65)<.1f,"Rigidbody trigger contact picks up the original health supply");
        Check(manager.weapons.All(w=>w.currentReserve==(int)(w.maxReserveAmmo*.2f)),"Supply replenishes all four weapons");
        foreach(var enemy in FindObjectsByType<EnemyAI>(FindObjectsSortMode.None))Destroy(enemy.gameObject);
        var shooter=Instantiate(spawner.enemyPrefab,new Vector3(0,0,6),Quaternion.identity).GetComponent<EnemyAI>();
        float health=player.currentHealth;float shotDeadline=Time.time+4;
        while(player.currentHealth>=health&&Time.time<shotDeadline)yield return null;
        Check(player.currentHealth<health,"Original enemy projectile damages the Rigidbody player");Destroy(shooter.gameObject);
        spawner.enabled=true;yield return new WaitForSeconds(6.5f);
        Check(FindObjectsByType<EnemyAI>(FindObjectsSortMode.None).Any(e=>e.GetComponent<NavMeshAgent>().isOnNavMesh),"Wave spawning still places enemies on the original NavMesh");spawner.enabled=false;
        Capture(player.playerCamera.GetComponent<Camera>());
        player.TakeDamage(1000);Check(player.IsDead&&GameManager.Instance.IsGameOver()&&Time.timeScale==0,"Death enters the original game-over flow");
        var stopped=body.position;Keys(Key.W);yield return new WaitForSecondsRealtime(.2f);Check(Vector3.Distance(stopped,body.position)<.001f,"Game over stops player movement");
        Keys();yield return null;int oldScene=SceneManager.GetActiveScene().handle;Keys(Key.R);
        float restartDeadline=Time.realtimeSinceStartup+8;
        while(SceneManager.GetActiveScene().handle==oldScene&&Time.realtimeSinceStartup<restartDeadline)yield return null;
        Keys();yield return new WaitForSecondsRealtime(.5f);
        var restarted=FindFirstObjectByType<PlayerController>();
        Check(restarted!=null&&restarted!=player&&restarted.GetComponent<Rigidbody>()!=null&&restarted.GetComponent<CharacterController>()==null,"R restarts into the converted Rigidbody scene");
        Check(!GameManager.Instance.IsGameOver()&&Time.timeScale==1&&restarted.currentHealth==restarted.maxHealth,"Restart restores health and normal game time");
        Check(errors.Count==0,"No runtime errors in movement and gameplay scenarios");
    }
    static void Capture(Camera camera)
    {
        var canvas=UnityEngine.Object.FindFirstObjectByType<Canvas>();var mode=canvas.renderMode;var oldCamera=canvas.worldCamera;
        canvas.renderMode=RenderMode.ScreenSpaceCamera;canvas.worldCamera=camera;canvas.planeDistance=.1f;
        var rt=new RenderTexture(1600,900,24);camera.targetTexture=rt;Canvas.ForceUpdateCanvases();camera.Render();
        var old=RenderTexture.active;RenderTexture.active=rt;var image=new Texture2D(1600,900,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,1600,900),0,0);image.Apply();
        File.WriteAllBytes("Validation/gameplay.png",image.EncodeToPNG());RenderTexture.active=old;camera.targetTexture=null;canvas.renderMode=mode;canvas.worldCamera=oldCamera;Destroy(image);Destroy(rt);
    }
}
