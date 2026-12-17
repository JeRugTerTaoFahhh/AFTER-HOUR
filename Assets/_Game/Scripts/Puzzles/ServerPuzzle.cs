using System;
using UnityEngine;
using UnityEngine.InputSystem;
namespace AfterHours
{
    public class ServerPuzzle:MonoBehaviour
    {
        public RecoverySnapshot Data=new RecoverySnapshot();
        public bool Power=>Data.power;
        public bool Solved=>Data.stage==3;
        public int[] Ports=>Data.ports;
        public int SelectedRow;
        public event Action ProgressChanged;
        public string Feedback{get;private set;}="Diagnose the fault using the local device status and the maintenance log.";
        public string Evidence => Data.stage == 0
            ? "00:12  Fan warning. Remote backup completed normally.\n00:17  Lab PCs still exchange files. Archive disk check passed. Phones still join campus Wi-Fi.\n00:18  The core receives local replies, but no replies from beyond the building. Which single fault explains these observations?"
            : Data.stage == 1
            ? "CABLE LOG\nR17 carries traffic outside the building. D12 feeds the lab desks. S04 serves the archive.\nPORT REGISTER\n" + string.Join("\n", RecoveryRules.PortNames)
            : "VERIFIED PORT REGISTER\n" + string.Join("\n", RecoveryRules.PortNames) + "\nManagement shares the lab desks' segment. The supervisor belongs to the core and ends in -17. For remote help, choose the policy that allows traffic to leave the building.";
        public string PortLabel(int row) => Ports[row] < 0 ? "UNPLUGGED" : RecoveryRules.PortNames[Ports[row]];
        public void TogglePower(){if(Solved)return;Data.power=!Data.power;Data.stage=0;Changed();}
        public void SelectFault(int value){if(Solved)return;Data.fault=value;Data.stage=0;Changed();}
        public void Cycle(int row){if(Solved||Data.stage!=1||row<0||row>2)return;Data.ports[row] = Data.ports[row] == 2 ? -1 : Data.ports[row] + 1; Feedback = Data.ports[row] < 0 ? "Cable disconnected." : "Cable seated. Test the links to check their destinations."; Changed();}
        public void CycleConfig(int row){if(Solved||Data.stage!=2)return;if(row==0)Data.management=(Data.management+1)%3;else if(row==1)Data.device=(Data.device+1)%3;else Data.isolated=!Data.isolated;Changed();}
        public bool Validate()
        {
            if(Solved)return true;
            if(Data.stage==0){if(!RecoveryRules.Diagnose(Data.power,Data.fault)){Feedback=Data.power?"The diagnosis does not explain which links failed. Compare local traffic against uplink status.":"Enable backup power before running diagnostics.";Changed();return false;}Data.stage=1;Feedback="Fault isolated. Repatch the three leads using the cable log and port register.";}
            else if(Data.stage==1){if(!RecoveryRules.Links(Ports)){Feedback="End-to-end link roles do not match. Trace each cable purpose to its destination; every port is dedicated.";Changed();return false;}Data.stage=2;Feedback="Physical links stable. Restore management segment, supervisor identity and routing policy.";}
            else{if(!RecoveryRules.Config(Data.management,Data.device,Data.isolated)){Feedback="Physical links pass, configuration fails. Compare management with the workstation bank and read the supervisor/routing note.";Changed();return false;}Data.stage=3;Feedback="NETWORK RESTORED. Wi-Fi available.";CampaignDirector.Instance.NetworkRestored();}
            Changed();return true;
        }
        public void Hint(){Data.hints=Mathf.Min(3,Data.hints+1);Feedback=Data.hints==1?"Separate the old fan warning from the new communication failure.":Data.hints==2?"A working local network with a dead perimeter feed points to an uplink problem. Cable tags describe functions, not matching numbers.":"Map perimeter to gateway, desks to workstation bank and files to storage. Management uses the workstation segment; the supervisor is CORE-17; isolation must be disabled.";Changed();}
        public void ResetPuzzle(){if(Solved)return;Data=new RecoverySnapshot();Feedback="Reset. Nothing is permanently damaged; inspect the evidence again.";Changed();}
        public void EditWiring(){if(Data.stage!=2)return;Data.stage=1;Changed();}
        public RecoverySnapshot Snapshot()=>new RecoverySnapshot{stage=Data.stage,fault=Data.fault,power=Data.power,management=Data.management,device=Data.device,isolated=Data.isolated,hints=Data.hints,ports=(int[])Data.ports.Clone()};
        public void Restore(bool solved,RecoverySnapshot saved=null){Data=RecoveryRules.Valid(saved)?saved:new RecoverySnapshot();if(solved)Data=new RecoverySnapshot{stage=3,fault=1,power=true,ports=new[]{2,0,1},management=1,device=1,isolated=false};Feedback=solved?"NETWORK RESTORED.":"Checkpoint panel state restored. Inspect the evidence.";ProgressChanged?.Invoke();}
        void Changed(){ProgressChanged?.Invoke();CampaignDirector.Instance?.SaveCheckpoint();}
        void Update()
        {
            var g=CampaignDirector.Instance;var k=Keyboard.current;if(g==null||g.CurrentScreen!=CampaignDirector.Screen.Puzzle||k==null)return;
            if(k.upArrowKey.wasPressedThisFrame)SelectedRow=(SelectedRow+2)%3;
            if(k.downArrowKey.wasPressedThisFrame)SelectedRow=(SelectedRow+1)%3;
            if(k.upArrowKey.wasPressedThisFrame||k.downArrowKey.wasPressedThisFrame)ProgressChanged?.Invoke();
            if(k.spaceKey.wasPressedThisFrame&&Data.stage==0)TogglePower();
            if(k.digit1Key.wasPressedThisFrame&&Data.stage==0)SelectFault(0);if(k.digit2Key.wasPressedThisFrame&&Data.stage==0)SelectFault(1);if(k.digit3Key.wasPressedThisFrame&&Data.stage==0)SelectFault(2);if(k.digit4Key.wasPressedThisFrame&&Data.stage==0)SelectFault(3);
            if(k.rightArrowKey.wasPressedThisFrame||k.leftArrowKey.wasPressedThisFrame){if(Data.stage==1)Cycle(SelectedRow);else if(Data.stage==2)CycleConfig(SelectedRow);}
            if(k.enterKey.wasPressedThisFrame)Validate();if(k.hKey.wasPressedThisFrame)Hint();if(k.rKey.wasPressedThisFrame)ResetPuzzle();
        }
    }
}
