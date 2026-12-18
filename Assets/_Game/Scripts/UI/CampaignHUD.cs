using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;

namespace AfterHours
{
    public class CampaignHUD : MonoBehaviour
    {
        CampaignDirector game;
        RectTransform canvasRoot, modal;
        Text objective, prompt, notice, subtitle, mic, body, reticle;
        Image blackout;
        Font font;
        CampaignDirector.Screen shown=(CampaignDirector.Screen)(-1);
        readonly Color ink=new Color(.86f,.88f,.84f), accent=new Color(.9f,.48f,.18f), panel=new Color(.035f,.045f,.05f,.98f);
        bool dirty=true;
        Button sendButton;
        public string SendButtonState => sendButton == null || shown != CampaignDirector.Screen.Phone ? "closed" : sendButton.interactable.ToString();
        void Start()
        {
            game=GetComponent<CampaignDirector>(); game.UIChanged+=MarkDirty;
            game.puzzle.ProgressChanged+=MarkDirty;
            font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var root=new GameObject("AFTER HOURS UI",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster));
            root.transform.SetParent(transform,false); var canvas=root.GetComponent<Canvas>(); canvas.renderMode=RenderMode.ScreenSpaceOverlay; canvas.sortingOrder=20;
            var scaler=root.GetComponent<CanvasScaler>(); scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution=new Vector2(1920,1080); scaler.screenMatchMode=CanvasScaler.ScreenMatchMode.Expand;
            var frame=new GameObject("Reference frame",typeof(RectTransform));frame.transform.SetParent(root.transform,false);canvasRoot=frame.GetComponent<RectTransform>();canvasRoot.anchorMin=canvasRoot.anchorMax=new Vector2(.5f,.5f);canvasRoot.pivot=new Vector2(.5f,.5f);canvasRoot.sizeDelta=new Vector2(1920,1080);
            if(FindAnyObjectByType<EventSystem>()==null)
            {
                var events=new GameObject("UI Event System",typeof(EventSystem),typeof(InputSystemUIInputModule)); events.transform.SetParent(transform,false); events.GetComponent<InputSystemUIInputModule>().AssignDefaultActions();
            }
            objective=Text(canvasRoot,"Objective",new Vector2(36,-30),new Vector2(1000,100),25,TextAnchor.UpperLeft);
            prompt=Text(canvasRoot,"Interaction",new Vector2(570,-590),new Vector2(780,75),23,TextAnchor.MiddleCenter);
            notice=Text(canvasRoot,"Notice",new Vector2(440,-140),new Vector2(1040,70),22,TextAnchor.MiddleCenter);
            subtitle=Text(canvasRoot,"Subtitles",new Vector2(360,-875),new Vector2(1200,90),26,TextAnchor.MiddleCenter);
            mic=Text(canvasRoot,"Controls",new Vector2(36,-985),new Vector2(1800,75),18,TextAnchor.UpperLeft);
            reticle=Text(canvasRoot,"Reticle",new Vector2(950,-530),new Vector2(20,20),19,TextAnchor.MiddleCenter);reticle.text="·";
            blackout=Image(canvasRoot,"Ending fade",Vector2.zero,new Vector2(1920,1080),Color.clear); blackout.raycastTarget=false;
            blackout.transform.SetParent(root.transform,false);blackout.rectTransform.anchorMin=Vector2.zero;blackout.rectTransform.anchorMax=Vector2.one;blackout.rectTransform.offsetMin=blackout.rectTransform.offsetMax=Vector2.zero;
            blackout.transform.SetAsFirstSibling();
            modal=Image(canvasRoot,"Modal",new Vector2(390,-95),new Vector2(1140,880),panel).rectTransform;
            Rebuild();
        }
        void MarkDirty() { dirty=true; }
        void Update()
        {
            if(game==null||canvasRoot==null) return;
            if(shown!=game.CurrentScreen||dirty) Rebuild();
            bool playing=game.CurrentScreen==CampaignDirector.Screen.Game;
            objective.gameObject.SetActive(playing); prompt.gameObject.SetActive(playing);
            reticle.gameObject.SetActive(playing);
            notice.gameObject.SetActive(playing||game.CurrentScreen==CampaignDirector.Screen.Title);
            notice.rectTransform.anchoredPosition=new Vector2(440,playing?-140:-985);
            mic.gameObject.SetActive(playing||game.CurrentScreen==CampaignDirector.Screen.Pause);
            objective.text="FLOOR "+game.CurrentFloor+"  /  "+game.Objective;
            prompt.text=game.player.Prompt;
            notice.text=game.Notice;
            subtitle.text=game.Subtitles?game.Subtitle:"";
            mic.text=game.microphone.Status+"  |  Level "+game.microphone.Level.ToString("F3")+"\nWASD  Move    E  Interact    F  Flashlight    Q  Phone    Tab  Inventory    Esc  Pause";
            blackout.color=new Color(0,0,0,game.Fade);
        }
        void Rebuild()
        {
            dirty=false; shown=game.CurrentScreen;
            for(int i=modal.childCount-1;i>=0;i--) Destroy(modal.GetChild(i).gameObject);
            bool open=shown!=CampaignDirector.Screen.Game&&shown!=CampaignDirector.Screen.Ending;
            modal.gameObject.SetActive(open); if(!open) return;
            modal.anchoredPosition=new Vector2(390,shown==CampaignDirector.Screen.Puzzle||shown==CampaignDirector.Screen.Pause?-35:-95);modal.sizeDelta=new Vector2(1140,shown==CampaignDirector.Screen.Puzzle||shown==CampaignDirector.Screen.Pause?1010:880);
            string heading=shown==CampaignDirector.Screen.Title?"AFTER HOURS":shown==CampaignDirector.Screen.Puzzle?"NETWORK RECOVERY":shown==CampaignDirector.Screen.Dead?"YOU WERE FOUND":shown==CampaignDirector.Screen.Lock?"KEY CABINET":shown==CampaignDirector.Screen.Credits?"AFTER HOURS":shown.ToString().ToUpperInvariant();
            Text(modal,"Heading",new Vector2(60,-35),new Vector2(1020,70),42,TextAnchor.MiddleLeft).text=heading;
            Image(modal,"Accent",new Vector2(60,-110),new Vector2(1020,3),accent);
            switch(shown)
            {
                case CampaignDirector.Screen.Title:
                    Paragraph("00:17. The university should be empty.\nFind a connection. Stay out of sight. Keep quiet.\n\nA fictional story in a building inspired by a Thai university.\nContains sudden sounds and a scripted fatal ending.\nReduced flashing is enabled by default. Microphone is optional.",140,250);
                    Button("NEW GAME",420,()=>game.StartNew());
                    var c=Button("CONTINUE FROM CHECKPOINT",485,()=>game.Continue()); c.interactable=game.HasCheckpoint;
                    Button("QUIT",550,()=>game.Quit());
                    break;
                case CampaignDirector.Screen.Pause:
                    Paragraph("The game is paused. Microphone audio is processed locally.\nHold V during gameplay to simulate a sustained loud sound.",135,100);
                    Button("RESUME",240,()=>game.ClosePanel());
                    Button("MIC: ENABLE / DISABLE + CALIBRATE",305,()=>game.microphone.Toggle());
                    Toggle("Reduced flashing",385,game.ReducedFlashing,v=>game.SetAccessibility(v,game.Subtitles));
                    Toggle("Subtitles",440,game.Subtitles,v=>game.SetAccessibility(game.ReducedFlashing,v));
                    Slider("Master volume",510,game.MasterVolume,0,1,v=>game.SetVolume(v));
                    Slider("Mouse sensitivity",590,game.player.sensitivity,.03f,.3f,v=>game.SetMouseSensitivity(v));
                    Slider("Mic sensitivity",670,game.microphone.sensitivity,.25f,4,v=>game.SetMicSensitivity(v));
                    Slider("SFX",735,game.audioDirector.sfxVolume,0,1,v=>game.audioDirector.SetBusVolumes(v,game.audioDirector.ambienceVolume,game.audioDirector.ghostVolume));
                    Slider("Ambience",800,game.audioDirector.ambienceVolume,0,1,v=>game.audioDirector.SetBusVolumes(game.audioDirector.sfxVolume,v,game.audioDirector.ghostVolume));
                    Slider("Ghost",865,game.audioDirector.ghostVolume,0,1,v=>game.audioDirector.SetBusVolumes(game.audioDirector.sfxVolume,game.audioDirector.ambienceVolume,v));
                    Button("RETURN TO TITLE",935,()=>game.ToTitle()); break;
                case CampaignDirector.Screen.Note:
                    Paragraph(game.NoteTitle+"\n\n"+game.NoteBody,140,570);
                    Button("CLOSE  [ESC]",755,()=>game.ClosePanel()); break;
                case CampaignDirector.Screen.Phone:
                    string connection=game.NetworkOnline?"CAMPUS WI-FI  /  CONNECTED":"NO SIGNAL  /  WI-FI OFFLINE";
                    string messages=game.Stage>=CampaignStage.Escape?"You: I'm trapped in the engineering building. Please help.\n\nMESSAGE SENT\n\nUnknown: We're coming. Meet us at the east exit on floor 2.":"No outgoing messages.\n\n"+(game.CanSendHelp ? game.Objective : game.SendDisabledReason);
                    Paragraph("00:17\n"+connection+"\n\n"+messages,140,420);
                    sendButton=Button("SEND HELP MESSAGE",650,game.SendHelp); sendButton.interactable=game.CanSendHelp;
                    Button("PUT PHONE AWAY",755,()=>game.ClosePanel()); break;
                case CampaignDirector.Screen.Inventory:
                    string inventory="ITEMS\n";
                    foreach(var item in game.Inventory) inventory+="  - "+item.Replace('_',' ')+"\n";
                    inventory+="\nCOLLECTED DOCUMENTS";
                    Paragraph(inventory,140,210);
                    // Up to eight documents in two columns, so the list never runs into the CLOSE button.
                    int listed=0;
                    if(game.documents!=null) foreach(var document in game.documents)
                    {
                        var entry=document;
                        if(entry==null||!game.Collected.Contains(entry.id)) continue;
                        var b=Button("READ  /  "+entry.title,385+(listed/2)*62,()=>game.OpenJournal(entry));
                        var r=(RectTransform)b.transform;r.sizeDelta=new Vector2(500,52);r.anchoredPosition=new Vector2(60+(listed%2)*520,r.anchoredPosition.y);
                        ((RectTransform)b.transform.GetChild(0)).sizeDelta=new Vector2(470,52);listed++;
                    }
                    Button("CLOSE  [ESC]",755,()=>game.ClosePanel()); break;
                case CampaignDirector.Screen.Puzzle: Puzzle(); break;
                case CampaignDirector.Screen.Lock: KeyLock(); break;
                case CampaignDirector.Screen.Dead:
                    Paragraph("You made too much noise, or he saw where you hid.\nBreak line of sight before hiding.\n\n"+(game.HasCheckpoint?"Your last safe checkpoint is available.":"No checkpoint is available. Start a new run."),160,250);
                    var retry=Button("RETRY CHECKPOINT  [R]",500,()=>game.RestartCheckpoint());retry.interactable=game.HasCheckpoint;
                    Button("NEW GAME",575,()=>game.NewRun());Button("TITLE",650,()=>game.ToTitle()); break;
                case CampaignDirector.Screen.Credits:
                    Paragraph("You were never safe.\n\nCreated by Chatchawal Labkim\nAFTER HOURS — prototype campaign\n\nAll characters, accidents and supernatural events are fictional.\nProcedural placeholder geometry and synthesized audio.\n\nThank you for playing.",150,480);
                    Button("PLAY AGAIN",675,()=>game.NewRun()); Button("TITLE",750,()=>game.ToTitle()); break;
            }
        }
        // Key cabinet combination lock: three wheels, each turned up or down, then the knob.
        void KeyLock()
        {
            Paragraph("A grey steel key cabinet outside the department office.\nA cheap combination lock with three number wheels holds the door shut.\n\n"+game.LockFeedback,140,200);
            for(int i=0;i<3;i++)
            {
                int wheel=i;float x=300+i*190;
                Small("+",x,370,()=>game.CycleLockDigit(wheel,1));
                var digit=Text(modal,"Wheel "+i,new Vector2(x,-432),new Vector2(150,110),84,TextAnchor.MiddleCenter);digit.text=game.LockDigits[i].ToString();digit.color=accent;
                Small("-",x,552,()=>game.CycleLockDigit(wheel,-1));
            }
            Button("TURN THE KNOB",650,()=>game.TryKeyCode(game.LockDigits[0],game.LockDigits[1],game.LockDigits[2]));
            Button("STEP BACK  [ESC]",755,()=>game.ClosePanel());
        }
        void Small(string label,float x,float y,UnityEngine.Events.UnityAction action)
        {
            var b=Button(label,y,action);var r=(RectTransform)b.transform;r.sizeDelta=new Vector2(150,52);r.anchoredPosition=new Vector2(x,-y);
            var t=b.transform.GetChild(0).GetComponent<Text>();t.alignment=TextAnchor.MiddleCenter;t.fontSize=34;((RectTransform)t.transform).sizeDelta=new Vector2(150,52);((RectTransform)t.transform).anchoredPosition=Vector2.zero;
        }
        void Puzzle()
        {
            var p=game.puzzle;
            Paragraph(p.Evidence,130,245);
            if(p.Data.stage==0)
            {
                Button(p.Power?"BACKUP POWER: ON [SPACE]":"BACKUP POWER: OFF [SPACE]",375,()=>p.TogglePower());
                string[] faults={"Server data loss","Disconnected uplink","Incorrect Wi-Fi name","Fan failure"};
                for(int i=0;i<4;i++){int n=i;Button((p.Data.fault==i?"[X] ":"[ ] ")+(i+1)+"  "+faults[i],435+i*52,()=>p.SelectFault(n));}
            }
            else if(p.Data.stage==1)
            {
                string[] leads={"R17","D12","S04"};for(int i=0;i<3;i++){int n=i;Button((p.SelectedRow==i?"> ":"  ")+leads[i]+" -> "+p.PortLabel(i),390+i*60,()=>p.Cycle(n));}
            }
            else if(p.Data.stage==2)
            {
                Button("Management segment: "+new[]{10,20,30}[p.Data.management],390,()=>p.CycleConfig(0));
                Button("Supervisor ID: "+new[]{"LAB-17","CORE-17","ARCHIVE-17"}[p.Data.device],450,()=>p.CycleConfig(1));
                Button("Isolation policy: "+(p.Data.isolated?"ISOLATED (local traffic only)":"ROUTED (outside traffic allowed)"),510,()=>p.CycleConfig(2));
                Button("EDIT WIRING",570,()=>p.EditWiring());
            }
            Paragraph("STAGE "+Mathf.Min(3,p.Data.stage+1)+" / 3: "+p.Feedback,650,80);
            Button("TEST / ADVANCE [ENTER]",745,()=>p.Validate());
            Button("HINT [H] / "+p.Data.hints,805,()=>p.Hint());
            Button("CLOSE [ESC] / Reset with R",865,()=>game.ClosePanel());
            if(!p.Solved)Button("RESET PUZZLE [R]",925,()=>p.ResetPuzzle());
        }
        void Paragraph(string text,float y,float height) { body=Text(modal,"Body",new Vector2(60,-y),new Vector2(1020,height),25,TextAnchor.UpperLeft); body.text=text; }
        RectTransform Rect(Transform parent,string name,Vector2 position,Vector2 size)
        {
            var o=new GameObject(name,typeof(RectTransform)); o.transform.SetParent(parent,false); var r=o.GetComponent<RectTransform>(); r.anchorMin=r.anchorMax=new Vector2(0,1); r.pivot=new Vector2(0,1); r.anchoredPosition=position; r.sizeDelta=size; return r;
        }
        Text Text(Transform parent,string name,Vector2 pos,Vector2 size,int fontSize,TextAnchor align)
        {
            var r=Rect(parent,name,pos,size); var t=r.gameObject.AddComponent<Text>(); t.font=font; t.fontSize=fontSize; t.color=ink; t.alignment=align; t.raycastTarget=false; t.horizontalOverflow=HorizontalWrapMode.Wrap; t.verticalOverflow=VerticalWrapMode.Overflow; return t;
        }
        Image Image(Transform parent,string name,Vector2 pos,Vector2 size,Color color) { var r=Rect(parent,name,pos,size); var image=r.gameObject.AddComponent<Image>(); image.color=color; return image; }
        Button Button(string label,float y,UnityEngine.Events.UnityAction action)
        {
            var image=Image(modal,label,new Vector2(60,-y),new Vector2(1020,52),new Color(.12f,.15f,.16f)); var button=image.gameObject.AddComponent<Button>(); button.targetGraphic=image;
            var colors=button.colors; colors.highlightedColor=new Color(1,.7f,.4f); colors.selectedColor=colors.highlightedColor; colors.disabledColor=new Color(.3f,.3f,.3f,.7f); button.colors=colors;
            Text(image.transform,"Label",new Vector2(18,0),new Vector2(980,52),22,TextAnchor.MiddleLeft).text=label;
            button.onClick.AddListener(()=>{game.audioDirector.PlayUI("click");action();}); return button;
        }
        void Toggle(string label,float y,bool value,UnityEngine.Events.UnityAction<bool> changed)
        {
            Button((value?"[ON]  ":"[OFF]  ")+label,y,()=>{changed(!value);dirty=true;});
        }
        void Slider(string label,float y,float value,float min,float max,UnityEngine.Events.UnityAction<float> changed)
        {
            Text(modal,label,new Vector2(60,-y),new Vector2(360,40),23,TextAnchor.MiddleLeft).text=label;
            var bg=Image(modal,label+" track",new Vector2(440,-y-12),new Vector2(640,18),new Color(.2f,.25f,.26f)); var slider=bg.gameObject.AddComponent<Slider>();
            var handle=Image(bg.transform,"Handle",Vector2.zero,new Vector2(24,36),accent); var hr=handle.rectTransform; hr.anchorMin=hr.anchorMax=new Vector2(0,.5f); hr.pivot=new Vector2(.5f,.5f);
            slider.handleRect=hr; slider.targetGraphic=handle; slider.direction=UnityEngine.UI.Slider.Direction.LeftToRight; slider.minValue=min; slider.maxValue=max; slider.value=value; slider.onValueChanged.AddListener(changed);
        }
        void OnDestroy() { if(game!=null){game.UIChanged-=MarkDirty;if(game.puzzle!=null)game.puzzle.ProgressChanged-=MarkDirty;} }
    }
}
