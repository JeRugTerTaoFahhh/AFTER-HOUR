using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;

namespace AfterHours
{
    public class CampaignHUD : MonoBehaviour
    {
        CampaignDirector game;
        RectTransform canvasRoot, modal;
        Text objective, prompt, notice, subtitle, controls, body;
        ThaiText mic;
        RawImage reticle, mark; Image micBack, micBar, micLine; Texture2D dotSoft, ringSoft; float markShown;
        Image blackout, lidAbove, lidBelow;
        RawImage eyeHole, tunnel;
        Text card, skip;
        Texture2D holeSoft, tunnelSoft;
        Font font, thai, thaiBold;
        CampaignDirector.Screen shown=(CampaignDirector.Screen)(-1);
        readonly Color ink=new Color(.86f,.88f,.84f), accent=new Color(.9f,.48f,.18f), panel=new Color(.035f,.045f,.05f,.98f);
        bool dirty=true;
        Button sendButton;
        DocumentInspector inspector;
        PuzzleScreens puzzles;
        public PuzzleScreens Puzzles => puzzles;
        bool describing; int inspectOpened;
        public DocumentInspector Inspector => inspector;
        public bool Describing => describing;
        bool Inspecting => game.CurrentScreen==CampaignDirector.Screen.Note&&game.NoteModel!=null;
        // Without a signal the phone is just a thing in the hand: turned round like everything else. Online it becomes the messages app.
        bool PhoneInHand => game.CurrentScreen==CampaignDirector.Screen.Phone&&!game.NetworkOnline&&game.phoneModel!=null;
        public string SendButtonState => sendButton == null || shown != CampaignDirector.Screen.Phone ? "closed" : sendButton.interactable.ToString();
        void Start()
        {
            game=GetComponent<CampaignDirector>(); game.UIChanged+=MarkDirty;
            font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); thai=Resources.Load<Font>("Fonts/Sarabun-Regular"); thaiBold=Resources.Load<Font>("Fonts/Sarabun-Bold"); if(thai==null||thaiBold==null) { Debug.LogError("Thai fonts missing in Resources/Fonts",this); thai=thaiBold=font; }
            var root=new GameObject("AFTER HOURS UI",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster));
            root.transform.SetParent(transform,false); var canvas=root.GetComponent<Canvas>(); canvas.renderMode=RenderMode.ScreenSpaceOverlay; canvas.sortingOrder=20;
            var scaler=root.GetComponent<CanvasScaler>(); scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution=new Vector2(1920,1080); scaler.screenMatchMode=CanvasScaler.ScreenMatchMode.Expand;
            var frame=new GameObject("Reference frame",typeof(RectTransform));frame.transform.SetParent(root.transform,false);canvasRoot=frame.GetComponent<RectTransform>();canvasRoot.anchorMin=canvasRoot.anchorMax=new Vector2(.5f,.5f);canvasRoot.pivot=new Vector2(.5f,.5f);canvasRoot.sizeDelta=new Vector2(1920,1080);
            if(FindAnyObjectByType<EventSystem>()==null)
            {
                var events=new GameObject("UI Event System",typeof(EventSystem),typeof(InputSystemUIInputModule)); events.transform.SetParent(transform,false); events.GetComponent<InputSystemUIInputModule>().AssignDefaultActions();
            }
            objective=Text(canvasRoot,"Objective",new Vector2(36,-30),new Vector2(1000,100),25,TextAnchor.UpperLeft);
            prompt=Text(canvasRoot,"Interaction",new Vector2(460,-600),new Vector2(1000,60),27,TextAnchor.MiddleCenter); prompt.gameObject.AddComponent<Shadow>().effectColor=new Color(0,0,0,.8f);
            notice=Text(canvasRoot,"Notice",new Vector2(440,-140),new Vector2(1040,70),22,TextAnchor.MiddleCenter);
            subtitle=Text(canvasRoot,"Subtitles",new Vector2(360,-875),new Vector2(1200,90),26,TextAnchor.MiddleCenter);
            controls=Text(canvasRoot,"Controls",new Vector2(36,-1024),new Vector2(1800,30),18,TextAnchor.UpperLeft); controls.text="WASD  Move    E  Interact    Ctrl  Crouch    F  Flashlight    Q  Phone    Tab  Inventory    M  Microphone    Esc  Pause"; controls.color=new Color(ink.r,ink.g,ink.b,.6f);
            // How loud the player is: the bar is the voice, the line is where he starts to hear it.
            micBack=Image(canvasRoot,"Mic track",new Vector2(36,-1004),new Vector2(260,8),new Color(1,1,1,.14f)); micBar=Image(micBack.transform,"Mic level",Vector2.zero,new Vector2(0,8),ink); micLine=Image(micBack.transform,"Mic limit",new Vector2(0,4),new Vector2(2,16),accent);
            micBack.raycastTarget=micBar.raycastTarget=micLine.raycastTarget=false; mic=Thai(canvasRoot,"Mic status",new Vector2(36,-962),new Vector2(900,36),22,TextAnchor.MiddleLeft,"");
            // A soft dot in the middle; a ring settles on whatever E would use, so that a sheet on a dark desk is seen to be in reach.
            dotSoft=Round(d=>1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.35f,.95f,d)),false); ringSoft=Round(d=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(.66f,.76f,d))*(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.86f,.97f,d))),false);
            reticle=Raw(canvasRoot,"Reticle",new Vector2(956,-536),new Vector2(8,8),dotSoft); reticle.color=new Color(ink.r,ink.g,ink.b,.75f);
            mark=Raw(canvasRoot,"Reach mark",Vector2.zero,new Vector2(34,34),ringSoft); mark.rectTransform.anchorMin=mark.rectTransform.anchorMax=mark.rectTransform.pivot=new Vector2(.5f,.5f);
            blackout=Image(canvasRoot,"Ending fade",Vector2.zero,new Vector2(1920,1080),Color.clear); blackout.raycastTarget=false;
            blackout.transform.SetParent(root.transform,false);blackout.rectTransform.anchorMin=Vector2.zero;blackout.rectTransform.anchorMax=Vector2.one;blackout.rectTransform.offsetMin=blackout.rectTransform.offsetMax=Vector2.zero;
            blackout.transform.SetAsFirstSibling();
            BuildSceneLayer(root.transform);
            modal=Image(canvasRoot,"Modal",new Vector2(390,-95),new Vector2(1140,880),panel).rectTransform;
            puzzles=gameObject.AddComponent<PuzzleScreens>();puzzles.Init(game,canvasRoot);
            Rebuild();
        }
        void MarkDirty() { dirty=true; }
        // After the scenes have moved the camera in this frame, so that a cut never shows one frame of what is behind it.
        void LateUpdate() { if(game==null||blackout==null) return; blackout.color=new Color(0,0,0,game.Fade); DrawSceneLayer(); }
        // What StoryScenes lays over the picture: eyelids, the sight closing in, the opening words and how to skip.
        void BuildSceneLayer(Transform root)
        {
            tunnelSoft=Round(d=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(.2f,1,d))); holeSoft=Round(d=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(.62f,.97f,d)));
            tunnel=Raw(root,"Tunnel sight",Vector2.zero,Vector2.zero,tunnelSoft); Stretch(tunnel.rectTransform,Vector2.zero,Vector2.one);
            eyeHole=Raw(root,"Eye opening",Vector2.zero,Vector2.zero,holeSoft); eyeHole.color=Color.black; lidAbove=Image(root,"Upper lid",Vector2.zero,Vector2.zero,Color.black); lidBelow=Image(root,"Lower lid",Vector2.zero,Vector2.zero,Color.black);
            lidAbove.raycastTarget=lidBelow.raycastTarget=false;
            for(int i=0;i<4;i++) new Component[]{tunnel,eyeHole,lidAbove,lidBelow}[i].transform.SetSiblingIndex(1+i);   // over the blackout, under every word
            card=Thai(canvasRoot,"Opening words",new Vector2(260,-430),new Vector2(1400,220),40,TextAnchor.MiddleCenter,""); card.lineSpacing=1.25f;
            skip=Thai(canvasRoot,"Skip",new Vector2(1440,-1005),new Vector2(440,46),24,TextAnchor.MiddleRight,"Space  ข้าม"); skip.color=new Color(.86f,.88f,.84f,.45f);
        }
        static Texture2D Round(System.Func<float,float> alpha,bool solidEdge=true)
        {
            const int n=128; var t=new Texture2D(n,n,TextureFormat.RGBA32,false){wrapMode=TextureWrapMode.Clamp,name="Soft round"}; var p=new Color32[n*n];
            for(int y=0;y<n;y++) for(int x=0;x<n;x++) { float d=new Vector2((x+.5f)/n*2-1,(y+.5f)/n*2-1).magnitude; p[y*n+x]=new Color(1,1,1,solidEdge&&(x==0||y==0||x==n-1||y==n-1)?1:alpha(d)); }
            t.SetPixels32(p); t.Apply(); return t;
        }
        static void Stretch(RectTransform r,Vector2 from,Vector2 to) { r.anchorMin=from; r.anchorMax=to; r.offsetMin=r.offsetMax=Vector2.zero; }
        void DrawSceneLayer()
        {
            var scene=game.Scenes; bool on=scene!=null&&game.Cinematic; float lids=on?scene.Lids:0, close=on?scene.Tunnel:0;
            tunnel.enabled=close>.01f; if(close>.01f) { float s=Mathf.Lerp(.75f,2.7f,close); tunnel.uvRect=new Rect(.5f-s*.5f,.5f-s*.5f,s,s); tunnel.color=new Color(.012f,0,0,Mathf.Clamp01(close*2.2f)); }
            // The opening between the lids is a wide lens shape; above and below it there is only lid.
            bool blinking=lids>.01f; eyeHole.enabled=lidAbove.enabled=lidBelow.enabled=blinking;
            if(blinking)
            {
                float half=Mathf.Lerp(.95f,0,Mathf.Clamp01(lids)), mid=.5f-.05f*lids;
                Stretch(eyeHole.rectTransform,new Vector2(-.45f,mid-half),new Vector2(1.45f,mid+half)); Stretch(lidAbove.rectTransform,new Vector2(0,mid+half),new Vector2(1,Mathf.Max(1,mid+half))); Stretch(lidBelow.rectTransform,new Vector2(0,Mathf.Min(0,mid-half)),new Vector2(1,mid-half));
            }
            card.text=on?scene.Card:""; card.color=new Color(ink.r,ink.g,ink.b,on?scene.CardAlpha:0); skip.enabled=on&&scene.CanSkip;
        }
        void Update()
        {
            if(game==null||canvasRoot==null) return;
            if(shown!=game.CurrentScreen||dirty) Rebuild();
            if(game.CurrentScreen==CampaignDirector.Screen.Phone&&game.CanSendHelp&&Keyboard.current!=null&&Keyboard.current.eKey.wasPressedThisFrame) { game.audioDirector.PlayUI("click"); game.SendHelp(); }
            // The key that picked the paper up must not open the description in the same press.
            if(Inspecting&&Time.frameCount>inspectOpened&&Keyboard.current!=null)
            {
                if(Keyboard.current.eKey.wasPressedThisFrame||Keyboard.current.tabKey.wasPressedThisFrame) ToggleDescription();
                else if(Keyboard.current.qKey.wasPressedThisFrame) { game.audioDirector.PlayUI("click"); game.ClosePanel(); }
            }
            bool playing=game.CurrentScreen==CampaignDirector.Screen.Game;
            objective.gameObject.SetActive(playing); prompt.gameObject.SetActive(playing);
            reticle.gameObject.SetActive(playing);
            notice.gameObject.SetActive(playing||game.CurrentScreen==CampaignDirector.Screen.Title);
            notice.rectTransform.anchoredPosition=new Vector2(440,playing?-140:-985);
            controls.gameObject.SetActive(playing); bool ears=playing||game.CurrentScreen==CampaignDirector.Screen.Pause; mic.gameObject.SetActive(ears); micBack.gameObject.SetActive(ears&&game.microphone.Enabled); DrawMark(playing);
            objective.text="FLOOR "+game.CurrentFloor+"  /  "+game.Objective;
            prompt.text=game.player.Prompt;
            notice.text=game.Notice;
            subtitle.text=game.Subtitles&&!Inspecting&&!PhoneInHand?game.Subtitle:"";   // never half hidden behind a paper
            var ear=game.microphone; mic.text=ear.Status; mic.color=ear.Loud?accent:new Color(ink.r,ink.g,ink.b,.75f);
            if(ear.Enabled) { micBar.rectTransform.sizeDelta=new Vector2(260*Loudness(ear.Level),8); micBar.color=ear.Loud?accent:ink; micLine.rectTransform.anchoredPosition=new Vector2(260*Loudness(ear.Threshold),4); }
        }
        // Loudness the way ears feel it: a whisper already moves the bar, a shout fills it.
        static float Loudness(float rms) => Mathf.InverseLerp(-60,-8,20*Mathf.Log10(Mathf.Max(rms,1e-5f)));
        void DrawMark(bool playing)
        {
            var target=playing?game.player.Target:null; markShown=Mathf.MoveTowards(markShown,target!=null?1:0,Time.unscaledDeltaTime*9); mark.enabled=markShown>.01f&&playing; if(!mark.enabled) { markShown=0; return; }
            mark.color=new Color(ink.r,ink.g,ink.b,markShown*.9f); if(target==null) return;
            var v=game.player.view.WorldToViewportPoint(game.player.TargetPoint); var size=((RectTransform)canvasRoot.parent).rect.size; var at=v.z>0?new Vector2((v.x-.5f)*size.x,(v.y-.5f)*size.y):Vector2.zero;
            if(!target.Small) at=Vector2.zero;   // a door or a desk: the ring stays in the middle
            mark.rectTransform.anchoredPosition=new Vector2(960,-540)+at; mark.rectTransform.sizeDelta=Vector2.one*Mathf.Lerp(54,target.Small?34:26,markShown);
        }
        void Rebuild()
        {
            dirty=false; shown=game.CurrentScreen;
            if(!Inspecting) describing=false;
            if(!Inspecting&&!PhoneInHand&&inspector!=null) inspector.Close();
            for(int i=modal.childCount-1;i>=0;i--) Destroy(modal.GetChild(i).gameObject);
            // The lock and the server rack are close-up pictures with their own controls (PuzzleScreens).
            bool closeUp=shown==CampaignDirector.Screen.Lock||shown==CampaignDirector.Screen.Puzzle;
            if(closeUp) puzzles.Open(shown); else puzzles.Close();
            bool open=!closeUp&&shown!=CampaignDirector.Screen.Game&&!game.Cinematic;
            modal.gameObject.SetActive(open); if(!open) return;
            var modalImage=modal.GetComponent<Image>();
            // Reading a sheet and looking at the phone are pictures, not text boxes: the printed paper itself, the phone in hand.
            if(shown==CampaignDirector.Screen.Phone||(shown==CampaignDirector.Screen.Note&&(game.NoteImage!=null||game.NoteModel!=null)))
            {
                modal.anchoredPosition=Vector2.zero;modal.sizeDelta=new Vector2(1920,1080);modalImage.color=new Color(0,0,0,.84f);
                if(shown==CampaignDirector.Screen.Phone) PhoneView(); else if(Inspecting) InspectView(); else NoteView();
                return;
            }
            modalImage.color=panel;
            modal.anchoredPosition=new Vector2(390,shown==CampaignDirector.Screen.Pause?-35:-95);modal.sizeDelta=new Vector2(1140,shown==CampaignDirector.Screen.Pause?1010:880);
            string heading=shown==CampaignDirector.Screen.Title?"AFTER HOURS":shown==CampaignDirector.Screen.Dead?"YOU WERE FOUND":shown==CampaignDirector.Screen.Credits?"AFTER HOURS":shown.ToString().ToUpperInvariant();
            Text(modal,"Heading",new Vector2(60,-35),new Vector2(1020,70),42,TextAnchor.MiddleLeft).text=heading;
            Image(modal,"Accent",new Vector2(60,-110),new Vector2(1020,3),accent);
            switch(shown)
            {
                case CampaignDirector.Screen.Title:
                    Paragraph("00:17. The university should be empty.\nFind a connection. Stay out of sight. Keep quiet.\n\nA fictional story in a building inspired by a Thai university.\nContains sudden sounds and a scripted fatal ending.\nReduced flashing is enabled by default. With the microphone on, he hears your real voice.",140,250);
                    Button("NEW GAME",420,()=>game.BeginNew());
                    var c=Button("CONTINUE FROM CHECKPOINT",485,()=>game.Continue()); c.interactable=game.HasCheckpoint;
                    Button("MICROPHONE: "+(game.microphone.Wanted?"ON":"OFF"),550,()=>{game.microphone.Toggle();dirty=true;});
                    Button("QUIT",615,()=>game.Quit());
                    break;
                case CampaignDirector.Screen.Pause:
                    Paragraph("The game is paused. Microphone audio is processed locally.\nHold V during gameplay to simulate a sustained loud sound.",135,100);
                    Button("RESUME",240,()=>game.ClosePanel());
                    Button("MICROPHONE: "+(game.microphone.Wanted?"ON":"OFF"),305,()=>{game.microphone.Toggle();dirty=true;});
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
                case CampaignDirector.Screen.Inventory:
                    string inventory="ITEMS\n";
                    foreach(var item in game.Inventory) inventory+="  - "+item.Replace('_',' ')+"\n";
                    inventory+="\nCOLLECTED DOCUMENTS";
                    Paragraph(inventory,140,210);
                    // Up to ten things in two columns, so the list never runs into the CLOSE button.
                    int listed=0;
                    if(game.documents!=null) foreach(var document in game.documents)
                    {
                        var entry=document;
                        if(entry==null||!game.Collected.Contains(entry.id)) continue;
                        var b=Button(entry.id,385+(listed/2)*62,()=>game.OpenJournal(entry));
                        var r=(RectTransform)b.transform;r.sizeDelta=new Vector2(500,52);r.anchoredPosition=new Vector2(60+(listed%2)*520,r.anchoredPosition.y);
                        Destroy(b.transform.GetChild(0).gameObject);Thai(b.transform,"Title",new Vector2(18,0),new Vector2(470,52),24,TextAnchor.MiddleLeft,entry.title);listed++;
                    }
                    Button("CLOSE  [ESC]",755,()=>game.ClosePanel()); break;
                case CampaignDirector.Screen.Dead:
                    Paragraph("You made too much noise, or he saw where you hid.\nBreak line of sight before hiding.\n\n"+(game.HasCheckpoint?"Your last safe checkpoint is available.":"No checkpoint is available. Start a new run."),160,250);
                    var retry=Button("RETRY CHECKPOINT  [R]",500,()=>game.RestartCheckpoint());retry.interactable=game.HasCheckpoint;
                    Button("NEW GAME",575,()=>game.NewRun());Button("TITLE",650,()=>game.ToTitle()); break;
                case CampaignDirector.Screen.Credits:
                    Paragraph("You were never safe.\n\nCreated by Chatchawal Labkim\nAFTER HOURS — prototype campaign\n\nAll characters, accidents and supernatural events are fictional.\nSounds: free CC0 recordings (see the audio credits).\nWalking motion: mocap.cs.cmu.edu, created with funding from NSF EIA-0196217.\n\nThank you for playing.",150,480);
                    Button("PLAY AGAIN",675,()=>game.NewRun()); Button("TITLE",750,()=>game.ToTitle()); break;
            }
        }
        public void ToggleDescription() { describing=!describing; game.audioDirector.PlayUI("click"); dirty=true; }
        // The thing itself, held up and turned with the mouse (DocumentInspector draws it). Its description takes the whole screen:
        // the thing goes away, and what it says is told in Thai on a dark page.
        void InspectView()
        {
            if(inspector==null) inspector=gameObject.AddComponent<DocumentInspector>();
            if(!inspector.IsOpen) inspectOpened=Time.frameCount;
            inspector.Open(game.NoteModel); inspector.enabled=!describing;
            float x=1840;
            if(describing)
            {
                modal.GetComponent<Image>().color=new Color(.022f,.036f,.031f,1);
                Thai(modal,"Title",new Vector2(160,-96),new Vector2(1600,80),50,TextAnchor.MiddleCenter,game.NoteTitle,true);
                Image(modal,"Title rule",new Vector2(880,-196),new Vector2(160,2),new Color(.55f,.62f,.56f,.7f));
                var text=Thai(modal,"Description",new Vector2(190,-262),new Vector2(1540,660),34,TextAnchor.UpperLeft,""); text.lineSpacing=1.12f; text.text=Wrapped(text,game.NoteBody,1540);
            }
            else
            {
                modal.GetComponent<Image>().color=new Color(0,0,0,.9f);
                Raw(modal,"Held document",Vector2.zero,new Vector2(1920,1080),inspector.View);
            }
            Image(modal,"Hint rule",new Vector2(80,-984),new Vector2(1760,1),new Color(1,1,1,.14f));
            Hint(80,"Esc","วางกลับ",()=>game.ClosePanel());
            if(describing) x=HintLeftOf(x,"E","ดูของชิ้นนี้",ToggleDescriptionQuietly);
            else { x=HintLeftOf(x,"E","คำอธิบาย",ToggleDescriptionQuietly); TurnHints(x); }
        }
        void TurnHints(float x)
        {
            x=HintLeftOf(x,"ล้อเมาส์","เข้าใกล้"); x=HintLeftOf(x,"R","จับให้ตรง",()=>inspector.ResetView()); x=HintLeftOf(x,"F","พลิกด้านหลัง",()=>inspector.Flip()); HintLeftOf(x,"W A S D","หมุน หรือลากเมาส์");
        }
        // A key cap and what it does; a click on it does the same.
        float Hint(float x,string key,string what,UnityEngine.Events.UnityAction act=null)
        {
            const float y=1003; float cap=Mathf.Max(44,Width(key,24,thaiBold)+26), w=cap+14+Width(what,26,thai);
            var hit=Image(modal,"Hint "+key,new Vector2(x,-y),new Vector2(w,46),Color.clear); hit.raycastTarget=act!=null;
            if(act!=null) { var b=hit.gameObject.AddComponent<Button>(); b.transition=Selectable.Transition.None; b.onClick.AddListener(()=>{game.audioDirector.PlayUI("click");act();}); }
            Image(hit.transform,"Key edge",new Vector2(0,-1),new Vector2(cap,44),new Color(.62f,.66f,.62f)).raycastTarget=false; Image(hit.transform,"Key",new Vector2(2,-3),new Vector2(cap-4,38),new Color(.07f,.09f,.085f)).raycastTarget=false;
            Thai(hit.transform,"Key name",new Vector2(0,0),new Vector2(cap,44),24,TextAnchor.MiddleCenter,key,true);
            Thai(hit.transform,"What",new Vector2(cap+14,0),new Vector2(w-cap-14,46),26,TextAnchor.MiddleLeft,what); return w;
        }
        // Ends at x; returns where the next one to the left ends.
        float HintLeftOf(float x,string key,string what,UnityEngine.Events.UnityAction act=null)
        {
            float w=Mathf.Max(44,Width(key,24,thaiBold)+26)+14+Width(what,26,thai); Hint(x-w,key,what,act); return x-w-44;
        }
        readonly TextGenerator ruler=new TextGenerator();
        float Width(string s,int size,Font f) => ruler.GetPreferredWidth(s,new TextGenerationSettings{font=f,fontSize=size,scaleFactor=1,lineSpacing=1,horizontalOverflow=HorizontalWrapMode.Overflow,verticalOverflow=VerticalWrapMode.Overflow,generationExtents=Vector2.zero,color=Color.white});
        // Breaks a description into lines at spaces and at "|" (a place between two Thai words, never shown).
        string Wrapped(Text t,string body,float width)
        {
            var page=new System.Text.StringBuilder();
            foreach(var paragraph in body.Split('\n'))
            {
                string line="",piece="";
                for(int i=0;i<=paragraph.Length;i++)
                {
                    bool end=i==paragraph.Length; if(!end&&paragraph[i]!=' '&&paragraph[i]!='|') { piece+=paragraph[i]; continue; }
                    if(line!=""&&Width((line+piece).TrimEnd(),t.fontSize,t.font)>width) { page.Append(line.TrimEnd()).Append('\n'); line=""; }
                    line+=piece+(!end&&paragraph[i]==' '?" ":""); piece="";
                }
                page.Append(line.TrimEnd()).Append('\n');
            }
            return page.ToString().TrimEnd('\n');
        }
        ThaiText Thai(Transform parent,string name,Vector2 pos,Vector2 size,int fontSize,TextAnchor align,string words,bool heavy=false)
        {
            var r=Rect(parent,name,pos,size); var t=r.gameObject.AddComponent<ThaiText>(); t.font=heavy?thaiBold:thai; t.fontSize=fontSize; t.color=ink; t.alignment=align; t.raycastTarget=false; t.supportRichText=false;
            t.horizontalOverflow=HorizontalWrapMode.Overflow; t.verticalOverflow=VerticalWrapMode.Overflow; t.text=words; return t;
        }
        void ToggleDescriptionQuietly() { describing=!describing; dirty=true; }  // the button already clicked
        // The sheet itself, large on the left with a drop shadow and a slight tilt as if held; the English transcript beside it.
        void NoteView()
        {
            var tex=game.NoteImage; float aspect=(float)tex.width/tex.height, maxH=980, maxW=1060, ih=maxH, iw=ih*aspect;
            if(iw>maxW){iw=maxW;ih=iw/aspect;}
            float x=80, y=50+(maxH-ih)/2;
            var shadow=Image(modal,"Paper shadow",new Vector2(x+14,-y-14),new Vector2(iw,ih),new Color(0,0,0,.55f));shadow.rectTransform.localRotation=Quaternion.Euler(0,0,-.8f);
            var paper=Raw(modal,"Paper",new Vector2(x,-y),new Vector2(iw,ih),tex);paper.rectTransform.localRotation=Quaternion.Euler(0,0,-.8f);
            float cx=x+iw+70, cw=1920-cx-80;
            var title=Text(modal,"Title",new Vector2(cx,-70),new Vector2(cw,90),32,TextAnchor.UpperLeft);title.text=game.NoteTitle;
            Image(modal,"Accent",new Vector2(cx,-165),new Vector2(cw,3),accent);
            var label=Text(modal,"Transcript label",new Vector2(cx,-180),new Vector2(cw,30),17,TextAnchor.UpperLeft);label.text="TRANSCRIPT";label.color=new Color(.55f,.57f,.55f);
            var text=Text(modal,"Transcript",new Vector2(cx,-215),new Vector2(cw,700),cw<520?18:21,TextAnchor.UpperLeft);text.text=game.NoteBody;
            Place(Button("CLOSE  [ESC]",0,()=>game.ClosePanel()),cx,960,cw);
        }
        // The phone and nothing else: the handset in the hand while there is no signal; once the network is back, its messages app.
        // Whatever the phone has to say it says on its own screen.
        void PhoneView()
        {
            var tex=game.phoneWallpaper; float sh=900, sw=tex!=null?sh*tex.width/tex.height:sh*.466f, px=960-sw/2, py=50; sendButton=null;
            modal.GetComponent<Image>().color=new Color(0,0,0,.9f);
            Image(modal,"Hint rule",new Vector2(80,-984),new Vector2(1760,1),new Color(1,1,1,.14f)); Hint(80,"Q","เก็บโทรศัพท์",()=>game.ClosePanel());
            if(PhoneInHand)
            {
                if(inspector==null) inspector=gameObject.AddComponent<DocumentInspector>();
                inspector.Open(game.phoneModel); inspector.enabled=true; Raw(modal,"Held phone",Vector2.zero,new Vector2(1920,1080),inspector.View); TurnHints(1840); return;
            }
            Image(modal,"Phone body",new Vector2(px-18,-py+18),new Vector2(sw+36,sh+36),new Color(.035f,.035f,.04f));
            Image(modal,"Phone bezel",new Vector2(px-4,-py+4),new Vector2(sw+8,sh+8),new Color(.01f,.01f,.012f));
            if(tex!=null) Raw(modal,"Lock screen",new Vector2(px,-py),new Vector2(sw,sh),tex); else Image(modal,"Lock screen",new Vector2(px,-py),new Vector2(sw,sh),new Color(.06f,.07f,.1f));
            float top=sh*.40f, low=py+sh; var grey=new Color(.6f,.62f,.66f);
            Image(modal,"Messages",new Vector2(px,-py-top),new Vector2(sw,sh-top),new Color(.05f,.06f,.08f,.98f));
            Thai(modal,"Messages header",new Vector2(px+24,-py-top-12),new Vector2(sw-48,44),24,TextAnchor.MiddleLeft,"ข้อความ",true); var wifi=Thai(modal,"Wi-Fi",new Vector2(px+24,-py-top-12),new Vector2(sw-48,44),18,TextAnchor.MiddleRight,"CAMPUS-WIFI"); wifi.color=new Color(.55f,.85f,.6f);
            Image(modal,"Header rule",new Vector2(px,-py-top-62),new Vector2(sw,1),new Color(1,1,1,.12f));
            float by=py+top+86;
            if(game.Stage>=CampaignStage.Escape)
            {
                by=Bubble("ช่วยด้วย ติดอยู่ในตึกวิศวะไฟฟ้า\nมีคนตามเราอยู่",px,sw,by,true);
                var seen=Thai(modal,"Delivered",new Vector2(px+22,-by+4),new Vector2(sw-44,26),17,TextAnchor.MiddleRight,"ส่งแล้ว"); seen.color=grey;
                Bubble("กำลังไปรับ\nรอที่ทางออกฝั่งตะวันออก ชั้น 2",px,sw,by+40,false); return;
            }
            var state=Thai(modal,"State",new Vector2(px+24,-by),new Vector2(sw-48,100),21,TextAnchor.UpperLeft,game.CanSendHelp?"ยังไม่มีใครรู้ว่าคุณอยู่ที่นี่":game.GhostActive?"เขายังอยู่แถวนี้ หนีให้พ้นก่อน":"ต้องหนีให้พ้นเขาก่อน"); state.color=grey;
            var draft=Image(modal,"SEND HELP MESSAGE",new Vector2(px+20,-low+116),new Vector2(sw-40,88),game.CanSendHelp?new Color(.16f,.42f,.86f):new Color(.16f,.18f,.22f)); sendButton=draft.gameObject.AddComponent<Button>(); sendButton.targetGraphic=draft; sendButton.interactable=game.CanSendHelp;
            sendButton.onClick.AddListener(()=>{game.audioDirector.PlayUI("click");game.SendHelp();}); var line=Thai(draft.transform,"Draft",new Vector2(18,0),new Vector2(sw-76,88),23,TextAnchor.MiddleCenter,"ส่งข้อความขอความช่วยเหลือ",true); line.color=game.CanSendHelp?Color.white:grey;
            if(game.CanSendHelp) HintLeftOf(1840,"E","ส่งข้อความ",()=>game.SendHelp());
        }
        float Bubble(string message,float px,float sw,float y,bool mine)
        {
            int lines=message.Split('\n').Length; float wide=0; foreach(var l in message.Split('\n')) wide=Mathf.Max(wide,Width(l,21,thai)); float w=wide+34, h=lines*32+20, x=mine?px+sw-w-16:px+16;
            Image(modal,"Bubble",new Vector2(x,-y),new Vector2(w,h),mine?new Color(.16f,.42f,.86f):new Color(.2f,.22f,.26f));
            Thai(modal,"Bubble text",new Vector2(x+17,-y),new Vector2(w-30,h),21,TextAnchor.MiddleLeft,message).color=Color.white;
            return y+h+6;
        }
        void Place(Button b,float x,float y,float w)
        {
            var r=(RectTransform)b.transform;r.anchoredPosition=new Vector2(x,-y);r.sizeDelta=new Vector2(w,52);
            ((RectTransform)b.transform.GetChild(0)).sizeDelta=new Vector2(w-36,52);
        }
        RawImage Raw(Transform parent,string name,Vector2 pos,Vector2 size,Texture texture)
        {
            var r=Rect(parent,name,pos,size); var image=r.gameObject.AddComponent<RawImage>(); image.texture=texture; image.raycastTarget=false; return image;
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
        void OnDestroy() { if(game!=null)game.UIChanged-=MarkDirty; Destroy(holeSoft); Destroy(tunnelSoft); Destroy(dotSoft); Destroy(ringSoft); }
    }
}
