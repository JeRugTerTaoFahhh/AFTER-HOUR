using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using AfterHours;
using Object=UnityEngine.Object;

public static class UniversityEnvironmentPass
{
    const string Campaign="Assets/_Game/Scenes/Campaign/AfterHours_FullGame.unity";
    const string Pass="Assets/_Game/Scenes/Environment/AfterHours_FullGame_EnvironmentPass.unity";
    const string Models="Assets/_Game/Art/Environment/UniversityKit";
    const string Prefabs="Assets/_Game/Prefabs/Environment/UniversityKit";
    const string Mats="Assets/_Game/Art/Environment/Corridor/";
    const string Report="ArtSource/UniversityPass/";
    static readonly Dictionary<string,GameObject> kit=new Dictionary<string,GameObject>();
    static readonly Dictionary<int,Transform> floors=new Dictionary<int,Transform>();
    static Scene scene;
    static T[] All<T>() where T:Component =>scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<T>(true)).ToArray();
    static Material Mat(string name)=>AssetDatabase.LoadAssetAtPath<Material>(Mats+"AH_"+name+".mat");
    static Transform Group(string name,Transform parent=null){
        var t=new GameObject(name).transform;t.SetParent(parent,false);return t;
    }
    static string PathOf(Transform t)=>t.parent?PathOf(t.parent)+"/"+t.name:t.name;
    static void Audit(){
        var lines=new List<string>{"Path\tWorld position\tWorld rotation\tCollider or renderer bounds\tComponents\tSerialized scene references"};
        foreach(var t in All<Transform>()){
            var cs=t.GetComponents<Component>();
            var col=t.GetComponent<Collider>();var renderer=t.GetComponent<Renderer>();Bounds? bounds=col?col.bounds:renderer?renderer.bounds:(Bounds?)null;
            var refs=new List<string>();
            foreach(var c in cs.Where(c=>c && !(c is Transform))){
                var it=new SerializedObject(c).GetIterator();
                while(it.Next(true))if(it.propertyType==SerializedPropertyType.ObjectReference && it.objectReferenceValue is Component dest && dest.gameObject.scene==scene)
                    refs.Add(c.GetType().Name+"."+it.propertyPath+"="+PathOf(dest.transform));
                else if(it.propertyType==SerializedPropertyType.ObjectReference && it.objectReferenceValue is GameObject go && go.scene==scene)refs.Add(it.propertyPath+"="+PathOf(go.transform));
            }
            lines.Add(string.Join("\t",PathOf(t),t.position.ToString("F3"),t.eulerAngles.ToString("F2"),bounds?.ToString()??"",string.Join(",",cs.Select(c=>c?c.GetType().Name:"MISSING")),string.Join(" | ",refs)));
        }
        File.WriteAllLines(Report+"Before_Inventory.tsv",lines);
    }

    static void Library(){
        Directory.CreateDirectory(Prefabs);AssetDatabase.Refresh();kit.Clear();
        foreach(string raw in Directory.GetFiles(Models,"*.fbx",SearchOption.AllDirectories)){
            string path=raw.Replace('\\','/');string name=Path.GetFileNameWithoutExtension(path);
            var importer=(ModelImporter)AssetImporter.GetAtPath(path);
            var model=AssetDatabase.LoadAssetAtPath<GameObject>(path);
            var names=model.GetComponentsInChildren<MeshRenderer>().SelectMany(r=>r.sharedMaterials).Where(m=>m).Select(m=>m.name).Distinct().ToArray();
            foreach(string label in names){
                var m=AssetDatabase.LoadAssetAtPath<Material>(Mats+label+".mat");
                if(!m)throw new Exception(path+" unknown finish "+label);
                importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material),label),m);
            }
            importer.generateSecondaryUV=true;importer.SaveAndReimport();
            var root=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(path));
            // Preserve references to imported meshes but keep colliders editable in the architectural prefab.
            PrefabUtility.UnpackPrefabInstance(root,PrefabUnpackMode.Completely,InteractionMode.AutomatedAction);
            root.name=name;
            foreach(var r in root.GetComponentsInChildren<MeshRenderer>()){
                if(r.sharedMaterials.Any(m=>!m || m.shader.name!="Universal Render Pipeline/Lit"))throw new Exception("Material "+name);
                GameObjectUtility.SetStaticEditorFlags(r.gameObject,StaticEditorFlags.BatchingStatic|StaticEditorFlags.ReflectionProbeStatic|StaticEditorFlags.OccludeeStatic);
                string n=r.name.ToLowerInvariant();
                if(n.Contains("glass"))r.shadowCastingMode=ShadowCastingMode.Off;
                if(n.Contains("floor")||n.Contains("tread")||n.Contains("plaster")||n.Contains("column")||n.Contains("pier")||n.Contains("spandrel")||n.Contains("roomwall")||n.Contains("doorlining")||n.Contains("handrail"))
                    r.gameObject.AddComponent<MeshCollider>();
            }
            kit[name]=PrefabUtility.SaveAsPrefabAsset(root,Prefabs+"/"+name+".prefab");Object.DestroyImmediate(root);
        }
        if(kit.Count!=42)throw new Exception("Incomplete kit "+kit.Count);
    }
    static GameObject Place(string name,Transform parent,Vector3 pos,float yaw,Vector3 scale){
        var o=(GameObject)PrefabUtility.InstantiatePrefab(kit[name],parent);
        o.transform.SetPositionAndRotation(pos,Quaternion.Euler(0,yaw,0));o.transform.localScale=scale;
        foreach(var c in o.GetComponentsInChildren<Collider>()){c.enabled=false;PrefabUtility.RecordPrefabInstancePropertyModifications(c);}
        PrefabUtility.RecordPrefabInstancePropertyModifications(o.transform);return o;
    }
    static void Bays(string kind,Transform parent,Bounds b,bool north){
        int count=Mathf.Max(1,Mathf.RoundToInt(b.size.x/4));float pitch=b.size.x/count;
        for(int i=0;i<count;i++){
            float x=north?b.max.x-i*pitch:b.min.x+i*pitch;
            Place(kind,parent,new Vector3(x,b.min.y,north?b.min.z:b.max.z),north?90:-90,new Vector3(1,b.size.y/3.10f,pitch/4));
        }
    }
    static void Plinth(Transform parent,Bounds b){
        bool alongX=b.size.x>b.size.z;float length=alongX?b.size.x:b.size.z;
        foreach(int side in new[]{-1,1}){
            Vector3 pos=alongX?new Vector3(b.min.x,b.min.y,b.center.z+side*(b.extents.z+.012f)):new Vector3(b.center.x+side*(b.extents.x+.012f),b.min.y,b.max.z);
            // A slender trim touches the wall on either face, ending at the opening.
            if(alongX && side<0)pos.z+=.012f;
            if(!alongX && side>0)pos.x-=0;
            if(!alongX && side<0)pos.x+=.012f;
            Place("Baseboard_Straight",parent,pos,alongX?-90:0,new Vector3(1,1,length/4));
        }
    }
    static void SlabUV(MeshRenderer r,bool stripe){
        var b=r.bounds;float w=b.size.x,d=b.size.z;
        if(w<.05f||d<.05f)return;
        var mf=r.GetComponent<MeshFilter>();if(!mf||!mf.sharedMesh||mf.sharedMesh.name!="Cube")return;
        var mesh=Object.Instantiate(mf.sharedMesh);var uv=mesh.uv;var vs=mesh.vertices;
        for(int i=0;i<vs.Length;i++){var p=r.transform.TransformPoint(vs[i]);uv[i]=new Vector2(p.x,p.z)*.5f;}
        mesh.uv=uv;
        if(stripe){
            // Replace the slab top with adjoining stone rectangles, including integral dark bands.
            var vertices=vs.ToList();var normals=mesh.normals.ToList();var coords=uv.ToList();
            var original=mesh.triangles;var main=new List<int>();var bands=new List<int>();
            for(int i=0;i<original.Length;i+=3)if(mesh.normals[original[i]].y<.99f)main.AddRange(original.Skip(i).Take(3));
            float x=b.min.x;
            while(x<b.max.x-.001f){
                float phase=Mathf.Repeat(x-b.min.x,4);bool band=phase<.159f;float next=Mathf.Min(b.max.x,x+(band?.16f-phase:4-phase));
                int idx=vertices.Count;
                foreach(var v in new[]{new Vector3(x,b.max.y,b.min.z),new Vector3(x,b.max.y,b.max.z),new Vector3(next,b.max.y,b.max.z),new Vector3(next,b.max.y,b.min.z)}){
                    vertices.Add(r.transform.InverseTransformPoint(v));normals.Add(Vector3.up);coords.Add(new Vector2(v.x,v.z)*.5f);
                }
                (band?bands:main).AddRange(new[]{idx,idx+1,idx+2,idx,idx+2,idx+3});x=next;
            }
            mesh.Clear();mesh.SetVertices(vertices);mesh.SetNormals(normals);mesh.SetUVs(0,coords);mesh.subMeshCount=2;mesh.SetTriangles(main,0);mesh.SetTriangles(bands,1);
            r.sharedMaterials=new[]{Mat("Terrazzo"),Mat("Basalt")};
        }
        mesh.RecalculateTangents();
        string path=Models+"/FittedSlabs/"+GlobalObjectId.GetGlobalObjectIdSlow(r).targetObjectId+".asset";
        AssetDatabase.CreateAsset(mesh,path);mf.sharedMesh=mesh;
    }
    static void Cube(string name,Transform parent,Vector3 pos,Vector3 size,Material m){
        var o=GameObject.CreatePrimitive(PrimitiveType.Cube);Object.DestroyImmediate(o.GetComponent<Collider>());
        o.name=name;o.transform.SetParent(parent,false);o.transform.position=pos;o.transform.localScale=size;o.GetComponent<Renderer>().sharedMaterial=m;
    }
    static void Outside(Transform group){
        foreach(int side in new[]{-1,1}){
            float z=side<0?-37:29;
            Cube("Opposite faculty wing",group,new Vector3(0,6,z),new Vector3(122,23,.4f),Mat("Chalk"));
            for(int f=-1;f<5;f++){
                float y=f*3.6f;Cube("Gallery deck",group,new Vector3(0,y-.12f,z-side*2),new Vector3(120,.24f,4),Mat("Soffit"));
                Cube("Gallery parapet",group,new Vector3(0,y+.42f,z-side*3.8f),new Vector3(120,.84f,.16f),Mat("CourtyardTile"));
                for(int x=-58;x<59;x+=6){
                    Cube("Colonnade",group,new Vector3(x,y+1.8f,z-side*3.8f),new Vector3(.4f,3.6f,.4f),Mat("CourtyardTile"));
                    Cube("Recessed sash",group,new Vector3(x+2,y+1.7f,z-side*.23f),new Vector3(3.2f,1.5f,.06f),Mat("CourtyardPane"));
                }
            }
        }
    }
    static readonly (string name,Vector3 position,Vector3 direction)[] Views={
        ("F2",new Vector3(-49,1.65f,1.7f),new Vector3(1,-.04f,.06f)),
        ("F3",new Vector3(-10,5.25f,1.5f),new Vector3(1,-.04f,.08f)),
        ("F4",new Vector3(-37.5f,8.85f,-18.4f),new Vector3(1,-.06f,.1f)),
        ("F5",new Vector3(35,12.45f,1.5f),new Vector3(-1,-.04f,.08f)),
        ("Stair",new Vector3(-39.6f,1.65f,-18.5f),new Vector3(0,.13f,-1)),
        ("Lobby",new Vector3(-30,1.65f,-18.8f),new Vector3(1,-.06f,.15f)),
        ("Classroom",new Vector3(-36.6f,1.65f,4.4f),new Vector3(-1,-.12f,.55f)),
        ("Lab",new Vector3(-4.4f,5.25f,4.3f),new Vector3(.25f,-.12f,1)),
        ("Office",new Vector3(-13.6f,12.45f,-19.0f),new Vector3(1,-.14f,-.4f)),
        ("WestEnd",new Vector3(-44.5f,1.65f,2.2f),new Vector3(-1,-.08f,-.2f)),
        ("SmallOffice",new Vector3(-26.4f,1.65f,-17.2f),new Vector3(-.6f,-.1f,-1)),
        ("ClassDoor",new Vector3(-37.2f,1.65f,.9f),new Vector3(-.35f,-.02f,1)),
        ("Corridor",new Vector3(-13,1.65f,2.7f),new Vector3(1,-.07f,-.22f)),
        ("ClassB",new Vector3(-26.6f,1.65f,12.2f),new Vector3(-1,-.2f,-.55f)),
        ("ClassC",new Vector3(-17,1.65f,12.2f),new Vector3(-1,-.2f,-.55f)),
        ("ClassF5",new Vector3(-17,12.45f,12.2f),new Vector3(-1,-.2f,-.55f))};
    static void Pictures(string suffix,bool day){
        var cam=All<SlicePlayer>().Single().view;
        var pos=cam.transform.position;var rot=cam.transform.rotation;
        var light=new GameObject("Survey daylight").AddComponent<Light>();light.type=LightType.Directional;light.intensity=.93f;light.color=new Color(.97f,.98f,1);light.transform.rotation=Quaternion.Euler(43,-26,0);light.shadows=LightShadows.Soft;light.enabled=day;
        var ambient=RenderSettings.ambientLight;if(day)RenderSettings.ambientLight=new Color(.65f,.66f,.68f);
        foreach(var v in Views){
            
            cam.transform.SetPositionAndRotation(v.position,Quaternion.LookRotation(v.direction));
            AfterHoursCorridorDiagnostics.Capture(cam,Report+v.name+"_"+suffix+".png");
        }
        cam.transform.SetPositionAndRotation(pos,rot);RenderSettings.ambientLight=ambient;Object.DestroyImmediate(light.gameObject);
    }
    public static void FinishLighting(){
        scene=EditorSceneManager.OpenScene(Pass);
        var root=scene.GetRootGameObjects().Single(o=>o.name=="ENVIRONMENT");
        foreach(Transform section in root.transform){
            var cells=section.Find("Static surfaces");
            if(!cells)continue;
            foreach(Transform cell in cells){
                if(cell.name.StartsWith(section.name+"_"))cell.name="Cell "+cell.name.Substring(section.name.Length+1);
            }
        }
        var stair=root.transform.Find("Stairwell_Architecture");
        if(!stair.Find("Landing surrounds")){
            var surrounds=Group("Landing surrounds",stair);
            for(int f=2;f<=5;f++){
                float y=(f-2)*3.6f;
                Cube("Plaster return",surrounds,new Vector3(-34,y+1.55f,-17.05f),new Vector3(.16f,3.1f,.30f),Mat("Chalk"));

                Cube("Hinge jamb",surrounds,new Vector3(-34,y+1.15f,-18.75f),new Vector3(.176f,2.3f,.10f),Mat("DoorLining"));
                Cube("Latch jamb",surrounds,new Vector3(-34,y+1.15f,-17.25f),new Vector3(.176f,2.3f,.10f),Mat("DoorLining"));
                Cube("Frame head",surrounds,new Vector3(-34,y+2.25f,-18),new Vector3(.176f,.10f,1.4f),Mat("DoorLining"));
            }
            var cap=All<MeshRenderer>().Single(r=>r.name=="F4 inaccessible corridor cap"); cap.enabled=false;
        }
        var signs=All<TextMesh>().Where(t=>t.name.StartsWith("Sign")).ToArray();
        string path=Models+"/SignLetters.mat";
        var mat=AssetDatabase.LoadAssetAtPath<Material>(path);
        if(!mat){mat=new Material(Shader.Find("AFTER HOURS/Architectural Lettering"));AssetDatabase.CreateAsset(mat,path);}
        foreach(var sign in signs){
            sign.characterSize=Mathf.Min(.035f,sign.characterSize);
            sign.GetComponent<Renderer>().sharedMaterial=mat;
        }
        var bind=root.TryGetComponent<UniversitySigns>(out var existing)?existing:root.AddComponent<UniversitySigns>();
        bind.signs=signs;bind.enabled=false;bind.enabled=true;
        // Night: very little bounce, so unlit stretches fall away into real darkness between the tubes that are still on.
        RenderSettings.ambientMode=AmbientMode.Flat;
        RenderSettings.ambientLight=new Color(.085f,.095f,.115f);
        RenderSettings.ambientIntensity=1;
        // Upper walls: the warm off-white of old emulsion rather than clean grey-white.
        var chalk=Mat("Chalk");chalk.SetColor("_BaseColor",new Color(.93f,.89f,.80f));EditorUtility.SetDirty(chalk);
        Moonlight();
        Grade();
        foreach(var probe in All<ReflectionProbe>()){
            if(!probe.name.EndsWith(" reflections"))continue;
            string cubepath=AssetDatabase.GetAssetPath(probe.customBakedTexture);
            probe.mode=ReflectionProbeMode.Baked;
            if(!Lightmapping.BakeReflectionProbe(probe,cubepath))throw new Exception("Reflection bake failed");
            AssetDatabase.ImportAsset(cubepath);probe.mode=ReflectionProbeMode.Custom;probe.customBakedTexture=AssetDatabase.LoadAssetAtPath<Cubemap>(cubepath);
        }
        Pictures("After",true);Pictures("Night",false);
        EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();
    }
    // Cold moonlight from over the south wing: high enough to clear the opposite building, so the window bars lay
    // pale stripes across corridor floors and frames pick up a blue edge.
    static void Moonlight(){
        var moon=All<Light>().FirstOrDefault(l=>l.type==LightType.Directional && l.name=="Moonlight");
        if(!moon){moon=new GameObject("Moonlight").AddComponent<Light>();moon.type=LightType.Directional;SceneManager.MoveGameObjectToScene(moon.gameObject,scene);}
        moon.enabled=true;moon.intensity=.2f;moon.color=new Color(.55f,.66f,.86f);moon.transform.rotation=Quaternion.Euler(52,18,0);
        moon.shadows=LightShadows.Soft;moon.shadowStrength=1;moon.shadowBias=.04f;moon.shadowNormalBias=.3f;
    }
    // Camera look: a cheap sensor at night rather than a clean render. Filmic roll-off, crushed and slightly cool shadows,
    // fluorescent green cast, grain, vignette and a touch of lens fringing.
    const string GradePath="Assets/_Game/Settings/NightGrade.asset";
    static void Grade(){
        Directory.CreateDirectory(Path.GetDirectoryName(GradePath));
        if(File.Exists(GradePath))AssetDatabase.DeleteAsset(GradePath);
        var profile=ScriptableObject.CreateInstance<VolumeProfile>();AssetDatabase.CreateAsset(profile,GradePath);
        T Add<T>() where T:VolumeComponent{var c=profile.Add<T>(true);c.name=typeof(T).Name;AssetDatabase.AddObjectToAsset(c,profile);return c;}
        Add<Tonemapping>().mode.Override(TonemappingMode.ACES);
        var adjust=Add<ColorAdjustments>();adjust.postExposure.Override(1.05f);adjust.contrast.Override(14);adjust.saturation.Override(-28);
        var balance=Add<WhiteBalance>();balance.temperature.Override(-6);balance.tint.Override(-9);
        var smh=Add<ShadowsMidtonesHighlights>();smh.shadows.Override(new Vector4(.93f,1f,1.07f,-.04f));smh.highlights.Override(new Vector4(1.03f,1.02f,.96f,0));
        var bloom=Add<Bloom>();bloom.threshold.Override(.95f);bloom.intensity.Override(.45f);bloom.scatter.Override(.7f);
        var vignette=Add<Vignette>();vignette.intensity.Override(.28f);vignette.smoothness.Override(.38f);vignette.color.Override(Color.black);
        var grain=Add<FilmGrain>();grain.type.Override(FilmGrainLookup.Medium3);grain.intensity.Override(.3f);grain.response.Override(.75f);
        Add<ChromaticAberration>().intensity.Override(.06f);
        EditorUtility.SetDirty(profile);AssetDatabase.SaveAssets();
        var volume=All<Volume>().FirstOrDefault(v=>v.name=="Night grade");
        if(!volume){volume=new GameObject("Night grade").AddComponent<Volume>();SceneManager.MoveGameObjectToScene(volume.gameObject,scene);}
        volume.isGlobal=true;volume.priority=1;volume.sharedProfile=profile;
        foreach(var player in All<SlicePlayer>()){
            var data=player.view.GetUniversalAdditionalCameraData();
            data.renderPostProcessing=true;data.antialiasing=AntialiasingMode.SubpixelMorphologicalAntiAliasing;data.antialiasingQuality=AntialiasingQuality.Medium;
            player.view.allowHDR=true;EditorUtility.SetDirty(data);
        }
    }
    // Layout v2: discard the previous pass and its generated meshes, then rebuild from the regenerated campaign.
    public static void Rebuild(){
        if(File.Exists(Pass))AssetDatabase.DeleteAsset(Pass);
        foreach(string folder in new[]{Models+"/FittedSlabs",Models+"/StaticSurfaces"})if(AssetDatabase.IsValidFolder(folder))AssetDatabase.DeleteAsset(folder);
        AssetDatabase.Refresh();Build();
    }
    public static void Build(){
        if(EditorApplication.isPlaying || SceneManager.GetActiveScene().isDirty)throw new Exception("Open a saved scene before building");
        Directory.CreateDirectory(Report);Directory.CreateDirectory(Path.GetDirectoryName(Pass));Directory.CreateDirectory(Models+"/FittedSlabs");AssetDatabase.Refresh();
        if(File.Exists(Pass) && !File.ReadAllBytes(Pass).SequenceEqual(File.ReadAllBytes(Campaign)))throw new Exception("Existing environment pass has edits");
        scene=EditorSceneManager.OpenScene(Campaign);Audit();Pictures("Before",true);
        if(!File.Exists(Pass) && !AssetDatabase.CopyAsset(Campaign,Pass))throw new Exception("Copy failed");
        scene=EditorSceneManager.OpenScene(Pass);Library();
        var original=All<MeshRenderer>();var lights=All<Light>();var env=Group("ENVIRONMENT");floors.Clear();
        for(int f=2;f<=5;f++){floors[f]=Group("Floor_"+f+"_Architecture",env);floors[f].gameObject.AddComponent<FloorVisibility>().floor=f;}
        var stair=Group("Stairwell_Architecture",env);var exterior=Group("Exterior_Proxy",env);Group("Shared_Lighting",env);var probes=Group("Reflection_Probes",env);
        foreach(var r in original){
            if(!r.sharedMaterial || !r.enabled)continue;
            string n=r.name.ToLowerInvariant(),m=r.sharedMaterial.name;var b=r.bounds;
            var level=r.GetComponentInParent<FloorVisibility>();
            bool stairs=PathOf(r.transform).Contains("Physical Stairwell");
            if(!level && !stairs)continue;
            var parent=level?floors[level.floor]:stair;
            if(n.StartsWith("south gallery wall")||n=="north gallery wall"||n=="room north wall"){
                Bays(n=="room north wall"?"Room_Window":"Corridor_Window_4m",parent,b,n!="south gallery wall / west" && n!="south gallery wall / east" && !n.StartsWith("south gallery"));
                r.enabled=false;continue;
            }
            if(m=="Campaign_Floor"||n.StartsWith("step up")||n.StartsWith("landing f")||n=="half landing"){
                r.sharedMaterial=Mat("Terrazzo");SlabUV(r,n.StartsWith("main floor"));continue;
            }
            if(m=="Campaign_Ceiling"){r.sharedMaterial=Mat("Soffit");continue;}
            if(n=="door glass"||n=="frosted glass"){r.sharedMaterial=Mat("Glazing");continue;}
            if(n=="window frame"||n=="black frame"||n.Contains("handrail")||n.Contains("railing post")){r.sharedMaterial=Mat("Bronze");continue;}
            if(m=="Campaign_Wall"||n.Contains("stairwell")||n.Contains("landing entry")){
                r.sharedMaterial=Mat("Chalk");if(b.size.y>2.7f && Mathf.Min(b.size.x,b.size.z)<.4f)Plinth(parent,b);
            }
            if(n=="door lintel"){
                bool x=b.size.x>b.size.z;
                Place("Door_Frame",parent,new Vector3(x?b.min.x:b.center.x,b.min.y-2.2f,x?b.center.z:b.max.z),x?-90:0,Vector3.one);
            }
            if(n=="fluorescent housing")r.enabled=false;
        }
        foreach(var l in lights){
            var level=l.GetComponentInParent<FloorVisibility>();
            if(l.type!=LightType.Point || l.name.StartsWith("Practical",StringComparison.Ordinal) || (!level && !PathOf(l.transform).Contains("Physical Stairwell")))continue;
            var parent=level?floors[level.floor]:stair;
            float deck=level?(level.floor-2)*3.6f:Mathf.Round((l.transform.position.y-2.9f)/3.6f)*3.6f;
            var p=l.transform.position;p.y=deck+2.96f;
            Place("Fluorescent_Housing",parent,p,90,Vector3.one);
            var fixture=Place("Fluorescent_Tube",parent,p,90,Vector3.one);
            var driver=fixture.AddComponent<UniversityTube>();driver.source=l;driver.tube=fixture.GetComponentInChildren<Renderer>();driver.onMaterial=Mat("Phosphor");driver.offMaterial=Mat("TubeOff");
            if(!l.enabled)driver.tube.sharedMaterial=driver.offMaterial;
            l.type=LightType.Spot;l.transform.rotation=Quaternion.LookRotation(Vector3.down,Vector3.forward);l.spotAngle=138;l.innerSpotAngle=86;l.intensity*=2.3f;
        }
        // The locked fourth floor has no traversable interior in the campaign.
                // F4 uses the neighbouring floor shell as a visual-only, locked department.
        var closed=floors[4];
        foreach(Transform piece in floors[2]){
            var src=PrefabUtility.GetCorrespondingObjectFromSource(piece.gameObject);
            if(!src || piece.name.Contains("Fluorescent"))continue;
            Place(src.name,closed,piece.position+Vector3.up*7.2f,piece.eulerAngles.y,piece.localScale);
        }
        foreach(var r in original){
            var level=r.GetComponentInParent<FloorVisibility>();
            if(!level || level.floor!=2 || !r.enabled || !r.GetComponent<MeshFilter>())continue;
            string n=r.name.ToLowerInvariant();
            if(!(n.Contains("wall")||n.Contains("floor")||n.Contains("platform")||n.Contains("ceiling")||n.Contains("lintel")||n.Contains("branch")||n.Contains("lobby")||n.Contains("end")||n.Contains("lower panel")||n.Contains("upper frame")||n.Contains("door glass")||n.Contains("window frame")))continue;
            var t=Group(r.name,closed);t.SetPositionAndRotation(r.transform.position+Vector3.up*7.2f,r.transform.rotation);t.localScale=r.transform.lossyScale;
            t.gameObject.AddComponent<MeshFilter>().sharedMesh=r.GetComponent<MeshFilter>().sharedMesh;
            t.gameObject.AddComponent<MeshRenderer>().sharedMaterials=r.sharedMaterials;
        }
Outside(exterior);
        foreach(int f in floors.Keys){
            var p=Group("Level "+f+" reflections",probes).gameObject.AddComponent<ReflectionProbe>();p.transform.position=new Vector3(0,(f-2)*3.6f+1.55f,2.5f);p.center=new Vector3(0,0,-11);p.size=new Vector3(103,3.5f,47);p.boxProjection=true;p.resolution=128;
            foreach(var r in All<MeshRenderer>().Where(r=>r.enabled && !r.GetComponentInParent<CampaignInteractable>() && !r.GetComponentInParent<SlicePlayer>()))
                GameObjectUtility.SetStaticEditorFlags(r.gameObject,GameObjectUtility.GetStaticEditorFlags(r.gameObject)|StaticEditorFlags.ReflectionProbeStatic);
            string target=Models+"/Floor"+f+"_Reflection.exr";
            if(!Lightmapping.BakeReflectionProbe(p,target))throw new Exception("Probe "+f);
            AssetDatabase.ImportAsset(target);p.mode=ReflectionProbeMode.Custom;p.customBakedTexture=AssetDatabase.LoadAssetAtPath<Cubemap>(target);
        }
        Physics.SyncTransforms();Pictures("After",true);Pictures("Night",false);
        if(!EditorSceneManager.SaveScene(scene))throw new Exception("Save failed");AssetDatabase.SaveAssets();
        int missing=All<Transform>().Sum(t=>GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject));
        var surfaces=All<Unity.AI.Navigation.NavMeshSurface>();
        var results=new List<string>{"Missing scripts: "+missing,"Imported prefabs: "+kit.Count,"NavMesh assets: "+surfaces.Count(s=>s.navMeshData),"Unique shared materials: "+All<MeshRenderer>().SelectMany(r=>r.sharedMaterials).Where(m=>m).Distinct().Count()};
        foreach(int f in new[]{2,3,4})foreach(bool reverse in new[]{false,true}){
            var a=new Vector3(-37.3f,(f-2)*3.6f,-18);var b=a+Vector3.up*3.6f;var path=new NavMeshPath();
            bool ok=NavMesh.SamplePosition(a,out var u,.8f,-1)&&NavMesh.SamplePosition(b,out var v,.8f,-1)&&NavMesh.CalculatePath(reverse?v.position:u.position,reverse?u.position:v.position,-1,path)&&path.status==NavMeshPathStatus.PathComplete;
            results.Add("Stair "+f+"-"+(f+1)+(reverse?" down ":" up ")+ok);
        }
        File.WriteAllLines(Report+"Checks.txt",results);
    }
}
