using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Unity.Profiling;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using AfterHours;
using Object=UnityEngine.Object;

public static class UniversityCameraCheck
{
    const string Key="AfterHours.CameraQA";
    const string Report="ArtSource/UniversityPass/Renderer.csv";
    public static void Begin(){
        EditorSceneManager.OpenScene("Assets/_Game/Scenes/Environment/AfterHours_FullGame_EnvironmentPass.unity");
        File.WriteAllText(Report,"floor,width,height,frames,median_camera_render_sync_ms,p95_camera_render_sync_ms,median_draw_calls,peak_draw_calls\n");
        SessionState.SetBool(Key,true);
        EditorApplication.EnterPlaymode();
    }
    [InitializeOnLoadMethod] static void Hook(){
        EditorApplication.playModeStateChanged+=s=>{
            if(!SessionState.GetBool(Key,false))return;
            if(s==PlayModeStateChange.EnteredPlayMode)EditorApplication.delayCall+=()=>{
                var game=Object.FindAnyObjectByType<CampaignDirector>();
                EditorWindow.GetWindow(typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView")).Focus();
                game.StartCoroutine(Sample(game));
            };
            if(s==PlayModeStateChange.EnteredEditMode){SessionState.EraseBool(Key);EditorApplication.Exit(0);}
        };
    }
    static IEnumerator Sample(CampaignDirector game){
        yield return null;
        // Cache checkpoint bytes during this isolated run, including in case floor detection saves.
        var save=Path.Combine(Application.persistentDataPath,"afterhours-checkpoint-v1.json");
        byte[] previous=File.Exists(save)?File.ReadAllBytes(save):null;
        Application.runInBackground=true;
        var frames=new List<float>();var draws=new List<long>();
        var camera=game.player.view;
        var rt=new RenderTexture(1920,1080,24,RenderTextureFormat.ARGB32);
        var originalTarget=camera.targetTexture;
        var pixel=new Texture2D(1,1,TextureFormat.RGB24,false);
        camera.targetTexture=rt;
        using(var counter=ProfilerRecorder.StartNew(ProfilerCategory.Render,"Draw Calls Count")){
            try{
                game.SetScreen(CampaignDirector.Screen.Game);
                foreach(int floor in new[]{2,3,5}){
                    game.player.Teleport(new Vector3(-46,(floor-2)*3.6f+.04f,2.8f),90);
                    frames.Clear();draws.Clear();
                    for(int i=0;i<105;i++){
                        yield return null;
                        if(i<15)continue;
                                                var sw=System.Diagnostics.Stopwatch.StartNew();
                        camera.Render();
                        var prev=RenderTexture.active;
                        RenderTexture.active=rt;pixel.ReadPixels(new Rect(960,540,1,1),0,0,false);RenderTexture.active=prev;
                        sw.Stop();
                        frames.Add((float)sw.Elapsed.TotalMilliseconds);
                        draws.Add(System.Math.Max(UnityStats.drawCalls,counter.Valid?counter.LastValue:0));
                    }
                    frames.Sort();draws.Sort();
                    File.AppendAllText(Report,string.Join(",",floor,game.player.view.pixelWidth,game.player.view.pixelHeight,frames.Count,frames[45].ToString("F2"),frames[85].ToString("F2"),draws[45],draws.Last())+"\n");
                }
                var top=new GameObject("Test upper landing").transform;
                var bottom=new GameObject("Test lower landing").transform;
                bottom.position=new Vector3(-37.3f,0,-18);top.position=bottom.position+Vector3.up*10.8f;
                bool started=game.ghost.BeginEncounter(bottom.position,top,bottom,new Transform[0]);
                float maxY=game.ghost.transform.position.y;float deadline=Time.realtimeSinceStartup+90;
                Time.timeScale=3;
                while(started && game.ghost.State!=SliceGhost.Mode.Dormant && Time.realtimeSinceStartup<deadline){
                    maxY=Mathf.Max(maxY,game.ghost.transform.position.y);yield return null;
                }
                File.WriteAllText("ArtSource/UniversityPass/GhostStairs.txt","Started="+started+" peakY="+maxY.ToString("F2")+" returnedY="+game.ghost.transform.position.y.ToString("F2")+" finalMode="+game.ghost.State+"\n");
                Time.timeScale=1;
            }finally{
                camera.targetTexture=originalTarget;rt.Release();Object.Destroy(rt);Object.Destroy(pixel);
                if(previous!=null)File.WriteAllBytes(save,previous);else if(File.Exists(save))File.Delete(save);
            }
        }
        EditorApplication.ExitPlaymode();
    }
}