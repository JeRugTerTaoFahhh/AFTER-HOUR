using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace AfterHours
{
    // Where the professor walks once he is inside a room: one stop in the middle and one at the far end, both proven reachable from its door.
    public static class RoomSweep
    {
        static FloorPlacement[] layout;
        static readonly Dictionary<string, Vector3[]> known = new Dictionary<string, Vector3[]>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Forget() { layout = null; known.Clear(); }

        // Rooms a player can be in, nearest door first.
        public static List<RoomPlacement> Near(int floor, Vector3 to, CampaignDirector game)
        {
            layout ??= BuildingLayout.DefaultFloors(); var rooms = new List<RoomPlacement>();
            foreach (var f in layout) if (f.floor == floor) foreach (var r in f.rooms) if (r.accessible && (string.IsNullOrEmpty(r.key) || game.HasItem(r.key))) rooms.Add(r);
            float Far(RoomPlacement r) => Contains(r, to) ? -1 : Vector3.Distance(Door(r, floor), to);
            rooms.Sort((a, b) => Far(a).CompareTo(Far(b))); return rooms;
        }
        public static RoomPlacement At(int floor, Vector3 p, CampaignDirector game) { foreach (var r in Near(floor, p, game)) return Contains(r, p) ? r : null; return null; }
        public static bool Contains(RoomPlacement r, Vector3 p) => p.x > r.West && p.x < r.East && p.z > r.South && p.z < r.North;

        static DoorPlacement Entrance(RoomPlacement r) { foreach (var d in r.doors) if (!d.passageOnly) return d; return r.doors[0]; }
        static Vector3 Door(RoomPlacement r, int floor)
        {
            var d = Entrance(r); float y = BuildingLayout.Y(floor);
            return d.side == DoorPlacement.Side.South ? new Vector3(BuildingLayout.X(d.pixel), y, r.South) : d.side == DoorPlacement.Side.North ? new Vector3(BuildingLayout.X(d.pixel), y, r.North)
                : new Vector3(d.side == DoorPlacement.Side.West ? r.West : r.East, y, BuildingLayout.Z(d.pixel));
        }
        static Vector3 Inward(DoorPlacement.Side side) => side == DoorPlacement.Side.South ? Vector3.forward : side == DoorPlacement.Side.North ? Vector3.back : side == DoorPlacement.Side.West ? Vector3.right : Vector3.left;

        // Empty when nothing inside can be walked to.
        public static Vector3[] Inside(RoomPlacement room, int floor)
        {
            string id = floor + room.id; if (known.TryGetValue(id, out var ready)) return ready;
            var door = Door(room, floor); var stops = new List<Vector3>();
            if (NavMesh.SamplePosition(door + Inward(Entrance(room).side) * 1.5f, out var entry, .9f, NavMesh.AllAreas))
            {
                var free = new List<Vector3>(); var path = new NavMeshPath();
                for (float x = room.West + 1; x < room.East - .9f; x += 1.3f)
                    for (float z = room.South + 1; z < room.North - .9f; z += 1.3f)
                    {
                        if (!NavMesh.SamplePosition(new Vector3(x, door.y, z), out var hit, .4f, NavMesh.AllAreas) || Mathf.Abs(hit.position.y - door.y) > .3f) continue;
                        if (NavMesh.CalculatePath(entry.position, hit.position, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete && Length(path) < 2 * Vector3.Distance(entry.position, hit.position) + 3) free.Add(hit.position);
                    }
                Vector3 Best(System.Func<Vector3, float> score) { var best = free[0]; foreach (var p in free) if (score(p) > score(best)) best = p; return best; }
                if (free.Count > 0)
                {
                    var deep = Best(p => Vector3.Distance(p, entry.position)); var middle = (deep + entry.position) * .5f;
                    stops.Add(Best(p => -Vector3.Distance(p, middle))); if (Vector3.Distance(stops[0], deep) > 1.5f) stops.Add(deep);
                }
                else stops.Add(entry.position);
            }
            return known[id] = stops.ToArray();
        }
        public static float Length(NavMeshPath path) { float d = 0; var c = path.corners; for (int i = 1; i < c.Length; i++) d += Vector3.Distance(c[i - 1], c[i]); return d; }
    }
}
