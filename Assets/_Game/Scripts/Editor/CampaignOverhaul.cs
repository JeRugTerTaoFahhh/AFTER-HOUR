using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using Unity.AI.Navigation;
using Object=UnityEngine.Object;
namespace AfterHours.Editor
{
    public static class CampaignOverhaul
    {
        static bool applying,noDialogs;
        [Serializable] public class Inspection
        {
            public string scenePath,phase,timeUtc;
            public bool applying,playing,compiling,updating,dirty;
            public int stairwells,landings,landingDoors,navigationSurfaces,bakedSurfaces,legacyTravelMarkers;
        }
        static string phase="Idle";
        [MenuItem("AFTER HOURS/Apply Overhaul To Open Campaign",false,0)]
        public static void Apply(){Run(false);}
        public static void ApplyAutomated(){Run(true);}
        public static string InspectOpenCampaign()
        {
            var state=new Inspection{phase=phase,timeUtc=DateTime.UtcNow.ToString("o"),applying=applying,playing=EditorApplication.isPlaying,compiling=EditorApplication.isCompiling,updating=EditorApplication.isUpdating};
            var game=Object.FindAnyObjectByType<CampaignDirector>();
            if(game!=null){state.scenePath=game.gameObject.scene.path;state.dirty=game.gameObject.scene.isDirty;}
            foreach(var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include))
            {
                if(t.name=="Physical Stairwell")state.stairwells++;
                if(t.name=="Landing F2"||t.name=="Landing F3"||t.name=="Landing F4"||t.name=="Landing F5")state.landings++;
            }
            foreach(var i in Object.FindObjectsByType<CampaignInteractable>(FindObjectsInactive.Include)){if(i.landingFloor>=2&&i.landingFloor<=5)state.landingDoors++;if(i.action==CampaignInteractable.Action.Travel)state.legacyTravelMarkers++;}
            foreach(var n in Object.FindObjectsByType<NavMeshSurface>()){state.navigationSurfaces++;if(n.navMeshData!=null)state.bakedSurfaces++;}
            return JsonUtility.ToJson(state,true);
        }
        static void Progress(string value)
        {
            phase=value;Directory.CreateDirectory("Assets/_Game/Documentation");File.WriteAllText("Assets/_Game/Documentation/OverhaulOperationStatus.json",InspectOpenCampaign());
        }
        static void Inform(string message){if(!noDialogs)EditorUtility.DisplayDialog("AFTER HOURS",message,"OK");}
        static void Run(bool automated)
        {
            if(applying)return;
            noDialogs=automated;applying=true;
            try{Progress("Started");ApplyCore();}
            catch(Exception e){Progress("Failed: "+e.GetType().Name+": "+e.Message);throw;}
            finally{applying=false;noDialogs=false;Progress(phase);}
        }
        static void ApplyCore()
        {
            if(EditorApplication.isPlaying){Progress("Stopped: exit Play Mode first");return;}
            var game=Object.FindAnyObjectByType<CampaignDirector>();if(game==null){Progress("Stopped: no campaign in open scene");Inform("Open the existing Full Game scene first.");return;}
            if(noDialogs){if(string.IsNullOrEmpty(game.gameObject.scene.path))throw new InvalidOperationException("Save the scene to an asset path first.");if(game.gameObject.scene.isDirty&&!EditorSceneManager.SaveScene(game.gameObject.scene))throw new IOException("Could not save existing scene before backup.");}
            else if(!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()){Progress("Cancelled");return;}
            Progress("Preparing audio");
            PrepareAudio(game);
            string path=game.gameObject.scene.path;
            if(!string.IsNullOrEmpty(path)){Directory.CreateDirectory("Backups");File.Copy(path,"Backups/BeforeStairs_"+DateTime.UtcNow.ToString("yyyyMMdd_HHmmss")+".unity",false);if(File.Exists(path+".meta"))File.Copy(path+".meta","Backups/BeforeStairs_"+DateTime.UtcNow.ToString("yyyyMMdd_HHmmss")+".meta",false);}
            if(GameObject.Find("Physical Stairwell")!=null)
            {
                Progress("Already applied: inspect counts and navigation before any repair");
                Inform("Physical stairs already exist. Existing geometry retained. Inspect the scene before re-baking navigation.");return;
            }
            Progress("Creating physical stairs");
            Undo.SetCurrentGroupName("AFTER HOURS campaign overhaul");
            foreach(var item in Object.FindObjectsByType<CampaignInteractable>(FindObjectsInactive.Include))if(item.action==CampaignInteractable.Action.Travel)Undo.DestroyObjectImmediate(item.gameObject);
            foreach(var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include))
            {
                if(t==null)continue;
                if(t.name.StartsWith("Elevator doors"))
                {
                    var capMaterial=AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Materials/Campaign_Wall.mat");
                    if(capMaterial!=null)Box("Former lift opening / temporary wall",t.position+Vector3.up*.35f,new Vector3(2.2f,3.1f,.15f),capMaterial,t.parent);
                    Undo.DestroyObjectImmediate(t.gameObject);
                }
                else if(t.name=="Sign / LIFT / OUT OF SERVICE")Undo.DestroyObjectImmediate(t.gameObject);
            }
            var root=new GameObject("Physical Stairwell");Undo.RegisterCreatedObjectUndo(root,"Create physical stairwell");
            var stone=Material("Stair stone",new Color(.35f,.36f,.34f));var trim=Material("Stair metal",new Color(.13f,.15f,.16f));var pale=Material("Stair walls",new Color(.65f,.63f,.54f));
            const string settingsPath="Assets/_Game/ScriptableObjects/StairwellSettings.asset";
            var settings=AssetDatabase.LoadAssetAtPath<StairwellSettings>(settingsPath);if(settings==null){settings=ScriptableObject.CreateInstance<StairwellSettings>();AssetDatabase.CreateAsset(settings,settingsPath);}
            int steps=Mathf.CeilToInt(1.8f/Mathf.Clamp(settings.targetRiser,.15f,.18f));float riseHeight=1.8f/steps,tread=Mathf.Clamp(settings.tread,.28f,.3f),width=Mathf.Clamp(settings.clearWidth,1.2f,1.6f),halfZ=-19.5f-steps*tread;
            for(int floor=2;floor<=5;floor++)
            {
                float y=BuildingLayout.Y(floor);
                Box("Landing F"+floor,new Vector3(-37.25f,y-.1f,-17.95f),new Vector3(6.5f,.2f,3.1f),stone,root.transform);
                if(floor<5)
                {
                    for(int s=0;s<steps;s++)
                    {
                        float rise=(s+1)*riseHeight;
                        // Individual riser-height treads: stacked flights must not have a flat, solid underside.
                        Box("Step up A",new Vector3(-39.6f,y+rise-riseHeight*.5f,-19.5f-(s+.5f)*tread),new Vector3(width,riseHeight,tread),stone,root.transform);
                        Box("Step up B",new Vector3(-36.1f,y+1.8f+rise-riseHeight*.5f,halfZ+(s+.5f)*tread),new Vector3(width,riseHeight,tread),stone,root.transform);
                    }
                    Box("Half landing",new Vector3(-37.8f,y+1.7f,halfZ-.75f),new Vector3(5.3f,.2f,1.5f),stone,root.transform);
                    Rail(new Vector3(-39.6f-width*.5f,y+.9f,-19.5f),new Vector3(-39.6f-width*.5f,y+2.7f,halfZ),trim,root.transform);
                    Rail(new Vector3(-36.1f+width*.5f,y+2.7f,halfZ),new Vector3(-36.1f+width*.5f,y+4.5f,-19.5f),trim,root.transform);
                    Rail(new Vector3(-39.6f+width*.5f,y+.9f,-19.5f),new Vector3(-39.6f+width*.5f,y+2.7f,halfZ),trim,root.transform);
                    Rail(new Vector3(-36.1f-width*.5f,y+2.7f,halfZ),new Vector3(-36.1f-width*.5f,y+4.5f,-19.5f),trim,root.transform);
                }
                var lamp=new GameObject("Landing light F"+floor);lamp.transform.SetParent(root.transform,false);lamp.transform.position=new Vector3(-37.5f,y+2.9f,-17.6f);var light=lamp.AddComponent<Light>();light.type=LightType.Point;light.range=7;light.intensity=.9f;
                if(floor!=4)
                {
                    var floorRoot=GameObject.Find("Floor_"+floor);
                    if(floorRoot!=null)
                    {
                        foreach(var t in floorRoot.GetComponentsInChildren<Transform>())if(t.name=="Stair lobby west")Undo.DestroyObjectImmediate(t.gameObject);
                    }
                }
                Box("Landing entry upper wall",new Vector3(-34,y+1.55f,-16.65f),new Vector3(.16f,3.1f,.5f),pale,root.transform);
                Box("Landing entry lower wall",new Vector3(-34,y+1.55f,-20.4f),new Vector3(.16f,3.1f,3.2f),pale,root.transform);
                Box("Landing door lintel",new Vector3(-34,y+2.7f,-18),new Vector3(.16f,.8f,1.6f),pale,root.transform);
                LandingDoor(floor,y,trim,pale,root.transform);
            }
            Box("Stairwell west wall",new Vector3(-40.5f,6,-20.1f),new Vector3(.16f,15,8),pale,root.transform);
            Box("Stairwell south wall",new Vector3(-37.3f,6,halfZ-1.6f),new Vector3(6.5f,15,.16f),pale,root.transform);
            Box("Stairwell north wall",new Vector3(-37.3f,6,-16.3f),new Vector3(6.5f,15,.16f),pale,root.transform);
            if(game.GetComponent<FloorRegistry>()==null)Undo.AddComponent<FloorRegistry>(game.gameObject);
            if(game.GetComponent<GhostEncounterDirector>()==null)Undo.AddComponent<GhostEncounterDirector>(game.gameObject);
            game.player.GetComponent<CharacterController>().stepOffset=.25f;game.player.GetComponent<CharacterController>().slopeLimit=45;
            // One continuous bake joins the existing floor geometry and the new stairwell without warp links.
            Progress("Baking navigation");
            foreach(var surface in Object.FindObjectsByType<NavMeshSurface>())surface.RemoveData();
            foreach(var surface in Object.FindObjectsByType<NavMeshSurface>())Undo.DestroyObjectImmediate(surface);
            var navRoot=GameObject.Find("Continuous Building Navigation")??new GameObject("Continuous Building Navigation");
            var nav=navRoot.AddComponent<NavMeshSurface>();nav.collectObjects=CollectObjects.All;nav.useGeometry=NavMeshCollectGeometry.PhysicsColliders;nav.overrideVoxelSize=true;nav.voxelSize=.05f;
            nav.BuildNavMesh();Directory.CreateDirectory("Assets/_Game/Scenes/Navigation");AssetDatabase.Refresh();
            if(nav.navMeshData!=null)AssetDatabase.CreateAsset(nav.navMeshData,AssetDatabase.GenerateUniqueAssetPath("Assets/_Game/Scenes/Navigation/ContinuousStairs.asset"));
            EditorSceneManager.MarkSceneDirty(game.gameObject.scene);EditorSceneManager.SaveScene(game.gameObject.scene);AssetDatabase.SaveAssets();
            Progress("Saved: scene and navigation assets written; Play Mode not tested");
            Inform("Existing scene upgraded in place.\nPhysical stairs 2-3-4-5; F3 keyed door; F4 permanently locked; elevator markers removed.\nContinuous navigation baked.\nRun Play Mode acceptance checks; no runtime result is implied.");
        }
        static void PrepareAudio(CampaignDirector game)
        {
            Directory.CreateDirectory("Assets/_Game/Resources");AssetDatabase.Refresh();const string path="Assets/_Game/Resources/HorrorAudioLibrary.asset";
            var library=AssetDatabase.LoadAssetAtPath<HorrorAudioLibrary>(path);if(library==null){library=ScriptableObject.CreateInstance<HorrorAudioLibrary>();AssetDatabase.CreateAsset(library,path);}
            game.audioDirector.library=library;EditorUtility.SetDirty(game.audioDirector);
            string mixerResult=CampaignMixerFactory.Ensure(library);Directory.CreateDirectory("Logs");File.WriteAllText("Logs/AudioIntegrationStatus.txt",mixerResult);
            foreach(var text in Object.FindObjectsByType<TextMesh>())if(text.text.StartsWith("A: CAMPUS UPLINK")){Undo.RecordObject(text,"Update network clues");text.text="R17: perimeter feed\nD12: workstation bank\nS04: archive vault";}
            foreach(var document in game.documents)if(document!=null&&document.body.Contains("near the lift")){document.body=document.body.Replace("near the lift","beside the stair lobby");EditorUtility.SetDirty(document);}
            EditorSceneManager.MarkSceneDirty(game.gameObject.scene);AssetDatabase.SaveAssets();
        }
        static void LandingDoor(int floor,float y,Material metal,Material wall,Transform parent)
        {
            var pivot=new GameObject("Landing door hinge F"+floor).transform;pivot.SetParent(parent,false);pivot.position=new Vector3(-34,y,-18.7f);
            var leaf=new GameObject("Glass landing door F"+floor);leaf.transform.SetParent(pivot,false);leaf.transform.localPosition=new Vector3(0,1.1f,.7f);
            var col=leaf.AddComponent<BoxCollider>();col.size=new Vector3(.1f,2.2f,1.4f);
            foreach(float z in new[]{-.65f,.65f})LocalBox("Black frame",new Vector3(0,0,z),new Vector3(.12f,2.2f,.1f),metal,leaf.transform);
            foreach(float height in new[]{-1.05f,0,1.05f})LocalBox("Black frame",new Vector3(0,height,0),new Vector3(.12f,.1f,1.4f),metal,leaf.transform);
            var glass=AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Materials/Campaign_Glass.mat")??wall;
            var pane=LocalBox("Frosted glass",Vector3.zero,new Vector3(.025f,2,1.2f),glass,leaf.transform);Object.DestroyImmediate(pane.GetComponent<Collider>());
            var door=leaf.AddComponent<CampaignInteractable>();door.action=CampaignInteractable.Action.Door;door.hinge=pivot;door.landingFloor=floor;door.displayName="Floor "+floor+" landing door";door.permanentlyLocked=floor==4;door.requiredKey=floor==3?"floor3_key":floor==5?"phone":"";door.automaticForGhost=floor!=4;
            var obstacle=leaf.AddComponent<NavMeshObstacle>();obstacle.shape=NavMeshObstacleShape.Box;obstacle.size=new Vector3(.1f,2.2f,1.4f);obstacle.carving=true;
            leaf.AddComponent<NavMeshModifier>().ignoreFromBuild=true;
            if(floor==4)Box("F4 inaccessible corridor cap",new Vector3(-33.8f,y+1.55f,-18),new Vector3(.1f,3.1f,1.7f),wall,parent);
        }
        static Material Material(string name,Color c){string p="Assets/_Game/Materials/"+name.Replace(' ','_')+".mat";var m=AssetDatabase.LoadAssetAtPath<Material>(p);if(m!=null)return m;m=new Material(Shader.Find("Universal Render Pipeline/Lit"));m.color=c;AssetDatabase.CreateAsset(m,p);return m;}
        static GameObject Box(string name,Vector3 p,Vector3 size,Material m,Transform parent){var o=GameObject.CreatePrimitive(PrimitiveType.Cube);o.name=name;o.transform.SetParent(parent,false);o.transform.position=p;o.transform.localScale=size;o.GetComponent<Renderer>().sharedMaterial=m;return o;}
        static GameObject LocalBox(string n,Vector3 p,Vector3 s,Material m,Transform parent){var o=Box(n,Vector3.zero,s,m,parent);o.transform.localPosition=p;return o;}
        static void Rail(Vector3 a,Vector3 b,Material m,Transform parent){var o=Box("Metal handrail",(a+b)*.5f,new Vector3(.055f,.055f,(b-a).magnitude),m,parent);o.transform.rotation=Quaternion.LookRotation(b-a);foreach(var p in new[]{a,b})Box("Railing post",p-Vector3.up*.45f,new Vector3(.045f,.9f,.045f),m,parent);}
    }
}
