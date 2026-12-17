using System;
using System.Collections.Generic;

namespace AfterHours
{
    public enum CampaignStage { FindPhone, Explore, ResearchNotice, OfficeKey, Records, SurviveOffice, FloorThree, Network, SendHelp, Escape, Ending }
    public static class CampaignRules
    {
        public const int SaveVersion = 1;
        public enum MessageGate { Ready, Sent, Offline, EscapePending, WrongStage, GhostNearby }
        public static MessageGate HelpMessageGate(CampaignStage stage, bool online, bool escaped, bool ghostActive)
        {
            if (stage >= CampaignStage.Escape) return MessageGate.Sent;
            if (!online) return MessageGate.Offline;
            if (stage != CampaignStage.SendHelp) return MessageGate.WrongStage;
            if (!escaped) return MessageGate.EscapePending;
            return ghostActive ? MessageGate.GhostNearby : MessageGate.Ready;
        }
        public static bool CanFindProfessorKey(bool researchNoteRead, bool collected) => researchNoteRead && !collected;
        public static bool CanEnterFloor(int floor, CampaignStage stage, bool hasKey)
        {
            if (floor == 2) return true;
            if (floor == 5) return stage >= CampaignStage.Explore;
            return floor == 3 && hasKey && stage >= CampaignStage.FloorThree;
        }
        public static bool NetworkValid(bool power, int[] ports)
        {
            return power && ports != null && ports.Length == 3 && ports[0] == 2 && ports[1] == 0 && ports[2] == 1;
        }
        public static bool SaveValid(CampaignSave save)
        {
            if (save == null || save.version != SaveVersion || save.stage < 0 || save.stage > (int)CampaignStage.Escape) return false;
            if (save.stage == (int)CampaignStage.SurviveOffice) return false;
            if (save.floor != 2 && save.floor != 3 && save.floor != 5) return false;
            if (!Finite(save.x) || !Finite(save.y) || !Finite(save.z) || !Finite(save.yaw)) return false;
            float expectedY = save.floor == 2 ? 0 : save.floor == 3 ? 3.6f : 10.8f;
            if (Math.Abs(save.y - expectedY) > .75f || Math.Abs(save.x) > 52 || save.z > 13 || save.z < -31) return false;
            if (save.items == null || save.collected == null || save.events == null || save.items.Length > 20 || save.collected.Length > 100 || save.events.Length > 100) return false;
            foreach(var array in new[]{save.items,save.collected,save.events}) foreach(var id in array) if(string.IsNullOrWhiteSpace(id)||id.Length>80) return false;
            var items = new HashSet<string>(save.items);
            foreach(var item in items) if(item!="phone"&&item!="office_key"&&item!="floor3_key") return false;
            if (save.stage >= (int)CampaignStage.Explore && !items.Contains("phone")) return false;
            if (save.stage >= (int)CampaignStage.Records && !items.Contains("office_key")) return false;
            if (save.stage >= (int)CampaignStage.FloorThree && !items.Contains("floor3_key")) return false;
            if (save.floor == 3 && save.stage < (int)CampaignStage.Network) return false;
            if (save.stage >= (int)CampaignStage.SendHelp && !save.network) return false;
            if (save.stage >= (int)CampaignStage.Escape && !save.chaseSurvived) return false;
            if (save.chaseSurvived && !save.network) return false;
            if (save.network && save.stage < (int)CampaignStage.SendHelp) return false;
            return true;
        }
        static bool Finite(float n) { return !float.IsNaN(n) && !float.IsInfinity(n); }
    }
    [Serializable]
    public class CampaignSave
    {
        public int version = CampaignRules.SaveVersion;
        public int stage, floor = 2;
        public float x, y, z, yaw;
        public string[] items = Array.Empty<string>(), collected = Array.Empty<string>(), events = Array.Empty<string>();
        public bool network, chaseSurvived;
        public RecoverySnapshot recovery;
    }
}
