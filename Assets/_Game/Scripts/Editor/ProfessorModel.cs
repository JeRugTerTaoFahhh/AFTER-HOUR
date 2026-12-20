using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

namespace AfterHours.Editor
{
    // The professor: a MakeHuman-based character built and animated by ArtSource/Blender/build_professor.py.
    // This sets up its import (generic rig, clips as in ClipNames), URP materials from the painted textures and a Speed blend tree.
    public static class ProfessorModel
    {
        public const string Folder="Assets/_Game/Art/Characters/Professor";
        const string Fbx=Folder+"/Professor.fbx",Textures=Folder+"/Textures",Materials=Folder+"/Materials",Controller=Folder+"/Professor.controller";
        static bool prepared;

        static readonly (string part,float smooth,bool cutout)[] Parts={("Skin",.34f,false),("Eyes",.85f,false),("Teeth",.5f,false),("Hair",.22f,true),
            ("Eyebrows",.2f,true),("Eyelashes",.2f,true),("Clothes",.14f,false),("Shoes",.45f,false)};

        public static void Prepare()
        {
            if(prepared)return;
            if(!File.Exists(Fbx))throw new InvalidOperationException("Run ArtSource/Blender/build_professor.py first: "+Fbx+" is missing.");
            foreach(string raw in Directory.GetFiles(Textures,"*.png"))
            {
                string path=raw.Replace('\\','/');var ti=(TextureImporter)AssetImporter.GetAtPath(path);
                bool normal=path.EndsWith("_Normal.png"),ao=path.EndsWith("_AO.png"),mask=path.EndsWith("_Mask.png");
                ti.textureType=normal?TextureImporterType.NormalMap:TextureImporterType.Default;ti.sRGBTexture=!normal&&!ao&&!mask;
                ti.alphaSource=normal||ao?TextureImporterAlphaSource.None:TextureImporterAlphaSource.FromInput;ti.alphaIsTransparency=!normal&&!ao&&!mask;
                ti.mipmapEnabled=true;ti.anisoLevel=4;ti.maxTextureSize=2048;ti.textureCompression=TextureImporterCompression.CompressedHQ;ti.SaveAndReimport();
            }
            Directory.CreateDirectory(Materials);AssetDatabase.Refresh();
            var lit=Shader.Find("Universal Render Pipeline/Lit");
            var mi=(ModelImporter)AssetImporter.GetAtPath(Fbx);
            foreach(var (part,smooth,cutout) in Parts)
            {
                string path=Materials+"/Professor_"+part+".mat";var m=AssetDatabase.LoadAssetAtPath<Material>(path);
                if(m==null){m=new Material(lit);AssetDatabase.CreateAsset(m,path);}
                m.shader=lit;m.SetColor("_BaseColor",Color.white);m.SetFloat("_Metallic",0);m.SetFloat("_Smoothness",smooth);
                m.SetTexture("_BaseMap",Tex(part+"_Albedo"));
                var bump=Tex(part+"_Normal",false);if(bump){m.SetTexture("_BumpMap",bump);m.SetFloat("_BumpScale",1);m.EnableKeyword("_NORMALMAP");}
                var occ=Tex(part+"_AO",false);if(occ){m.SetTexture("_OcclusionMap",occ);m.SetFloat("_OcclusionStrength",1);m.EnableKeyword("_OCCLUSIONMAP");}
                // Raw flesh is wet and char is dead dry: smoothness comes from the painted mask.
                var gloss=Tex(part+"_Mask",false);if(gloss){m.SetTexture("_MetallicGlossMap",gloss);m.SetFloat("_Smoothness",1);m.EnableKeyword("_METALLICSPECGLOSSMAP");}
                if(cutout)
                {
                    // Hair cards, brows and lashes: alpha-tested and visible from both sides.
                    m.SetFloat("_AlphaClip",1);m.SetFloat("_Cutoff",.42f);m.EnableKeyword("_ALPHATEST_ON");m.SetFloat("_Cull",(float)CullMode.Off);
                    m.renderQueue=(int)RenderQueue.AlphaTest;m.SetOverrideTag("RenderType","TransparentCutout");
                }
                EditorUtility.SetDirty(m);
                mi.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material),"Professor_"+part),m);
            }
            mi.materialImportMode=ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            mi.animationType=ModelImporterAnimationType.Generic;mi.avatarSetup=ModelImporterAvatarSetup.CreateFromThisModel;
            mi.importAnimation=true;mi.importCameras=false;mi.importLights=false;mi.meshCompression=ModelImporterMeshCompression.Off;
            mi.optimizeGameObjects=false;mi.importBlendShapes=false;
            mi.SaveAndReimport();
            // One clip per take, named after the Blender action; all loop but Grab and Peer.
            mi=(ModelImporter)AssetImporter.GetAtPath(Fbx);
            mi.clipAnimations=mi.importedTakeInfos.Select(take=>new ModelImporterClipAnimation{
                name=ClipName(take.name),takeName=take.name,firstFrame=take.startTime*take.sampleRate,lastFrame=take.stopTime*take.sampleRate,
                loopTime=Loops(take.name),loopPose=Loops(take.name),keepOriginalOrientation=true,keepOriginalPositionY=true,keepOriginalPositionXZ=true}).ToArray();
            mi.SaveAndReimport();
            var clips=AssetDatabase.LoadAllAssetsAtPath(Fbx).OfType<AnimationClip>().Where(c=>!c.name.StartsWith("__preview")).ToDictionary(c=>c.name);
            foreach(string need in ClipNames) if(!clips.ContainsKey(need)) throw new InvalidOperationException("Professor.fbx has no "+need+" clip; takes: "+string.Join(", ",mi.importedTakeInfos.Select(t=>t.name)));
            AssetDatabase.DeleteAsset(Controller);
            var controller=AnimatorController.CreateAnimatorControllerAtPath(Controller);
            controller.AddParameter("Speed",AnimatorControllerParameterType.Float);
            controller.CreateBlendTreeInController("Locomotion",out var tree,0);
            tree.blendType=BlendTreeType.Simple1D;tree.blendParameter="Speed";tree.useAutomaticThresholds=false;
            tree.AddChild(clips["Idle"],0);tree.AddChild(clips["Walk"],1);tree.AddChild(clips["Run"],2);   // ProfessorMotion.Gait
            // The kill (StoryScenes): he takes hold, then holds on. Entered by name through ProfessorMotion.Act.
            var machine=controller.layers[0].stateMachine;var grab=machine.AddState("Grab");grab.motion=clips["Grab"];var hold=machine.AddState("Strangle");hold.motion=clips["Strangle"];
            var on=grab.AddTransition(hold);on.hasExitTime=true;on.exitTime=.97f;on.hasFixedDuration=true;on.duration=.05f;
            foreach(string act in new[]{"Peer","Crawl","Write"}) machine.AddState(act).motion=clips[act];   // the frights and the search under desks, by name too
            AssetDatabase.SaveAssets();prepared=true;
        }
        static readonly string[] ClipNames={"Idle","Walk","Run","Grab","Strangle","Peer","Crawl","Write"};
        static bool Loops(string take){string n=ClipName(take);return n!="Grab"&&n!="Peer";}
        static string ClipName(string take){foreach(string n in ClipNames) if(take.Contains(n)) return n; return take;}
        static Texture2D Tex(string stem,bool required=true)
        {
            var t=AssetDatabase.LoadAssetAtPath<Texture2D>(Textures+"/Professor_"+stem+".png");
            if(t==null&&required)throw new InvalidOperationException("Missing texture Professor_"+stem);return t;
        }

        // The animated character under an empty root (the root keeps the NavMeshAgent / gameplay components); faces +Z.
        public static GameObject Create(string name,Vector3 position,Transform parent)
        {
            Prepare();
            var root=new GameObject(name);root.transform.SetParent(parent,false);root.transform.position=position;
            var model=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Fbx),root.transform);
            PrefabUtility.UnpackPrefabInstance(model,PrefabUnpackMode.Completely,InteractionMode.AutomatedAction);
            model.name="Professor model";model.transform.localPosition=Vector3.zero;
            model.transform.localRotation=Quaternion.Euler(0,FacingYaw(model),0)*model.transform.localRotation;
            var animator=model.GetComponent<Animator>()??model.AddComponent<Animator>();
            animator.runtimeAnimatorController=AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(Controller);
            animator.applyRootMotion=false;animator.cullingMode=AnimatorCullingMode.CullUpdateTransforms;
            foreach(var r in model.GetComponentsInChildren<SkinnedMeshRenderer>(true)){r.updateWhenOffscreen=false;r.shadowCastingMode=ShadowCastingMode.On;}
            // The file was saved in the middle of a crawl; in the editor, and until the animator first runs, he should be standing.
            AssetDatabase.LoadAllAssetsAtPath(Fbx).OfType<AnimationClip>().First(c=>c.name=="Idle").SampleAnimation(model,0);
            // The imported bounds are those of the crawl the file was saved in, 0.8 m too low: his head vanished at arm's length.
            // One box that holds every clip instead, the same for all his parts.
            foreach(var r in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var bone=r.rootBone!=null?r.rootBone:r.transform;var scale=bone.lossyScale;
                r.localBounds=new Bounds(bone.InverseTransformPoint(root.transform.position+Vector3.up*.95f),new Vector3(3.4f/Mathf.Abs(scale.x),3.4f/Mathf.Abs(scale.y),3.4f/Mathf.Abs(scale.z)));
            }
            return root;
        }
        // Batch check: -executeMethod AfterHours.Editor.ProfessorModel.Check -quit → Logs/ProfessorCheck.txt and Logs/ProfessorCheck_*.png
        public static void Check()
        {
            UnityEditor.SceneManagement.EditorSceneManager.NewScene(UnityEditor.SceneManagement.NewSceneSetup.EmptyScene);
            var log=new System.Text.StringBuilder();
            var o=Create("Professor check",Vector3.zero,null);
            var model=o.transform.GetChild(0).gameObject;var animator=model.GetComponent<Animator>();
            foreach(var r in model.GetComponentsInChildren<Renderer>()) log.AppendLine($"renderer {r.name}: {string.Join(", ",r.sharedMaterials.Select(m=>m?m.name:"NULL"))}");
            var bounds=model.GetComponentsInChildren<Renderer>().Select(r=>r.bounds).Aggregate((a,b)=>{a.Encapsulate(b);return a;});
            log.AppendLine($"bounds {bounds.min:F2} .. {bounds.max:F2}");
            var head=model.GetComponentsInChildren<Transform>().First(t=>t.name=="head");
            var floor=GameObject.CreatePrimitive(PrimitiveType.Plane);floor.transform.localScale=Vector3.one*.6f;
            var key=new GameObject("Key").AddComponent<Light>();key.type=LightType.Directional;key.intensity=1.2f;key.transform.rotation=Quaternion.Euler(35,200,0);
            RenderSettings.ambientLight=new Color(.35f,.36f,.4f);
            var cam=new GameObject("Cam").AddComponent<Camera>();cam.fieldOfView=35;cam.backgroundColor=new Color(.05f,.05f,.06f);cam.clearFlags=CameraClearFlags.SolidColor;
            cam.transform.position=new Vector3(0,1,3);cam.transform.LookAt(Vector3.up);AfterHoursCorridorDiagnostics.Capture(cam,"Logs/ProfessorCheck_warmup.png");
            AnimationMode.StartAnimationMode();
            foreach(var (clip,time,shot,pos,look) in new[]{("Idle",0f,"front",new Vector3(.4f,1.2f,3.6f),new Vector3(0,.95f,0)),("Idle",0f,"face",new Vector3(.15f,1.55f,.75f),new Vector3(0,1.5f,0)),
                ("Walk",.25f,"walk",new Vector3(3.4f,1.1f,1.2f),new Vector3(0,.9f,0)),("Run",.25f,"run",new Vector3(3.4f,1.1f,1.2f),new Vector3(0,.9f,0)),("Peer",.5f,"peer",new Vector3(0,.62f,1.6f),new Vector3(0,.55f,0)),("Crawl",.25f,"crawl",new Vector3(1.6f,1.3f,2.2f),new Vector3(0,.35f,0)),("Write",.2f,"write",new Vector3(.9f,1.6f,-2.2f),new Vector3(0,1.3f,0))})
            {
                var c=AssetDatabase.LoadAllAssetsAtPath(Fbx).OfType<AnimationClip>().First(a=>a.name==clip);
                AnimationMode.BeginSampling();AnimationMode.SampleAnimationClip(model,c,time*c.length);AnimationMode.EndSampling();
                var thigh=model.GetComponentsInChildren<Transform>().First(t=>t.name=="thigh_l");
                var b=AnimationUtility.GetCurveBindings(c);
                log.AppendLine($"{shot}: {clip} curves {b.Length}, thigh_l paths {b.Count(x=>x.path.EndsWith("thigh_l"))}, thigh_l local {thigh.localEulerAngles:F1}, sample path {(b.Length>0?b[0].path+"/"+b[0].propertyName:"-")}");
                cam.transform.position=pos;cam.transform.LookAt(look);
                // Batch mode does not re-skin between captures: render baked copies of the skinned meshes instead.
                var baked=new System.Collections.Generic.List<GameObject>();
                foreach(var s in model.GetComponentsInChildren<SkinnedMeshRenderer>()){var mesh=new Mesh();s.BakeMesh(mesh,true);var g=new GameObject("baked");g.transform.SetPositionAndRotation(s.transform.position,s.transform.rotation);g.AddComponent<MeshFilter>().sharedMesh=mesh;g.AddComponent<MeshRenderer>().sharedMaterials=s.sharedMaterials;s.enabled=false;baked.Add(g);}
                AfterHoursCorridorDiagnostics.Capture(cam,"Logs/ProfessorCheck_"+shot+".png");
                foreach(var g in baked)Object.DestroyImmediate(g);foreach(var s in model.GetComponentsInChildren<SkinnedMeshRenderer>())s.enabled=true;
                if(shot=="front") log.AppendLine($"head {head.position:F2}; toes forward {(model.GetComponentsInChildren<Transform>().First(t=>t.name=="ball_l").position-model.GetComponentsInChildren<Transform>().First(t=>t.name=="foot_l").position):F3}");
            }
            AnimationMode.StopAnimationMode();
            log.AppendLine("clips "+string.Join(", ",AssetDatabase.LoadAllAssetsAtPath(Fbx).OfType<AnimationClip>().Where(c=>!c.name.StartsWith("__")).Select(c=>$"{c.name} {c.length:F2}s loop {c.isLooping}")));
            File.WriteAllText("Logs/ProfessorCheck.txt",log.ToString());
        }
        // Do his hands tremble? How far (mm) each hand and fingertip strays from its own path smoothed over a fifth of a second, for every
        // clip and for the blend at the speeds he really moves at. -executeMethod AfterHours.Editor.ProfessorModel.Tremor -quit → Logs/ProfessorTremor.txt
        public static void Tremor()
        {
            UnityEditor.SceneManagement.EditorSceneManager.NewScene(UnityEditor.SceneManagement.NewSceneSetup.EmptyScene);
            var log=new System.Text.StringBuilder();var root=Create("Tremor",Vector3.zero,null);var model=root.transform.GetChild(0).gameObject;var animator=model.GetComponent<Animator>();
            animator.cullingMode=AnimatorCullingMode.AlwaysAnimate;var all=model.GetComponentsInChildren<Transform>();var bones=new[]{"hand_l","hand_r","middle_03_l","middle_03_r","head"}.Select(n=>all.First(t=>t.name==n)).ToArray();
            const float dt=1/60f;bool bad=false;
            void Measure(string what,bool still,Action<int> step)
            {
                const int n=420,w=6;var path=new Vector3[bones.Length][];for(int b=0;b<path.Length;b++)path[b]=new Vector3[n];
                for(int i=0;i<n;i++){step(i);for(int b=0;b<path.Length;b++)path[b][i]=model.transform.InverseTransformPoint(bones[b].position);}
                var line=what.PadRight(16);bool shakes=false;
                for(int b=0;b<path.Length;b++)
                {
                    float sum=0;int turns=0;Vector3 last=Vector3.zero;
                    for(int i=w;i<n-w;i++){var mean=Vector3.zero;for(int k=-w;k<=w;k++)mean+=path[b][i+k];var off=path[b][i]-mean/(2*w+1);sum+=off.sqrMagnitude;var v=path[b][i]-path[b][i-1];if(Vector3.Dot(v,last)<0&&v.magnitude>.0004f)turns++;last=v;}
                    float rms=Mathf.Sqrt(sum/(n-2*w))*1000*model.transform.lossyScale.x;shakes|=b<4&&rms>4&&turns/(n*dt)>6;line+=$"  {bones[b].name} {rms:F1} mm, {turns/(n*dt):F1} turns/s";
                }
                bool ok=!still||!shakes;bad|=!ok;log.AppendLine((ok?"ok    ":"FAIL  ")+line);
            }
            foreach(var c in AssetDatabase.LoadAllAssetsAtPath(Fbx).OfType<AnimationClip>().Where(c=>!c.name.StartsWith("__")))
                Measure(c.name,c.name!="Write"&&c.name!="Crawl",i=>c.SampleAnimation(model,Loops(c.name)?i*dt%c.length:Mathf.Min(i*dt,c.length)));
            foreach(float speed in new[]{0,.3f,.8f,1.5f,1.9f,2.7f,4.6f,5.6f})
            {
                animator.Rebind();var gait=ProfessorMotion.Gait(speed);animator.SetFloat("Speed",gait.blend);animator.speed=gait.rate;
                Measure($"moving {speed:F1} m/s",true,i=>animator.Update(dt));
            }
            log.AppendLine(bad?"TREMOR FAIL":"TREMOR PASS");File.WriteAllText("Logs/ProfessorTremor.txt",log.ToString());
        }
        // Blender's front (-Y) must end up on Unity's +Z: measure where the toes point and turn the model if needed.
        static float FacingYaw(GameObject model)
        {
            // Both feet in the bind pose, never the pose the file happened to be saved in: a clip turns them where it likes.
            var d=Vector3.zero;
            foreach(var skin in model.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                var poses=skin.sharedMesh.bindposes;Vector3? At(string bone){int i=Array.FindIndex(skin.bones,b=>b!=null&&b.name==bone);return i<0?(Vector3?)null:skin.transform.TransformPoint(poses[i].inverse.MultiplyPoint3x4(Vector3.zero));}
                foreach(string side in new[]{"l","r"}){var ball=At("ball_"+side);var foot=At("foot_"+side);if(ball.HasValue&&foot.HasValue)d+=ball.Value-foot.Value;}
                if(d.sqrMagnitude>1e-6f)break;
            }
            d.y=0;
            return d.sqrMagnitude<1e-6f?0:-Vector3.SignedAngle(Vector3.forward,d,Vector3.up);
        }
    }
}
