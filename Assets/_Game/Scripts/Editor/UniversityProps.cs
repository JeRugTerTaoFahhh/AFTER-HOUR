using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

namespace AfterHours.Editor
{
    // Furniture and fixtures modelled in Blender (ArtSource/Blender/build_props.py), imported from Assets/_Game/Art/Props.
    // Model axes: front faces local -Z, origin on the floor (wall items: on the wall plane), metres.
    public static class UniversityProps
    {
        public const string Folder="Assets/_Game/Art/Props";
        const string MaterialFolder=Folder+"/Materials",TextureFolder=Folder+"/Textures",PrintFolder=Folder+"/Prints",DecalFolder=Folder+"/Decals";
#pragma warning disable CS0649 // filled by JsonUtility
        [Serializable] class FinishSpec{public string name;public float[] color;public float metallic,roughness,emission,alpha;public bool textured,transparent;public string print;}
        [Serializable] class Finishes{public FinishSpec[] items;}
#pragma warning restore CS0649
        static bool prepared;

        public static void Prepare()
        {
            if(prepared)return;
            string json=Folder+"/PropMaterials.json";
            if(!File.Exists(json))throw new InvalidOperationException("Run ArtSource/Blender/build_props.py first: "+json+" is missing.");
            Directory.CreateDirectory(MaterialFolder);AssetDatabase.Refresh();
            var lit=Shader.Find("Universal Render Pipeline/Lit");if(lit==null)throw new InvalidOperationException("URP/Lit shader is missing.");
            var finishes=JsonUtility.FromJson<Finishes>("{\"items\":"+File.ReadAllText(json)+"}").items;
            // Procedural PBR maps from prop_textures.py: albedo (sRGB), normal, metallic (R) + smoothness (A).
            foreach(string raw in Directory.GetFiles(TextureFolder,"*.png"))
            {
                string path=raw.Replace('\\','/');var ti=(TextureImporter)AssetImporter.GetAtPath(path);
                bool normal=path.EndsWith("_Normal.png"),data=path.EndsWith("_MS.png");
                ti.textureType=normal?TextureImporterType.NormalMap:TextureImporterType.Default;ti.sRGBTexture=!normal&&!data;
                ti.alphaSource=data?TextureImporterAlphaSource.FromInput:TextureImporterAlphaSource.None;ti.alphaIsTransparency=false;
                ti.wrapMode=TextureWrapMode.Repeat;ti.anisoLevel=4;ti.mipmapEnabled=true;ti.maxTextureSize=path.Contains("_Scan_")?1024:512;ti.textureCompression=TextureImporterCompression.CompressedHQ;
                ti.SaveAndReimport();
            }
            // Printed pictures (signs, notices, posters, board writing) and alpha grime decals.
            foreach(string folder in new[]{PrintFolder,DecalFolder})
                foreach(string raw in Directory.GetFiles(folder,"*.png"))
                {
                    var ti=(TextureImporter)AssetImporter.GetAtPath(raw.Replace('\\','/'));
                    ti.textureType=TextureImporterType.Default;ti.sRGBTexture=true;ti.alphaSource=TextureImporterAlphaSource.FromInput;ti.alphaIsTransparency=true;
                    ti.wrapMode=folder==DecalFolder?TextureWrapMode.Repeat:TextureWrapMode.Clamp;ti.anisoLevel=8;ti.mipmapEnabled=true;
                    // With mipmaps only sizes that are powers of two are compressed: larger, never smaller. The phone's pictures are measured by the HUD and keep their shape.
                    ti.npotScale=raw.Contains("Phone_")?TextureImporterNPOTScale.None:TextureImporterNPOTScale.ToLarger;
                    ti.mipMapsPreserveCoverage=raw.Contains("Cut_");ti.alphaTestReferenceValue=.35f;ti.maxTextureSize=2048;ti.textureCompression=TextureImporterCompression.CompressedHQ;ti.SaveAndReimport();
                }
            foreach(var f in finishes)
            {
                string path=MaterialFolder+"/"+f.name+".mat";var m=AssetDatabase.LoadAssetAtPath<Material>(path);
                if(m==null){m=new Material(lit);AssetDatabase.CreateAsset(m,path);}
                // Blender stores linear colours; Unity material colours are authored in sRGB.
                var c=new Color(f.color[0],f.color[1],f.color[2]).gamma;c.a=f.alpha;
                m.shader=lit;m.SetColor("_BaseColor",c);m.SetFloat("_Metallic",f.metallic);m.SetFloat("_Smoothness",Mathf.Clamp01(1-f.roughness));
                if(f.textured)
                {
                    string stem=TextureFolder+"/"+f.name;
                    var albedo=AssetDatabase.LoadAssetAtPath<Texture2D>(stem+"_Albedo.png");var bump=AssetDatabase.LoadAssetAtPath<Texture2D>(stem+"_Normal.png");var ms=AssetDatabase.LoadAssetAtPath<Texture2D>(stem+"_MS.png");
                    if(albedo==null||bump==null||ms==null)throw new InvalidOperationException("Missing texture maps for "+f.name);
                    m.SetColor("_BaseColor",new Color(1,1,1,f.alpha));m.SetTexture("_BaseMap",albedo);
                    m.SetTexture("_BumpMap",bump);m.SetFloat("_BumpScale",1);m.EnableKeyword("_NORMALMAP");
                    m.SetTexture("_MetallicGlossMap",ms);m.SetFloat("_Smoothness",1);m.SetFloat("_SmoothnessTextureChannel",0);m.EnableKeyword("_METALLICSPECGLOSSMAP");
                }
                Texture2D picture=null;
                if(!string.IsNullOrEmpty(f.print))
                {
                    picture=AssetDatabase.LoadAssetAtPath<Texture2D>(PrintFolder+"/"+f.print+".png");if(picture==null)throw new InvalidOperationException("Missing print "+f.print);
                    m.SetColor("_BaseColor",Color.white);m.SetTexture("_BaseMap",picture);
                }
                bool leaf=!string.IsNullOrEmpty(f.print)&&f.print.StartsWith("Cut_");
                if(leaf)
                {
                    // Leaves and grass: cut out along the picture's alpha, seen from both sides.
                    m.SetFloat("_AlphaClip",1);m.SetFloat("_Cutoff",.35f);m.EnableKeyword("_ALPHATEST_ON");m.SetFloat("_Cull",(float)CullMode.Off);m.renderQueue=(int)RenderQueue.AlphaTest;m.SetOverrideTag("RenderType","TransparentCutout");
                }
                else if(f.alpha<1||f.transparent)
                {
                    m.SetFloat("_Surface",1);m.SetFloat("_Blend",0);m.SetFloat("_SrcBlend",(float)BlendMode.SrcAlpha);m.SetFloat("_DstBlend",(float)BlendMode.OneMinusSrcAlpha);m.SetFloat("_ZWrite",0);
                    m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");m.renderQueue=(int)RenderQueue.Transparent;m.SetOverrideTag("RenderType","Transparent");
                }
                if(f.emission>0){m.EnableKeyword("_EMISSION");m.SetColor("_EmissionColor",new Color(f.color[0],f.color[1],f.color[2])*Mathf.Min(f.emission,2.5f));m.globalIlluminationFlags=MaterialGlobalIlluminationFlags.BakedEmissive;/* with None, URP strips _EMISSION */if(picture!=null)m.SetTexture("_EmissionMap",picture);}
                EditorUtility.SetDirty(m);
            }
            foreach(string raw in Directory.GetFiles(Folder,"*.fbx"))
            {
                string path=raw.Replace('\\','/');var importer=(ModelImporter)AssetImporter.GetAtPath(path);
                importer.importAnimation=false;importer.importCameras=false;importer.importLights=false;importer.animationType=ModelImporterAnimationType.None;
                importer.materialImportMode=ModelImporterMaterialImportMode.ImportViaMaterialDescription;importer.meshCompression=ModelImporterMeshCompression.Off;
                foreach(var f in finishes)importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material),f.name),AssetDatabase.LoadAssetAtPath<Material>(MaterialFolder+"/"+f.name+".mat"));
                importer.SaveAndReimport();
                var model=AssetDatabase.LoadAssetAtPath<GameObject>(path);
                var wrong=model.GetComponentsInChildren<Renderer>(true).SelectMany(r=>r.sharedMaterials).FirstOrDefault(m=>m==null||!AssetDatabase.GetAssetPath(m).StartsWith(MaterialFolder));
                if(model.GetComponentsInChildren<Renderer>(true).Length==0||wrong!=null)throw new InvalidOperationException(path+" has an unmapped finish "+(wrong?wrong.name:"(none)"));
            }
            AssetDatabase.SaveAssets();prepared=true;
        }

        public static Material Finish(string name){Prepare();return AssetDatabase.LoadAssetAtPath<Material>(MaterialFolder+"/AHP_"+name+".mat");}

        // Instance of a model as plain GameObjects (meshes stay linked to the FBX). No colliders are added.
        public static GameObject Model(string model,string name,Transform parent,Vector3 localPosition,float localYaw=0)
        {
            Prepare();
            var asset=AssetDatabase.LoadAssetAtPath<GameObject>(Folder+"/"+model+".fbx");
            if(asset==null)throw new InvalidOperationException("Missing prop model "+model);
            var o=Object.Instantiate(asset,parent,false);o.name=name;
            o.transform.localPosition=localPosition;o.transform.localRotation=Quaternion.Euler(0,localYaw,0)*o.transform.localRotation;
            foreach(var r in o.GetComponentsInChildren<MeshRenderer>(true))
            {
                if(r.sharedMaterials.Any(m=>m!=null&&m.renderQueue>=(int)RenderQueue.Transparent))r.shadowCastingMode=ShadowCastingMode.Off;
                GameObjectUtility.SetStaticEditorFlags(r.gameObject,StaticEditorFlags.BatchingStatic|StaticEditorFlags.OccludeeStatic);
            }
            return o;
        }

        // A world-placed prop with one box collider on its root.
        public static GameObject Placed(string model,string name,Vector3 position,float yaw,Transform parent,Vector3 colliderCenter,Vector3 colliderSize)
        {
            var root=new GameObject(name);root.transform.SetParent(parent,false);root.transform.SetPositionAndRotation(position,Quaternion.Euler(0,yaw,0));
            // Mesh objects get a neutral name: the level validator treats any renderer named "...wall..." or "...ceiling..." as architecture.
            Model(model,"Mesh",root.transform,Vector3.zero);
            if(colliderSize!=Vector3.zero){var c=root.AddComponent<BoxCollider>();c.center=colliderCenter;c.size=colliderSize;}
            return root;
        }

        // Decoration with no collider (ceiling fans, wall clocks, air conditioners).
        public static GameObject Fixture(string model,string name,Vector3 position,float yaw,Transform parent)=>Placed(model,name,position,yaw,parent,Vector3.zero,Vector3.zero);

        public static Renderer Part(GameObject root,string name)=>root.GetComponentsInChildren<Renderer>(true).FirstOrDefault(r=>r.name==name);

        // Signs, posters and plates are generic models with a blank face: this puts the named picture (Prints/<print>.png) on it.
        public static GameObject Print(GameObject root,string print){Swap(root,"Print_Blank","Print_"+print);return root;}
        public static bool HasPrint(string print)=>File.Exists(PrintFolder+"/"+print+".png");

        // Transparent grime decal material (Decals/Decal_<kind>.png).
        public static Material Decal(string kind)
        {
            Prepare();
            string path=MaterialFolder+"/Decal_"+kind+".mat";var m=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(m==null){m=new Material(Shader.Find("Universal Render Pipeline/Lit"));AssetDatabase.CreateAsset(m,path);}
            var tex=AssetDatabase.LoadAssetAtPath<Texture2D>(DecalFolder+"/Decal_"+kind+".png");if(tex==null)throw new InvalidOperationException("Missing decal "+kind);
            m.SetTexture("_BaseMap",tex);m.SetColor("_BaseColor",Color.white);m.SetFloat("_Smoothness",.08f);m.SetFloat("_Metallic",0);
            m.SetFloat("_Surface",1);m.SetFloat("_Blend",0);m.SetFloat("_SrcBlend",(float)BlendMode.SrcAlpha);m.SetFloat("_DstBlend",(float)BlendMode.OneMinusSrcAlpha);m.SetFloat("_ZWrite",0);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");m.renderQueue=(int)RenderQueue.Transparent-10;m.SetOverrideTag("RenderType","Transparent");
            EditorUtility.SetDirty(m);return m;
        }

        // A flat quad facing along 'normal' (decal or printed sheet), no collider. tiles repeats the picture along its width.
        public static GameObject Sheet(Material material,string name,Vector3 position,Vector3 normal,Vector2 size,Transform parent,float tiles=1,float spin=0)
        {
            var o=GameObject.CreatePrimitive(PrimitiveType.Quad);Object.DestroyImmediate(o.GetComponent<Collider>());
            o.name=name;o.transform.SetParent(parent,false);
            var up=Mathf.Abs(normal.y)>.9f?Vector3.forward:Vector3.up;
            o.transform.SetPositionAndRotation(position,Quaternion.LookRotation(-normal,up)*Quaternion.Euler(0,0,spin));o.transform.localScale=new Vector3(size.x,size.y,1);
            var r=o.GetComponent<MeshRenderer>();r.sharedMaterial=material;r.shadowCastingMode=ShadowCastingMode.Off;
            if(!Mathf.Approximately(tiles,1)){var block=new MaterialPropertyBlock();block.SetVector("_BaseMap_ST",new Vector4(tiles,1,0,0));r.SetPropertyBlock(block);}
            GameObjectUtility.SetStaticEditorFlags(o,StaticEditorFlags.BatchingStatic);
            return o;
        }
        public static GameObject Stain(string kind,Vector3 position,Vector3 normal,Vector2 size,Transform parent,float tiles=1,float spin=0)=>Sheet(Decal(kind),"Stain",position,normal,size,parent,tiles,spin);

        // Per-instance finish variant (e.g. a sun-faded seat shell); prefab instances keep this as an override.
        public static void Swap(GameObject root,string from,string to)
        {
            var a=Finish(from);var b=Finish(to);if(a==null||b==null)throw new InvalidOperationException("Unknown finish "+from+" / "+to);
            foreach(var r in root.GetComponentsInChildren<Renderer>(true))
            {
                var mats=r.sharedMaterials;bool changed=false;
                for(int i=0;i<mats.Length;i++)if(mats[i]==a){mats[i]=b;changed=true;}
                if(changed)r.sharedMaterials=mats;
            }
        }

        // Nudges only the visual model inside a furniture instance: the root collider (and so the NavMesh and walk routes) stays put.
        public static void Jitter(GameObject instance,System.Random rng,float move,float degrees)
        {
            if(instance.transform.childCount==0)return;
            var visual=instance.transform.GetChild(0);
            visual.localPosition+=new Vector3(((float)rng.NextDouble()*2-1)*move,0,((float)rng.NextDouble()*2-1)*move);
            visual.localRotation=Quaternion.Euler(0,((float)rng.NextDouble()*2-1)*degrees,0)*visual.localRotation;
        }

        // How people actually leave seats: mostly a little out of line, some pushed back or swung round to talk, a few turned right away.
        public static void Leave(GameObject chair,System.Random rng)
        {
            double roll=rng.NextDouble();
            if(roll<.55) Jitter(chair,rng,.07f,12);
            else if(roll<.8) Jitter(chair,rng,.13f,28);
            else if(roll<.94) Jitter(chair,rng,.1f,65);
            else Jitter(chair,rng,.08f,150);
        }
    }
}
