using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using AfterHours;

// The authoring prefabs and their colliders remain in place. Only stationary opaque surfaces are batched.
public static class UniversityStaticSurfaces
{
    const string Subdir="Assets/_Game/Art/Environment/UniversityKit/StaticSurfaces";
    public static void Build(){
        var scene=EditorSceneManager.OpenScene("Assets/_Game/Scenes/Environment/AfterHours_FullGame_EnvironmentPass.unity");
        Directory.CreateDirectory(Subdir);AssetDatabase.Refresh();
        var env=scene.GetRootGameObjects().Single(g=>g.name=="ENVIRONMENT");
        foreach(Transform section in env.transform){
            if(!section.name.StartsWith("Floor_") && section.name!="Exterior_Proxy" && section.name!="Stairwell_Architecture")continue;
            if(section.Find("Static surfaces"))throw new System.InvalidOperationException("Already combined: "+section.name);
            var sources=section.GetComponentsInChildren<MeshRenderer>(true).Where(r=>r.enabled && r.gameObject.activeInHierarchy &&
                r.sharedMaterials.Length>0 && r.sharedMaterials.All(m=>m && m.renderQueue<2500 && m.name!="AH_Phosphor" && m.name!="AH_TubeOff") &&
                !r.GetComponentInParent<UniversityTube>() && !r.GetComponentInParent<CampaignInteractable>()).ToArray();
            var buckets=new Dictionary<(int,int,int,Material),List<CombineInstance>>();
            foreach(var r in sources){
                var mf=r.GetComponent<MeshFilter>();if(!mf || !mf.sharedMesh)continue;
                var mesh=mf.sharedMesh;
                Vector3 centre=r.bounds.center;
                var materials=r.sharedMaterials;
                for(int i=0;i<mesh.subMeshCount;i++){
                    var m=materials[Mathf.Min(i,materials.Length-1)];
                    var key=(Mathf.FloorToInt(centre.x/16),Mathf.FloorToInt(centre.z/16),Mathf.FloorToInt(centre.y/3.6f),m);
                    if(!buckets.TryGetValue(key,out var list)){list=new List<CombineInstance>();buckets[key]=list;}
                    list.Add(new CombineInstance{mesh=mesh,subMeshIndex=i,transform=r.localToWorldMatrix});
                }
                r.enabled=false;
                PrefabUtility.RecordPrefabInstancePropertyModifications(r);
            }
            var group=new GameObject("Static surfaces").transform;group.SetParent(section,false);
            foreach(var item in buckets){
                var (x,z,y,mat)=item.Key;
                string name=section.name+"_"+x+"_"+z+"_"+y+"_"+mat.name;
                var mesh=new Mesh{name=name,indexFormat=IndexFormat.UInt32};
                mesh.CombineMeshes(item.Value.ToArray(),true,true);
                AssetDatabase.CreateAsset(mesh,Subdir+"/"+name+".asset");
                var o=new GameObject("Cell "+x+","+z+","+y+" "+mat.name);o.transform.SetParent(group,false);
                o.AddComponent<MeshFilter>().sharedMesh=mesh;
                o.AddComponent<MeshRenderer>().sharedMaterial=mat;
                GameObjectUtility.SetStaticEditorFlags(o,StaticEditorFlags.ReflectionProbeStatic|StaticEditorFlags.OccludeeStatic);
            }
        }
        EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();
    }
}