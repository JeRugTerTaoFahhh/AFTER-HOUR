using System;
using System.Reflection;
using UnityEditor;
using UnityEngine.Audio;
namespace AfterHours.Editor
{
    // Editor-only guarded adapter. Signatures were checked in this project's UnityEditor.dll.
    // Unity has no public mixer-authoring API; if this adapter is unavailable, retain the gain fallback.
    public static class CampaignMixerFactory
    {
        public static string Ensure(HorrorAudioLibrary library)
        {
            if(library.mixer!=null)return "Existing mixer retained.";
            const string path="Assets/_Game/Resources/AfterHoursAudio.mixer";
            var existing=AssetDatabase.LoadAssetAtPath<AudioMixer>(path);
            if(existing!=null){library.mixer=existing;Assign(library);return "Existing generated mixer reused.";}
            Type controller=null;foreach(var assembly in AppDomain.CurrentDomain.GetAssemblies()){controller=assembly.GetType("UnityEditor.Audio.AudioMixerController",false);if(controller!=null)break;}
            if(controller==null)return "Mixer authoring type unavailable; gain fallback active.";
            var create=controller.GetMethod("CreateMixerControllerAtPath",BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Static,null,new[]{typeof(string)},null);
            var group=controller.GetMethod("CreateNewGroup",BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance,null,new[]{typeof(string),typeof(bool)},null);
            var master=controller.GetProperty("masterGroup",BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance);
            if(create==null||group==null||master==null)return "Mixer authoring signatures changed; gain fallback active.";
            try
            {
                create.Invoke(null,new object[]{path});
                var mixer=AssetDatabase.LoadAssetAtPath<AudioMixer>(path);if(mixer==null)return "Mixer creation did not produce an asset; assign one manually.";
                var masterGroup=master.GetValue(mixer);var children=masterGroup.GetType().GetProperty("children",BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance);
                if(children==null)return "Mixer created, but child-group adapter unavailable.";
                var array=Array.CreateInstance(children.PropertyType.GetElementType(),3);int i=0;
                foreach(string name in new[]{"SFX","Ambience","Ghost"})
                {
                    var child=group.Invoke(mixer,new object[]{name,true});array.SetValue(child,i++);
                    if(child is UnityEngine.Object asset&&!AssetDatabase.Contains(asset))AssetDatabase.AddObjectToAsset(asset,mixer);
                }
                children.SetValue(masterGroup,array);library.mixer=mixer;Assign(library);EditorUtility.SetDirty(mixer);EditorUtility.SetDirty(library);AssetDatabase.SaveAssets();return "Created Master / SFX / Ambience / Ghost mixer. Source gains implement category sliders.";
            }
            catch(Exception e) when(e is TargetInvocationException||e is ArgumentException||e is InvalidOperationException||e is MemberAccessException)
            {return "Mixer adapter deferred: "+e.GetType().Name+". Assign a mixer in HorrorAudioLibrary; gain fallback stays active.";}
        }
        static void Assign(HorrorAudioLibrary library)
        {
            var sfx=library.mixer.FindMatchingGroups("SFX");var ambient=library.mixer.FindMatchingGroups("Ambience");var ghost=library.mixer.FindMatchingGroups("Ghost");
            if(sfx.Length>0)library.sfx=sfx[0];if(ambient.Length>0)library.ambience=ambient[0];if(ghost.Length>0)library.ghost=ghost[0];EditorUtility.SetDirty(library);
        }
    }
}
