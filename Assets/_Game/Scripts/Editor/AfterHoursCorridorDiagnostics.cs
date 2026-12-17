using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEditor.SceneManagement;

// Run on the original preview before rebuilding its assets.
public static class AfterHoursCorridorDiagnostics
{
    public static void Before()
    {
        EditorSceneManager.OpenScene("Assets/_Game/Art/Environment/Corridor/AH_Corridor_Preview.unity");
        if(Object.FindObjectsByType<MeshRenderer>().Any(r=>r.name=="SM_AH_Sockets")) throw new System.InvalidOperationException("Before capture is reserved for the original 12-part kit.");
        var camera = Camera.main;
        var data = camera.GetUniversalAdditionalCameraData();
        var lights = Object.FindObjectsByType<Light>();
        var closest = lights.Where(l => l.type == LightType.Point)
            .OrderBy(l => Vector3.Distance(camera.transform.position,l.transform.position)).First();
        Debug.Log($"BASELINE camera {camera.transform.position:F5} rotation {camera.transform.rotation:F5} FOV {camera.fieldOfView} post {data.renderPostProcessing} ambient {RenderSettings.ambientLight}");
        foreach(var light in lights) Debug.Log($"BASELINE {light.name} {light.type} at {light.transform.position} intensity {light.intensity} enabled {light.enabled}");
        Capture(camera,"Logs/Corridor_Warmup.png");
        Capture(camera,"ArtSource/Blender/Unity_Before.png");
        closest.enabled=false;
        Capture(camera,"Logs/Corridor_NoLight.png");
        closest.enabled=true;
        var tube=Object.FindObjectsByType<MeshRenderer>()
            .Where(r=>r.name.StartsWith("SM_AH_Tubes")).OrderBy(r=>Vector3.Distance(r.bounds.center,closest.transform.position)).First();
        var original=tube.sharedMaterial;
        var dark=new Material(original);
        dark.DisableKeyword("_EMISSION");
        dark.SetColor("_EmissionColor",Color.black);
        tube.sharedMaterial=dark;
        Capture(camera,"Logs/Corridor_NoEmission.png");
        tube.sharedMaterial=original;
        var volume = new GameObject("Bloom isolation").AddComponent<Volume>();
        volume.isGlobal=true;
        volume.priority=10000;
        volume.sharedProfile=ScriptableObject.CreateInstance<VolumeProfile>();
        volume.sharedProfile.Add<Bloom>(true).intensity.Override(0);
        Capture(camera,"Logs/Corridor_NoBloom.png");
    }

