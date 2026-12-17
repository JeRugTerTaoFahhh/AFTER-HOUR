using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using AfterHours;
using AfterHours.Editor;
public static class UniversitySceneAudit
{
    const string Folder="ArtSource/UniversityPass/";
    public static void Run(){
        var baseline=Inspect("Assets/_Game/Scenes/Campaign/AfterHours_FullGame.unity","Original");
        var pass=Inspect("Assets/_Game/Scenes/Environment/AfterHours_FullGame_EnvironmentPass.unity","Environment");
        File.WriteAllLines(Folder+"Regression.txt",pass.Except(baseline).DefaultIfEmpty("No additional geometry, navigation or gameplay reference failures."));
    }
    public static void Promote(){
        const string original="Assets/_Game/Scenes/Campaign/AfterHours_FullGame.unity";
        const string candidate="Assets/_Game/Scenes/Environment/AfterHours_FullGame_EnvironmentPass.unity";
        const string approvedSource="BA7001FECD5ED8DDCCA5F1406090E91C474927E30F2D8D4C28E2B920A22EC54F";
        if(!File.ReadAllLines(Folder+"PlayWalk.txt").Contains("CREDITS PASS"))throw new Exception("Credits check pending");
        Run();
        var extra=File.ReadAllLines(Folder+"Regression.txt").Where(e=>!e.StartsWith("Structural mesh without collider: ENVIRONMENT/Floor_4_Architecture/")).ToArray();
        if(extra.Any())throw new Exception("Unexpected geometry check: "+extra[0]);
        using(var hash=System.Security.Cryptography.SHA256.Create()){
            var actual=BitConverter.ToString(hash.ComputeHash(File.ReadAllBytes(original))).Replace("-","");
            if(actual!=approvedSource)throw new Exception("Campaign source changed since survey");
        }
        string backup="Backups/AfterHours_FullGame.before-university.unity";
        if(File.Exists(backup))throw new Exception("Previous integration backup exists");
        Directory.CreateDirectory("Backups");
        string temp="Backups/UniversityPass.integration.tmp";
        File.Copy(candidate,temp,true);
        File.Replace(temp,original,backup);
        try{
            AssetDatabase.ImportAsset(original,ImportAssetOptions.ForceSynchronousImport);
            var integrated=Inspect(original,"Integrated");
            if(!integrated.SequenceEqual(File.ReadAllLines(Folder+"EnvironmentGeometry.errors.txt")))throw new Exception("Reopened scene validation differed");
            if(!File.ReadAllBytes(candidate).SequenceEqual(File.ReadAllBytes(original)))throw new Exception("Scene copy differs");
            File.WriteAllText(Folder+"Integration.txt","Campaign reopened and validated. Original preserved at "+backup);
        }catch{
            File.Copy(backup,original,true);AssetDatabase.ImportAsset(original);
            EditorSceneManager.OpenScene(candidate);throw;
        }
    }
    static string[] Inspect(string file,string label){
        var scene=EditorSceneManager.OpenScene(file);
        var roots=scene.GetRootGameObjects();
        var components=roots.SelectMany(g=>g.GetComponentsInChildren<Component>(true)).ToArray();
        var game=components.OfType<CampaignDirector>().Single();
        var type=typeof(CampaignLevelRepair);
        const BindingFlags flags=BindingFlags.Static|BindingFlags.NonPublic;
        var field=type.GetField("current",flags);
        var old=field.GetValue(null);
        var report=new CampaignLevelRepair.Result{scene=file};
        try{
            field.SetValue(null,report);
            type.GetMethod("Inspect",flags).Invoke(null,new object[]{game,true});
        }finally{field.SetValue(null,old);}
        foreach(var component in components.OfType<MonoBehaviour>()){
            var property=new SerializedObject(component).GetIterator();
            while(property.Next(true)){
                if(property.propertyType==SerializedPropertyType.ObjectReference && !property.objectReferenceEntityIdValue.Equals(default(EntityId)) && !property.objectReferenceValue)
                    report.errors.Add("Missing reference "+component.name+" / "+component.GetType().Name+"."+property.propertyPath);
            }
        }
        File.WriteAllText(Folder+label+"Geometry.json",JsonUtility.ToJson(report,true));
        var door=components.OfType<CampaignInteractable>().Count(o=>o.action==CampaignInteractable.Action.Door);
        File.WriteAllLines(Folder+label+"Counts.txt",new[]{"Gameplay doors "+door,"Interactions "+components.OfType<CampaignInteractable>().Count(),"Lights "+components.OfType<Light>().Count(),"Audio sources "+components.OfType<AudioSource>().Count(),"Probes "+components.OfType<ReflectionProbe>().Count(),"Volumes "+components.OfType<UnityEngine.Rendering.Volume>().Count(),"Missing materials "+components.OfType<MeshRenderer>().Count(r=>r.sharedMaterials.Any(m=>!m)),"Shared materials "+components.OfType<MeshRenderer>().SelectMany(r=>r.sharedMaterials).Where(m=>m).Distinct().Count()});
        var errors=report.errors.Distinct().OrderBy(e=>e,StringComparer.Ordinal).ToArray();File.WriteAllLines(Folder+label+"Geometry.errors.txt",errors);return errors;
    }
}
