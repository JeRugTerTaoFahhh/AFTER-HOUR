using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEditor;
using UnityEngine.Rendering.Universal;
using AfterHours;
using UnityEditor.SceneManagement;

public static class AfterHoursCorridorPreview
{
    const string Folder = "Assets/_Game/Art/Environment/Corridor/";
    const string Fbx = Folder + "AH_Corridor.fbx";
    static Material Finish(string name, Color color, float smoothness, float metal = 0)
    {
        var path = Folder + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!m) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
        m.SetColor("_BaseColor", color); m.SetFloat("_Smoothness", smoothness); m.SetFloat("_Metallic", metal);
        if (name == "AH_Terrazzo" || name == "AH_Basalt")
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Folder + name + "_Chips.png"));
        if (name == "AH_Phosphor") {
            m.SetColor("_EmissionColor",new Color(1.18f,1.13f,1.03f));
            m.globalIlluminationFlags=MaterialGlobalIlluminationFlags.RealtimeEmissive;
            MaterialEditor.FixupEmissiveFlag(m);
            m.EnableKeyword("_EMISSION");
        }
        if (name == "AH_Glazing") {
            m.SetFloat("_Surface",1); m.SetFloat("_SrcBlend",(int)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend",(int)BlendMode.OneMinusSrcAlpha); m.SetFloat("_ZWrite",0); m.SetShaderPassEnabled("ShadowCaster",false);
            m.SetOverrideTag("RenderType","Transparent");m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");m.renderQueue=3000;
        }
        EditorUtility.SetDirty(m); return m;
    }
    const string Output = "ArtSource/Blender/";
    static void Capture(Camera camera,string file) => AfterHoursCorridorDiagnostics.Capture(camera, file);

    static Texture2D Map(string name, bool normal, bool linear)
    {
        string path=Folder+name+".png";
        var importer=(TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType=normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
        importer.sRGBTexture=!normal && !linear;
        importer.alphaSource=TextureImporterAlphaSource.FromInput;
        importer.alphaIsTransparency=false;
        importer.mipmapEnabled=true;
        importer.anisoLevel=8;
        importer.filterMode=FilterMode.Trilinear;
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    static void SetNormal(Material mat, Texture tex, float strength)
    {
        mat.SetTexture("_BumpMap",tex);
        mat.SetFloat("_BumpScale",strength);
        mat.EnableKeyword("_NORMALMAP");
        EditorUtility.SetDirty(mat);
    }

    static GameObject Block(Transform parent,string name,Vector3 position,Vector3 size,Material finish)
    {
        var block=GameObject.CreatePrimitive(PrimitiveType.Cube);
        block.name=name;
        block.transform.SetParent(parent,false);
        block.transform.localPosition=position;
        block.transform.localScale=size;
        block.GetComponent<Renderer>().sharedMaterial=finish;
        return block;
    }

    static Light Spot(string name,Vector3 position,Vector3 aim,float angle,float intensity,float range,Color colour)
    {
        var light=new GameObject(name).AddComponent<Light>();
        light.type=LightType.Spot;
        light.transform.SetPositionAndRotation(position,Quaternion.LookRotation(aim));
        light.spotAngle=angle;
        light.innerSpotAngle=angle*.64f;
        light.range=range;
        light.intensity=intensity;
        light.color=colour;
        return light;
    }

    // Coordinates follow the imported kit: travelling toward -Z puts the windows on the right.
    static void Surroundings(Material plaster,Material sill,Material glazing,Material rail,Material stone,Material skirt)
    {
        var outer=new GameObject("Opposite engineering wing").transform;
        var tile=Finish("AH_CourtyardTile",new Color(.64f,.65f,.60f),.35f);
        var beam=Finish("AH_CourtyardSoffit",new Color(.47f,.49f,.46f),.18f);
        Block(outer,"Far court return",new Vector3(-8.5f,3,-31),new Vector3(10,14,.28f),tile);
        Block(outer,"Near court return",new Vector3(-8.5f,3,10),new Vector3(10,14,.28f),tile);
        Block(outer,"Court paving",new Vector3(-7.4f,-3.82f,-10),new Vector3(10,.25f,42),beam);
        Block(outer,"Stair tower",new Vector3(-9.95f,2,-13.2f),new Vector3(2.2f,10,3.15f),tile);
        for(int j=0;j<8;j++)
            Block(outer,"Stair ventilation blade",new Vector3(-8.81f,1.12f+j*.15f,-13.2f),new Vector3(.07f,.065f,2.22f),rail);
        Block(outer,"Painted facade",new Vector3(-12,2,-9),new Vector3(.3f,11,35),plaster);
        for(int level=-1;level<3;level++) {
            float y=level*3.6f;
            Block(outer,"Shadow beam below walkway",new Vector3(-8.90f,y-.40f,-9),new Vector3(.40f,.23f,34),beam);
            Block(outer,"Gallery slab",new Vector3(-10.35f,y-.14f,-9),new Vector3(3.4f,.28f,34),sill);
            Block(outer,"Low parapet",new Vector3(-8.9f,y+.42f,-9),new Vector3(.16f,.84f,34),plaster);
            Block(outer,"Parapet coping",new Vector3(-8.9f,y+.86f,-9),new Vector3(.23f,.055f,34),sill);
            for(int z=-24;z<=8;z+=4) {
                Block(outer,"Square column",new Vector3(-8.9f,y+1.80f,z),new Vector3(.38f,3.6f,.38f),tile);
                if(z==-8 || z==4) {
                    Block(outer,"Screen return",new Vector3(-9.6f,y+1.78f,z),new Vector3(1.05f,3.56f,.17f),tile);
                    for(int k=0;k<4;k++) Block(outer,"Deep sun fin",new Vector3(-10.7f,y+1.78f,z+.5f+k*.73f),new Vector3(.55f,2.85f,.08f),beam);
                }
                Block(outer,"Recessed window",new Vector3(-11.82f,y+1.75f,z+2),new Vector3(.09f,1.48f,2.55f),rail);
                Block(outer,"Window reveal",new Vector3(-11.75f,y+1.75f,z+2),new Vector3(.07f,1.38f,2.44f),glazing);
                Block(outer,"Centre mullion",new Vector3(-11.69f,y+1.75f,z+2),new Vector3(.04f,1.39f,.045f),rail);
            }
        }
        foreach(var renderer in outer.GetComponentsInChildren<Renderer>()) renderer.renderingLayerMask=3u;
        var room=new GameObject("Room beyond existing doorway").transform;
        Block(room,"Stone beyond threshold",new Vector3(4.11f,-.075f,-2),new Vector3(2.675f,.15f,3.8f),stone);
        Block(room,"Room wall",new Vector3(5.47f,1.55f,-2),new Vector3(.12f,3.1f,3.8f),plaster);
        Block(room,"Room return",new Vector3(4.1f,1.55f,-3.90f),new Vector3(2.8f,3.1f,.12f),plaster);
        Block(room,"Room skirting",new Vector3(5.402f,.064f,-2),new Vector3(.018f,.128f,3.8f),skirt);
        var hall=new GameObject("Cross lobby and stair return").transform;
        Block(hall,"Lobby floor",new Vector3(1.2f,-.075f,-18.7f),new Vector3(8.3f,.15f,5.4f),stone);
        Block(hall,"Lobby soffit",new Vector3(1.2f,3.20f,-18.7f),new Vector3(8.3f,.2f,5.4f),plaster);
        Block(hall,"Return wall",new Vector3(-1.68f,1.55f,-20),new Vector3(2.35f,3.1f,.16f),plaster);
        Block(hall,"Return plinth",new Vector3(-1.68f,.067f,-19.91f),new Vector3(2.35f,.134f,.02f),skirt);
        Block(hall,"End wall",new Vector3(1.2f,1.55f,-21.42f),new Vector3(8.3f,3.1f,.15f),plaster);
        Block(hall,"End plinth",new Vector3(1.2f,.064f,-21.335f),new Vector3(8.3f,.128f,.02f),skirt);
        Block(hall,"Service door",new Vector3(2.1f,1.07f,-21.31f),new Vector3(1.04f,2.14f,.08f),rail);
        Block(hall,"Door vision panel",new Vector3(2.1f,1.55f,-21.26f),new Vector3(.46f,.67f,.025f),glazing);
    }

    static Cubemap BakeView(ReflectionProbe probe,string name)
    {
        string path=Folder+name+".exr";
        probe.mode=ReflectionProbeMode.Baked;
        bool asyncShaders=ShaderUtil.allowAsyncCompilation;
        try {
            ShaderUtil.allowAsyncCompilation=false;
            if(!Lightmapping.BakeReflectionProbe(probe,path)) throw new Exception("Reflection capture failed: "+name);
        } finally { ShaderUtil.allowAsyncCompilation=asyncShaders; }
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
        var cube=AssetDatabase.LoadAssetAtPath<Cubemap>(path);
        if (!cube || cube.mipmapCount<3) throw new Exception("Missing filtered probe "+name);
        probe.mode=ReflectionProbeMode.Custom;
        probe.customBakedTexture=cube;
        return cube;
    }

    [MenuItem("AFTER HOURS/Art/Build Corridor Preview")]
    public static void Build()
    {
        if(!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        AssetDatabase.Refresh();
        var stone=Finish("AH_Terrazzo",Color.white,1);
        var stripe=Finish("AH_Basalt",Color.white,1);
        var walls=Finish("AH_Chalk",new Color(.84f,.835f,.806f),.21f);
        var ceiling=Finish("AH_Soffit",new Color(.89f,.886f,.858f),.14f);
        var skirt=Finish("AH_Umber",new Color(.245f,.183f,.145f),.45f);
        var metal=Finish("AH_Bronze",new Color(.195f,.205f,.198f),.53f,.55f);
        var glass=Finish("AH_Glazing",new Color(.78f,.84f,.85f,.18f),.93f);
        var shell=Finish("AH_Enamel",new Color(.73f,.72f,.665f),.47f,.14f);
        var bulb=Finish("AH_Phosphor",new Color(.97f,.95f,.91f),.42f);
        var sockets=Finish("AH_Socket",new Color(.45f,.42f,.36f),.37f);
        var gasket=Finish("AH_Gasket",new Color(.115f,.124f,.122f),.13f);
        glass.SetFloat("_EnvironmentReflections",1); glass.SetFloat("_SpecularHighlights",1);
        var lining=Finish("AH_DoorLining",new Color(.49f,.50f,.49f),.40f,.20f);
        var darkTube=Finish("AH_TubeOff",new Color(.69f,.71f,.70f),.40f);
        var distantPane=Finish("AH_CourtyardPane",new Color(.40f,.51f,.54f),.53f,.11f);
        var normal=Map("AH_Terrazzo_NormalGL",true,true);
        var gloss=Map("AH_Terrazzo_MetalGloss",false,true);
        foreach(var floor in new[]{stone,stripe}) {
            floor.SetTexture("_BaseMap",Map(floor.name+"_Chips",false,false));
            floor.SetTexture("_MetallicGlossMap",gloss);
            floor.EnableKeyword("_METALLICSPECGLOSSMAP");
            SetNormal(floor,normal,.15f);
        }
        SetNormal(walls,Map("AH_Paint_NormalGL",true,true),.48f);
        walls.SetTexture("_BaseMap",Map("AH_Chalk_Paint",false,false));
        walls.SetTextureScale("_BaseMap",new Vector2(.25f,1/3.12f));
        var importer=(ModelImporter)AssetImporter.GetAtPath(Fbx);
        importer.generateSecondaryUV=true;
        foreach(var m in new[]{stone,stripe,walls,ceiling,skirt,metal,glass,shell,bulb,sockets,lining,gasket})
            importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material),m.name),m);
        importer.SaveAndReimport();
        AssetDatabase.SaveAssets();

        var model=AssetDatabase.LoadAssetAtPath<GameObject>(Fbx);
        var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        var lamps=new List<Light>();
        var tubes=new List<Renderer>();
        var windowLights=new List<Light>();
        var down=Vector3.down;
        for(int i=0;i<4;i++) {
            var bay=(GameObject)PrefabUtility.InstantiatePrefab(model);
            bay.name="Gallery bay "+(i+1);
            bay.transform.position=Vector3.back*(4*i);
            var meshes=bay.GetComponentsInChildren<MeshRenderer>();
            if(meshes.Length!=17) throw new Exception("Expected 17 unique parts");
            foreach(var r in meshes) {
                string part=r.name.Replace("SM_AH_","");
                if(part=="WallInfill") r.gameObject.SetActive(i!=0);
                if(part=="DoorLining") r.gameObject.SetActive(i==0);
                if(new[]{"Floor","Pier","RoomWall","WallInfill","Spandrel","DoorLining","Glass"}.Contains(part))
                    r.gameObject.AddComponent<MeshCollider>();
                if(part=="Tubes") tubes.Add(r);
                if(part=="Glass") r.shadowCastingMode=ShadowCastingMode.Off;
                if(r.sharedMaterials.Any(m=>!m || m.shader.name!="Universal Render Pipeline/Lit"))
                    throw new Exception("Material remap "+r.name);
            }
            var centre=new Vector3(0,2.946f,-2-4*i);
            lamps.Add(Spot("Twin-tube downward spill "+(i+1),centre,down,130,3.3f,7,new Color(1,.96f,.88f)));
            windowLights.Add(Spot("Broad window daylight "+(i+1),new Vector3(-3.05f,2.32f,centre.z),
                new Vector3(1,-.32f,.08f),122,2.7f,9,new Color(.88f,.94f,1)));
        }
        Surroundings(walls,shell,distantPane,metal,stone,skirt);
        windowLights.Add(Spot("Lobby clerestory",new Vector3(-2.56f,2.6f,-18.4f),new Vector3(1,-.45f,-.15f),114,3.3f,10,new Color(.92f,.96f,1)));
        var arcadeFill=new GameObject("Sky bounced onto opposite gallery").AddComponent<Light>();
        arcadeFill.type=LightType.Directional; arcadeFill.intensity=.88f;
        arcadeFill.transform.rotation=Quaternion.LookRotation(new Vector3(-1,-.55f,-.20f));
        arcadeFill.color=new Color(1,.98f,.93f); arcadeFill.shadows=LightShadows.None;
        arcadeFill.GetUniversalAdditionalLightData().renderingLayers=2u;
        var camera=new GameObject("Player view").AddComponent<Camera>();
        camera.tag="MainCamera";
        camera.transform.SetPositionAndRotation(new Vector3(.72f,1.65f,-.25f),new Quaternion(-.00022664564f,.999449f,-.0069810706f,-.03244786f));
        camera.fieldOfView=75; camera.nearClipPlane=.04f;
        camera.clearFlags=CameraClearFlags.SolidColor;
        camera.backgroundColor=new Color(.81f,.86f,.89f);
        camera.GetUniversalAdditionalCameraData().renderPostProcessing=false;
        var sun=new GameObject("Courtyard skylight").AddComponent<Light>();
        sun.type=LightType.Directional;
        sun.transform.rotation=Quaternion.LookRotation(new Vector3(1,-.44f,-.33f));
        sun.shadows=LightShadows.Soft; sun.shadowStrength=.54f; sun.intensity=1.02f;
        RenderSettings.sun=sun;
        RenderSettings.ambientMode=AmbientMode.Flat;
        RenderSettings.ambientLight=new Color(.66f,.69f,.70f);
        var probe=new GameObject("Gallery reflections - window wall").AddComponent<ReflectionProbe>();
        probe.transform.position=new Vector3(0,1.45f,-6);
        probe.center=new Vector3(0,.10f,-2);
        probe.size=new Vector3(6.1f,3.48f,17.2f);
        probe.boxProjection=true; probe.resolution=256; probe.hdr=true; probe.nearClipPlane=.08f;
        probe.clearFlags=ReflectionProbeClearFlags.SolidColor; probe.backgroundColor=camera.backgroundColor;
        foreach(var r in UnityEngine.Object.FindObjectsByType<MeshRenderer>())
            GameObjectUtility.SetStaticEditorFlags(r.gameObject,StaticEditorFlags.ReflectionProbeStatic);
        foreach(var lamp in lamps) lamp.enabled=false;
        foreach(var tube in tubes) tube.sharedMaterial=darkTube;
        Capture(camera,"Logs/Corridor_DaylightOnly.png");
        foreach(var lamp in lamps) lamp.enabled=true;
        foreach(var tube in tubes) tube.sharedMaterial=bulb;
        var dayProbe=BakeView(probe,"AH_GalleryReflection_Day");
        Capture(camera,Output+"Unity_Day.png");
        var oldPosition=camera.transform.position;
        var oldRotation=camera.transform.rotation;
        camera.transform.position=new Vector3(1.89f,1.65f,-.5f);
        camera.transform.rotation=Quaternion.LookRotation(new Vector3(-.045f,-.018f,-1));
        Capture(camera,Output+"Unity_WindowView.png");
        camera.transform.SetPositionAndRotation(oldPosition,oldRotation);
        camera.transform.position=new Vector3(.80f,1.65f,-2);
        camera.transform.rotation=Quaternion.LookRotation(new Vector3(1,-.33f,0));
        Capture(camera,Output+"Door_Front.png");
        camera.transform.position=new Vector3(3.92f,1.65f,-1.40f);
        camera.transform.rotation=Quaternion.LookRotation(new Vector3(-1,-.32f,-.42f));
        Capture(camera,Output+"Door_Return.png");
        camera.transform.SetPositionAndRotation(oldPosition,oldRotation);
        for(int i=0;i<12;i++){
            camera.transform.position=new Vector3(-1.45f,1.65f,-.55f-i*.10f);
            camera.transform.rotation=Quaternion.LookRotation(new Vector3(-1,-.05f,-.75f));
            Capture(camera,"Logs/GlassMotion"+i.ToString("D2")+".png");
            camera.transform.position=new Vector3(1.2f+i*.035f,1.65f,-.86f);
            camera.transform.LookAt(new Vector3(2.45f,1.32f,-2));
            Capture(camera,"Logs/JambMotion"+i.ToString("D2")+".png");
        }
        camera.transform.SetPositionAndRotation(oldPosition,oldRotation);
        ValidateWalk(camera);
        if(!bulb.IsKeywordEnabled("_EMISSION") || bulb.globalIlluminationFlags.HasFlag(MaterialGlobalIlluminationFlags.EmissiveIsBlack))
            throw new Exception("Lit tube emission failed to survive import");
        var lighting=camera.gameObject.AddComponent<CorridorPreviewLighting>();
        lighting.sun=sun;
        lighting.arcade=arcadeFill;
        lighting.skyWindows=windowLights.ToArray();
        lighting.windowDayStrength=windowLights.Select(l=>l.intensity).ToArray();
        lighting.middleLamp=lamps[1];
        lighting.middleTubes=tubes[1];
        lighting.lit=bulb;
        lighting.unlit=darkTube;
        lighting.probe=probe;
        lighting.dayProbe=dayProbe;
        lighting.dayAmbient=RenderSettings.ambientLight;
        lighting.daySky=camera.backgroundColor;
        lighting.daySun=sun.intensity;
        lighting.SetNight(true);
        if(tubes[1].sharedMaterial.IsKeywordEnabled("_EMISSION") || !tubes[1].enabled || lamps[1].enabled)
            throw new Exception("Dark bay state mismatch");
        probe.backgroundColor=camera.backgroundColor;
        lighting.nightProbe=BakeView(probe,"AH_GalleryReflection_Night");
        Capture(camera,Output+"Unity_Night.png");
        camera.transform.position=new Vector3(1.89f,1.65f,-.5f);
        camera.transform.rotation=Quaternion.LookRotation(new Vector3(-.045f,-.018f,-1));
        Capture(camera,Output+"Window_Night.png");
        camera.transform.SetPositionAndRotation(oldPosition,oldRotation);
        lighting.SetNight(false);
        probe.backgroundColor=camera.backgroundColor;
        InstallPlayer(camera);
        EditorSceneManager.SaveScene(scene,Folder+"AH_Corridor_Preview.unity");
        Debug.Log("AH_CORRIDOR_COMPLETE: day/night, window camera, door and pier, 2 moving seam crossings.");
    }

    static void ValidateWalk(Camera camera)
    {
        Physics.SyncTransforms();
        if(Physics.Raycast(new Vector3(1.9f,1.15f,-2),Vector3.right,.95f))
            throw new Exception("Door opening blocked");
        if(!Physics.Raycast(new Vector3(-1.8f,1.4f,-4.2f),Vector3.left,out var hit,1) || !hit.collider.name.EndsWith("_Pier"))
            throw new Exception("Column collider not found");
        var pos=camera.transform.position; var rot=camera.transform.rotation;
        var rig=new GameObject("Walking test");
        rig.transform.position=new Vector3(.68f,.001f,-.8f);
        var body=rig.AddComponent<CharacterController>();
        body.radius=.28f; body.height=1.8f; body.center=Vector3.up*.9f; body.minMoveDistance=0;
        for(int i=0;i<180;i++) {
            body.Move(new Vector3(0,-.018f,-.05f));
            float distance=-rig.transform.position.z;
            if(rig.transform.position.y<-.06f || rig.transform.position.y>.09f || Mathf.Abs(distance-(.8f+(i+1)*.05f))>.025f)
                throw new Exception("Character interrupted at "+distance);
            if((distance>3.75f && distance<4.26f) || (distance>7.75f && distance<8.26f)) {
                camera.transform.position=rig.transform.position+Vector3.up*1.65f;
                camera.transform.rotation=Quaternion.LookRotation(new Vector3(-.24f,-.39f,-1));
                Capture(camera,"Logs/CorridorWalk_"+i.ToString("D3")+".png");
            }
        }
        if(!body.isGrounded) throw new Exception("Controller lost contact");
        body.enabled=false;
        rig.transform.position=new Vector3(1.86f,.001f,-2);
        body.enabled=true;
        for(int i=0;i<25;i++)body.Move(new Vector3(.045f,-.018f,0));
        if(rig.transform.position.x<2.95f || rig.transform.position.y<-.06f)throw new Exception("Door threshold blocked");
        UnityEngine.Object.DestroyImmediate(rig);
        camera.transform.SetPositionAndRotation(pos,rot);
    }

    static void InstallPlayer(Camera camera)
    {
        var rig=new GameObject("Preview player - WASD");
        rig.transform.position=camera.transform.position-Vector3.up*1.65f;
        rig.transform.rotation=Quaternion.Euler(0,camera.transform.eulerAngles.y,0);
        camera.transform.SetParent(rig.transform,true);
        var controller=rig.AddComponent<CharacterController>();
        controller.radius=.28f; controller.height=1.8f; controller.center=Vector3.up*.9f;
        var player=rig.AddComponent<SlicePlayer>();
        player.view=camera;
        var torch=new GameObject("Player flashlight").AddComponent<Light>();
        torch.transform.SetParent(camera.transform,false);
        torch.type=LightType.Spot; torch.spotAngle=62; torch.range=14; torch.intensity=4; torch.enabled=false;
        player.flashlight=torch;
    }
}