    public static void Capture(Camera camera,string path)
    {
        var rt=RenderTexture.GetTemporary(960,540,24,RenderTextureFormat.ARGB32);
        rt.antiAliasing=1;
        var oldTarget=camera.targetTexture;
        var previous=RenderTexture.active;
        bool asyncShaders=UnityEditor.ShaderUtil.allowAsyncCompilation;
        try {
            UnityEditor.ShaderUtil.allowAsyncCompilation=false;
            camera.targetTexture=rt;
            camera.Render();
            RenderTexture.active=rt;
            var tex=new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false);
            tex.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);
            tex.Apply();
            File.WriteAllBytes(path,tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
        } finally {
            UnityEditor.ShaderUtil.allowAsyncCompilation=asyncShaders;
            camera.targetTexture=oldTarget;
            RenderTexture.active=previous;
            RenderTexture.ReleaseTemporary(rt);
        }
    }

    const string PlayTestKey = "AfterHours.VerifyCorridorWalk";
    static int step;
    static Vector3 start;

    public static void VerifyInPlay()
    {
        EditorSceneManager.OpenScene("Assets/_Game/Art/Environment/Corridor/AH_Corridor_Preview.unity");
        UnityEditor.SessionState.SetBool(PlayTestKey,true);
        UnityEditor.EditorApplication.EnterPlaymode();
    }

    [UnityEditor.InitializeOnLoadMethod]
    static void InstallPlayCheck()
    {
        UnityEditor.EditorApplication.playModeStateChanged += state => {
            if (state == UnityEditor.PlayModeStateChange.EnteredPlayMode && UnityEditor.SessionState.GetBool(PlayTestKey,false))
                UnityEditor.EditorApplication.update += CheckStep;
        };
    }

    static void CheckStep()
    {
        try {
            var camera = Camera.main;
            var lighting = camera.GetComponent<AfterHours.CorridorPreviewLighting>();
            var player = camera.GetComponentInParent<AfterHours.SlicePlayer>();
            var body = player.GetComponent<CharacterController>();
            if (step == 0) {
                player.enabled=false;
                if (!lighting.dayProbe || !lighting.nightProbe || !lighting.lit.IsKeywordEnabled("_EMISSION") ||
                    Mathf.Abs(camera.fieldOfView-75)>.01f || Mathf.Abs(camera.transform.position.y-1.65f)>.09f)
                    throw new System.Exception("Saved scene, lens or materials differ from preview");
                lighting.SetNight(true);
                if(lighting.middleLamp.enabled || lighting.middleTubes.sharedMaterial!=lighting.unlit ||
                    lighting.probe.customBakedTexture!=lighting.nightProbe) throw new System.Exception("Night switch");
                Capture(camera,"Logs/CorridorPlayNight.png");
                lighting.SetNight(false);
                Capture(camera,"Logs/CorridorPlayDay.png");
                start = body.transform.position;
                camera.transform.rotation=Quaternion.LookRotation(new Vector3(-.17f,-.38f,-1));
            }
            body.Move(new Vector3(0,-.023f,-.10f));
            float distance=start.z-body.transform.position.z;
            if (Mathf.Abs(distance-(step+1)*.1f)>.035f || Mathf.Abs(body.transform.position.y-start.y)>.08f)
                throw new System.Exception("Character interrupted at "+distance);
            if(step%2==0) Capture(camera,"Logs/CorridorPlayWalk_"+step.ToString("D3")+".png");
            if(++step<90) return;
            if(!body.isGrounded) throw new System.Exception("Lost floor crossing");
            Debug.Log("AH_PLAY_PASS: 9.00m, actual preview player, 45 moving frames, two joints, night/day toggle.");
            EndPlayCheck(0);
        } catch (System.Exception e) {
            Debug.LogException(e);
            EndPlayCheck(1);
        }
    }

    static void EndPlayCheck(int exitCode)
    {
        UnityEditor.EditorApplication.update-=CheckStep;
        UnityEditor.SessionState.EraseBool(PlayTestKey);
        UnityEditor.EditorApplication.Exit(exitCode);
    }

    public static void InspectWindowAssembly()
    {
        EditorSceneManager.OpenScene("Assets/_Game/Art/Environment/Corridor/AH_Corridor_Preview.unity");
        var scene=UnityEditor.EditorWindow.GetWindow<UnityEditor.SceneView>();
        scene.LookAtDirect(new Vector3(-2.66f,1.86f,-2f),Quaternion.LookRotation(new Vector3(-1,-.05f,-.4f)),2.3f);
        var window=ScriptableObject.CreateInstance<CorridorSceneCheck>();
        window.scene=scene;
        window.ShowUtility();
        window.Focus();
    }
}
class CorridorSceneCheck : UnityEditor.EditorWindow
{
    internal UnityEditor.SceneView scene;
    int index;
    double when;
    void Update(){if(scene && UnityEditor.EditorApplication.timeSinceStartup>when) Repaint();}
    void OnGUI(){
        if(!scene || Event.current.type!=EventType.Repaint || when>UnityEditor.EditorApplication.timeSinceStartup)return;
        try {
            var mode=index==0?UnityEditor.DrawCameraMode.Textured:UnityEditor.DrawCameraMode.Wireframe;
            scene.cameraMode=UnityEditor.SceneView.GetBuiltinCameraMode(mode);
            var cam=scene.camera;
            var target=RenderTexture.GetTemporary(800,450,24);
            var old=cam.targetTexture;
            var prev=RenderTexture.active;
            cam.targetTexture=target;
            UnityEditor.Handles.DrawCamera(new Rect(0,0,800,450),cam,mode);
            RenderTexture.active=target;
            var image=new Texture2D(800,450,TextureFormat.RGB24,false);
            image.ReadPixels(new Rect(0,0,800,450),0,0);image.Apply();
            File.WriteAllBytes("Logs/WindowScene"+mode+".png",image.EncodeToPNG());
            Object.DestroyImmediate(image);
            cam.targetTexture=old;RenderTexture.active=prev;RenderTexture.ReleaseTemporary(target);
            when=UnityEditor.EditorApplication.timeSinceStartup+1;
            if(++index==2){scene=null;UnityEditor.EditorApplication.delayCall+=()=>UnityEditor.EditorApplication.Exit(0);}
        } catch(System.Exception e){Debug.LogException(e);scene=null;UnityEditor.EditorApplication.delayCall+=()=>UnityEditor.EditorApplication.Exit(1);}
    }
}

