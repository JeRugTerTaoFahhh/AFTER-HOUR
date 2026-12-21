using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using Unity.AI.Navigation;
using Object=UnityEngine.Object;

namespace AfterHours.Editor
{
    public static class FullGameBuilder
    {
        const string Root="Assets/_Game";
        static Material wall,floor,ceiling,wood,metal,paper,green,black,skin,shirt;
        static string assetFolder;
        static CampaignDirector game;
        static readonly List<HorrorEventManager.EventBinding> bindings=new List<HorrorEventManager.EventBinding>();
        static readonly Dictionary<string,List<Light>> roomLights=new Dictionary<string,List<Light>>();
        static readonly Dictionary<int,Transform> arrivals=new Dictionary<int,Transform>();
        static readonly Dictionary<int,Transform> roots=new Dictionary<int,Transform>();
        static GameObject deskPrefab,chairPrefab,rackPrefab,phonePrefab,officeDeskPrefab,officeChairPrefab,labChairPrefab,workstationPrefab;
        static GameObject[] officeDeskVariants;
        static Renderer hauntedMonitor;
        [MenuItem("AFTER HOURS/Build Full Game (Phases 2-7)",false,1)]
        public static void Build()
        {
            if(EditorApplication.isPlaying) { EditorUtility.DisplayDialog("AFTER HOURS","Stop Play Mode before building a scene.","OK");return; }
            if(!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            BuildInto(null,false);
        }
        // folder==null creates a fresh Campaign folder; otherwise the scene and navigation assets in that folder are replaced.
        public static string BuildInto(string folder,bool quiet)
        {
            Directory.CreateDirectory(Root+"/Scenes");Directory.CreateDirectory(Root+"/Materials");Directory.CreateDirectory(Root+"/ScriptableObjects");Directory.CreateDirectory(Root+"/Prefabs");
            assetFolder=folder??AssetDatabase.GenerateUniqueAssetPath(Root+"/Scenes/Campaign");Directory.CreateDirectory(assetFolder);AssetDatabase.Refresh();
            var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            bindings.Clear();roomLights.Clear();arrivals.Clear();roots.Clear();hauntedMonitor=null;
            Materials(); CreatePrefabs();
            var layout=AssetDatabase.LoadAssetAtPath<BuildingLayout>(Root+"/ScriptableObjects/BuildingLayout.asset");
            if(layout==null) { layout=ScriptableObject.CreateInstance<BuildingLayout>();AssetDatabase.CreateAsset(layout,Root+"/ScriptableObjects/BuildingLayout.asset"); }
            // The authored defaults are the source of truth; refresh the stored copy so it can never drift from them.
            layout.floors=BuildingLayout.DefaultFloors();layout.sourceNote=CreateInstanceNote();EditorUtility.SetDirty(layout);
            var manager=new GameObject("AFTER HOURS / Campaign");game=manager.AddComponent<CampaignDirector>();
            game.audioDirector=manager.AddComponent<CampaignAudio>();game.horror=manager.AddComponent<HorrorEventManager>();game.puzzle=manager.AddComponent<ServerPuzzle>();game.hud=manager.AddComponent<CampaignHUD>();
            missingFound=false;exitTable=null;leafletSpot=null;foreach(var f in layout.floors) CreateFloor(f);
            foreach(var f in layout.floors) ConnectFloors(f.floor);
            var startRoom=Array.Find(layout.floors[0].rooms,r=>r.id=="class_a");
            var player=CreatePlayer(new Vector3(startRoom.West+2.9f,.05f,(startRoom.South+startRoom.North)*.5f));
            player.transform.rotation=Quaternion.Euler(0,270,0);
            game.player=player;game.initialSpawn=Point("Start / classroom 2A",player.transform.position,roots[2],270);
            var ghostObject=Professor("Professor / placeholder",Vector3.zero,manager.transform);
            var agent=ghostObject.AddComponent<NavMeshAgent>();agent.radius=.28f;agent.height=1.8f;agent.speed=1.5f;agent.angularSpeed=160;agent.acceleration=12;agent.stoppingDistance=.35f;
            game.ghost=ghostObject.AddComponent<SliceGhost>();
            var session=manager.AddComponent<SliceSession>();session.player=player;session.ghost=game.ghost;session.microphone=manager.AddComponent<SliceMicrophone>();game.microphone=session.microphone;
            game.audioDirector.player=player;game.audioDirector.ghost=game.ghost;
            PlaceStory();
            game.documents=Array.ConvertAll(new[]{"research_notice","merit_flyer","night_memo","keybox_log","newspaper_fire","student_note","records","computer_log","office_key","resistor_1","resistor_2","resistor_3","resistorchart","morsechart","belief_substitute","belief_dusk","belief_rollcall"},id=>AssetDatabase.LoadAssetAtPath<CampaignDocument>(Root+"/ScriptableObjects/"+id+".asset"));
            if(Array.IndexOf(game.documents,null)>=0) throw new InvalidOperationException("A story document asset is missing.");
            game.endingGhost=Professor("Ending professor",new Vector3(0,-3.6f,-45),manager.transform);game.endingGhost.SetActive(false);
            game.sightingFigure=Professor("Sighting figure",new Vector3(0,-3.6f,-48),manager.transform);game.sightingFigure.SetActive(false);
            Courtyard();
            // Bake static colliders only. Actors are created after the surfaces, but excluded explicitly.
            player.gameObject.AddComponent<NavMeshModifier>().ignoreFromBuild=true;
            ghostObject.AddComponent<NavMeshModifier>().ignoreFromBuild=true;
            foreach(var root in roots.Values)
            {
                var surface=root.gameObject.AddComponent<NavMeshSurface>();surface.collectObjects=CollectObjects.Children;surface.useGeometry=NavMeshCollectGeometry.PhysicsColliders;surface.overrideVoxelSize=true;surface.voxelSize=.07f;
                surface.BuildNavMesh();
                if(surface.navMeshData!=null) AssetDatabase.CreateAsset(surface.navMeshData,assetFolder+"/NavMesh_"+root.name+".asset");
            }
            ghostObject.transform.position=game.officeGhostSpawn.position;
            game.horror.bindings=bindings.ToArray();
            RenderSettings.ambientMode=AmbientMode.Flat;RenderSettings.ambientLight=new Color(.075f,.085f,.105f);RenderSettings.fog=true;RenderSettings.fogMode=FogMode.ExponentialSquared;RenderSettings.fogColor=new Color(.045f,.055f,.075f);RenderSettings.fogDensity=.012f;
            var sun=new GameObject("Moonlight").AddComponent<Light>();sun.type=LightType.Directional;sun.intensity=.13f;sun.color=new Color(.4f,.53f,.7f);sun.transform.rotation=Quaternion.Euler(40,-25,0);sun.shadows=LightShadows.None;
            string path=assetFolder+"/AfterHours_FullGame.unity";EditorSceneManager.SaveScene(scene,path);
            var buildScenes=new List<EditorBuildSettingsScene>{new EditorBuildSettingsScene(path,true)};
            foreach(var s in EditorBuildSettings.scenes) if(s.path!=path) buildScenes.Add(s);EditorBuildSettings.scenes=buildScenes.ToArray();
            AssetDatabase.SaveAssets();Selection.activeGameObject=manager;
            if(!quiet) EditorUtility.DisplayDialog("AFTER HOURS","Full campaign scene created. Press Play, then NEW GAME.\n\n2 -> 5 -> 3 -> 2 -> ending\nQ phone / Tab inventory / Esc pause\n\nFloor transitions are marked at the stairs. Layout scale is estimated; red marks are door locations only.\n\nUse AFTER HOURS > Validate Open Campaign before a Windows build.","OK");
            return path;
        }
        static string CreateInstanceNote() { var t=ScriptableObject.CreateInstance<BuildingLayout>();string note=t.sourceNote;Object.DestroyImmediate(t);return note; }
        static void Materials()
        {
            wall=Mat("Wall",new Color(.58f,.61f,.57f));floor=Mat("Floor",new Color(.27f,.3f,.29f));ceiling=Mat("Ceiling",new Color(.35f,.39f,.38f));wood=Mat("Wood",new Color(.24f,.13f,.065f));metal=Mat("Metal",new Color(.16f,.19f,.2f));paper=Mat("Paper",new Color(.9f,.85f,.7f));green=Mat("Exit",new Color(.05f,.42f,.2f),true);black=Mat("Black",new Color(.025f,.028f,.035f));skin=Mat("Skin",new Color(.29f,.28f,.24f));shirt=Mat("Shirt",new Color(.53f,.51f,.44f));
        }
        static Material Mat(string name,Color color,bool emission=false)
        {
            string path=Root+"/Materials/Campaign_"+name+".mat";var m=AssetDatabase.LoadAssetAtPath<Material>(path);if(m!=null)return m;
            var shader=Shader.Find("Universal Render Pipeline/Lit");if(shader==null) throw new InvalidOperationException("URP/Lit shader is missing.");
            m=new Material(shader);m.color=color;m.SetFloat("_Smoothness",.13f);
            if(name=="Glass") { m.SetFloat("_Surface",1);m.SetFloat("_SrcBlend",(float)BlendMode.SrcAlpha);m.SetFloat("_DstBlend",(float)BlendMode.OneMinusSrcAlpha);m.SetFloat("_ZWrite",0);m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");m.renderQueue=(int)RenderQueue.Transparent;m.color=new Color(color.r,color.g,color.b,.28f); }
            if(emission) { m.EnableKeyword("_EMISSION");m.SetColor("_EmissionColor",color*1.5f); }
            if(name=="Floor"||name=="Wall") { m.mainTexture=SurfaceTexture(name,color);m.color=Color.white; }
            AssetDatabase.CreateAsset(m,path);return m;
        }
        // The picture on the haunted monitor gives its own light; HorrorEventManager feeds it at run time.
        static Material ScreenFace()
        {
            string path=Root+"/Materials/Campaign_MonitorFace.mat";var m=AssetDatabase.LoadAssetAtPath<Material>(path);if(m!=null)return m;
            m=new Material(Shader.Find("Universal Render Pipeline/Unlit"));m.color=new Color(1.25f,1.25f,1.25f);AssetDatabase.CreateAsset(m,path);return m;
        }
        static Texture2D SurfaceTexture(string name,Color baseColor)
        {
            string path=Root+"/Materials/Campaign_"+name+"Texture.asset";var texture=AssetDatabase.LoadAssetAtPath<Texture2D>(path);if(texture!=null)return texture;
            texture=new Texture2D(64,64,TextureFormat.RGB24,true);texture.name=name+" / procedural";texture.wrapMode=TextureWrapMode.Repeat;texture.filterMode=FilterMode.Bilinear;
            var random=new System.Random(313);var pixels=new Color[4096];
            for(int y=0;y<64;y++)for(int x=0;x<64;x++)
            {
                float variation=(float)random.NextDouble()*.08f-.04f;
                if(name=="Floor"&&(x%8==0||y%8==0)) variation-=.13f;
                pixels[y*64+x]=new Color(Mathf.Clamp01(baseColor.r+variation),Mathf.Clamp01(baseColor.g+variation),Mathf.Clamp01(baseColor.b+variation));
            }
            texture.SetPixels(pixels);texture.Apply(true,false);AssetDatabase.CreateAsset(texture,path);return texture;
        }
        static void CreatePrefabs()
        {
            // Furniture v3: Blender-modelled Thai university furniture (UniversityProps). One collider per item keeps navigation clean.
            UniversityProps.Prepare();heldSaved.Clear();
            var desk=Furniture("TeacherDesk","Lecturer desk");
            var hide=desk.AddComponent<CampaignInteractable>();hide.action=CampaignInteractable.Action.Hide;hide.displayName="Hide under desk";hide.hidePoint=Point("Hide anchor",new Vector3(0,0,0),desk.transform);
            deskPrefab=SaveFurniture(desk,"HidingDesk",new Vector3(0,.38f,0),new Vector3(1.6f,.76f,.8f));
            chairPrefab=SaveFurniture(Furniture("LectureChair","Lecture chair"),"LectureChairV2",new Vector3(0,.45f,0),new Vector3(.62f,.9f,.5f));
            officeChairPrefab=SaveFurniture(Furniture("OfficeChair","Office chair"),"OfficeChair",new Vector3(0,.5f,0),new Vector3(.56f,1,.56f));
            labChairPrefab=SaveFurniture(Furniture("LabChair","Lab chair"),"LabChair",new Vector3(0,.5f,0),new Vector3(.56f,1,.56f));
            officeDeskPrefab=SaveFurniture(Hideable(Furniture("StaffDesk","Staff desk"),"Hide under desk"),"OfficeDesk",new Vector3(0,.38f,0),new Vector3(1.2f,.76f,.7f));
            // Same desk with different personal clutter (mug and trays / paper piles and a water bottle).
            officeDeskVariants=new[]{officeDeskPrefab,
                SaveFurniture(Hideable(Furniture("StaffDeskB","Staff desk"),"Hide under desk"),"OfficeDeskB",new Vector3(0,.38f,0),new Vector3(1.2f,.76f,.7f)),
                SaveFurniture(Hideable(Furniture("StaffDeskC","Staff desk"),"Hide under desk"),"OfficeDeskC",new Vector3(0,.38f,0),new Vector3(1.2f,.76f,.7f))};
            workstationPrefab=SaveFurniture(Hideable(Furniture("LabWorkstation","Lab workstation"),"Hide under desk"),"LabWorkstation",new Vector3(0,.38f,0),new Vector3(1.2f,.76f,.75f));
            rackPrefab=SaveFurniture(Furniture("ServerRack","Server rack"),"ServerRack",new Vector3(0,1,0),new Vector3(.6f,2,1));
            var phone=Furniture("Phone","Mobile phone");
            var screen=UniversityProps.Part(phone,"Screen");if(screen==null)throw new InvalidOperationException("Phone model has no Screen part.");
            screen.sharedMaterial=UniversityProps.Finish("Print_Phone_Lock");screen.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            foreach(var r in phone.GetComponentsInChildren<Renderer>())GameObjectUtility.SetStaticEditorFlags(r.gameObject,0);
            phonePrefab=PrefabUtility.SaveAsPrefabAsset(phone,Root+"/Prefabs/Phone.prefab");Object.DestroyImmediate(phone);
        }
        // Almost every desk and table can be crawled under: he is thorough, so the player needs the choice. He knows them all too (SliceGhost).
        static GameObject Hideable(GameObject desk,string name="Hide under table")
        {
            var hide=desk.AddComponent<CampaignInteractable>();hide.action=CampaignInteractable.Action.Hide;hide.displayName=name;
            var anchor=new GameObject("Hide anchor").transform;anchor.SetParent(desk.transform,false);hide.hidePoint=anchor;return desk;
        }
        static GameObject Furniture(string model,string name){var root=new GameObject(name);UniversityProps.Model(model,model,root.transform,Vector3.zero);return root;}
        static GameObject Prop(string model,string name,Vector3 position,float yaw,Transform parent,Vector3 center,Vector3 size)=>UniversityProps.Placed(model,name,position,yaw,parent,center,size);
        static GameObject Fixture(string model,string name,Vector3 position,float yaw,Transform parent)=>UniversityProps.Fixture(model,name,position,yaw,parent);
        static GameObject Existing(string name) { return AssetDatabase.LoadAssetAtPath<GameObject>(Root+"/Prefabs/"+name+".prefab"); }
        static GameObject SaveFurniture(GameObject template,string name,Vector3 center,Vector3 size)
        {
            foreach(var c in template.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
            var col=template.AddComponent<BoxCollider>();col.center=center;col.size=size;
            foreach(var r in template.GetComponentsInChildren<Renderer>()) GameObjectUtility.SetStaticEditorFlags(r.gameObject,StaticEditorFlags.BatchingStatic|StaticEditorFlags.OccludeeStatic);
            var prefab=PrefabUtility.SaveAsPrefabAsset(template,Root+"/Prefabs/"+name+".prefab");Object.DestroyImmediate(template);return prefab;
        }
        static void LegacyPrefabs()
        {
            var desk=new GameObject("Hiding desk");
            Box("Top",new Vector3(0,1.05f,0),new Vector3(2.6f,.16f,1.4f),wood,desk.transform);
            foreach(float x in new[]{-1.15f,1.15f}) foreach(float z in new[]{-.55f,.55f}) Box("Leg",new Vector3(x,.5f,z),new Vector3(.12f,1,.12f),metal,desk.transform);
            var hide=desk.AddComponent<CampaignInteractable>();hide.action=CampaignInteractable.Action.Hide;hide.displayName="Hide under desk";hide.hidePoint=Point("Hide anchor",new Vector3(0,0,0),desk.transform);
            deskPrefab=SavePrefab(desk,"HidingDesk");
            var chair=new GameObject("Lecture chair");Box("Seat",new Vector3(0,.5f,0),new Vector3(.48f,.08f,.5f),wood,chair.transform);Box("Back",new Vector3(0,.86f,.22f),new Vector3(.48f,.65f,.06f),wood,chair.transform);
            foreach(float x in new[]{-.19f,.19f}) foreach(float z in new[]{-.19f,.19f}) Box("Leg",new Vector3(x,.24f,z),new Vector3(.035f,.48f,.035f),metal,chair.transform);
            chairPrefab=SavePrefab(chair,"LectureChair");
            var rack=new GameObject("Server rack");Box("Rack",new Vector3(0,1,0),new Vector3(.8f,2,.7f),black,rack.transform);
            for(int i=0;i<7;i++) { Box("Server",new Vector3(0,.2f+i*.24f,-.36f),new Vector3(.68f,.15f,.035f),metal,rack.transform);Box("Status LED",new Vector3(.25f,.2f+i*.24f,-.385f),new Vector3(.025f,.025f,.01f),green,rack.transform); }
            rackPrefab=SavePrefab(rack,"ServerRack");
            var phone=new GameObject("Mobile phone");Box("Case",Vector3.zero,new Vector3(.09f,.17f,.014f),black,phone.transform);Box("Screen",new Vector3(0,0,-.009f),new Vector3(.078f,.145f,.006f),green,phone.transform);phonePrefab=SavePrefab(phone,"Phone");
        }
        static GameObject SavePrefab(GameObject template,string name)
        {
            string path=AssetDatabase.GenerateUniqueAssetPath(Root+"/Prefabs/"+name+".prefab");var prefab=PrefabUtility.SaveAsPrefabAsset(template,path);Object.DestroyImmediate(template);return prefab;
        }
        static GameObject Instantiate(GameObject prefab,Vector3 position,Transform parent,float yaw=0)
        {
            var o=(GameObject)PrefabUtility.InstantiatePrefab(prefab,parent);o.transform.position=position;o.transform.rotation=Quaternion.Euler(0,yaw,0);return o;
        }
        static void CreateFloor(FloorPlacement placement)
        {
            int f=placement.floor;float y=BuildingLayout.Y(f);var root=new GameObject("Floor_"+f).transform;roots[f]=root;
            root.gameObject.AddComponent<FloorVisibility>().floor=f;
            // Topology follows the sketch: long east-west gallery and south-facing T branch.
            Box("Main floor / gallery and room platforms",new Vector3(0,y-.1f,6.5f),new Vector3(102,.2f,13),floor,root);
            Box("Main ceiling",new Vector3(0,y+3.2f,6.5f),new Vector3(102,.2f,13),ceiling,root);
            WallZ("South gallery wall / west",-51,-27.7f,0,y,root);
            WallZ("South gallery wall / east",-17.5f,51,0,y,root);
            // No separate north gallery wall: the continuous row of rooms forms the wing's exterior wall.
            WallX("West end",-51,0,13,y,root);WallX("East end",51,0,13,y,root);
            Box("T branch floor",new Vector3(-22.6f,y-.1f,-8.2f),new Vector3(10.2f,.2f,16.4f),floor,root);
            Box("T branch ceiling",new Vector3(-22.6f,y+3.2f,-8.2f),new Vector3(10.2f,.2f,16.4f),ceiling,root);
            WallX("Branch west",-27.7f,-16.4f,0,y,root);WallX("Branch east",-17.5f,-16.4f,0,y,root);
            float officeWest=BuildingLayout.OfficeWest(f);
            LobbySlabs(y,officeWest,root);
            WallX("Stair lobby west",-34,-22,-16.4f,y,root);WallZ("Lobby south",-27,officeWest,-22,y,root);
            WallZ("Lobby north / west",-34,-27.7f,-16.4f,y,root);
            // Between the branch's east wall (x=-17.5) and the office's west wall the lobby's north edge is closed. On F2/F3 the office
            // starts west of the branch wall, so without this the pocket north of the office (no floor) showed through as a hole.
            WallZ("Lobby north / east",Mathf.Min(-17.5f,officeWest),Mathf.Max(-17.5f,officeWest),-16.4f,y,root);
            // On F5 the department office's own west wall closes the lobby's east side.
            if(f!=5) WallX("Lobby east return",officeWest,BuildingLayout.Z(594),-16.4f,y,root);
            // Solid wall beside the stair lobby: the building has no lift.
            Box("Lobby infill wall",new Vector3(-17.8f,y+1.55f,-16.35f),new Vector3(2.2f,3.1f,.15f),wall,root);
            arrivals[f]=Point("Stair arrival F"+f,new Vector3(-30,y+.05f,-18),root,0);
            // Lobby signage as printed boards: floor number on the lobby's south wall, building directory beside the small office door,
            // and a lit exit sign over the stair door.
            Printed("LevelSign","Level sign","Level_"+f,new Vector3(-24.5f,y+1.75f,-21.92f),180,root);
            Fixture("DirectoryBoard","Building directory",new Vector3(-31.6f,y+1.6f,BuildingLayout.Z(622)+.08f),180,root);
            // Lit exit boxes spill a little green onto the wall and door below them: one of the few lights that never goes off.
            Glow("exit sign",Fixture("ExitSign","Exit sign / stairs",new Vector3(-33.92f,y+2.45f,-18),-90,root).transform,new Vector3(0,-.08f,-.3f),new Color(.2f,1f,.42f),.45f,2.6f);
            float corridor=BuildingLayout.CorridorNorth*.5f;
            for(float x=-46;x<51;x+=8) { Lamp(new Vector3(x,y+2.85f,corridor),root,.95f);Box("Fluorescent housing",new Vector3(x,y+3.03f,corridor),new Vector3(1.2f,.08f,.25f),paper,root); }
            for(float z=-4;z>-21;z-=6) Lamp(new Vector3(-22.6f,y+2.8f,z),root,.8f);
            Lamp(new Vector3(-30,y+2.8f,-19),root,.85f);
            foreach(var room in placement.rooms) CreateRoom(room,f,root,placement.rooms);
            var exitBox=Box("East exit",new Vector3(50.85f,y+1.1f,2.5f),new Vector3(.12f,2.2f,1.15f),green,root);
            var east=exitBox.AddComponent<CampaignInteractable>();east.action=CampaignInteractable.Action.Exit;east.displayName=f==2?"Leave building":"East fire door / secured";east.permanentlyLocked=f!=2;
            // The interaction volume stays; what the player sees is a steel fire door with a lit exit sign above it.
            exitBox.GetComponent<Renderer>().enabled=false;
            Fixture("FireDoor","East fire door",new Vector3(50.92f,y,2.5f),90,root);
            Glow("exit sign",Fixture("ExitSign","Exit sign / east",new Vector3(50.92f,y+2.45f,2.5f),90,root).transform,new Vector3(0,-.08f,-.3f),new Color(.2f,1f,.42f),.45f,2.6f);
            CorridorDressing(f,y,root);
        }
        // Corridors are furnished like a working faculty: benches and study tables on the window side, lockers, extinguishers
        // and posters on the room fronts, odds and ends at the dead end, and wear on floors and ceilings.
        static bool missingFound;
        static Vector3? exitTable;   // the study table by the F2 exit, where the old newspaper lies
        static Vector3? leafletSpot;   // clear place on an F5 study table in the main corridor, for one of the old leaflets
        static void CorridorDressing(int f,float y,Transform root)
        {
            var rng=new System.Random(Seed("corridor",f));
            var group=new GameObject("Corridor furniture").transform;group.SetParent(root,false);
            // Window side (wall face z=0.08). Everything stays south of z=1.35 so the walking line (z 1.5-2.1) is clear.
            foreach(float slot in new[]{-43.5f,-38.5f,-34f,-12f,-7f,-2f,3f,8f,13f,18f,23f,28f,33f,38f,43f})
            {
                double roll=rng.NextDouble();if(roll<.1) continue;
                float x=slot+(float)(rng.NextDouble()-.5)*.8f;
                if(roll<.55)
                {
                    var bench=Prop("CorridorBench","Bench",new Vector3(x,y,.34f),180,group,new Vector3(0,.42f,0),new Vector3(1.8f,.84f,.44f));
                    if(rng.NextDouble()<.35) UniversityProps.Model(rng.Next(2)==0?"BackpackNavy":"BackpackGrey","Backpack",bench.transform.GetChild(0),new Vector3((float)rng.NextDouble()-.5f,.46f,0),rng.Next(-40,40));
                    if(rng.NextDouble()<.3) UniversityProps.Model("WaterBottle","Water bottle",bench.transform.GetChild(0),new Vector3((float)rng.NextDouble()*1.2f-.6f,.45f,.05f));
                }
                else
                {
                    var table=Hideable(Prop("FoldingTable","Study table",new Vector3(x,y,.45f),0,group,new Vector3(0,.37f,0),new Vector3(1.8f,.74f,.6f)));
                    if(f==2&&slot==38) exitTable=table.transform.position;
                    foreach(float dx in new[]{-.45f,.45f})
                    {
                        if(rng.NextDouble()<.15) continue;
                        var chair=Prop("PlasticChair","Plastic chair",new Vector3(x+dx,y,1.08f),0,group,new Vector3(0,.43f,0),new Vector3(.44f,.86f,.44f));
                        UniversityProps.Jitter(chair,rng,.06f,rng.NextDouble()<.3?35:10);
                        string shell=new[]{null,"PlasticGreen","PlasticRed","PlasticOrange"}[rng.Next(4)];if(shell!=null) UniversityProps.Swap(chair,"PlasticBlue",shell);
                    }
                    if(rng.NextDouble()<.6) UniversityProps.Model("PaperSheets","Handout",table.transform.GetChild(0),new Vector3((float)rng.NextDouble()*1.2f-.6f,.74f,.05f),rng.Next(-40,40));
                    if(rng.NextDouble()<.4) UniversityProps.Model("WaterBottle","Water bottle",table.transform.GetChild(0),new Vector3((float)rng.NextDouble()*1.2f-.6f,.74f,-.15f));
                    if(f==5&&(leafletSpot==null||Mathf.Abs(x-13)<Mathf.Abs(leafletSpot.Value.x-13)))
                    {
                        // As far as it goes from whatever already lies on this table.
                        var taken=table.transform.GetChild(0).Cast<Transform>().Where(t=>t.name=="Handout"||t.name=="Water bottle").Select(t=>t.position.x).ToArray();
                        leafletSpot=new Vector3(new[]{-.55f,-.2f,.2f,.55f}.Select(d=>x+d).OrderByDescending(p=>taken.Length==0?0:taken.Min(t=>Mathf.Abs(t-p))).First(),y+.741f,.5f);
                    }
                }
            }
            // T branch: a study table with chairs against each side wall, away from the walking line at x=-22.6.
            foreach(var (x,z,yaw,chairX) in new[]{(-27.25f,-6.5f,90f,-26.5f),(-17.95f,-11f,-90f,-18.7f)})
            {
                Hideable(Prop("FoldingTable","Study table",new Vector3(x,y,z),yaw,group,new Vector3(0,.37f,0),new Vector3(1.8f,.74f,.6f)));
                foreach(float dz in new[]{-.45f,.45f}) UniversityProps.Leave(Prop("PlasticChair","Plastic chair",new Vector3(chairX,y,z+dz),yaw,group,new Vector3(0,.43f,0),new Vector3(.44f,.86f,.44f)),rng);
            }
            // Dead end of the gallery (west): notice board, a stack of spare chairs and cartons left by the cleaners.
            Fixture("NoticeBoard","Notice board",new Vector3(-50.92f,y+1.5f,1.6f),-90,group);
            Prop("ChairStack","Chair stack",new Vector3(-50.55f,y,.45f),-80,group,new Vector3(0,.55f,0),new Vector3(.5f,1.1f,.5f));
            Prop("Carton","Carton",new Vector3(-50.6f,y,3.05f),rng.Next(-20,20),group,new Vector3(0,.15f,0),new Vector3(.45f,.3f,.35f));
            Prop("CartonOpen","Carton",new Vector3(-50.55f,y,2.4f),rng.Next(60,110),group,new Vector3(0,.16f,0),new Vector3(.5f,.32f,.38f));
            if(f==2){Prop("MopBucket","Mop bucket",new Vector3(-49.4f,y,3.1f),30,group,new Vector3(0,.25f,0),new Vector3(.6f,.5f,.38f));Fixture("PushBroom","Push broom",new Vector3(-48.85f,y,3.25f),rng.Next(-20,20),group);}
            // Long blank front of the east hall: two banks of student lockers, an extinguisher point and posters.
            foreach(float x0 in new[]{25.2f,34.2f}) for(int k=0;k<4;k++) Prop("LockerBank","Lockers",new Vector3(x0+k*.9f,y,3.295f),0,group,new Vector3(0,.915f,0),new Vector3(.9f,1.83f,.45f));
            Fixture("FireExtinguisher","Fire extinguisher",new Vector3(31,y,3.52f),0,group);
            Printed("SmallSign","Fire extinguisher sign","FireSign",new Vector3(31,y+1.55f,3.52f),0,group);
            Fixture("FireAlarm","Fire alarm call point",new Vector3(31.6f,y+1.4f,3.52f),0,group);
            Fixture("ElectricPanel","Electrical panel",new Vector3(33.1f,y+1.55f,3.52f),0,group);
            foreach(float x in new[]{23f,29.6f,38.8f,44.2f}) if(f!=5||Mathf.Abs(x-42)>1.2f)
            {
                rng.Next(3);string picture=rng.Next(3)==0?"Timetable":PosterPrints[rng.Next(PosterPrints.Length)];   // the sheet follows the picture; the first draw is kept so the rest of the dressing stays put
                Printed(picture=="Timetable"?"PosterWide":"Poster","Poster",picture,new Vector3(x,y+1.55f,3.52f),0,group);
            }
            Printed("SmallSign","No smoking sign","NoSmoking",new Vector3(-50.92f,y+1.6f,3.1f),-90,group);
            // Stair lobby: a waiting bench under the floor sign, plants and a bin along the lobby's south wall (clear of the lobby route at z=-18).
            Prop("CorridorBench","Bench",new Vector3(-25.3f,y,-21.62f),180,group,new Vector3(0,.42f,0),new Vector3(1.8f,.84f,.44f));
            Prop("SnakePlant","Potted plant",new Vector3(-26.7f,y,-21.65f),rng.Next(0,360),group,new Vector3(0,.3f,0),new Vector3(.32f,.6f,.32f));
            if(f%2==0) Prop("PothosPot","Potted plant",new Vector3(-21.5f,y,-21.55f),rng.Next(0,360),group,new Vector3(0,.4f,0),new Vector3(.5f,.8f,.5f));
            else Prop("SnakePlant","Potted plant",new Vector3(-21.6f,y,-21.65f),rng.Next(0,360),group,new Vector3(0,.3f,0),new Vector3(.32f,.6f,.32f));
            if(rng.NextDouble()<.6) Prop("TrashBag","Rubbish bag",new Vector3(-24.08f,y,-21.62f),rng.Next(0,360),group,new Vector3(0,.27f,0),new Vector3(.45f,.54f,.42f));
            Prop("TrashBin","Lobby bin",new Vector3(-23.6f,y,-21.7f),0,group,new Vector3(0,.23f,0),new Vector3(.36f,.46f,.36f));
            UniversityProps.Stain("ceiling_stain",new Vector3(-24f,y+3.095f,-19.5f),Vector3.down,new Vector2(1.8f,1.8f),group,1,rng.Next(0,360));
            UniversityProps.Stain("floor_dirt",new Vector3(-29f,y+.015f,-18.2f),Vector3.up,new Vector2(3.2f,2.2f),group,1,rng.Next(0,360));
            // Wear: dirt tracked along the walking line, water stains on the ceiling.
            for(int i=0;i<10;i++)
                UniversityProps.Stain("floor_dirt",new Vector3(-48+(float)rng.NextDouble()*96,y+.015f,1.5f+(float)rng.NextDouble()*.8f),Vector3.up,new Vector2(2+(float)rng.NextDouble()*2,1.4f+(float)rng.NextDouble()),group,1,rng.Next(0,360));
            for(int i=0;i<4;i++)
            {
                float size=.9f+(float)rng.NextDouble()*1.3f;
                UniversityProps.Stain("ceiling_stain",new Vector3(-48+(float)rng.NextDouble()*96,y+3.095f,.8f+(float)rng.NextDouble()*2),Vector3.down,new Vector2(size,size),group,1,rng.Next(0,360));
            }
            // Lived-in odds and ends: a broom at the dead end, someone's flip-flops under a bench,
            // a lost-card sheet by the notice board, and one sheet nobody admits to writing.
            Fixture("GrassBroom","Broom",new Vector3(-50.92f,y,.9f),-90,group);
            if(rng.NextDouble()<.7) Fixture("SandalsBlue","Flip-flops",new Vector3(-12+(float)rng.NextDouble()*40,y,.6f),rng.Next(0,360),group);
            // Two sheets used to hang here; their random draws stay so that the rest of the dressing does not move.
            for(int i=0;i<(f==5?2:1);i++) rng.NextDouble();
            if(f==2) Taped("Taped_Lost",new Vector3(-50.92f,y+1.35f,2.75f),-90,group,rng,"TapedA4Torn","Lost property notice");
            if(f==5) Taped("Taped_Night",new Vector3(-22.3f,y+1.3f,-21.92f),180,group,rng);
            // The shrine's red lotus lamps are left on all night.
            if(f==2) Glow("shrine lamp",Fixture("ShrineShelf","Shrine shelf",new Vector3(-26.4f,y+2.1f,-21.92f),180,group).transform,new Vector3(0,.12f,-.2f),new Color(1f,.14f,.07f),.2f,1.2f);
            Fixture("WallFan","Wall fan",new Vector3(-23.0f,y+2.45f,-21.92f),180,group);
            Prop(rng.Next(2)==0?"StoolRed":"StoolBlue","Plastic stool",new Vector3(-22.6f,y,-21.35f),rng.Next(0,90),group,new Vector3(0,.23f,0),new Vector3(.4f,.46f,.4f));
            // Damp has got into the lobby ceiling corner and the dead-end wall.
            UniversityProps.Stain("peel",new Vector3(-50.91f,y+2.5f,2.2f),Vector3.right,new Vector2(1.1f,.9f),group,1,rng.Next(0,360));
            UniversityProps.Stain("crack",new Vector3(-50.91f,y+1.9f,.5f),Vector3.right,new Vector2(.8f,1.2f),group,1,rng.Next(-20,20));
        }
        static void CreateRoom(RoomPlacement room,int f,Transform root,RoomPlacement[] all)
        {
            float y=BuildingLayout.Y(f),left=room.West,right=room.East,south=room.South,north=room.North;
            var group=new GameObject(room.id+" / "+room.label).transform;group.SetParent(root,false);
            bool department=f==5&&room.id=="large_office";
            if(room.topPixel>310)
            {
                // The department office has window bays for outside walls (north and south): their inner face stands a little outside the
                // room line, so its floor runs on under them. Cut at the line it left a strip open to the night along the skirting.
                float under=department?.14f:0;
                Box("Office platform",new Vector3((left+right)*.5f,y-.1f,(south+north)*.5f),new Vector3(right-left,.2f,north-south+under*2),floor,group);
                Box("Office ceiling",new Vector3((left+right)*.5f,y+3.2f,(south+north)*.5f),new Vector3(right-left,.2f,north-south),ceiling,group);
            }
            if(room.InWing)
            {
                // Continuous wing: one corridor wall, one exterior wall, and a single shared party wall between neighbours.
                WallWithHoles(DoorPlacement.Side.South,left,right,south,y,group,Holes(room,DoorPlacement.Side.South));
                WallZ("Room north wall",left,right,north,y,group);
                var next=Array.Find(all,r=>r!=room&&r.InWing&&Mathf.Abs(r.West-right)<.01f);
                var previous=Array.Find(all,r=>r!=room&&r.InWing&&Mathf.Abs(r.East-left)<.01f);
                if(right<50.99f)
                {
                    var holes=Holes(room,DoorPlacement.Side.East);if(next!=null) holes.AddRange(Holes(next,DoorPlacement.Side.West));
                    WallWithHoles(DoorPlacement.Side.East,south,north,right,y,group,holes);
                }
                if(left>-50.99f&&previous==null) WallWithHoles(DoorPlacement.Side.West,south,north,left,y,group,Holes(room,DoorPlacement.Side.West));
            }
            else
            {
                if(department) WallZ("South gallery wall / electrical office",left,right,south,y,group);
                else BuildRoomWall(room,DoorPlacement.Side.South,left,right,south,y,group);
                BuildRoomWall(room,DoorPlacement.Side.West,south,north,left,y,group);
                BuildRoomWall(room,DoorPlacement.Side.East,south,north,right,y,group);
                if(room.doors.Any(d=>d.side==DoorPlacement.Side.North)) BuildRoomWall(room,DoorPlacement.Side.North,left,right,north,y,group);
                // Only the department office's north wall is an outside wall; the closed offices' north walls are interior (no windows into them).
                else WallZ(department?"Room north wall":"Room north wall / interior",left,right,north,y,group);
            }
            if(room.InWing) { Grime(group,y,true,south-.085f,left,right,Vector3.back,Holes(room,DoorPlacement.Side.South)); RoomFront(room,f,y,group); }
            foreach(var d in room.doors)
            {
                if(d.passageOnly) continue;
                float coordinate=AlongX(d.side)?BuildingLayout.X(d.pixel):BuildingLayout.Z(d.pixel);
                Vector3 pos=d.side==DoorPlacement.Side.South?new Vector3(coordinate,y,south):d.side==DoorPlacement.Side.North?new Vector3(coordinate,y,north):new Vector3(d.side==DoorPlacement.Side.West?left:right,y,coordinate);
                float yaw=d.side==DoorPlacement.Side.South?0:d.side==DoorPlacement.Side.North?180:90;
                // Locked rooms with nothing inside (toilets, closed offices and halls) get obscured glass in their door leaves.
                bool frosted=!room.accessible&&!room.id.StartsWith("class_")&&room.id!="computer"&&room.id!="server";
                Door(room.label,pos,yaw,!room.accessible,room.key,group,frosted);
                Vector3 normal=d.side==DoorPlacement.Side.South?Vector3.back:d.side==DoorPlacement.Side.North?Vector3.forward:d.side==DoorPlacement.Side.West?Vector3.left:Vector3.right;
                float faceYaw=d.side==DoorPlacement.Side.South?0:d.side==DoorPlacement.Side.North?180:d.side==DoorPlacement.Side.West?90:-90;
                // 'along' points to the right of someone facing the door from outside (the latch side).
                Vector3 along=d.side==DoorPlacement.Side.South?Vector3.right:d.side==DoorPlacement.Side.North?Vector3.left:d.side==DoorPlacement.Side.West?Vector3.back:Vector3.forward;
                if(department) Fixture("DeptSign","Department name board",pos+normal*.08f+Vector3.up*2.62f,faceYaw,group);
                // Printed door plate beside the latch, and a double-sided room sign projecting over the corridor.
                string print="Plate_"+f+"_"+room.id;
                if(!UniversityProps.HasPrint(print)) continue;
                Printed("RoomPlate","Door plate",print,pos+normal*.08f+along+Vector3.up*1.55f,faceYaw,group);
                if(d.side==DoorPlacement.Side.South) Printed("FlagSign","Room sign",print,pos+normal*.08f-along*.95f+Vector3.up*2.42f,faceYaw,group);
            }
            var lights=new List<Light>();
            if(room.id.StartsWith("class_")) Classroom(room,f,y,group,lights);
            else if(room.id=="computer") ComputerLab(room,y,group,lights);
            else if(room.id=="server") ServerRoom(room,y,group,lights);
            else if(department) DepartmentOffice(room,y,group,lights);
            if(room.accessible) roomLights[f+"_"+room.id]=lights;
        }
        // Whatever piles up on top of storage furniture: cartons, loose paper, sometimes nothing.
        static void StackOnTop(GameObject furniture,float height,System.Random rng)
        {
            var top=furniture.transform.childCount>0?furniture.transform.GetChild(0):furniture.transform;
            double roll=rng.NextDouble();
            if(roll<.3){bool open=rng.Next(2)!=0;UniversityProps.Model(open?"CartonOpen":"Carton",open?"Open carton":"Carton on top",top,new Vector3((float)rng.NextDouble()*.16f-.08f,height,0),rng.Next(-25,25));}
            else if(roll<.5) UniversityProps.Model("PaperSheets","Paper on top",top,new Vector3((float)rng.NextDouble()*.2f-.1f,height,0),rng.Next(-40,40));
        }
        // Corridor face of a wing room: painted lower wall (a different scheme per floor, as departments repaint their own),
        // hand and shoe marks beside the door, settlement cracks off the door head corners, flaking paint where damp gets in,
        // and whatever has collected outside this particular room.
        static readonly Color[] CorridorDado={new Color(.52f,.62f,.57f),new Color(.72f,.64f,.50f),new Color(.52f,.62f,.57f),new Color(.50f,.58f,.68f)};
        static void RoomFront(RoomPlacement room,int f,float y,Transform group)
        {
            var rng=new System.Random(Seed(room.id+"/front",f));
            float left=room.West,right=room.East,face=room.South-.083f;
            var holes=Holes(room,DoorPlacement.Side.South);
            Dado(Mat("CorridorDado_"+f,CorridorDado[f-2]),Mat("DadoLine",new Color(.24f,.27f,.25f)),group,y,true,face,left,right,Vector3.back,holes);
            foreach(float h in holes)
            {
                UniversityProps.Stain("scuff",new Vector3(h+.95f,y+.75f,face-.004f),Vector3.back,new Vector2(.9f,.9f),group,1,rng.Next(-8,8));
                if(rng.NextDouble()<.55) UniversityProps.Stain("crack",new Vector3(h+(rng.Next(2)==0?-.75f:.75f),y+2.6f,face-.004f),Vector3.back,new Vector2(.7f,.9f),group,1,rng.Next(-30,30));
            }
            for(int i=0,n=rng.Next(0,3);i<n;i++)
            {
                float x=left+.8f+(float)rng.NextDouble()*(right-left-1.6f);
                if(holes.Any(h=>Mathf.Abs(h-x)<1.2f)) continue;
                float s=.5f+(float)rng.NextDouble()*.7f;
                UniversityProps.Stain("peel",new Vector3(x,y+(rng.NextDouble()<.5?2.55f:.55f),face-.005f),Vector3.back,new Vector2(s,s*.8f),group,1,rng.Next(0,360));
            }
            float door=holes.Count>0?holes[0]:(left+right)*.5f,front=BuildingLayout.CorridorNorth-.08f;
            if(room.id=="men")
            {
                // The floor's drinking point, the stools people sit on to wait, and the cleaner's broom against the wall.
                Prop("WaterCooler","Drinking water",new Vector3(left+.9f,y,front),0,group,new Vector3(0,.55f,-.25f),new Vector3(1.24f,1.1f,.5f));
                Prop(rng.Next(2)==0?"StoolRed":"StoolBlue","Plastic stool",new Vector3(left+1.95f,y,front-.3f),rng.Next(0,90),group,new Vector3(0,.23f,0),new Vector3(.4f,.46f,.4f));
                double second=rng.NextDouble();
                if(second<.35) Prop("StoolRed","Plastic stool",new Vector3(left+1.9f,y,front-.85f),rng.Next(0,90),group,new Vector3(0,.23f,0),new Vector3(.4f,.46f,.4f));
                else if(second<.75) UniversityProps.Leave(Prop("MonoblocChair","Plastic armchair",new Vector3(left+1.95f,y,front-.85f),180+rng.Next(-25,25),group,new Vector3(0,.44f,0),new Vector3(.6f,.88f,.6f)),rng);
                Fixture("GrassBroom","Broom",new Vector3(right-.6f,y,front),0,group);
                Fixture("CleanerBottle","Cleaner bottle",new Vector3(right-.88f,y,front-.1f),rng.Next(150,210),group);
                if(rng.NextDouble()<.6) Fixture("BleachBottle","Bleach bottle",new Vector3(right-.98f,y,front-.16f),rng.Next(120,240),group);
                if(f==2) Taped("Taped_Toilet",new Vector3(door+.95f,y+1.5f,front),0,group,rng);
            }
            if(room.id=="women") Taped("Taped_Toilet",new Vector3(door+.95f,y+1.5f,front),0,group,rng);
            if(room.id.StartsWith("class_") && rng.NextDouble()<.3) Taped("Taped_Quiet",new Vector3(door-.95f,y+1.45f,front),0,group,rng);
        }
        // An A4 sheet stuck up with tape, never quite straight.
        static GameObject Taped(string print,Vector3 position,float yaw,Transform parent,System.Random rng,string model="TapedA4",string name="Taped notice")
        {
            var sheet=Printed(model,name,print,position,yaw,parent);
            sheet.transform.rotation=sheet.transform.rotation*Quaternion.Euler(0,0,(float)rng.NextDouble()*7-3.5f);return sheet;
        }
        static List<float> Holes(RoomPlacement room,DoorPlacement.Side side)
        {
            var holes=new List<float>();
            foreach(var d in room.doors) if(d.side==side) holes.Add(AlongX(side)?BuildingLayout.X(d.pixel):BuildingLayout.Z(d.pixel));
            return holes;
        }
        static void WallWithHoles(DoorPlacement.Side side,float from,float to,float fixedPosition,float y,Transform parent,List<float> holes)
        {
            holes=holes.Distinct().OrderBy(h=>h).ToList();float start=from;
            foreach(float hole in holes)
            {
                float lo=Mathf.Max(from,hole-.6f),hi=Mathf.Min(to,hole+.6f);
                if(lo>start) Segment(side,start,lo,fixedPosition,y,parent);
                if(AlongX(side)) Box("Door lintel",new Vector3(hole,y+2.65f,fixedPosition),new Vector3(1.2f,.9f,.16f),wall,parent);
                else Box("Door lintel",new Vector3(fixedPosition,y+2.65f,hole),new Vector3(.16f,.9f,1.2f),wall,parent);
                start=hi;
            }
            if(start<to) Segment(side,start,to,fixedPosition,y,parent);
        }
        // 40 seats: two blocks (3 + 2 columns) of 8 rows, facing a whiteboard and the lecturer's desk on the west wall.
        static void Classroom(RoomPlacement room,int f,float y,Transform group,List<Light> lights)
        {
            float left=room.West,right=room.East,south=room.South,north=room.North,cz=(south+north)*.5f,door=BuildingLayout.ClassroomDoor(left);
            var rng=new System.Random(Seed(room.id,f));
            // Five room styles so neighbouring classrooms differ: seating, board, curtains, wall paint and state of repair.
            //   0 lecture chairs, whiteboard, bare windows      1 orange lecture chairs, chalkboard, curtains open, a chair knocked over
            //   2 tables, whiteboard + projector, curtains shut  3 half-cleared room, chalkboard, cartons, damp and mould
            //   4 tables in mixed colours, projector, curtains half drawn
            int style=(room.id[room.id.Length-1]-'a'+(f==3?2:f==5?4:0))%5;
            bool tables=style==2||style==4,chalk=style==1||style==3;
            // Lecturer sits on the board side facing the class; the modesty panel faces the students.
            var desk=Instantiate(deskPrefab,new Vector3(left+1.5f,y,cz),group,-90);
            if(chalk)
            {
                var board=Fixture("Chalkboard480","Chalkboard",new Vector3(left+.08f,y+1.5f,cz),-90,group);
                if(style==3) UniversityProps.Swap(board,"Print_Chalk_1","Print_Chalk_2");
            }
            else
            {
                Fixture("Whiteboard480","Whiteboard",new Vector3(left+.08f,y+1.5f,cz),-90,group);
                if(style!=4) UniversityProps.Sheet(UniversityProps.Finish(style==2?"Print_Marker_1":"Print_Marker_2"),"Board writing",new Vector3(left+.08f+.019f,y+1.52f,cz-.8f),Vector3.right,new Vector2(2.9f,.97f),group);
            }
            if(tables)
            {
                Fixture("ProjectorScreen","Projector screen",new Vector3(left+.08f,y+2.88f,cz+1.25f),-90,group);
                Fixture("Projector","Projector",new Vector3(left+4.3f,y+3.1f,cz+1.25f),90,group);
            }
            Fixture("WallClock","Wall clock",new Vector3(left+.08f,y+2.55f,cz-.2f),-90,group);
            Fixture("WallAC","Air conditioner",new Vector3(right-.08f,y+2.5f,cz),90,group);
            foreach(float z in new[]{cz-2.4f,cz+2.4f}) Fixture("CeilingFan","Ceiling fan",new Vector3(left+5.4f,y+3.1f,z),0,group);
            Prop("TrashBin","Waste bin",new Vector3(left+.35f,y,north-.4f),0,group,new Vector3(0,.23f,0),new Vector3(.36f,.46f,.36f));
            // Curtains over the two window bays of the outside wall (Unity stretches each 4 m set to the 4.8 m bay).
            string curtain=style==1?"CurtainsOpen":style==2||style==3?"CurtainsClosed":style==4?"CurtainsHalf":null;
            if(curtain!=null) for(int b=0;b<2;b++)
            {
                var c=Fixture(curtain,"Curtains",new Vector3(left+2.4f+b*4.8f,y+2.78f,north-.08f),0,group);c.transform.localScale=new Vector3(1.2f,1,1);
                if(style==2) UniversityProps.Swap(c,"CurtainBlue","CurtainMaroon"); else if(style==3) UniversityProps.Swap(c,"CurtainBlue","CurtainCream");
            }
            // Corridor side of the room front: extinguisher point, notice board, poster, bin by the door and a bank of lockers.
            Fixture("NoticeBoard","Notice board",new Vector3(left+3f,y+1.5f,south-.08f),0,group);
            Prop("TrashBin","Corridor bin",new Vector3(door+1f,y,south-.28f),0,group,new Vector3(0,.23f,0),new Vector3(.36f,.46f,.36f));
            if(rng.NextDouble()<.6)
            {
                string sheet=PosterPrints[rng.Next(PosterPrints.Length)];var poster=Printed("Poster","Poster",sheet,new Vector3(left+4.75f,y+1.55f,south-.08f),0,group);
                // Phuri's notice hangs in several places; only this one, in the floor 2 corridor, can be looked at (the owner's choice).
                if(sheet=="Poster_Missing"&&f==2&&!missingFound) { missingFound=true;Look(poster,sheet); }
            }
            if((room.id[room.id.Length-1]-'a')%2==0)
            {
                Fixture("FireExtinguisher","Fire extinguisher",new Vector3(left+1f,y,south-.08f),0,group);
                Printed("SmallSign","Fire extinguisher sign","FireSign",new Vector3(left+1f,y+1.55f,south-.08f),0,group);
            }
            if(rng.NextDouble()<.55) Prop("LockerBank","Lockers",new Vector3(left+8.2f,y,south-.305f),0,group,new Vector3(0,.915f,0),new Vector3(.9f,1.83f,.45f));
            // Inside: painted dado, switch and conduit by the door, notices, timetable, outlets and a poster.
            var paint=Mat("Dado_"+style,new[]{new Color(.55f,.66f,.58f),new Color(.78f,.72f,.58f),new Color(.56f,.66f,.74f),new Color(.70f,.68f,.60f),new Color(.80f,.76f,.52f)}[style]);
            var line=Mat("DadoLine",new Color(.24f,.27f,.25f));var none=new float[0];
            Dado(paint,line,group,y,true,south+.084f,left+.08f,right-.08f,Vector3.forward,new[]{door});
            Dado(paint,line,group,y,false,left+.084f,south+.08f,north-.08f,Vector3.right,none);
            Dado(paint,line,group,y,false,right-.084f,south+.08f,north-.08f,Vector3.left,none);
            Fixture("SwitchConduit","Light switch",new Vector3(door+.9f,y,south+.08f),180,group);
            Fixture("NoticeDoor","Notice / door",new Vector3(door-.95f,y+1.5f,south+.08f),180,group);
            Printed("PosterWide","Timetable","Timetable",new Vector3(door-2.1f,y+1.6f,south+.08f),180,group);
            Printed("Poster","Poster",PosterPrints[rng.Next(PosterPrints.Length)],new Vector3(right-.08f,y+1.55f,cz-2.6f),90,group);
            foreach(float z in new[]{south+1.2f,cz-1.2f,north-1.5f}) Fixture("PowerOutlet","Outlet",new Vector3(right-.08f,y,z),90,group);
            Fixture("PowerOutlet","Outlet",new Vector3(left+.08f,y,cz+3.2f),-90,group);
            // Rooms are used: seats a little out of line (visual only, colliders stay on the grid), faded shells,
            // and students have left bags, bottles and handouts behind.
            var chairs=new List<GameObject>();
            if(tables)
            {
                // 4 columns x 5 two-seat tables; the central aisle (x left+5.6..6.8) runs from the door, the lecturer's path
                // along x=left+2.9 stays clear of the first table column (x >= left+3.25).
                foreach(float cx in new[]{left+4.0f,left+5.3f,left+7.5f,left+8.8f})
                    for(int t=0;t<5;t++)
                    {
                        float z0=south+2.35f+t*1.45f;
                        var table=Prop("ClassTable","Student table",new Vector3(cx-.5f,y,z0),90,group,new Vector3(0,.37f,0),new Vector3(1.2f,.74f,.5f));
                        // The last column stands against the wall behind its neighbours' chairs: nobody can walk up to it, not even he.
                        if(cx<left+8) Hideable(table);
                        UniversityProps.Jitter(table,rng,.07f,rng.NextDouble()<.2?9:4);
                        if(rng.NextDouble()<.3) UniversityProps.Swap(table,"Laminate","LaminateB");
                        if(rng.NextDouble()<.45) UniversityProps.Model("PaperSheets","Handout",table.transform.GetChild(0),new Vector3((float)rng.NextDouble()*.8f-.4f,.74f,.05f),rng.Next(-40,40));
                        if(rng.NextDouble()<.25) UniversityProps.Model("WaterBottle","Water bottle",table.transform.GetChild(0),new Vector3((float)rng.NextDouble()*.8f-.4f,.74f,-.1f));
                        foreach(float dz in new[]{-.3f,.3f})
                        {
                            if(rng.NextDouble()<.08) continue;
                            var chair=Prop("PlasticChair","Plastic chair",new Vector3(cx+.05f,y,z0+dz),90,group,new Vector3(0,.43f,0),new Vector3(.44f,.86f,.44f));
                            UniversityProps.Leave(chair,rng);
                            string shell=style==2?(rng.NextDouble()<.2?"PlasticOrange":null):new[]{null,"PlasticGreen","PlasticRed","PlasticOrange"}[rng.Next(4)];
                            if(shell!=null) UniversityProps.Swap(chair,"PlasticBlue",shell);
                            chairs.Add(chair);
                        }
                    }
            }
            else
            {
                foreach(float x in new[]{left+3.6f,left+4.6f,left+5.6f,left+7.2f,left+8.2f})
                    // Front row stands clear of the inward door swing so the walkway stays passable with the door open.
                    for(int row=0;row<8;row++)
                    {
                        if(style==3&&rng.NextDouble()<.3) continue;
                        var chair=Instantiate(chairPrefab,new Vector3(x,y,south+2.25f+row*.86f),group,90);
                        UniversityProps.Leave(chair,rng);
                        if(style==1) UniversityProps.Swap(chair,"PlasticBlue","PlasticOrange");
                        else if(rng.NextDouble()<.3) UniversityProps.Swap(chair,"PlasticBlue","PlasticBlueB");
                        if(rng.NextDouble()<.25) UniversityProps.Swap(chair,"Laminate","LaminateB");
                        chairs.Add(chair);
                    }
                for(int i=0;i<5;i++) UniversityProps.Model("WaterBottle","Water bottle",chairs[rng.Next(chairs.Count)].transform.GetChild(0),new Vector3(-.24f,.714f,-.3f));
                for(int i=0;i<7;i++) UniversityProps.Model("PaperSheets","Handout",chairs[rng.Next(chairs.Count)].transform.GetChild(0),new Vector3(-.14f,.714f,-.17f),rng.Next(-25,25));
                if(style==1)
                {
                    // One seat knocked onto its side in a back row.
                    var fallen=chairs[chairs.Count-1-rng.Next(5)].transform.GetChild(0);
                    fallen.localRotation=Quaternion.Euler(0,rng.Next(-40,40),0)*Quaternion.Euler(0,0,84);fallen.localPosition+=Vector3.up*.27f;
                }
            }
            for(int i=0;i<4;i++) UniversityProps.Model(rng.Next(2)==0?"BackpackNavy":"BackpackGrey","Backpack",chairs[rng.Next(chairs.Count)].transform.GetChild(0),new Vector3(.43f,0,.04f),rng.Next(-30,30));
            if(style==3)
            {
                Prop("ChairStack","Chair stack",new Vector3(right-.55f,y,north-.5f),rng.Next(-10,10),group,new Vector3(0,.55f,0),new Vector3(.5f,1.1f,.5f));
                Prop("Carton","Carton",new Vector3(right-1.3f,y,north-.4f),rng.Next(-20,20),group,new Vector3(0,.15f,0),new Vector3(.45f,.3f,.35f));
                Prop("CartonOpen","Carton",new Vector3(right-1.95f,y,north-.45f),rng.Next(-20,20),group,new Vector3(0,.16f,0),new Vector3(.5f,.32f,.38f));
            }
            UniversityProps.Model("PaperSheets","Lecture notes",desk.transform,new Vector3(.3f,.762f,.05f),10);
            if(rng.NextDouble()<.65) foreach(float z in new[]{south+1.0f,north-1.0f}) Fixture("WallFan","Wall fan",new Vector3(right-.08f,y+2.45f,z),90,group);
            Fixture("PowerStrip","Power strip",new Vector3(left+.08f,y,cz+2.1f),-90,group);
            if(style==1||style==3) UniversityProps.Stain("peel",new Vector3(right-.088f,y+2.6f,north-2.2f),Vector3.left,new Vector2(1.2f,.9f),group,1,rng.Next(0,360));
            Fixture("WallCalendar","Wall calendar",new Vector3(right-.08f,y+1.55f,cz+2.6f),90,group);
            // Wear: dirty skirting, tracked dirt inside the door, water stains on the ceiling; the shabbier rooms also leak and grow mould.
            Grime(group,y,true,south+.088f,left+.08f,right-.08f,Vector3.forward,new[]{door});
            Grime(group,y,false,right-.088f,south+.08f,north-.08f,Vector3.left,none);
            UniversityProps.Stain("floor_dirt",new Vector3(door,y+.015f,south+1.3f),Vector3.up,new Vector2(2.4f,1.8f),group,1,rng.Next(0,360));
            for(int i=0,n=style==3?3:1+rng.Next(2);i<n;i++)
            {
                float size=1+(float)rng.NextDouble()*1.4f;
                UniversityProps.Stain("ceiling_stain",new Vector3(left+2+(float)rng.NextDouble()*6,y+3.095f,south+1.5f+(float)rng.NextDouble()*7),Vector3.down,new Vector2(size,size),group,1,rng.Next(0,360));
            }
            if(style==1||style==3||rng.NextDouble()<.3) UniversityProps.Stain("leak",new Vector3(right-.089f,y+2.4f,south+1.6f+(float)rng.NextDouble()*2),Vector3.left,new Vector2(.8f,1.4f),group);
            if(style==3)
            {
                UniversityProps.Stain("mold",new Vector3(right-.089f,y+2.75f,north-.7f),Vector3.left,new Vector2(1.3f,.9f),group);
                UniversityProps.Stain("mold",new Vector3(right-.9f,y+3.094f,north-.6f),Vector3.down,new Vector2(1.4f,1f),group,1,40);
            }
            if(f==2&&room.id=="class_b") Printed("Poster","Resistor colour chart","ResistorChart",new Vector3(door+2.1f,y+1.55f,south+.08f),180,group);   // Printed makes it readable
            if(f==2&&room.id=="class_a")
            {
                // The intro: the player has fallen asleep over the notes on this chair, the front one nearest the middle with nothing else on it.
                int Clutter(GameObject c)=>c.GetComponentsInChildren<Transform>().Count(t=>t.name=="Handout"||t.name=="Water bottle"||t.name=="Backpack");
                var bed=chairs.Where(c=>Mathf.Abs(c.transform.position.x-(left+3.6f))<.35f).OrderBy(c=>Mathf.Abs(c.transform.position.z-cz)+Clutter(c)*2).First().transform.GetChild(0);
                UniversityProps.Model("PaperSheets","Handout",bed,new Vector3(-.14f,.714f,-.17f),12);
                game.introHead=Point("Intro / head on the desk",bed.TransformPoint(new Vector3(-.16f,.80f,-.18f)),group);
                var phone=Instantiate(phonePrefab,desk.transform.position+new Vector3(.12f,.772f,-.3f),group);phone.transform.rotation=Quaternion.Euler(90,200,0);
                var grip=phone.AddComponent<BoxCollider>();grip.size=new Vector3(.14f,.22f,.06f);var interact=phone.AddComponent<CampaignInteractable>();interact.action=CampaignInteractable.Action.Phone;interact.id="phone";interact.displayName="Pick up phone";
            }
            if(!room.accessible) return;
            lights.Add(Lamp(new Vector3(left+3.2f,y+2.85f,cz),group,.95f));
            lights.Add(Lamp(new Vector3(right-2.4f,y+2.85f,cz),group,.95f));
        }
        static void ComputerLab(RoomPlacement room,float y,Transform group,List<Light> lights)
        {
            float left=room.West,right=room.East,south=room.South;
            var desk=Instantiate(deskPrefab,new Vector3(left+2.3f,y,south+1.4f),group);
            Readable("computer_log","Read maintenance log",
                Fixture("MaintLogFile","Network maintenance log",desk.transform.position+new Vector3(-.2f,.77f,0),172,group),new Vector3(0,.01f,0),new Vector3(.27f,.03f,.34f),true);
            // Three rows of benches with a central aisle from the corridor door; monitors face the seats to the south.
            float aisleWest=-5.8f,aisleEast=-3f;var labRng=new System.Random(Seed(room.id,3));
            // Laminated notices inside, on the latch side of the corridor door.
            float labDoor=BuildingLayout.X(room.doors.First(d=>d.side==DoorPlacement.Side.South&&!d.passageOnly).pixel);
            Fixture("NoticeLights","Notice / lights",new Vector3(labDoor+.95f,y+1.5f,south+.08f),180,group);
            Fixture("NoticeNoFood","Notice / food",new Vector3(labDoor+1.25f,y+1.5f,south+.08f),180,group);
            var morse=UniversityProps.Print(Fixture("PosterWide","Morse code chart",new Vector3(labDoor-1.15f,y+1.55f,south+.08f),180,group),"MorseChart");if(Mathf.Abs(y-BuildingLayout.Y(3))<.1f) Look(morse,"MorseChart");   // the shut floor 4 has a lab too
            // South of the server-room doorway (z 5.8-7.0 in this wall): at 6.2 it hung in the open door.
            Fixture("WallCalendar","Wall calendar",new Vector3(right-.08f,y+1.55f,4.7f),90,group);
            foreach(float z in new[]{7.6f,9.8f,12.0f})
            {
                foreach(var (from,to) in new[]{(left+.6f,aisleWest),(aisleEast,right-1.2f)})
                    for(float x=from+.6f;x<=to-.6f+.01f;x+=1.2f)
                    {
                        var station=Instantiate(workstationPrefab,new Vector3(x,y,z),group,180);UniversityProps.Jitter(station,labRng,.025f,1.5f);
                        // Seats left wherever the last class got up; about one in eight has been borrowed by another row.
                        if(labRng.NextDouble()<.12) continue;
                        var labChair=Instantiate(labChairPrefab,new Vector3(x,y,z-.62f),group,180);UniversityProps.Leave(labChair,labRng);
                        if(labRng.NextDouble()<.08) UniversityProps.Model(labRng.Next(2)==0?"BackpackNavy":"BackpackGrey","Backpack",labChair.transform.GetChild(0),new Vector3(.48f,0,.1f),labRng.Next(-30,30));
                        if(labRng.NextDouble()<.15) UniversityProps.Model("PaperSheets","Handout",station.transform,new Vector3(.42f,.751f,.12f),labRng.Next(-30,30));
                        if(hauntedMonitor==null&&z==7.6f&&from==aisleEast&&x>from+1.2f)
                        {
                            // The haunted screen is this station's own monitor panel; it must not be static-batched because H08 swaps its material.
                            hauntedMonitor=UniversityProps.Part(station,"Screen");if(hauntedMonitor==null) throw new InvalidOperationException("Lab workstation has no Screen part.");
                            hauntedMonitor.gameObject.name="Lab monitor";GameObjectUtility.SetStaticEditorFlags(hauntedMonitor.gameObject,0);
                        }
                    }
            }
            foreach(float z in new[]{8.2f,12.6f}) Fixture("PowerStrip","Power strip",new Vector3(right-.08f,y,z),90,group);
            Fixture("Whiteboard400","Whiteboard",new Vector3(left+.08f,y+1.5f,9.8f),-90,group);
            Fixture("WallClock","Wall clock",new Vector3(left+.08f,y+2.55f,9.8f),-90,group);
            foreach(float z in new[]{8.6f,11.6f}) Fixture("WallAC","Air conditioner",new Vector3(right-.08f,y+2.5f,z),90,group);
            foreach(float x in new[]{left+5,right-5}) foreach(float z in new[]{6f,10.6f}) lights.Add(Lamp(new Vector3(x,y+2.85f,z),group,.9f));
        }
        static void ServerRoom(RoomPlacement room,float y,Transform group,List<Light> lights)
        {
            float left=room.West,right=room.East,south=room.South,north=room.North;
            // Two contiguous rows of 600mm racks, fronts (glass doors and status LEDs) facing the entrance side.
            for(float x=left+1.3f;x<right-1;x+=.62f) Instantiate(rackPrefab,new Vector3(x,y,north-1),group);
            for(float x=left+2.2f;x<right-1;x+=.62f) Instantiate(rackPrefab,new Vector3(x,y,north-3.6f),group);
            // Recovery console: wall-type network cabinet with a status display, standing on a steel cabinet, facing the room.
            var consoleRoot=Prop("LowCabinet","Network recovery console",new Vector3((left+right)*.5f,y,south+1.3f),180,group,new Vector3(0,.75f,0),new Vector3(1,1.5f,.46f));
            var cabinetUnit=UniversityProps.Model("NetworkCabinet","Network cabinet",consoleRoot.transform,new Vector3(0,.9f,.225f));
            var display=UniversityProps.Part(cabinetUnit,"Screen");if(display!=null) display.sharedMaterial=green;
            var terminal=consoleRoot.AddComponent<CampaignInteractable>();terminal.action=CampaignInteractable.Action.Terminal;terminal.displayName="Look at the breaker panel";
            Fixture("WallAC","Air conditioner",new Vector3(right-.08f,y+2.5f,(south+north)*.5f),90,group);
            // The UPS circuit chart (which breaker takes how much) is a print on the wall beside the panel.
            Look(Fixture("PatchChart","UPS circuit chart",new Vector3((left+right)*.5f+1.05f,y+1.6f,south+.08f),180,group),"PatchChart");
            lights.Add(Lamp(new Vector3(left+2.5f,y+2.85f,south+3.4f),group,.95f));
            lights.Add(Lamp(new Vector3(right-2.5f,y+2.85f,south+3.4f),group,.95f));
        }
        // Electrical Department staff office: entry area with the records/hiding desks, then four banks of paired staff desks.
        static void DepartmentOffice(RoomPlacement room,float y,Transform group,List<Light> lights)
        {
            float left=room.West,right=room.East,south=room.South,north=room.North;
            Instantiate(deskPrefab,new Vector3(left+4,y,-23.2f),group);
            // The incident file is on the desk in the far north-east corner, almost 30 m from the only door: when the
            // professor comes in, the player has to hide right there and let him walk the whole room towards them.
            Instantiate(deskPrefab,new Vector3(RecordsDesk.x,y,RecordsDesk.y),group);
            var doc=Readable("records","Missing student records",
                Fixture("RecordsFile","Missing student records",new Vector3(RecordsDesk.x-.3f,y+.77f,RecordsDesk.y),8,group),new Vector3(0,.01f,0),new Vector3(.27f,.03f,.34f),true);doc.action=CampaignInteractable.Action.Records;
            UniversityProps.Model("Binders","Binders",doc.transform.parent,Vector3.zero).transform.position=new Vector3(RecordsDesk.x+.45f,y+.765f,RecordsDesk.y+.1f);
            // The head of department faces the entrance; the name plate stands on the front edge of the desk.
            Instantiate(deskPrefab,new Vector3(left+4,y,-27.6f),group,180);
            Fixture("DeskNameplate","Head of department nameplate",new Vector3(left+4,y+.762f,-27.25f),180,group);
            for(float z=-22.8f;z>south+.9f;z-=1.25f) Prop("Bookshelf","Bookshelf",new Vector3(left+.31f,y,z),-90,group,new Vector3(0,1,0),new Vector3(1.2f,2,.45f));
            var storeRng=new System.Random(Seed(room.id,7));
            for(float x=left+2.6f;x<right-1;x+=1.1f) if(Mathf.Repeat(x-left,8.8f)>1.2f)
                foreach(float dx in new[]{-.25f,.25f})
                {
                    if(storeRng.NextDouble()<.12) continue;
                    var cabinet=Prop("FilingCabinet","Filing cabinet",new Vector3(x+dx,y,north-.4f-(float)storeRng.NextDouble()*.05f),0,group,new Vector3(0,.66f,0),new Vector3(.47f,1.32f,.62f));
                    UniversityProps.Jitter(cabinet,storeRng,.015f,2.5f);
                    StackOnTop(cabinet,1.32f,storeRng);
                }
            for(float x=left+9;x<right-1;x+=1.1f)
            {
                if(storeRng.NextDouble()<.1) continue;
                var low=Prop("LowCabinet","Low cabinet",new Vector3(x,y,south+.31f),180,group,new Vector3(0,.45f,0),new Vector3(1,.9f,.45f));
                UniversityProps.Jitter(low,storeRng,.015f,2);
                StackOnTop(low,.9f,storeRng);
            }
            // Free-standing shelving between desk banks, staggered, so the room reads as several work areas instead of one endless hall.
            // Each run leaves the middle aisle (z -24..-25.2) and both outer aisles open.
            foreach(var (gx,zs) in new[]{(left+13.3f,new[]{-21.9f,-23.1f}),(left+23.7f,new[]{-26.0f,-27.2f})})
                foreach(float z in zs)
                {
                    var shelf=Prop("Bookshelf","Room divider shelving",new Vector3(gx,y,z),storeRng.Next(2)==0?90:-90,group,new Vector3(0,1,0),new Vector3(1.2f,2,.45f));
                    UniversityProps.Jitter(shelf,storeRng,.02f,2);
                    StackOnTop(shelf,2f,storeRng);
                }
            Fixture("Whiteboard400","Department whiteboard",new Vector3(right-.08f,y+1.5f,-21.5f),90,group);
            Fixture("WallClock","Wall clock",new Vector3(right-.08f,y+2.45f,-21.5f),90,group);
            foreach(float x in new[]{left+7f,left+15.5f,left+24f}) Fixture("WallAC","Air conditioner",new Vector3(x,y+2.5f,north-.08f),0,group);
            Prop("WaterDispenser","Water dispenser",new Vector3(left+.3f,y,-17.2f),-90,group,new Vector3(0,.71f,0),new Vector3(.34f,1.42f,.34f));
            var officeRng=new System.Random(Seed(room.id,5));
            foreach(var spot in new[]{new Vector3(left+1.15f,y,-16.95f),new Vector3(left+5.5f,y,-29.5f),new Vector3(left+7.6f,y,south+.35f)})
                Prop("SnakePlant","Potted plant",spot,officeRng.Next(0,360),group,new Vector3(0,.3f,0),new Vector3(.32f,.6f,.32f));
            Fixture("WallCalendar","Wall calendar",new Vector3(right-.08f,y+1.55f,-25.6f),90,group);
            Glow("shrine lamp",Fixture("ShrineShelf","Shrine shelf",new Vector3(right-.08f,y+2.1f,-28.4f),90,group).transform,new Vector3(0,.12f,-.2f),new Color(1f,.14f,.07f),.2f,1.2f);
            foreach(float z in new[]{-18.0f,-24.0f}) Fixture("WallFan","Wall fan",new Vector3(right-.08f,y+2.45f,z),90,group);
            Prop("StoolRed","Plastic stool",new Vector3(left+.9f,y,-18.0f),officeRng.Next(0,90),group,new Vector3(0,.23f,0),new Vector3(.4f,.46f,.4f));
            var steel=Hideable(Prop("SteelDesk","Old steel desk",new Vector3(right-.48f,y,-27.1f),90,group,new Vector3(0,.37f,0),new Vector3(1.58f,.74f,.79f)),"Hide under desk");
            var top=steel.transform.GetChild(0);
            UniversityProps.Model("CartonWorn","Carton on desk",top,new Vector3(-.52f,.741f,-.05f),officeRng.Next(-15,15));
            UniversityProps.Model("Binders","Binders",top,new Vector3(.05f,.741f,.1f),officeRng.Next(-10,10));
            UniversityProps.Model("Clipboard","Clipboard",top,new Vector3(.45f,.741f,-.15f),officeRng.Next(-30,30));
            UniversityProps.Model("Stapler","Stapler",top,new Vector3(.7f,.741f,.2f),officeRng.Next(0,360));
            UniversityProps.Model("Stationery","Pen pot",top,new Vector3(.25f,.741f,.3f),officeRng.Next(0,360));
            Prop("MetalRack","Storage rack",new Vector3(left+1.65f,y,south+.33f),180,group,new Vector3(0,.95f,0),new Vector3(.92f,1.9f,.6f));
            var crate=Prop("CrateRed","Plastic crate",new Vector3(left+2.55f,y,south+.3f),officeRng.Next(-12,12),group,new Vector3(0,.13f,0),new Vector3(.32f,.26f,.42f));
            UniversityProps.Model("WaterGallon","Water gallon",crate.transform.GetChild(0),new Vector3(0,.264f,.05f),officeRng.Next(0,360));
            foreach(float dz in new[]{.25f,.45f}) Fixture("WaterGallon","Water gallon",new Vector3(left+.3f,y,-17.2f+dz),officeRng.Next(0,360),group);
            Fixture("SandalsBlue","Flip-flops at the door",new Vector3(left-.7f,y,BuildingLayout.OfficeDoorZ-.9f),officeRng.Next(0,360),group);
            Fixture("PowerStrip","Power strip",new Vector3(left+12.5f,y,north-.08f),180,group);
            foreach(float x0 in new[]{left+8.9f,left+14.1f,left+19.3f,left+24.5f})
                foreach(float zc in new[]{-22.6f,-26.4f})
                {
                    Prop("DeskDivider","Desk divider",new Vector3(x0+1.8f,y+.96f,zc),0,group,Vector3.zero,new Vector3(3.6f,.42f,.04f));
                    for(int i=0;i<3;i++)
                    {
                        float x=x0+.6f+i*1.2f;
                        Instantiate(officeDeskVariants[officeRng.Next(officeDeskVariants.Length)],new Vector3(x,y,zc+.36f),group,0);
                        UniversityProps.Jitter(Instantiate(officeChairPrefab,new Vector3(x,y,zc+1.15f),group,0),officeRng,.07f,35);
                        Instantiate(officeDeskVariants[officeRng.Next(officeDeskVariants.Length)],new Vector3(x,y,zc-.36f),group,180);
                        UniversityProps.Jitter(Instantiate(officeChairPrefab,new Vector3(x,y,zc-1.15f),group,180),officeRng,.07f,35);
                    }
                }
            foreach(float x in new[]{left+6.5f,left+16.5f,left+26.5f}) foreach(float z in new[]{-19.6f,-25.2f}) lights.Add(Lamp(new Vector3(x,y+2.85f,z),group,.85f));
        }
        // Deep records desk (x, z) on F5, used by the office layout, the ghost's office route and the walk check.
        public static readonly Vector2 RecordsDesk=new Vector2(BuildingLayout.OfficeWestF5+27.6f,-18.9f);
        // A small coloured light that belongs to something in the room (exit sign, shrine lamp). Named so neither the
        // night-lighting pass nor the environment pass mistakes it for a ceiling tube.
        static Light Glow(string name,Transform parent,Vector3 local,Color color,float intensity,float range)
        {
            var o=new GameObject("Practical / "+name);o.transform.SetParent(parent,false);o.transform.localPosition=local;
            var l=o.AddComponent<Light>();l.type=LightType.Point;l.color=color;l.intensity=intensity;l.range=range;l.shadows=LightShadows.None;l.renderMode=LightRenderMode.ForcePixel;return l;
        }
        static void LobbySlabs(float y,float officeWest,Transform root)
        {
            float north=BuildingLayout.Z(622),left=BuildingLayout.X(283),right=BuildingLayout.X(372);
            foreach(bool top in new[]{false,true})
            {
                string name=top?"Stair lobby ceiling":"Stair lobby floor";float height=y+(top?3.2f:-.1f);var material=top?ceiling:floor;
                Box(name,new Vector3((-34+officeWest)*.5f,height,(north-16.4f)*.5f),new Vector3(officeWest+34,.2f,-16.4f-north),material,root);
                Box(name+" / west remainder",new Vector3((-34+left)*.5f,height,(-22+north)*.5f),new Vector3(left+34,.2f,north+22),material,root);
                Box(name+" / east remainder",new Vector3((right+officeWest)*.5f,height,(-22+north)*.5f),new Vector3(officeWest-right,.2f,north+22),material,root);
            }
        }
        static void BuildRoomWall(RoomPlacement room,DoorPlacement.Side side,float from,float to,float fixedPosition,float y,Transform parent)
        {
            var holes=new List<float>();foreach(var d in room.doors) if(d.side==side) holes.Add(AlongX(side)?BuildingLayout.X(d.pixel):BuildingLayout.Z(d.pixel));holes.Sort();
            float start=from;
            foreach(float hole in holes)
            {
                float lo=Mathf.Max(from,hole-.6f),hi=Mathf.Min(to,hole+.6f);
                if(lo>start) Segment(side,start,lo,fixedPosition,y,parent);
                if(AlongX(side)) Box("Door lintel",new Vector3(hole,y+2.65f,fixedPosition),new Vector3(1.2f,.9f,.16f),wall,parent);
                else Box("Door lintel",new Vector3(fixedPosition,y+2.65f,hole),new Vector3(.16f,.9f,1.2f),wall,parent);
                start=hi;
            }
            if(start<to) Segment(side,start,to,fixedPosition,y,parent);
        }
        static void Segment(DoorPlacement.Side side,float from,float to,float fixedPosition,float y,Transform p) { if(AlongX(side))WallZ("Room wall",from,to,fixedPosition,y,p);else WallX("Room wall",fixedPosition,from,to,y,p); }
        static CampaignInteractable Door(string name,Vector3 position,float yaw,bool locked,string key,Transform parent,bool frosted=false)
        {
            var hinge=new GameObject(name+" / hinge").transform;hinge.SetParent(parent,false);hinge.position=position;hinge.rotation=Quaternion.Euler(0,yaw,0);
            var pivot=new GameObject("Pivot").transform;pivot.SetParent(hinge,false);pivot.localPosition=new Vector3(-.595f,0,0);
            var leaf=new GameObject("Door");leaf.transform.SetParent(pivot,false);leaf.transform.localPosition=new Vector3(.595f,1.095f,0);
            var collider=leaf.AddComponent<BoxCollider>();collider.size=new Vector3(1.19f,2.19f,.1f);
            // Timber-veneer leaf with vision panel, levers and kick plates (Blender model); it swings, so nothing in it is static.
            var model=UniversityProps.Model("ClassDoor","Door leaf",leaf.transform,Vector3.zero);
            foreach(var r in model.GetComponentsInChildren<Renderer>(true)) GameObjectUtility.SetStaticEditorFlags(r.gameObject,0);
            var glass=UniversityProps.Part(model,"Door glass");
            if(frosted&&glass!=null){glass.gameObject.name="Door glass / frosted";glass.sharedMaterial=UniversityProps.Finish("GlassFrosted");}
            var i=leaf.AddComponent<CampaignInteractable>();i.action=CampaignInteractable.Action.Door;i.displayName=name;i.hinge=pivot;i.permanentlyLocked=locked;i.requiredKey=key;i.automaticForGhost=!locked;
            var obstacle=leaf.AddComponent<NavMeshObstacle>();obstacle.shape=NavMeshObstacleShape.Box;obstacle.size=Vector3.one;obstacle.carving=true;leaf.AddComponent<NavMeshModifier>().ignoreFromBuild=true;

            return i;
        }
        static GameObject LocalBox(string name,Vector3 local,Vector3 size,Material mat,Transform parent) { var o=Box(name,Vector3.zero,size,mat,parent);o.transform.localPosition=local;return o; }
        static void ConnectFloors(int f)
        {
            int index=0;foreach(int target in new[]{2,3,5})
            {
                if(target==f) continue;
                var o=Box("Stair transition to "+target,new Vector3(-33.8f,BuildingLayout.Y(f)+1.1f,-17.3f-index*1.6f),new Vector3(.12f,2.2f,1.1f),green,roots[f]);
                var i=o.AddComponent<CampaignInteractable>();i.action=CampaignInteractable.Action.Travel;i.displayName="Stairs to floor "+target;i.destinationFloor=target;i.destination=arrivals[target];
                index++;
            }
        }
        static void PlaceStory()
        {
            float y=BuildingLayout.Y(5);
            float mid=BuildingLayout.CorridorNorth*.5f;
            // Pinned to the meeting hall's corridor wall, between its two doors.
            // A real A4 department notice taped to the wall (paper sheet with curl and tape), not a flat board.
            Readable("research_notice","Read research notice",
                Printed("TapedA4Folded","Research notice","ResearchNotice",new Vector3(42,y+1.45f,3.52f),0,roots[5]),new Vector3(0,0,-.01f),new Vector3(.24f,.32f,.03f));
            game.phoneWallpaper=PrintTexture("Phone_Lock");game.phoneMessage=PrintTexture("Phone_Message");game.phoneModel=phonePrefab;
            KeyCabinet(y);
            Codes();StoryReadables();Leaflets();if(!missingFound) throw new Exception("No missing person poster in the floor 2 corridor to look at.");
            // Cleaner's wet-floor sign left outside the women's toilets on floor 2.
            Prop("WetFloorSign","Wet floor sign",new Vector3(-46.2f,BuildingLayout.Y(2),3.0f),200,roots[2],new Vector3(0,.31f,0),new Vector3(.34f,.62f,.36f));
            game.officeGhostSpawn=Point("H07 spawn",new Vector3(-22.5f,y,-10),roots[5],180);
            float officeWest=BuildingLayout.OfficeWestF5,aisle=BuildingLayout.OfficeDoorZ;
            game.officeInspection=Point("Office inspection",new Vector3(officeWest+3.5f,y,aisle),roots[5]);
            game.officeDeparture=Point("Office departure",new Vector3(-22.5f,y,-4),roots[5]);
            // He walks the length of the room along the aisle to a few steps from the records desk, stands, then leaves.
            game.officePatrol=new[]{Point("Office patrol / records corner",new Vector3(RecordsDesk.x-2.6f,y,aisle),roots[5]),Point("Office patrol B",new Vector3(officeWest+16.9f,y,-24.5f),roots[5])};
            float c=BuildingLayout.Y(3);
            game.chaseSpawn=Point("H10 spawn",new Vector3(16,c,mid),roots[3],270);
            game.chaseInspection=Point("H10 inspection",new Vector3(-10,c,mid),roots[3]);
            game.chaseDeparture=Point("H10 departure",new Vector3(45,c,mid),roots[3]);
            var labDoor=BuildingLayout.X(Array.Find(BuildingLayout.DefaultFloors()[1].rooms,r=>r.id=="computer").doors[0].pixel);
            game.chasePatrol=new[]{Point("Search lab entrance",new Vector3(labDoor,c,2.6f),roots[3])};
            float startDoor=BuildingLayout.ClassroomDoor(-45);
            Bind("H01",roomLights["2_class_a"].ToArray());Zone("H01",2,new Vector3(startDoor,0,BuildingLayout.CorridorNorth+.8f),CampaignStage.Explore,1.8f);
            // H02: a lecture chair left by the window wall on floor 5. They pass it on the way to the research notice and nothing happens;
            // on the way back (so only when they face west) it is dragged after them, then thrown. The middle of the game, not the start.
            // It moves at run time, so nothing in it may be static (a statically batched mesh stays where it was built).
            var chair=Instantiate(chairPrefab,new Vector3(HorrorEventManager.ChairStartX,y,HorrorEventManager.ChairStartZ),roots[HorrorEventManager.ChairFloor],160);
            foreach(var part in chair.GetComponentsInChildren<Transform>(true)) GameObjectUtility.SetStaticEditorFlags(part.gameObject,0);
            Bind("H02",new[]{NearestLight(roots[5],new Vector3(5,y+2.8f,mid))},null,chair.transform);
            Zone("H02",5,new Vector3(2.9f,y,mid),CampaignStage.OfficeKey,1.8f).lookTarget=Point("H02 way back",new Vector3(-15,y,mid),roots[5]);
            // H03: the locked classroom on the way to the east exit. Slow knocking draws the player in; close to the door something
            // throws itself against it, and again, harder, when they look. At the start of the game it only knocks: the answer comes
            // when they are back on floor 2 for the newspaper, or at the latest on the way out.
            float knockDoor=BuildingLayout.ClassroomDoor(-45+3*BuildingLayout.ClassroomWidth);var knockAt=new Vector3(knockDoor,0,BuildingLayout.CorridorNorth);
            var knockLeaf=roots[2].GetComponentsInChildren<CampaignInteractable>().Where(i=>i.action==CampaignInteractable.Action.Door).OrderBy(i=>Vector3.Distance(i.transform.position,knockAt+Vector3.up*1.1f)).First();
            if(!knockLeaf.permanentlyLocked||Vector3.Distance(knockLeaf.transform.position,knockAt+Vector3.up*1.1f)>.5f) throw new Exception("H03 needs a locked classroom door at "+knockAt);
            Bind("H03",new[]{NearestLight(roots[2],new Vector3(knockDoor,2.8f,mid))},null,knockLeaf.transform);
            Zone("H03",2,knockAt,CampaignStage.Explore,2.7f,true).answerStage=CampaignStage.OfficeKey;
            // H19: the one fright of the first minutes. The classroom next to the start, on the way to the stairs: nobody can miss it.
            float nextDoor=BuildingLayout.ClassroomDoor(-45+BuildingLayout.ClassroomWidth);var nextAt=new Vector3(nextDoor,0,BuildingLayout.CorridorNorth);
            var nextLeaf=roots[2].GetComponentsInChildren<CampaignInteractable>().Where(i=>i.action==CampaignInteractable.Action.Door).OrderBy(i=>Vector3.Distance(i.transform.position,nextAt+Vector3.up*1.1f)).First();
            if(nextLeaf.permanentlyLocked||Vector3.Distance(nextLeaf.transform.position,nextAt+Vector3.up*1.1f)>.5f) throw new Exception("H19 needs an open classroom door at "+nextAt);
            Bind("H19",null,null,nextLeaf.transform);Zone("H19",2,nextAt,CampaignStage.Explore,6.5f);
            Bind("H05",new[]{NearestLight(roots[5],new Vector3(42,y,mid))});
            float classE=BuildingLayout.ClassroomDoor(-45+4*BuildingLayout.ClassroomWidth);
            var classroomShadow=Professor("H06 shadow",new Vector3(classE,y,4.0f),roots[5]);Bind("H06",roomLights["5_class_e"].ToArray(),classroomShadow);
            // Right behind the door glass, and only once the player is within arm's reach of the door.
            var windowZone=Zone("H06",5,new Vector3(classE,y,2.5f),CampaignStage.ResearchNotice,1.25f);windowZone.requireFlashlight=true;windowZone.lookTarget=classroomShadow.transform;
            var reflection=Professor("H08 face in the monitor",new Vector3(hauntedMonitor.transform.position.x,c,hauntedMonitor.transform.position.z),roots[3]);
            var monitorEvent=Bind("H08",roomLights["3_computer"].ToArray(),reflection);monitorEvent.screen=hauntedMonitor;monitorEvent.screenOn=green;monitorEvent.screenOff=black;monitorEvent.screenFace=ScreenFace();
            var monitorZone=Zone("H08",3,hauntedMonitor.transform.position+new Vector3(-.2f,c-hauntedMonitor.transform.position.y,-1.5f),CampaignStage.Network,1.1f);monitorZone.lookTarget=hauntedMonitor.transform;monitorZone.lookHeight=0;
            Bind("H09",roomLights["3_server"].ToArray());Zone("H10",3,new Vector3(labDoor,c,2.2f),CampaignStage.SendHelp,3.5f);
            // The stairwell belongs to no floor (FloorVisibility would hide what stands there), so it has a root of its own.
            var stairRoot=new GameObject("Stairwell things").transform;
            // Floor 4 has been shut since the fire. Someone still climbs up here with an offering, and a pair of shoes stands beside it,
            // in the corner by the locked door, out of the way of the stairs. No colliders: nobody has to walk there.
            Fixture("OfferingTray","Offering for the dead",new Vector3(-34.42f,BuildingLayout.Y(4),-16.78f),-60,stairRoot);
            Fixture("LeatherShoes","Shoes by the offering",new Vector3(-34.95f,BuildingLayout.Y(4),-16.62f),8,stairRoot);
            // H12 (office door bangs once the key cabinet opens) needs no binding.
            // H14: floor 3, walking to the lab: the tubes die one by one towards the player, then footsteps go past and nobody is there.
            var corridorLights=new List<Light>();
            foreach(float x in new[]{5f,-1f,-7f,-13f}){var l=NearestLight(roots[3],new Vector3(x,c+2.8f,mid));if(l!=null&&!corridorLights.Contains(l))corridorLights.Add(l);}
            Bind("H14",corridorLights.ToArray());
            var corridorZone=Zone("H14",3,new Vector3(-13.5f,c,mid),CampaignStage.Network,2);corridorZone.lookTarget=Point("H14 lights",new Vector3(-5.5f,c,mid),roots[3]);corridorZone.lookHeight=1.5f;
            // H16: in the lab something runs across the middle aisle on all fours, between the second and the third row of benches.
            var crawler=Professor("H16 crawler",new Vector3(HorrorEventManager.CrawlFrom,c,HorrorEventManager.CrawlZ),roots[3]);Bind("H16",null,crawler);
            var crawlZone=Zone("H16",3,new Vector3(labDoor,c,4.7f),CampaignStage.Network,1.3f);crawlZone.lookTarget=Point("H16 aisle",new Vector3(labDoor,c,HorrorEventManager.CrawlZ),roots[3]);crawlZone.lookHeight=.7f;
            // H18: after a patrol has passed a hidden player by, a pair of feet stops in front of the desk. No trigger: CampaignDirector starts it.
            Bind("H18",null,Professor("H18 at the desk",new Vector3(-30,c,-18),new GameObject("H18 root").transform));
            Things(stairRoot);
        }
        // Frights without him: what falls, tips over or comes down the stairs by itself (FallingThing). Most of the jump scares are these, so
        // that seeing him stays rare. They are real bodies, so nothing in them may be static, and no route may lead through them.
        static FallingThing Loose(string id,int f,GameObject o,CampaignStage from,string creak,string hit,float loud,Vector3 push,Vector3 spin)
        {
            foreach(var part in o.GetComponentsInChildren<Transform>(true)) GameObjectUtility.SetStaticEditorFlags(part.gameObject,0);
            foreach(var old in o.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(old);
            var turn=o.transform.rotation;o.transform.rotation=Quaternion.identity;var all=o.GetComponentsInChildren<Renderer>();var bounds=all[0].bounds;foreach(var r in all) bounds.Encapsulate(r.bounds);
            var box=o.AddComponent<BoxCollider>();box.center=o.transform.InverseTransformPoint(bounds.center);box.size=bounds.size*.97f;o.transform.rotation=turn;
            var body=o.AddComponent<Rigidbody>();body.isKinematic=true;body.mass=6;body.interpolation=RigidbodyInterpolation.Interpolate;o.AddComponent<NavMeshModifier>().ignoreFromBuild=true;
            var thing=o.AddComponent<FallingThing>();thing.eventId=id;thing.floor=f;thing.minimumStage=from;thing.creak=creak;thing.hit=hit;thing.loud=loud;thing.push=push;thing.spin=spin;
            if(id!=null) Bind(id,null,null,o.transform);return thing;
        }
        // Stands against the room fronts and goes over into the corridor.
        static FallingThing Tip(string id,int f,GameObject o,CampaignStage from,float loud,float speed,string hit="chair_crash") { var t=Loose(id,f,o,from,"chair_drag",hit,loud,Vector3.zero,new Vector3(speed,0,0));t.topple=true;return t; }
        static GameObject Nearest(string name,Vector3 at,float within=1.5f)
        {
            var found=roots.Values.SelectMany(r=>r.GetComponentsInChildren<Transform>()).Where(t=>t.name==name&&Vector3.Distance(t.position,at)<within).OrderBy(t=>Vector3.Distance(t.position,at)).FirstOrDefault();
            if(found==null) throw new Exception("No '"+name+"' near "+at+" for a falling thing.");return found.gameObject;
        }
        static void Things(Transform stairRoot)
        {
            const float w=BuildingLayout.ClassroomWidth;float y2=BuildingLayout.Y(2),y3=BuildingLayout.Y(3),y5=BuildingLayout.Y(5),cz=(BuildingLayout.CorridorNorth+BuildingLayout.WingNorth)*.5f;
            // H17, the classroom with the resistor on floor 5: whoever has been at the lecturer's desk and turns back to the room sees the
            // ceiling fan over the front seats swing, creak and come down on the chairs.
            float roomC=-45+2*w;var fan=Loose("H17",5,Nearest("Ceiling fan",new Vector3(roomC+5.4f,y5+3.1f,cz-2.4f)),CampaignStage.ResearchNotice,"fan_creak","fan_crash",1,new Vector3(-.35f,-.6f,.1f),new Vector3(3.4f,4,1.9f));
            fan.after=Point("H17 lecturer's desk",new Vector3(roomC+1.5f,y5,cz),roots[5]);fan.near=2.2f;fan.far=7;fan.cone=34;fan.warning=1.1f;fan.wobble=7;
            // The hub and each blade, or it would come to rest upright on the seats like a table.
            var hub=fan.GetComponent<BoxCollider>();hub.center=new Vector3(0,-.33f,0);hub.size=new Vector3(.22f,.62f,.22f);for(int i=0;i<3;i++){var blade=new GameObject("Fan blade").AddComponent<BoxCollider>();blade.transform.SetParent(fan.transform,false);blade.transform.localPosition=new Vector3(0,-.555f,0);blade.transform.localRotation=Quaternion.Euler(0,-120*i,0);blade.center=new Vector3(.46f,0,0);blade.size=new Vector3(.66f,.04f,.12f);}
            // H04, floor 5: cartons somebody stored on the lockers slide off in front of the player, one after the other.
            FallingThing Box(string id,float x,float yaw,string model,Vector3 push)=>Loose(id,5,Fixture(model,"Carton on the lockers",new Vector3(x,y5+1.835f,3.27f),yaw,roots[5]),CampaignStage.ResearchNotice,"chair_drag","carton_fall",.9f,push,new Vector3(-2.4f,.5f,.4f));
            var first=Box("H04",34.5f,8,"CartonOpen",new Vector3(-.1f,.2f,-1.5f));first.far=5;first.warning=.7f;
            var second=Box(null,35.2f,-12,"Carton",new Vector3(.1f,.2f,-1.2f));second.onCue=true;first.next=second;first.nextAfter=.45f;
            // H11, the stairs above floor 3: an empty water bottle lying on the landing of the shut floor rolls over the edge and comes jumping down past them.
            var lying=Fixture("WaterGallon","Empty water bottle",new Vector3(-35.7f,BuildingLayout.Y(4),-19.2f),0,stairRoot);lying.transform.rotation=Quaternion.Euler(0,0,90);lying.transform.position+=Vector3.up*(BuildingLayout.Y(4)+.003f-lying.GetComponentsInChildren<Renderer>().Min(r=>r.bounds.min.y));
            var bottle=Loose("H11",-1,lying,CampaignStage.Explore,"bottle_fall","bottle_fall",.6f,new Vector3(0,0,-1.5f),new Vector3(-9,0,0));bottle.shove=.42f;bottle.bounce=.5f;
            bottle.near=1.2f;bottle.far=3.2f;bottle.cone=42;bottle.warning=.35f;bottle.wobble=4;
            var round=bottle.GetComponent<BoxCollider>();var size=round.size;var middle=round.center;Object.DestroyImmediate(round);var drum=bottle.gameObject.AddComponent<CapsuleCollider>();drum.center=middle;drum.height=size.y;drum.radius=Mathf.Min(size.x,size.z)*.5f;
            // H13, floor 2: the chair against the lockers behind whoever reads the newspaper.
            var chair=Tip("H13",2,Fixture("PlasticChair","Chair behind the reader",new Vector3(38.15f,y2,3.12f),5,roots[2]),CampaignStage.Explore,.9f,-3.6f);chair.onCue=true;chair.warning=.6f;chair.patience=1.8f;
            // The small ones: no thunder, only a clatter where they are looking.
            Vector3 off=new Vector3(.9f,.2f,0),roll=new Vector3(0,.5f,-4);
            Loose("T01",2,Nearest("Wall clock",new Vector3(-45+w+.08f,y2+2.55f,cz-.2f)),CampaignStage.OfficeKey,"click","clock_fall",.45f,off,roll).far=6;
            Loose("T02",5,Nearest("Wall clock",new Vector3(-45+4*w+.08f,y5+2.55f,cz-.2f)),CampaignStage.ResearchNotice,"click","clock_fall",.45f,off,roll).far=6;
            Tip("T03",3,Fixture("TrashBin","Corridor bin",new Vector3(-10.2f,y3,3.3f),0,roots[3]),CampaignStage.FloorThree,.45f,-5,"bin_fall");
            foreach(var spare in roots[5].GetComponentsInChildren<Transform>().Where(t=>(t.name=="Carton on top"||t.name=="Open carton"||t.name=="Paper on top")&&Vector3.Distance(t.position,new Vector3(-1.2f,y5+2,-21.7f))<.75f).ToArray()) Object.DestroyImmediate(spare.gameObject);
            var off2=Loose("T04",5,Fixture("Carton","Carton on the shelving",new Vector3(-1.2f,y5+2.005f,-21.62f),84,roots[5]),CampaignStage.Records,"chair_drag","carton_fall",.6f,new Vector3(-1.3f,0,0),Vector3.zero);off2.far=5.5f;off2.shove=.4f;
            Tip("T05",2,Nearest("Corridor bin",new Vector3(BuildingLayout.ClassroomDoor(-45+4*w)+1,y2,3.32f)),CampaignStage.Escape,.5f,-5,"bin_fall");
        }
        // What the two codes are read from (HiddenCodes): the professor's demonstration resistors on desks of floors 2 and 5, two places for
        // each, and a warning lamp high on the end wall of the corridor on floors 2, 3 and 5.
        static void Codes()
        {
            var codes=game.gameObject.AddComponent<HiddenCodes>();game.codes=codes;
            CampaignInteractable Lecturer(int band,int f,int room)
            {
                // On the lecturer's desk, whose front faces the class.
                var desk=roots[f].GetComponentsInChildren<CampaignInteractable>().Where(i=>i.action==CampaignInteractable.Action.Hide&&i.name.Contains("HidingDesk")).OrderBy(i=>Mathf.Abs(i.transform.position.x-(-45+room*BuildingLayout.ClassroomWidth+1.5f))).First().transform.position;
                return Resistor(band,f,new Vector3(desk.x+.05f,desk.y+.762f,desk.z-.38f),-84);
            }
            CampaignInteractable Table(int band,int f,bool west)=>Resistor(band,f,west?new Vector3(-27.32f,BuildingLayout.Y(f)+.742f,-6.95f):new Vector3(-17.88f,BuildingLayout.Y(f)+.742f,-10.5f),west?-98:97);
            codes.resistors=new[]{Lecturer(1,2,1),Lecturer(1,2,2),Lecturer(2,5,2),Lecturer(2,5,4),Table(3,5,true),Table(3,2,false)};
            codes.lamps=new[]{SignalLamp(2,true),SignalLamp(3,false),SignalLamp(5,true)};
        }
        static CampaignInteractable Resistor(int band,int f,Vector3 at,float yaw)=>
            Readable("resistor_"+band,"Pick up burnt resistor",Fixture("DemoResistor"+band,"Demonstration resistor "+band,at,yaw,roots[f]),new Vector3(0,.065f,0),new Vector3(.32f,.14f,.11f));
        static MorseLamp SignalLamp(int f,bool west)
        {
            var o=Fixture("SignalLamp","Warning lamp",new Vector3(west?-50.92f:50.92f,BuildingLayout.Y(f)+2.45f,1.8f),west?-90:90,roots[f]);
            foreach(var t in o.GetComponentsInChildren<Transform>(true)) GameObjectUtility.SetStaticEditorFlags(t.gameObject,0);
            var lamp=o.AddComponent<MorseLamp>();lamp.lens=UniversityProps.Part(o,"Lens");lamp.glow=Glow("warning lamp",o.transform,new Vector3(0,-.02f,-.3f),new Color(1f,.07f,.03f),1.1f,6);return lamp;
        }
        // Grey steel key cabinet on the lobby side of the office's west wall, north of the door (the door plate is south of it).
        public const float KeyCabinetZ=-18.9f;
        static void KeyCabinet(float y)
        {
            const float W=.34f,H=.44f,D=.085f;
            var cabinet=Fixture("KeyCabinet","Key cabinet",new Vector3(BuildingLayout.OfficeWestF5-.08f,y+1.45f,KeyCabinetZ),90,roots[5]);
            // Both models run along +X from the hinge line; centre the box on KeyCabinetZ whichever way the importer mapped X.
            var shell=cabinet.GetComponentsInChildren<Renderer>();var b=shell[0].bounds;foreach(var r in shell) b.Encapsulate(r.bounds);
            cabinet.transform.position+=new Vector3(0,0,KeyCabinetZ-b.center.z);
            var door=Fixture("KeyCabinetDoor","Key cabinet door",Vector3.zero,0,cabinet.transform);
            door.transform.localPosition=new Vector3(0,0,-D);door.transform.localRotation=Quaternion.identity;
            var leaf=door.GetComponentsInChildren<Renderer>();var lb=leaf[0].bounds;foreach(var r in leaf){lb.Encapsulate(r.bounds);GameObjectUtility.SetStaticEditorFlags(r.gameObject,0);}
            float side=Mathf.Sign(door.transform.InverseTransformPoint(lb.center).x);
            var hit=door.AddComponent<BoxCollider>();hit.center=new Vector3(side*W/2,0,-.012f);hit.size=new Vector3(W,H,.03f);
            var lockUse=door.AddComponent<CampaignInteractable>();lockUse.action=CampaignInteractable.Action.KeyBox;lockUse.id="key_cabinet";lockUse.displayName="Key cabinet (3-digit lock)";
            var box=cabinet.AddComponent<global::AfterHours.KeyCabinet>();box.door=door.transform;box.doorCollider=hit;
            // A leaf at local +X swings outward (towards local -Z) for a positive Y turn: angle = side * 100.
            box.openAngle=side*100;game.keyCabinet=box;
            // The spare office key hangs on the empty fourth hook of the top row (build_props.py KEY_HOOKS / OFFICE_HOOK).
            var key=new GameObject("Office key");key.transform.SetParent(cabinet.transform,false);key.transform.localPosition=new Vector3(side*(.04f+3*.052f),.144f,-.04f);
            UniversityProps.Model("OfficeKey","Key",key.transform,Vector3.zero);
            var keyPaper=Document("office_key",Held("office_key",key));
            var keyHit=key.AddComponent<BoxCollider>();keyHit.center=new Vector3(0,-.04f,0);keyHit.size=new Vector3(.05f,.09f,.03f);
            var pick=key.AddComponent<CampaignInteractable>();pick.id="office_key";pick.displayName="Office key";pick.action=CampaignInteractable.Action.Pickup;pick.document=keyPaper;
            // Sign-out sheet clipped beside it: the last line is tonight, and the note box gives the rule for the code.
            Readable("keybox_log","Read key sign-out sheet",
                Printed("TapedA4","Key sign-out sheet","KeyLog",new Vector3(BuildingLayout.OfficeWestF5-.08f,y+1.4f,KeyCabinetZ+.5f),90,roots[5]),new Vector3(0,0,-.01f),new Vector3(.22f,.3f,.02f));
        }
        // Story paper the player can read: a printed prop with a reading collider and a document for the journal.
        static CampaignInteractable Readable(string id,string label,GameObject prop,Vector3 center,Vector3 size,bool turned=false)
        {
            var held=Held(id,prop,turned);
            var c=prop.AddComponent<BoxCollider>();c.center=center;c.size=size;
            var i=prop.AddComponent<CampaignInteractable>();i.id=id;i.displayName=label;i.action=CampaignInteractable.Action.Note;i.document=Document(id,held);return i;
        }
        // A copy of the thing itself, saved as a prefab, so the player holds up and turns exactly what hung on the wall or lay on
        // the desk (DocumentInspector). Saved before any collider or script goes on the original.
        // turned: a paper whose top lies at the model's local +Z (the desk files, the booklet) is held the other way up.
        static readonly HashSet<string> heldSaved=new HashSet<string>();
        static GameObject Held(string id,GameObject prop,bool turned=false)
        {
            string folder=Root+"/Prefabs/Held",path=folder+"/"+id+".prefab";
            if(heldSaved.Add(id))
            {
                if(!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder(Root+"/Prefabs","Held");
                var copy=Object.Instantiate(prop);copy.name=id;copy.transform.SetPositionAndRotation(Vector3.zero,Quaternion.Euler(0,turned?180:0,0));
                foreach(var c in copy.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
                foreach(var r in copy.GetComponentsInChildren<Renderer>(true)) GameObjectUtility.SetStaticEditorFlags(r.gameObject,0);
                PrefabUtility.SaveAsPrefabAsset(copy,path);Object.DestroyImmediate(copy);
            }
            var held=AssetDatabase.LoadAssetAtPath<GameObject>(path);if(held==null) throw new Exception("Held copy missing: "+path);return held;
        }
        // Of everything else on the walls only the sheets that carry the story or a puzzle can be taken down and looked at (the owner's
        // choice): print name -> prompt; title and description are in StoryTexts. Other posters, notices and calendars are dressing.
        static readonly Dictionary<string,string> Papers=new Dictionary<string,string>{
            {"Taped_Night","Look at handwritten note"},
            {"Poster_Missing","Look at missing person poster"},
            {"PatchChart","Look at UPS circuit chart"},
            {"ResistorChart","Look at colour code chart"},
            {"MorseChart","Look at Morse code chart"}};
        static GameObject Look(GameObject prop,string print)
        {
            string id=print.ToLowerInvariant();var held=Held(id,prop);
            // Size of the sheet in its own axes.
            var turned=prop.transform.rotation;prop.transform.rotation=Quaternion.identity;
            var parts=prop.GetComponentsInChildren<Renderer>();var box=parts[0].bounds;foreach(var r in parts) box.Encapsulate(r.bounds);
            var centre=box.center-prop.transform.position;prop.transform.rotation=turned;
            var c=prop.AddComponent<BoxCollider>();c.center=centre;c.size=new Vector3(box.size.x,box.size.y,Mathf.Max(box.size.z,.02f));
            prop.AddComponent<NavMeshModifier>().ignoreFromBuild=true;
            var i=prop.AddComponent<CampaignInteractable>();i.id=id;i.displayName=Papers[print];i.action=CampaignInteractable.Action.Note;i.document=Document(id,held,print);
            return prop;
        }
        static void StoryReadables()
        {
            float y5=BuildingLayout.Y(5),y2=BuildingLayout.Y(2);
            // F2 stair lobby, beside the shrine: the merit-making notice for the professor's second anniversary.
            Readable("merit_flyer","Read merit-making notice",
                Printed("TapedA4","Merit-making notice","Merit",new Vector3(-23.65f,y2+1.45f,-21.92f),180,roots[2]),new Vector3(0,0,-.01f),new Vector3(.22f,.3f,.02f));
            // F5 stair lobby: Building Services' memo to the night cleaners, next to the unsigned warning.
            Readable("night_memo","Read Building Services memo",
                Printed("TapedA4Folded","Building Services memo","NightMemo",new Vector3(-23.65f,y5+1.4f,-21.92f),180,roots[5]),new Vector3(0,0,-.01f),new Vector3(.22f,.3f,.02f));
            // F2 stair lobby: a bench beside the stair door.
            var exitBench=Prop("CorridorBench","Bench / exit",new Vector3(-31.6f,y2,-16.7f),0,roots[2],new Vector3(0,.22f,0),new Vector3(1.8f,.44f,.44f));
            var backrest=exitBench.AddComponent<BoxCollider>();backrest.center=new Vector3(0,.64f,.19f);backrest.size=new Vector3(1.8f,.4f,.06f);
            // F2 corridor, on the study table by the way out of the building: the local paper from the morning after the fire, kept by
            // someone, 417 written on it, the right way up for whoever sits down there. E holds it up.
            if(exitTable==null) throw new Exception("No study table by the F2 exit for the newspaper.");
            Readable("newspaper_fire","Read old newspaper",
                Fixture("Newspaper","Old newspaper",exitTable.Value+new Vector3(-.04f,.741f,0),5,roots[2]),new Vector3(0,.025f,0),new Vector3(.42f,.055f,.59f));
            // F5 T branch study table: a student's lab booklet, left open at the page he added himself.
            Readable("student_note","Read open booklet",
                Fixture("OpenNotebook","Open notebook",new Vector3(-17.95f,y5+.742f,-11.2f),105,roots[5]),new Vector3(0,.01f,0),new Vector3(.32f,.03f,.24f),true);
        }
        // Three old leaflets about beliefs (the owner's pictures), each on a floor of its own: a study table near the start, the lobby
        // wall of floor 3 and a study table in the floor 5 corridor. Creased sheets of their own (old_leaflet in build_props.py).
        static void Leaflets()
        {
            if(leafletSpot==null) throw new Exception("No study table in the F5 corridor for the leaflet.");
            Vector3 centre=new Vector3(0,.01f,0),size=new Vector3(.22f,.03f,.29f);
            Readable("belief_substitute","Read old leaflet",Fixture("LeafletSubstitute","Old leaflet / substitute",new Vector3(-27.18f,BuildingLayout.Y(2)+.741f,-6.3f),97,roots[2]),centre,size);
            Readable("belief_dusk","Read old leaflet",Fixture("LeafletDusk","Old leaflet / dusk",new Vector3(-23.65f,BuildingLayout.Y(3)+1.45f,-21.92f),180,roots[3]),new Vector3(0,0,-.01f),new Vector3(.22f,.3f,.03f));
            Readable("belief_rollcall","Read old leaflet",Fixture("LeafletRollCall","Old leaflet / call at night",leafletSpot.Value,-6,roots[5]),centre,size);
        }
        static Light NearestLight(Transform root,Vector3 point) { Light nearest=null;float best=float.MaxValue;foreach(var l in root.GetComponentsInChildren<Light>()) { if(l.name.StartsWith("Practical",StringComparison.Ordinal)) continue;float d=Vector3.Distance(l.transform.position,point);if(d<best){best=d;nearest=l;} }return nearest; }
        static HorrorEventManager.EventBinding Bind(string id,Light[] lights=null,GameObject shadow=null,Transform moving=null) { var binding=new HorrorEventManager.EventBinding{id=id,lights=lights,shadow=shadow,movingObject=moving};bindings.Add(binding);return binding; }
        static HorrorZone Zone(string id,int f,Vector3 point,CampaignStage min,float radius,bool repeat=false) { var z=Point(id+" trigger",point,roots[f]).gameObject.AddComponent<HorrorZone>();z.eventId=id;z.floor=f;z.minimumStage=min;z.radius=radius;z.repeatKnocking=repeat;return z; }
        // The printed sheet each story document is read from (Art/Props/Prints/<name>.png); the HUD shows it full size.
        static readonly Dictionary<string,string> DocumentPrints=new Dictionary<string,string>{
            {"research_notice","ResearchNotice"},{"keybox_log","KeyLog"},{"merit_flyer","Merit"},{"night_memo","NightMemo"},
            {"newspaper_fire","Newspaper"},{"student_note","StudentNote"},{"records","Records"},{"computer_log","MaintLog"},
            {"belief_substitute","Belief_Substitute"},{"belief_dusk","Belief_Dusk"},{"belief_rollcall","Belief_RollCall"}};
        public static Texture2D PrintTexture(string print)=>AssetDatabase.LoadAssetAtPath<Texture2D>(Root+"/Art/Props/Prints/"+print+".png");
        static CampaignDocument Document(string id,GameObject held,string text=null)
        {
            string title=StoryTexts.Title(text??id),body=StoryTexts.Body(text??id);var english=StoryTexts.English[text??id];
            var image=DocumentPrints.TryGetValue(id,out var print)?PrintTexture(print):null;
            if(print!=null&&image==null) throw new Exception("Story print missing: Art/Props/Prints/"+print+".png (run build_props.py)");
            // The builder is the source of truth for story text: an existing asset is brought up to date, not kept stale.
            string path=Root+"/ScriptableObjects/"+id+".asset";var doc=AssetDatabase.LoadAssetAtPath<CampaignDocument>(path);if(doc!=null){if(doc.id!=id||doc.title!=title||doc.body!=body||doc.titleEnglish!=english.title||doc.bodyEnglish!=english.body||doc.image!=image||doc.model!=held){doc.id=id;doc.title=title;doc.body=body;doc.titleEnglish=english.title;doc.bodyEnglish=english.body;doc.image=image;doc.model=held;EditorUtility.SetDirty(doc);}return doc;}
            doc=ScriptableObject.CreateInstance<CampaignDocument>();doc.id=id;doc.title=title;doc.body=body;doc.titleEnglish=english.title;doc.bodyEnglish=english.body;doc.image=image;doc.model=held;AssetDatabase.CreateAsset(doc,path);return doc;
        }
        static CampaignInteractable PickupObject(string id,string name,Vector3 position,Transform parent,Material mat) { var o=Box(name,position,new Vector3(.55f,.04f,.4f),mat,parent);var i=o.AddComponent<CampaignInteractable>();i.id=id;i.displayName=name;i.action=CampaignInteractable.Action.Pickup;return i; }
        static SlicePlayer CreatePlayer(Vector3 position)
        {
            var o=new GameObject("Player");o.transform.position=position;var cc=o.AddComponent<CharacterController>();cc.radius=.27f;cc.height=1.8f;cc.center=Vector3.up*.9f;cc.stepOffset=.25f;cc.skinWidth=.035f;
            var p=o.AddComponent<SlicePlayer>();var camera=new GameObject("Camera");camera.tag="MainCamera";camera.transform.SetParent(o.transform,false);camera.transform.localPosition=Vector3.up*1.65f;p.view=camera.AddComponent<Camera>();p.view.nearClipPlane=.04f;p.view.farClipPlane=130;p.view.fieldOfView=75;camera.AddComponent<AudioListener>();
            // A phone LED, not a searchlight: cool white, a small hot centre with a soft wide edge, gone in about 12 m.
            // It sits off the eye line by the right hand, so it throws visible shadows and trails the view (HandheldBeam).
            // Kept inside the body capsule (20 cm forward) so it can never poke through a wall, and above the handset
            // so the phone model stays outside its cone.
            var light=new GameObject("Phone flashlight");light.transform.SetParent(camera.transform,false);light.transform.localPosition=new Vector3(.16f,-.07f,.2f);p.flashlight=light.AddComponent<Light>();p.flashlight.type=LightType.Spot;p.flashlight.intensity=4f;p.flashlight.range=13;p.flashlight.spotAngle=64;p.flashlight.innerSpotAngle=20;p.flashlight.color=new Color(.9f,.95f,1f);p.flashlight.shadows=LightShadows.Soft;p.flashlight.shadowNearPlane=.1f;
            var hand=light.AddComponent<HandheldBeam>();hand.view=camera.transform;hand.body=cc;
            var phone=Instantiate(phonePrefab,Vector3.zero,camera.transform);phone.transform.localPosition=new Vector3(.24f,-.27f,.48f);phone.transform.localRotation=Quaternion.Euler(12,-8,-10);foreach(var col in phone.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(col);foreach(var r in phone.GetComponentsInChildren<Renderer>()) r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            var phoneVisual=camera.AddComponent<CampaignPhoneVisual>();phoneVisual.handset=phone;phoneVisual.beam=p.flashlight;
            return p;
        }
        static GameObject Professor(string name,Vector3 position,Transform parent)
        {
            // The rigged, animated professor from ArtSource/Blender/build_professor.py (see ProfessorModel).
            var o=ProfessorModel.Create(name,position,parent);
            o.AddComponent<ProfessorMotion>();return o;
        }
        // The ending: out of the east exit onto the campus road at night. The player is walked from (0,-38.3) to about z -47, always
        // looking along -Z, so this is built for that one view (screen right is -X). Only the slab under their feet is always there;
        // the rest is switched on by EndingScenery.Begin.
        static void Courtyard()
        {
            const float y=-3.6f;
            var root=new GameObject("Fictional exit courtyard").transform;
            var slab=Box("Courtyard floor",new Vector3(0,y-.16f,-47),new Vector3(20,.2f,22),floor,root);slab.GetComponent<Renderer>().enabled=false;
            game.courtyardSpawn=Point("Exit arrival",new Vector3(0,y+.05f,-39.5f),root,180);
            var set=new GameObject("Ending scenery").transform;set.SetParent(root,false);
            GameObject Put(string model,string name,float x,float z,float yaw=0,float size=1)
            {
                var o=UniversityProps.Placed(model,name,new Vector3(x,y,z),yaw,set,Vector3.zero,Vector3.zero);o.transform.localScale=Vector3.one*size;return o;
            }
            Light Beam(string name,Transform parent,Vector3 local,Quaternion turn,Color colour,float power,float range,float angle,float inner,bool shadow)
            {
                var l=new GameObject(name).AddComponent<Light>();l.transform.SetParent(parent,false);l.transform.localPosition=local;l.transform.localRotation=turn;
                l.type=LightType.Spot;l.color=colour;l.intensity=power;l.range=range;l.spotAngle=angle;l.innerSpotAngle=inner;l.shadows=shadow?LightShadows.Soft:LightShadows.None;return l;
            }
            Put("CampusForecourt","Forecourt",0,-37);
            for(int k=0;k<9;k++) Put(k%2==0?"CampusRoad":"CampusRoadB","Campus road "+k,0,-46-k*10);
            var sodium=new Color(1,.70f,.40f);
            // Lamps on both sides; the arm reaches over the road. The first one stands just beyond where he will be.
            foreach(var (x,z) in new[]{(-5.4f,-48.5f),(5.4f,-57f),(-5.4f,-77f),(5.4f,-88f),(-5.4f,-100f)})
            {
                var lamp=Put("StreetLamp","Street lamp",x,z,x<0?-90:90);
                Beam("Sodium lamp",lamp.transform,new Vector3(0,6.95f,-1.78f),Quaternion.LookRotation(Vector3.down,Vector3.forward),sodium,72,19,132,60,z>-75);
                Glare(lamp.transform,new Vector3(0,7.0f,-1.78f),4f,sodium*.9f);
            }
            foreach(var (tree,x,z,yaw,size) in new[]{("RainTree",11f,-50f,20f,1.05f),("RainTreeB",-12f,-55f,80f,1.1f),("RainTreeB",12f,-60.5f,200f,1.1f),("RainTree",-13f,-72f,140f,1.2f),("RainTree",14f,-76f,300f,1.2f),("RainTreeB",-15f,-88f,30f,1.25f)})
                Put(tree,"Rain tree",x,z,yaw,size);
            // What people leave by a campus road overnight, set so that it is still in view from where he stops (z -48). Screen right is -X.
            foreach(var (model,x,z,yaw) in new[]{("OldScooter",-5.0f,-51.9f,62f),("OldScooterBlue",-5.15f,-52.95f,55f),("OldScooter",-5.05f,-54.2f,71f),("FoodCart",-4.95f,-57.2f,74f),("SpiritHouse",6.1f,-54.3f,140f),
                ("TrafficCone",-2.95f,-61.2f,20f),("TrafficCone",2.7f,-61.6f,-35f),("TrafficCone",3.0f,-60.9f,8f),("MonoblocChair",-3.95f,-59.3f,150f),("TrashBin",4.6f,-58.4f,15f),("TrashBag",4.75f,-59.1f,70f),("SnakePlant",5.3f,-54.9f,0f),("SnakePlant",6.9f,-55.1f,120f),
                ("CrateRed",-4.5f,-57.7f,24f),("StoolRed",-4.3f,-56.0f,10f)})
                if(System.IO.File.Exists(UniversityProps.Folder+"/"+model+".fbx")) Put(model,"Roadside "+model,x,z,yaw);else throw new Exception("No prop called "+model);
            var bulbs=Beam("Spirit house bulbs",set,new Vector3(5.45f,y+1.62f,-53.5f),Quaternion.identity,new Color(1,.46f,.22f),.1f,2.4f,120,90,false);bulbs.type=LightType.Point;
            Put("PowerLine","Overhead cables",-8.4f,-78,90);
            Put("CampusGate","Campus gate",0,-64);
            var booth=Put("GuardBooth","Guard booth",-5.1f,-60.6f,160);
            var tube=Beam("Booth light",booth.transform,new Vector3(0,2.3f,0),Quaternion.LookRotation(Vector3.down,Vector3.forward),new Color(.80f,.95f,.90f),5,7,150,110,false);tube.type=LightType.Point;
            Put("BarrierArm","Barrier",-3.95f,-62.6f,180);
            Put("CampusBlock","Teaching block",38,-84,112);Put("CampusBlock","Teaching block",-42,-86,-112);Put("CampusBlock","Teaching block",16,-128,180);
            Put("PowerLine","Roadside cables",0,-73);
            // The car that answered the message: it comes up to the shut barrier and stops.
            var car=Put("PickupTruck","Pickup",-1.5f,-67.6f,180);
            foreach(var t in car.GetComponentsInChildren<Transform>(true)) GameObjectUtility.SetStaticEditorFlags(t.gameObject,0);
            var white=new Color(.93f,.96f,1);var beams=new List<Light>();
            var glares=new List<GameObject>();
            foreach(float side in new[]{-.68f,.68f})
            {
                beams.Add(Beam("Headlight",car.transform,new Vector3(side,.85f,-2.75f),Quaternion.Euler(2.5f,180,0),white,260,55,44,12,side>0));
                glares.Add(Glare(car.transform,new Vector3(side,.85f,-2.9f),5.5f,white*2.4f));
            }
            var scenery=set.gameObject.AddComponent<EndingScenery>();scenery.car=car.transform;scenery.carTo=car.transform.position;scenery.carFrom=car.transform.position+new Vector3(0,0,-38);
            scenery.headlights=beams.ToArray();scenery.lampFaces=car.GetComponentsInChildren<Renderer>(true).Where(r=>r.sharedMaterials.Any(m=>m!=null&&m.name=="AHP_HeadLamp")).ToArray();
            scenery.ambient=new Color(.030f,.027f,.031f);
            if(scenery.lampFaces.Length==0) throw new Exception("The pickup has no lamps to switch off.");
            scenery.glares=glares.ToArray();scenery.lampsOff=UniversityProps.Finish("GlassDark");scenery.sky=NightSky();
            scenery.halos=set.GetComponentsInChildren<Transform>(true).Where(t=>t.name=="Glare").ToArray();
            game.endingScenery=scenery;set.gameObject.SetActive(false);
            Morning(root,scenery);
        }
        // The last picture: a piece of the floor 2 corridor by day, Phuri's notice and a new one beside it. Far below everything else.
        static void Morning(Transform root,EndingScenery scenery)
        {
            const float y=-60;var set=new GameObject("Morning corridor").transform;set.SetParent(root,false);
            Box("Corridor backdrop",new Vector3(0,y+1.6f,.06f),new Vector3(8,3.2f,.12f),wall,set);Box("Corridor ground",new Vector3(0,y-.1f,-2.5f),new Vector3(8,.2f,5),floor,set);
            Dado(Mat("Dado_0",new Color(.55f,.66f,.58f)),Mat("DadoLine",new Color(.24f,.27f,.25f)),set,y,true,-.004f,-4,4,Vector3.back,new float[0]);
            Fixture("NoticeBoard","Notice board",new Vector3(-1.45f,y+1.5f,0),0,set);
            Printed("Poster","Missing poster / Phuri","Poster_Missing",new Vector3(-.12f,y+1.56f,0),0,set);
            Printed("Poster","Missing poster / new","Poster_MissingNew",new Vector3(.3f,y+1.53f,0),0,set);
            // Low sun through the corridor windows: the glazing bars lie across the wall.
            for(int k=-3;k<=3;k++) Box("Glazing bar",new Vector3(k*.62f-1.5f,y+2.1f,-3.4f),new Vector3(.05f,2.2f,.05f),metal,set);
            foreach(float h in new[]{1.35f,2.0f,2.65f}) Box("Glazing bar",new Vector3(-1.5f,y+h,-3.4f),new Vector3(4.4f,.05f,.05f),metal,set);
            var sun=new GameObject("Morning sun").AddComponent<Light>();sun.transform.SetParent(set,false);sun.transform.position=new Vector3(-3.2f,y+3.4f,-7);sun.transform.LookAt(new Vector3(.1f,y+1.4f,0));
            sun.type=LightType.Spot;sun.range=16;sun.spotAngle=50;sun.innerSpotAngle=40;sun.intensity=34;sun.color=new Color(1,.93f,.82f);sun.shadows=LightShadows.Soft;
            var fill=new GameObject("Morning sky light").AddComponent<Light>();fill.transform.SetParent(set,false);fill.transform.position=new Vector3(.8f,y+2.2f,-2.6f);fill.type=LightType.Point;fill.range=8;fill.intensity=1.3f;fill.color=new Color(.82f,.9f,1);
            scenery.morning=Point("Morning / from",new Vector3(.02f,y+1.56f,-1.75f),set);scenery.morningEnd=Point("Morning / to",new Vector3(.27f,y+1.53f,-.72f),set);
            scenery.morningSet=set.gameObject;set.gameObject.SetActive(false);
        }
        // Light scattered round a lamp: a picture added to what is behind it, turned to where the player stands.
        static GameObject Glare(Transform lamp,Vector3 local,float size,Color colour)
        {
            const string folder=Root+"/Art/Environment/",picture=folder+"Glare.png";
            var import=(TextureImporter)AssetImporter.GetAtPath(picture);if(import==null) throw new Exception("Run ArtSource/Blender/night_sky.py first: "+picture+" is missing.");
            if(import.wrapMode!=TextureWrapMode.Clamp){import.wrapMode=TextureWrapMode.Clamp;import.SaveAndReimport();}
            string path=folder+(colour.b>colour.r?"GlareWhite":"GlareSodium")+".mat";var m=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(m==null){m=new Material(Shader.Find("Universal Render Pipeline/Unlit"));AssetDatabase.CreateAsset(m,path);}
            m.SetTexture("_BaseMap",AssetDatabase.LoadAssetAtPath<Texture2D>(picture));m.SetColor("_BaseColor",colour);m.SetFloat("_Surface",1);m.SetFloat("_Blend",2);m.SetFloat("_SrcBlend",(float)UnityEngine.Rendering.BlendMode.One);m.SetFloat("_DstBlend",(float)UnityEngine.Rendering.BlendMode.One);m.SetFloat("_ZWrite",0);m.SetFloat("_Cull",0);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");m.SetOverrideTag("RenderType","Transparent");m.renderQueue=3000;EditorUtility.SetDirty(m);
            var o=GameObject.CreatePrimitive(PrimitiveType.Quad);o.name="Glare";GameObjectUtility.SetStaticEditorFlags(o,0);Object.DestroyImmediate(o.GetComponent<Collider>());o.transform.SetParent(lamp,false);o.transform.localPosition=local;o.transform.localScale=Vector3.one*size;
            o.transform.rotation=Quaternion.LookRotation(o.transform.position-(game.courtyardSpawn.position+Vector3.up*1.65f));
            var r=o.GetComponent<Renderer>();r.sharedMaterial=m;r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;r.receiveShadows=false;return o;
        }
        // For SpotProbe.EndingDraft: the courtyard built again in an open scene that is not saved.
        public static void RebuildCourtyard(CampaignDirector director)
        {
            game=director;Object.DestroyImmediate(GameObject.Find("Fictional exit courtyard"));UniversityProps.Prepare();Materials();game.phoneMessage=PrintTexture("Phone_Message");Courtyard();
        }
        static Material NightSky()
        {
            const string picture=Root+"/Art/Environment/NightSky.png",path=Root+"/Art/Environment/NightSky.mat";
            var import=(TextureImporter)AssetImporter.GetAtPath(picture);if(import==null) throw new Exception("Run ArtSource/Blender/night_sky.py first: "+picture+" is missing.");
            if(import.mipmapEnabled||import.wrapMode!=TextureWrapMode.Repeat){import.mipmapEnabled=false;import.wrapMode=TextureWrapMode.Repeat;import.textureCompression=TextureImporterCompression.CompressedHQ;import.maxTextureSize=2048;import.SaveAndReimport();}
            var sky=AssetDatabase.LoadAssetAtPath<Material>(path);if(sky==null){sky=new Material(Shader.Find("Skybox/Panoramic"));AssetDatabase.CreateAsset(sky,path);}
            sky.SetTexture("_MainTex",AssetDatabase.LoadAssetAtPath<Texture2D>(picture));sky.SetColor("_Tint",new Color(.5f,.5f,.5f,.5f));sky.SetFloat("_Exposure",1);EditorUtility.SetDirty(sky);return sky;
        }
        static Transform Point(string name,Vector3 position,Transform parent,float yaw=0) { var t=new GameObject(name).transform;t.SetParent(parent,false);t.SetPositionAndRotation(position,Quaternion.Euler(0,yaw,0));return t; }
        static GameObject Box(string name,Vector3 position,Vector3 size,Material material,Transform parent)
        {
            var o=GameObject.CreatePrimitive(PrimitiveType.Cube);o.name=name;o.transform.SetParent(parent,false);o.transform.position=position;o.transform.localScale=size;var renderer=o.GetComponent<Renderer>();renderer.sharedMaterial=material;
            if(material==floor||material==wall) { var block=new MaterialPropertyBlock();block.SetVector("_BaseMap_ST",material==floor?new Vector4(size.x/4,size.z/4,0,0):new Vector4(Mathf.Max(size.x,size.z)/6,size.y/3,0,0));renderer.SetPropertyBlock(block); }
            return o;
        }
        static void WallZ(string name,float left,float right,float z,float y,Transform parent) { Box(name,new Vector3((left+right)*.5f,y+1.55f,z),new Vector3(right-left,3.1f,.16f),wall,parent); }
        static void WallX(string name,float x,float bottom,float top,float y,Transform parent) { Box(name,new Vector3(x,y+1.55f,(bottom+top)*.5f),new Vector3(.16f,3.1f,top-bottom),wall,parent); }
        static int Seed(string id,int floor){int h=floor*7919;foreach(char c in id)h=unchecked(h*31+c);return h&0x7fffffff;}
        static bool AlongX(DoorPlacement.Side side)=>side==DoorPlacement.Side.South||side==DoorPlacement.Side.North;
        // A printed sign/poster model with its picture (no lettering is typed in the scene: all text lives in the Prints images).
        static GameObject Printed(string model,string name,string print,Vector3 position,float yaw,Transform parent)
        {
            var o=UniversityProps.Print(Fixture(model,name,position,yaw,parent),print);return print!="Poster_Missing"&&Papers.ContainsKey(print)?Look(o,print):o;
        }
        static readonly string[] PosterPrints={"Poster_EngDay","Poster_Seminar","Poster_Safety","Poster_Club","Poster_Missing"};
        // Dirty band along the foot of a wall, interrupted at door openings (holes are door centres along the wall).
        static void Grime(Transform parent,float y,bool alongX,float fixedCoordinate,float from,float to,Vector3 normal,IEnumerable<float> holes)
        {
            float start=from;
            foreach(float h in holes.Where(h=>h>from&&h<to).OrderBy(h=>h).Concat(new[]{float.MaxValue}))
            {
                float end=Mathf.Min(to,h-.68f);
                if(end-start>.3f)
                {
                    float mid=(start+end)*.5f,length=end-start;
                    UniversityProps.Stain("grime_base",alongX?new Vector3(mid,y+.2f,fixedCoordinate):new Vector3(fixedCoordinate,y+.2f,mid),normal,new Vector2(length,.4f),parent,length/2.5f);
                }
                if(h==float.MaxValue) break;
                start=h+.68f;
            }
        }
        // Painted lower wall (dado) with a darker line on top, as in Thai teaching rooms; holes as for Grime.
        static void Dado(Material paint,Material line,Transform parent,float y,bool alongX,float fixedCoordinate,float from,float to,Vector3 normal,IEnumerable<float> holes)
        {
            float start=from;
            foreach(float h in holes.Where(h=>h>from&&h<to).OrderBy(h=>h).Concat(new[]{float.MaxValue}))
            {
                float end=Mathf.Min(to,h-.66f);
                if(end-start>.05f)
                {
                    float mid=(start+end)*.5f,length=end-start;
                    Vector3 At(float height)=>alongX?new Vector3(mid,y+height,fixedCoordinate):new Vector3(fixedCoordinate,y+height,mid);
                    UniversityProps.Sheet(paint,"Dado paint",At(.58f),normal,new Vector2(length,1.12f),parent);
                    UniversityProps.Sheet(line,"Dado line",At(1.155f),normal,new Vector2(length,.03f),parent);
                }
                if(h==float.MaxValue) break;
                start=h+.66f;
            }
        }
        static Light Lamp(Vector3 position,Transform parent,float intensity) { var o=new GameObject("Fluorescent light");o.transform.SetParent(parent,false);o.transform.position=position;var l=o.AddComponent<Light>();l.type=LightType.Point;l.intensity=intensity;l.range=8;l.color=new Color(.8f,.9f,.87f);l.shadows=LightShadows.None;return l; }
        [MenuItem("AFTER HOURS/Validate Open Campaign",false,2)]
        public static void Validate()
        {
            var director=Object.FindAnyObjectByType<CampaignDirector>();
            if(director==null) { EditorUtility.DisplayDialog("Validation","Open the generated full campaign scene first.","OK");return; }
            var issues=new List<string>();
            if(director.player==null||director.ghost==null||director.horror==null||director.puzzle==null||director.audioDirector==null||director.hud==null) issues.Add("Missing campaign manager reference.");
            foreach(var script in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include)) if(GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(script.gameObject)>0) issues.Add("Missing script: "+script.name);
            foreach(var surface in Object.FindObjectsByType<NavMeshSurface>()) if(surface.navMeshData==null) issues.Add("Missing navigation data: "+surface.name);
            foreach(var marker in new[]{director.officeGhostSpawn,director.officeInspection,director.officeDeparture,director.chaseSpawn,director.chaseInspection,director.chaseDeparture}) if(marker==null||!NavMesh.SamplePosition(marker.position,out _,1.5f,NavMesh.AllAreas)) issues.Add("Navigation marker missing/off mesh: "+(marker==null?"null":marker.name));
            var ids=new HashSet<string>();foreach(var i in Object.FindObjectsByType<CampaignInteractable>(FindObjectsInactive.Include)) if(!string.IsNullOrEmpty(i.id)&&!ids.Add(i.id))issues.Add("Duplicate item id: "+i.id);
            if(director.officeGhostSpawn!=null&&director.officeInspection!=null) CheckRoute(director.officeGhostSpawn.position,director.officeInspection.position,"H07 room entry",issues);
            if(director.officeInspection!=null&&director.officeDeparture!=null) CheckRoute(director.officeInspection.position,director.officeDeparture.position,"H07 room departure",issues);
            if(director.chaseSpawn!=null&&director.chaseInspection!=null) CheckRoute(director.chaseSpawn.position,director.chaseInspection.position,"H10 corridor chase",issues);
            foreach(var marker in Object.FindObjectsByType<Transform>()) if(marker.name.StartsWith("Stair arrival"))
            {
                int f=marker.name.EndsWith("2")?2:marker.name.EndsWith("3")?3:5;
                CheckRoute(marker.position,new Vector3(-22.6f,BuildingLayout.Y(f),2.5f),"Stair lobby to gallery F"+f,issues);
            }
            int surfaceCount=Object.FindObjectsByType<NavMeshSurface>().Length;
            if(surfaceCount!=1&&surfaceCount!=3)issues.Add("Expected continuous navigation or the legacy three-floor bake.");
            if(GameObject.Find("Physical Stairwell")!=null)CheckRoute(new Vector3(-37.5f,0,-18),new Vector3(-37.5f,10.8f,-18),"Physical stairs F2 to F5",issues);
            EditorUtility.DisplayDialog("Campaign validation",issues.Count==0?"Reference and navigation checks passed. Gameplay still needs Play Mode validation.":string.Join("\n",issues),"OK");
        }
        [MenuItem("AFTER HOURS/QA/Check active office encounter")]
        public static void CheckOfficeEncounter()
        {
            var game = Object.FindAnyObjectByType<CampaignDirector>();
            if (!Application.isPlaying || game == null || game.Stage != CampaignStage.SurviveOffice)
            {
                Debug.LogWarning("Run this check during H07 after closing the records.");
                return;
            }
            var issues = new List<string>();
            var agent = game.ghost.GetComponent<NavMeshAgent>();
            if (!agent.isOnNavMesh) issues.Add("The professor is off the navigation surface.");
            foreach (var door in Object.FindObjectsByType<CampaignInteractable>())
            {
                if (door.requiredKey != "office_key" || door.action != CampaignInteractable.Action.Door) continue;
                if (!door.IsOpen) issues.Add("The office door is closed.");
                var frame = door.hinge.parent;
                var axis = frame.forward;
                var foot = frame.position - axis * .8f;
                foreach (var hit in Physics.CapsuleCastAll(foot + Vector3.up * (agent.radius + .08f),
                    foot + Vector3.up * (agent.height - agent.radius), agent.radius, axis, 1.6f, ~0, QueryTriggerInteraction.Ignore))
                {
                    if (hit.collider.GetComponentInParent<SlicePlayer>() == null && hit.collider.GetComponentInParent<SliceGhost>() == null)
                        issues.Add("Office threshold obstructed by " + hit.collider.name + " on layer " + hit.collider.gameObject.layer);
                }
            }
            CheckRoute(game.officeGhostSpawn.position, game.officeInspection.position, "approach to office", issues);
            CheckRoute(game.officeInspection.position, game.officeDeparture.position, "office to corridor", issues);
            foreach (var point in game.officePatrol)
                CheckRoute(game.officeInspection.position, point.position, "office patrol " + point.name, issues);
            if (issues.Count > 0) Debug.LogError(string.Join("\n", issues) + "\n" + game.ghost.Navigation, game);
            else Debug.Log("Office capsule clearance and complete entry, patrol and departure routes verified at this frame.", game);
        }
        static void CheckRoute(Vector3 from,Vector3 to,string label,List<string> issues)
        {
            var path=new NavMeshPath();
            if(!NavMesh.SamplePosition(from,out var start,1.5f,NavMesh.AllAreas)||!NavMesh.SamplePosition(to,out var end,1.5f,NavMesh.AllAreas)||!NavMesh.CalculatePath(start.position,end.position,NavMesh.AllAreas,path)||path.status!=NavMeshPathStatus.PathComplete) issues.Add("Navigation route incomplete (check door carving): "+label);
        }
        [MenuItem("AFTER HOURS/Build Windows Prototype",false,3)]
        public static void BuildWindows()
        {
            var director=Object.FindAnyObjectByType<CampaignDirector>();if(director==null){EditorUtility.DisplayDialog("Windows build","Open the generated full campaign scene first.","OK");return;}if(!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            string scene=director.gameObject.scene.path;if(string.IsNullOrEmpty(scene))return;
            string folder="Builds/AfterHours_"+DateTime.Now.ToString("yyyyMMdd_HHmmss");Directory.CreateDirectory(folder);
            var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions{scenes=new[]{scene},locationPathName=folder+"/AfterHours.exe",target=BuildTarget.StandaloneWindows64,options=BuildOptions.Development});
            EditorUtility.DisplayDialog("Windows prototype",report.summary.result==BuildResult.Succeeded?"Build created: "+Path.GetFullPath(folder):"Build failed. Read the Console and Build Report.","OK");
        }
    }
}
