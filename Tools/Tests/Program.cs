using System;
using System.Collections.Generic;
using System.Text.Json;
using AfterHours;
namespace UnityEngine
{
 public class ScriptableObject { }
 [AttributeUsage(AttributeTargets.Field)] public class TextAreaAttribute:Attribute { }
 [AttributeUsage(AttributeTargets.Class)] public class CreateAssetMenuAttribute:Attribute { public string menuName; }
}
public static class Program
{
 static int checks;
 static void Assert(bool ok,string message){checks++;if(!ok)throw new Exception(message);}
 static CampaignSave Save(int stage=0,int floor=2) { return new CampaignSave{stage=stage,floor=floor,x=-30,y=floor==2?.05f:floor==3?3.65f:10.85f,z=-18,items=stage==0?Array.Empty<string>():stage<4?new[]{"phone"}:stage<6?new[]{"phone","office_key"}:new[]{"phone","office_key","floor3_key"},network=stage>=8,chaseSurvived=stage>=9}; }
 static CampaignSave Clone(CampaignSave s){return JsonSerializer.Deserialize<CampaignSave>(JsonSerializer.Serialize(s,new JsonSerializerOptions{IncludeFields=true}),new JsonSerializerOptions{IncludeFields=true});}
 public static void Main()
 {
  foreach(bool note in new[]{false,true})foreach(bool collected in new[]{false,true})
   Assert(CampaignRules.CanFindProfessorKey(note,collected)==(note&&!collected),"office key note gate, including repeat collection");
  foreach (CampaignStage stage in Enum.GetValues(typeof(CampaignStage)))
   foreach (bool online in new[]{false,true})
    foreach (bool escaped in new[]{false,true})
     foreach (bool active in new[]{false,true})
      Assert((CampaignRules.HelpMessageGate(stage,online,escaped,active)==CampaignRules.MessageGate.Ready)
       ==(stage==CampaignStage.SendHelp && online && escaped && !active),"help send gating");
  foreach (var stage in new[]{CampaignStage.SendHelp,CampaignStage.Escape})
   foreach(bool escaped in new[]{false,true})
   {
    var saved=Save((int)stage,3); saved.chaseSurvived=escaped;
    var restored=Clone(saved);
    Assert(CampaignRules.SaveValid(restored)==(stage==CampaignStage.SendHelp||escaped),"escape checkpoint validation");
    var gate=CampaignRules.HelpMessageGate((CampaignStage)restored.stage,restored.network,restored.chaseSurvived,false);
    Assert(gate==(stage==CampaignStage.Escape?CampaignRules.MessageGate.Sent:escaped?CampaignRules.MessageGate.Ready:CampaignRules.MessageGate.EscapePending),"phone checkpoint state");
   }
  int keyScenario=0;
  foreach(var ledger in new[]{Array.Empty<string>(),new[]{"research_notice"},new[]{"research_notice","professor_key_discovered"},new[]{"research_notice","professor_key_discovered","office_key"}})
  {
   var keySave=Save(ledger.Length==3?4:3,5);keySave.collected=ledger;
   var restored=Clone(keySave);var flags=new HashSet<string>(restored.collected);
   Assert(CampaignRules.SaveValid(restored),"key discovery checkpoint remains valid");
   Assert(CampaignRules.CanFindProfessorKey(flags.Contains("research_notice"),flags.Contains("office_key"))==new[]{false,true,true,false}[keyScenario++],"key gate survives checkpoint round trip");
   Assert(flags.Contains("professor_key_discovered")==Array.Exists(ledger,s=>s=="professor_key_discovered"),"discovery flag survives checkpoint round trip");
   Assert(Array.Exists(restored.items,s=>s=="office_key")==flags.Contains("office_key"),"collected professor key remains in inventory after load");
  }
  int solutions=0;
  for(int a=0;a<3;a++)for(int b=0;b<3;b++)for(int c=0;c<3;c++)foreach(bool power in new[]{false,true})
  { bool valid=CampaignRules.NetworkValid(power,new[]{a,b,c});Assert(valid==(power&&a==2&&b==0&&c==1),"patch-panel combination");if(valid)solutions++; }
  Assert(solutions==1,"puzzle must have exactly one solution");Assert(!CampaignRules.NetworkValid(true,null),"null patch panel");Assert(!CampaignRules.NetworkValid(true,new[]{2,0}),"short patch panel");
  for(int stage=0;stage<=10;stage++)foreach(bool key in new[]{false,true})foreach(int floor in new[]{1,2,3,4,5,6})
  { bool expected=floor==2||(floor==5&&stage>=1)||(floor==3&&key&&stage>=6);Assert(CampaignRules.CanEnterFloor(floor,(CampaignStage)stage,key)==expected,"floor gate"); }
  foreach(int stage in new[]{0,1,2,3,4,6,7,8,9})foreach(int floor in new[]{2,3,5})
  {var s=Save(stage,floor);bool expected=floor!=3||stage>=7;Assert(CampaignRules.SaveValid(s)==expected,"checkpoint stage/floor "+stage+"/"+floor);Assert(CampaignRules.SaveValid(Clone(s))==expected,"checkpoint round trip");}
  var initial=Save();Assert(CampaignRules.SaveValid(initial),"initial save");
  var corrupt=Clone(initial);corrupt.x=float.NaN;Assert(!CampaignRules.SaveValid(corrupt),"NaN position");
  corrupt=Clone(initial);corrupt.y=float.PositiveInfinity;Assert(!CampaignRules.SaveValid(corrupt),"infinite position");
  corrupt=Clone(initial);corrupt.z=-99;Assert(!CampaignRules.SaveValid(corrupt),"outside bounds");
  corrupt=Clone(initial);corrupt.floor=4;Assert(!CampaignRules.SaveValid(corrupt),"missing floor");
  corrupt=Clone(initial);corrupt.version=999;Assert(!CampaignRules.SaveValid(corrupt),"future save version");
  corrupt=Save(5);Assert(!CampaignRules.SaveValid(corrupt),"mid-encounter save rejected");
  corrupt=Save(9);corrupt.chaseSurvived=false;Assert(!CampaignRules.SaveValid(corrupt),"ending gate");
  corrupt=Save(8);corrupt.network=false;Assert(!CampaignRules.SaveValid(corrupt),"network gate");
  corrupt=Save(6);corrupt.items=new[]{"phone","office_key"};Assert(!CampaignRules.SaveValid(corrupt),"missing key");
  corrupt=Clone(initial);corrupt.items=new string[]{null};Assert(!CampaignRules.SaveValid(corrupt),"corrupt item");
  var floors=BuildingLayout.DefaultFloors();Assert(floors.Length==3,"three playable floors");
  foreach(var f in floors)
  {
    int open=0;var ids=new HashSet<string>();foreach(var room in f.rooms)
    {
      Assert(ids.Add(room.id),"unique room id");Assert(room.rightPixel>room.leftPixel&&room.bottomPixel>room.topPixel,"positive room dimensions");
      if(room.accessible)open++;
      foreach(var d in room.doors)Assert(d.side==DoorPlacement.Side.South?d.pixel>room.leftPixel&&d.pixel<room.rightPixel:d.pixel>room.topPixel&&d.pixel<room.bottomPixel,"door lies on named room edge: "+room.id);
      if(room.id=="men"||room.id=="women"||room.id=="east_hall"||room.id=="small_office")Assert(!room.accessible,"scope-locked room");
      if(room.id=="large_office")Assert(room.accessible==(f.floor==5),"office access from prompt");
    }
    Assert(open==3,"three accessible rooms on floor "+f.floor);
    // Layout v2: the wing is one continuous row of rooms (no recesses), each classroom seats 40 (>=80 m2).
    var wing=new List<RoomPlacement>();foreach(var room in f.rooms)if(room.InWing)wing.Add(room);
    wing.Sort((a,b)=>a.West.CompareTo(b.West));
    Assert(Math.Abs(wing[0].West+51)<.01f&&Math.Abs(wing[wing.Count-1].East-51)<.01f,"wing spans the building F"+f.floor);
    for(int i=1;i<wing.Count;i++)Assert(Math.Abs(wing[i].West-wing[i-1].East)<.01f,"rooms share a party wall F"+f.floor+" "+wing[i].id);
    foreach(var room in wing){if(room.id.StartsWith("class_"))Assert((room.East-room.West)*(room.North-room.South)>=80,"classroom for 40 "+room.id);foreach(var d in room.doors)if(!d.passageOnly&&room.id!="server")Assert(d.side==DoorPlacement.Side.South,"wing doors open onto the corridor "+room.id);}
    if(f.floor==5)foreach(var room in f.rooms)if(room.id=="large_office")Assert((room.East-room.West)*(room.North-room.South)>=350,"large electrical department office");
  }
  Assert(Math.Abs(BuildingLayout.X(1530)-BuildingLayout.X(20)-102)<.001f,"102m longitudinal scale");
  Assert(Math.Abs(BuildingLayout.Y(5)-10.8f)<.001f,"floor5 elevation");Assert(Math.Abs(BuildingLayout.Y(3)-3.6f)<.001f,"floor3 elevation");
  foreach(bool power in new[]{false,true})for(int fault=0;fault<4;fault++)Assert(RecoveryRules.Diagnose(power,fault)==(power&&fault==1),"recovery diagnosis");
  int patchSolutions=0;for(int a=0;a<3;a++)for(int b=0;b<3;b++)for(int c=0;c<3;c++){bool ok=RecoveryRules.Links(new[]{a,b,c});Assert(ok==(a==2&&b==0&&c==1),"role-based patch validation");if(ok)patchSolutions++;}Assert(patchSolutions==1,"one complete topology");
  for(int segment=0;segment<3;segment++)for(int device=0;device<3;device++)foreach(bool isolated in new[]{false,true})Assert(RecoveryRules.Config(segment,device,isolated)==(segment==1&&device==1&&!isolated),"configuration reasoning");
  var progress=new RecoverySnapshot();Assert(RecoveryRules.Valid(progress),"fresh panel");progress.stage=2;Assert(!RecoveryRules.Valid(progress),"cannot skip diagnose and patch");progress.power=true;progress.fault=1;progress.ports=new[]{2,0,1};Assert(RecoveryRules.Valid(progress),"configuration stage requires valid earlier stages");progress.stage=3;Assert(!RecoveryRules.Valid(progress),"cannot skip config");progress.management=1;progress.device=1;progress.isolated=false;Assert(RecoveryRules.Valid(progress),"fully solved panel");
  var panelRoundTrip=JsonSerializer.Deserialize<RecoverySnapshot>(JsonSerializer.Serialize(progress,new JsonSerializerOptions{IncludeFields=true}),new JsonSerializerOptions{IncludeFields=true});Assert(RecoveryRules.Valid(panelRoundTrip),"panel checkpoint round trip");panelRoundTrip.ports=new[]{2,2,1};Assert(!RecoveryRules.Valid(panelRoundTrip),"duplicate port invalidates later stage");
  var unplugged=new RecoverySnapshot{stage=1,power=true,fault=1,ports=new[]{-1,0,1}}; Assert(RecoveryRules.Valid(unplugged),"disconnected lead may be saved"); Assert(!RecoveryRules.Links(unplugged.ports),"disconnected lead fails link test"); unplugged.stage=2; Assert(!RecoveryRules.Valid(unplugged),"cannot skip wiring with disconnected lead");
  Console.WriteLine("PASS: "+checks+" assertions (note-gated key/save flags, legacy regression, three-stage recovery dependencies, all patch/config combinations and checkpoint round trips).");
 }
}
