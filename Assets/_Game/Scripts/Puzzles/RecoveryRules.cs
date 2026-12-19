using System;
namespace AfterHours
{
    [Serializable] public class RecoverySnapshot
    {
        public int stage,fault=-1,management,device,hints;
        public bool power,isolated=true;
        public int[] ports={-1,-1,-1};   // all three leads start out pulled
    }
    public static class RecoveryRules
    {
        // Port index: 0 = P07 workstation bank (segment 20), 1 = P11 storage vault (30), 2 = P03 perimeter gateway (10).
        static readonly string[] Roles={"workstation","storage","gateway"};
        static readonly string[] Required={"gateway","workstation","storage"};
        public static bool Diagnose(bool power,int fault)=>power&&fault==1;
        public static bool Links(int[] ports)
        {
            if(ports==null||ports.Length!=3)return false;
            for(int i=0;i<3;i++)if(ports[i]<0||ports[i]>=Roles.Length||Roles[ports[i]]!=Required[i])return false;
            return true;
        }
        public static bool Config(int management,int device,bool isolated)=>management==1&&device==1&&!isolated;
        public static bool Valid(RecoverySnapshot s)
        {
            if(s==null||s.stage<0||s.stage>3||s.fault< -1||s.fault>3||s.management<0||s.management>2||s.device<0||s.device>2||s.ports==null||s.ports.Length!=3||s.hints<0||s.hints>3)return false;
            foreach(int p in s.ports)if(p< -1||p>2)return false;
            return (s.stage<1||Diagnose(s.power,s.fault))&&(s.stage<2||Links(s.ports))&&(s.stage<3||Config(s.management,s.device,s.isolated));
        }
    }
}
