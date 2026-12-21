using System;
namespace AfterHours
{
    [Serializable] public class RecoverySnapshot
    {
        // 0 = the network is down, 3 = it is back. Saves from the older, longer puzzle also hold 1 and 2: those start over.
        public int stage, breakers = RecoveryRules.AtFirst, trips;
    }
    // The server room's UPS: eight breakers, ten amps. The network needs four of them, which is exactly ten.
    public static class RecoveryRules
    {
        public const int Count = 8, Capacity = 10, Solved = 3, RoomLight = 0;
        public static readonly string[] Names = { "ไฟห้องนี้", "สายไฟเบอร์", "แอร์", "เราเตอร์", "กล้องวงจรปิด", "พัดลมตู้", "แฟ้มนักศึกษา", "สวิตช์หลัก" };
        public static readonly string[] English = { "Room lights", "Fibre line", "Air conditioning", "Router", "Cameras", "Rack fan", "Student files", "Main switch" };
        public static readonly int[] Amps = { 3, 2, 5, 3, 2, 2, 4, 3 };
        public const int Needed = 1 << 1 | 1 << 3 | 1 << 5 | 1 << 7;
        public const int AtFirst = 1 << 0 | 1 << 2 | 1 << 4;   // lights, air conditioning, cameras: already ten, so something has to go
        public static bool On(int breakers, int i) => (breakers & 1 << i) != 0;
        public static int Load(int breakers) { int sum = 0; for (int i = 0; i < Count; i++) if (On(breakers, i)) sum += Amps[i]; return sum; }
        public static int Ready(int breakers) { int n = 0; for (int i = 0; i < Count; i++) if (On(breakers & Needed, i)) n++; return n; }
        public static bool Complete(int breakers) => (breakers & Needed) == Needed && Load(breakers) <= Capacity;
        public static bool Valid(RecoverySnapshot s) => s != null && s.stage >= 0 && s.stage <= Solved && s.breakers >= 0 && s.breakers < 1 << Count && Load(s.breakers) <= Capacity && s.trips >= 0;
    }
}
