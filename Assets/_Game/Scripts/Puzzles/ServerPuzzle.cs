using System;
using UnityEngine;
using UnityEngine.InputSystem;
namespace AfterHours
{
    // State and rules of the server repair: power and diagnosis, then the three leads, then the core settings.
    // PuzzleScreens draws it. Feedback is read on screen in Thai; keep line breaks by hand (ThaiText does not wrap).
    public class ServerPuzzle:MonoBehaviour
    {
        public RecoverySnapshot Data=new RecoverySnapshot();
        public bool Power=>Data.power;
        public bool Solved=>Data.stage==3;
        public int[] Ports=>Data.ports;
        public int SelectedRow;
        public event Action ProgressChanged;
        const string Start="ดูสถานะแต่ละอุปกรณ์ แล้วเลือกสาเหตุที่อธิบายได้ทุกบรรทัด";
        const string Wiring="เทียบทะเบียนสายกับป้ายเหนือช่อง แล้วเสียบให้ครบทั้งสามเส้น",Settings="ตั้งค่าแกนกลางตามบันทึกของผู้ดูแล";
        public string Feedback{get;private set;}=Start;
        static readonly string[] Leads={"R17","D12","S04"},PortIds={"P07","P11","P03"};
        public void TogglePower(){if(Solved)return;Data.power=!Data.power;Data.stage=0;Feedback=Start;Changed();}
        public void SelectFault(int value){if(Solved)return;Data.fault=value;Data.stage=0;Changed();}
        public void SelectLead(int row){if(Solved||Data.stage!=1||row<0||row>2)return;SelectedRow=row;Feedback="คลิกช่องที่จะเสียบ หรือคลิกป้ายสายเส้นอื่นเพื่อเปลี่ยน";ProgressChanged?.Invoke();}
        bool Taken(int port,int row){for(int i=0;i<3;i++)if(i!=row&&Data.ports[i]==port)return true;return false;}
        // Puts a lead in a port. A port holds one plug, so whatever was in it comes out; the same port again pulls the lead.
        public void Plug(int row,int port)
        {
            if(Solved||Data.stage!=1||row<0||row>2||port<0||port>2)return;
            if(Data.ports[row]==port){Data.ports[row]=-1;Feedback="ดึงสาย "+Leads[row]+" ออกจากช่อง "+PortIds[port]+" แล้ว";Changed();return;}
            int pulled=-1;for(int i=0;i<3;i++)if(i!=row&&Data.ports[i]==port){Data.ports[i]=-1;pulled=i;}
            Data.ports[row]=port;SelectedRow=row;
            Feedback="เสียบสาย "+Leads[row]+" เข้าช่อง "+PortIds[port]+" แล้ว"+(pulled>=0?"   สาย "+Leads[pulled]+" หลุดออกมา":"");Changed();
        }
        // Keyboard: the next free port, then unplugged.
        public void Cycle(int row)
        {
            if(Solved||Data.stage!=1||row<0||row>2)return;
            int port=Data.ports[row];do port=port==2?-1:port+1;while(port>=0&&Taken(port,row));
            Data.ports[row]=port;SelectedRow=row;Feedback=port<0?"ดึงสาย "+Leads[row]+" ออกแล้ว":"เสียบสาย "+Leads[row]+" เข้าช่อง "+PortIds[port]+" แล้ว";Changed();
        }
        public void CycleConfig(int row){if(Solved||Data.stage!=2)return;if(row==0)Data.management=(Data.management+1)%3;else if(row==1)Data.device=(Data.device+1)%3;else Data.isolated=!Data.isolated;Changed();}
        public bool Validate()
        {
            if(Solved)return true;
            if(Data.stage==0)
            {
                if(!RecoveryRules.Diagnose(Data.power,Data.fault)){Feedback=!Data.power?"ต้องเปิดเครื่องสำรองไฟก่อน":Data.fault<0?"ยังไม่ได้เลือกสาเหตุ":"สาเหตุนี้ยังอธิบายไม่ได้ครบทุกบรรทัด\nเทียบดูว่าอะไรในอาคารยังทำงาน และอะไรที่เงียบไป";Changed();return false;}
                Data.stage=1;Feedback="ใช่ สายหลุดจริง เสียบสายทั้งสามเส้นกลับให้ถูกช่อง\nเทียบทะเบียนสายกับป้ายเหนือช่อง";
            }
            else if(Data.stage==1)
            {
                if(!RecoveryRules.Links(Ports)){Feedback=Array.IndexOf(Ports,-1)>=0?"ยังมีสายที่ไม่ได้เสียบ":"ปลายทางยังไม่ตรง ดูทะเบียนสายว่าแต่ละเส้นไปที่ไหน\nแล้วหาป้ายช่องที่ทำหน้าที่เดียวกัน";Changed();return false;}
                Data.stage=2;SelectedRow=0;Feedback="สัญญาณเดินครบทุกเส้น\nเหลือตั้งค่าแกนกลางตามบันทึกของผู้ดูแล";
            }
            else
            {
                if(!RecoveryRules.Config(Data.management,Data.device,Data.isolated)){Feedback="สายถูกแล้ว แต่ค่าที่ตั้งยังไม่ผ่าน\nอ่านบันทึกผู้ดูแลอีกครั้ง แล้วเทียบกับทะเบียนช่อง";Changed();return false;}
                Data.stage=3;Feedback="เครือข่ายกลับมาแล้ว";CampaignDirector.Instance.NetworkRestored();
            }
            Changed();return true;
        }
        public void Hint()
        {
            if(Solved)return;
            Data.hints=Mathf.Min(3,Data.hints+1);
            string[,] hints={
                {"คำเตือนพัดลมเกิดก่อนหกนาที และไม่ได้ทำให้อะไรหยุด","ในอาคารยังคุยกันได้หมด เงียบเฉพาะข้างนอก\nปัญหาจึงอยู่ตรงทางออก","เลือกข้อ 2 สายที่ออกนอกอาคารหลุด"},
                {"ป้ายสายบอกว่าสายไปที่ไหน ไม่เกี่ยวกับเลขของช่อง","เกตเวย์คือประตูออกนอกอาคาร\nเครื่องลูกข่ายคือคอมพิวเตอร์ในแล็บ","R17 เข้า P03     D12 เข้า P07     S04 เข้า P11"},
                {"วงจัดการคือวงเดียวกับช่องของห้องแล็บ","ผู้ควบคุมเป็นของแกนกลาง (CORE)\nและต้องไม่กักข้อมูลไว้ในอาคาร","วง 20     CORE-17     ส่งออกนอกอาคารได้"}};
            Feedback=Data.stage==0&&!Data.power?"กดสวิตช์สีแดงที่เครื่องสำรองไฟด้านล่างก่อน":hints[Data.stage,Data.hints-1];Changed();
        }
        public void ResetPuzzle(){if(Solved)return;bool power=Data.power;Data=new RecoverySnapshot{power=power};SelectedRow=0;Feedback="เริ่มใหม่ "+Start;Changed();}
        public void EditWiring(){if(Data.stage!=2)return;Data.stage=1;SelectedRow=0;Feedback=Wiring;Changed();}
        public RecoverySnapshot Snapshot()=>new RecoverySnapshot{stage=Data.stage,fault=Data.fault,power=Data.power,management=Data.management,device=Data.device,isolated=Data.isolated,hints=Data.hints,ports=(int[])Data.ports.Clone()};
        public void Restore(bool solved,RecoverySnapshot saved=null){Data=RecoveryRules.Valid(saved)?saved:new RecoverySnapshot();if(solved)Data=new RecoverySnapshot{stage=3,fault=1,power=true,ports=new[]{2,0,1},management=1,device=1,isolated=false};Feedback=Data.stage==3?"เครือข่ายกลับมาแล้ว":Data.stage==2?Settings:Data.stage==1?Wiring:Start;SelectedRow=0;ProgressChanged?.Invoke();}
        void Changed(){ProgressChanged?.Invoke();CampaignDirector.Instance?.SaveCheckpoint();}
        void Update()
        {
            var g=CampaignDirector.Instance;var k=Keyboard.current;if(g==null||g.CurrentScreen!=CampaignDirector.Screen.Puzzle||k==null)return;
            if(k.upArrowKey.wasPressedThisFrame)Step(2);
            if(k.downArrowKey.wasPressedThisFrame)Step(1);
            if(k.spaceKey.wasPressedThisFrame&&Data.stage==0)TogglePower();
            for(int i=0;i<4;i++)if(k[Key.Digit1+i].wasPressedThisFrame&&Power){if(Data.stage==0)SelectFault(i);else if(Data.stage==1&&i<3)Plug(SelectedRow,PuzzleScreens.PortsLeftToRight[i]);}
            if(k.rightArrowKey.wasPressedThisFrame||k.leftArrowKey.wasPressedThisFrame){if(Data.stage==1)Cycle(SelectedRow);else if(Data.stage==2)CycleConfig(SelectedRow);}
            if(k.enterKey.wasPressedThisFrame)Validate();if(k.hKey.wasPressedThisFrame)Hint();if(k.rKey.wasPressedThisFrame)ResetPuzzle();
        }
        void Step(int by){if(Data.stage==1)SelectLead((SelectedRow+by)%3);else{SelectedRow=(SelectedRow+by)%3;ProgressChanged?.Invoke();}}
    }
}
