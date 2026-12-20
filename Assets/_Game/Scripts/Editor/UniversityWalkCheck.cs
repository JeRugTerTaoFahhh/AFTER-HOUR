using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEditor;
using AfterHours;
using Object=UnityEngine.Object;

public static class UniversityWalkCheck
{
    const string Log="ArtSource/UniversityPass/PlayWalk.txt";
    const string Flag="AfterHours.UniversityWalk";
    static CampaignDirector game;
    static CharacterController body;
    static string Task;
    static List<float> times=new List<float>();
    static string Save=>System.IO.Path.Combine(Application.persistentDataPath,"afterhours-checkpoint-v1.json");
    const string Backup="Library/UniversityWalkCheckpoint.bak";
    public static void Batch(){UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/_Game/Scenes/Environment/AfterHours_FullGame_EnvironmentPass.unity"); Start();}
    public static void Start(){
        if(!UnityEngine.SceneManagement.SceneManager.GetActiveScene().path.EndsWith("_EnvironmentPass.unity")||EditorApplication.isPlaying)throw new Exception("Select the saved EnvironmentPass.");
        if(File.Exists(Backup))throw new Exception("Previous checkpoint backup present");
        if(File.Exists(Save))File.Copy(Save,Backup);
        File.WriteAllText(Log,"Play Mode, physical CharacterController route\n");SessionState.SetBool(Flag,true);EditorApplication.EnterPlaymode();
    }
    [InitializeOnLoadMethod] static void Hook(){
        EditorApplication.playModeStateChanged+=s=>{
            if(!SessionState.GetBool(Flag,false))return;
            if(s==PlayModeStateChange.EnteredPlayMode)EditorApplication.delayCall+=()=>{
                game=Object.FindAnyObjectByType<CampaignDirector>();game.StartCoroutine(Drive());};
            if(s==PlayModeStateChange.EnteredEditMode){
                if(File.Exists(Backup)){File.Copy(Backup,Save,true);File.Delete(Backup);}else if(File.Exists(Save))File.Delete(Save);
                SessionState.EraseBool(Flag); if(Application.isBatchMode) EditorApplication.Exit(File.ReadAllText(Log).Contains("CREDITS PASS")?0:1);
            }
        };
    }
    static void Note(string s){Task=s;File.AppendAllText(Log,s+"\n");}
    static IEnumerator Drive(){
        yield return null;yield return null;
        var stack=new Stack<IEnumerator>();stack.Push(Route());
        while(stack.Count>0){
            object value=null;bool failed=false;
            try{
                var next=stack.Peek();if(!next.MoveNext()){stack.Pop();continue;}
                value=next.Current;if(value is IEnumerator inner){stack.Push(inner);continue;}
                if(game.CurrentScreen==CampaignDirector.Screen.Dead||game.CurrentScreen==CampaignDirector.Screen.Caught)throw new Exception("Caught at "+body.transform.position);
                if(Time.unscaledDeltaTime>0)times.Add(Time.unscaledDeltaTime*1000);
            }catch(Exception e){Note("STOP "+Task+" "+e.Message);failed=true;}
            if(failed)break;yield return value;
        }
        if(times.Count>0){times.Sort();Note("Editor frame ms median="+times[times.Count/2]+" p95="+times[(int)(times.Count*.95)]+" draws="+UnityStats.drawCalls);}
        EditorApplication.ExitPlaymode();
    }
    static IEnumerator Walk(float x,float z){
        var target=new Vector3(x,0,z);float best=999;int stuck=0;
        while(true){
            var delta=target-body.transform.position;delta.y=0;if(delta.magnitude<.09f)yield break;
            if(delta.magnitude<best-.025f){best=delta.magnitude;stuck=0;}else if(++stuck>25)throw new Exception("Obstruction "+body.transform.position+" towards "+target);
            for(int i=0;i<7;i++){delta=target-body.transform.position;delta.y=0;if(delta.magnitude<.08f)break;body.Move(Vector3.ClampMagnitude(delta,.065f)+Vector3.down*.045f);}
            yield return null;
        }
    }
    static IEnumerator Path(params float[] p){for(int i=0;i<p.Length;i+=2)yield return Walk(p[i],p[i+1]);}
    static CampaignInteractable Nearest(CampaignInteractable.Action a)=>Object.FindObjectsByType<CampaignInteractable>().Where(o=>o.action==a).OrderBy(o=>Vector3.Distance(o.transform.position,body.transform.position)).First();
    static void Use(CampaignInteractable.Action a){
        var o=Nearest(a);if(Vector3.Distance(o.transform.position,body.transform.position+Vector3.up) >2.6f)throw new Exception("Out of reach "+o.name);o.Use(game.player);
    }
    static IEnumerator Door(){var o=Nearest(CampaignInteractable.Action.Door);if(!o.IsOpen){Use(CampaignInteractable.Action.Door);yield return new WaitForSecondsRealtime(1.4f);if(!o.IsOpen)throw new Exception("Gate locked "+o.name);}}
    static IEnumerator Stairs(int from,int to){
        for(int f=from;f!=to;f+=Math.Sign(to-from)){
            if(to>from)yield return Path(-39.6f,-18,-39.6f,-23.3f,-36.1f,-23.3f,-36.1f,-18);
            else yield return Path(-36.1f,-18,-36.1f,-23.3f,-39.6f,-23.3f,-39.6f,-18);
            int dest=f+Math.Sign(to-from);
            if(Mathf.Abs(body.transform.position.y-(dest-2)*3.6f)>.32f)throw new Exception("Stair height "+body.transform.position);
            Note("Physical landing F"+dest);
        }
    }
    static IEnumerator Route(){
        body=game.player.GetComponent<CharacterController>();game.GetComponent<GhostEncounterDirector>().enabled=false;game.Sightings.enabled=false;game.horror.restlessDoors=false;   // the route is tested here, not his patrols (GhostRoomCheck)
        game.StartNew();Time.timeScale=3;times.Clear();
        // Layout v2 coordinates: corridor centre z=1.8, room fronts at z=3.6, classroom doors on each room's centre aisle.
        const float hall=1.8f,front=5.13f;float startDoor=BuildingLayout.ClassroomDoor(-45),desk=-45+2.9f,cz=8.3f;
        float lab=-4.4f,server=BuildingLayout.ServerWest,office=BuildingLayout.OfficeWestF5,aisle=BuildingLayout.OfficeDoorZ;
        Note("F2 spawn and phone");Use(CampaignInteractable.Action.Phone);game.ClosePanel();
        yield return Path(desk,front,startDoor,front);yield return Door();yield return Path(startDoor,hall,-22.6f,hall,-22.6f,-18,-32.6f,-18);
        Note("Left start classroom");
        yield return Door();yield return Walk(-36.1f,-18);yield return Stairs(2,5);
        yield return Walk(-35.35f,-18);yield return Door();yield return Path(-32.5f,-18,-22.6f,-18,-22.6f,hall,42,hall,42,2.7f);
        Note("Research notice");Use(CampaignInteractable.Action.Note);game.ClosePanel();
        // Key cabinet beside the office door: a wrong code must fail, the one on the resistors must open it.
        yield return Path(42,hall,-22.6f,hall,-22.6f,-18,-16,-18.75f,-15.45f,AfterHours.Editor.FullGameBuilder.KeyCabinetZ);
        Note("Key cabinet");Use(CampaignInteractable.Action.KeyBox);
        if(game.CurrentScreen!=CampaignDirector.Screen.Lock)throw new Exception("Key cabinet lock screen did not open");
        if(game.TryKeyCode(1,2,3))throw new Exception("Key cabinet opened with a wrong code");
        var code=game.codes.Key;if(game.TryKeyCode(4,1,7)&&code!="417")throw new Exception("The old code still opens the cabinet");if(!game.TryKeyCode(code[0]-'0',code[1]-'0',code[2]-'0'))throw new Exception("Key cabinet code rejected");
        yield return new WaitForSecondsRealtime(1.2f);Use(CampaignInteractable.Action.Pickup);
        if(!game.HasItem("office_key"))throw new Exception("Office key not taken from the cabinet");
        if(game.CurrentScreen!=CampaignDirector.Screen.Note||game.NoteModel==null)throw new Exception("The office key is not held up after taking it");game.ClosePanel();
        yield return Path(office-1.2f,aisle);yield return Door();
        // The records are on the desk in the far north-east corner; hide under that desk and let him walk the room.
        var records=AfterHours.Editor.FullGameBuilder.RecordsDesk;
        yield return Path(office+1.6f,aisle,records.x-.5f,aisle);Use(CampaignInteractable.Action.Records);game.ClosePanel();
        Use(CampaignInteractable.Action.Hide);Note("Office hide and H07");
        float until=Time.realtimeSinceStartup+150;
        while(game.Stage==CampaignStage.SurviveOffice && Time.realtimeSinceStartup<until)yield return null;
        if(game.Stage!=CampaignStage.FloorThree)throw new Exception("H07 incomplete "+game.ghost.Navigation);
        game.player.LeaveHide();yield return Path(records.x-.5f,aisle,office+1.6f,aisle,office-1.3f,aisle,-16,-18,-32.5f,-18);
        yield return Door();yield return Walk(-36.1f,-18);yield return Stairs(5,3);
        yield return Walk(-35.35f,-18);yield return Door();yield return Path(-32.5f,-18,-22.6f,-18,-22.6f,hall,lab,hall,lab,3);
        yield return Door();yield return Path(lab,5.2f,server-.6f,5.2f,server-.6f,6.4f);yield return Door();yield return Path(server+1.2f,6.4f,server+3.5f,5.6f);
        Note("Network Recovery");Use(CampaignInteractable.Action.Terminal);var puzzle=game.puzzle;
        puzzle.Toggle(1);if(puzzle.On(1)||puzzle.Tripped!=1)throw new Exception("the panel takes more than ten amps");
        if(puzzle.Press())throw new Exception("the network starts without its breakers");
        foreach(int i in new[]{0,2,4,1,3,5,7})puzzle.Toggle(i);
        if(puzzle.RoomLit||puzzle.Press()||!puzzle.Asking)throw new Exception("breakers "+puzzle.Feedback);
        foreach(char c in game.codes.Pin)puzzle.Type(9-(c-'0'));if(puzzle.Booting||!puzzle.Refused)throw new Exception("a wrong administrator code is accepted");
        foreach(char c in game.codes.Pin)puzzle.Type(c-'0');if(!puzzle.Booting)throw new Exception("the administrator code is refused");
        until=Time.realtimeSinceStartup+10;while(!puzzle.Solved&&Time.realtimeSinceStartup<until)yield return null;
        if(!puzzle.Solved)throw new Exception("network start-up");game.ClosePanel();
        yield return Path(server+1.2f,6.4f,server-.6f,6.4f,server-.6f,5.2f,lab,5.2f,lab,2.5f);game.StartFinalChase();
        yield return Path(startDoor,hall,startDoor,3);yield return Door();yield return Path(startDoor,front,desk,front,desk,cz);Use(CampaignInteractable.Action.Hide);
        until=Time.realtimeSinceStartup+150;while(!game.CanSendHelp && Time.realtimeSinceStartup<until)yield return null;
        if(!game.CanSendHelp)throw new Exception(game.SendDisabledReason);
        game.SendHelp();game.player.LeaveHide();yield return Path(desk,cz,desk,front,startDoor,front,startDoor,hall,-22.6f,hall,-22.6f,-18,-32.5f,-18);
        yield return Door();yield return Walk(-36.1f,-18);yield return Stairs(3,2);
        yield return Walk(-35.35f,-18);yield return Door();yield return Path(-32.5f,-18,-22.6f,-18,-22.6f,hall,49.6f,hall,49.6f,2.5f);
        Use(CampaignInteractable.Action.Exit);until=Time.realtimeSinceStartup+150;while(game.CurrentScreen!=CampaignDirector.Screen.Credits&&Time.realtimeSinceStartup<until)yield return null;
        if(game.CurrentScreen!=CampaignDirector.Screen.Credits)throw new Exception("Ending not reached");
        Note("CREDITS PASS");
    }
}