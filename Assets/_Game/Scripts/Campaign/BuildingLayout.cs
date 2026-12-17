using System;
using UnityEngine;
namespace AfterHours
{
    [Serializable] public class DoorPlacement
    {
        public enum Side { South, West, East, North }
        public Side side;
        public float pixel;
        public bool passageOnly;
        public DoorPlacement(Side wall,float coordinate,bool opening=false) { side=wall;pixel=coordinate;passageOnly=opening; }
    }
    [Serializable] public class RoomPlacement
    {
        public string id, label;
        public float leftPixel,rightPixel,topPixel=140,bottomPixel=235;
        public bool accessible;
        public string key;
        public DoorPlacement[] doors;
        public RoomPlacement(string identity,string name,float left,float right,bool open,params DoorPlacement[] openings)
        { id=identity;label=name;leftPixel=left;rightPixel=right;accessible=open;doors=openings; }
        public float West=>BuildingLayout.X(leftPixel);
        public float East=>BuildingLayout.X(rightPixel);
        public float South=>BuildingLayout.Z(bottomPixel);
        public float North=>BuildingLayout.Z(topPixel);
        // Rooms in the main wing share party walls and the corridor wall; annex rooms keep four walls.
        public bool InWing=>Math.Abs(South-BuildingLayout.CorridorNorth)<.01f&&Math.Abs(North-BuildingLayout.WingNorth)<.01f;
    }
    [Serializable] public class FloorPlacement { public int floor;public RoomPlacement[] rooms; }
    [CreateAssetMenu(menuName="AFTER HOURS/Building layout")]
    public class BuildingLayout : ScriptableObject
    {
        [TextArea] public string sourceNote="Layout v2: the classroom wing is one continuous row of rooms sharing party walls (no recesses), each door opening onto a 3.6m window corridor. Classrooms seat 40. Floor 5 holds a large Electrical Department staff office. Dimensions are game estimates, not surveyed dimensions.";
        public FloorPlacement[] floors;
        // Pixel space is retained for older saves/tools; the v2 rooms are authored in metres.
        public static float X(float pixel) { return -51+(pixel-20)*102/1510; }
        public static float Z(float pixel) { return (310-pixel)*.067f; }
        public static float Y(int floor) { return (floor-2)*3.6f; }
        public static float PixelX(float metres) { return 20+(metres+51)*1510/102f; }
        public static float PixelZ(float metres) { return 310-metres/.067f; }
        // Corridor: window wall at z=0, room fronts at z=CorridorNorth. Rooms run to the exterior wall at z=WingNorth.
        public const float CorridorNorth=3.6f, WingNorth=13f;
        public const float ClassroomWidth=9.6f;
        // Floor 3 network wing: the server room's only door leads west into the computer lab.
        public const float ServerWest=3f;
        // Floor 5 Electrical Department staff office, south of the stair lobby.
        public const float OfficeWestF5=-14.5f, OfficeEastF5=16f, OfficeNorthF5=-16.4f, OfficeSouthF5=-30f, OfficeDoorZ=-20.2f;
        public static float OfficeWest(int floor) { return floor==5?OfficeWestF5:X(469); }
        static RoomPlacement Wing(string id,string label,float west,float east,bool open,float door)
        {
            var r=new RoomPlacement(id,label,PixelX(west),PixelX(east),open,new DoorPlacement(DoorPlacement.Side.South,PixelX(door)));
            r.topPixel=PixelZ(WingNorth);r.bottomPixel=PixelZ(CorridorNorth);return r;
        }
        // A classroom's door sits on the central aisle between its seat blocks.
        public static float ClassroomDoor(float west) { return west+6.4f; }
        public static FloorPlacement[] DefaultFloors()
        {
            var west=DoorPlacement.Side.West;var east=DoorPlacement.Side.East;
            var floors=new FloorPlacement[3];
            foreach(int f in new[]{2,3,5})
            {
                var rooms=new System.Collections.Generic.List<RoomPlacement>();
                float w=ClassroomWidth;
                rooms.Add(Wing("women","WOMEN / CLOSED",-51,-45,false,-48));
                rooms.Add(Wing("class_a",f==2?"CLASSROOM / START":f==3?"CLASSROOM / SHELTER":"CLASSROOM",-45,-45+w,f==2||f==3,ClassroomDoor(-45)));
                rooms.Add(Wing("class_b","CLASSROOM",-45+w,-45+2*w,f==2,ClassroomDoor(-45+w)));
                rooms.Add(Wing("class_c","CLASSROOM",-45+2*w,-45+3*w,f==2||f==5,ClassroomDoor(-45+2*w)));
                float x=-45+3*w;
                if(f==3)
                {
                    // Computer lab spans two bays; the server room is reached only through the lab.
                    var lab=Wing("computer","CENTRAL COMPUTER LAB",x,ServerWest,true,-4.4f);
                    lab.doors=new[]{lab.doors[0],new DoorPlacement(east,PixelZ(6.4f),true)};rooms.Add(lab);
                    var server=Wing("server","SERVER ROOM",ServerWest,ServerWest+w,true,0);
                    server.doors=new[]{new DoorPlacement(west,PixelZ(6.4f))};rooms.Add(server);
                }
                else
                {
                    rooms.Add(Wing("class_d","CLASSROOM",x,x+w,false,ClassroomDoor(x)));
                    rooms.Add(Wing("class_e","CLASSROOM",x+w,x+2*w,f==5,ClassroomDoor(x+w)));
                    rooms.Add(Wing("class_f","CLASSROOM",x+2*w,x+3*w,false,ClassroomDoor(x+2*w)));
                }
                x+=3*w;
                rooms.Add(Wing("men","MEN / CLOSED",x,x+6,false,x+3));
                var hall=Wing("east_hall",f==5?"MEETING HALL / CLOSED":f==3?"EAST COMPUTER LAB / CLOSED":"LARGE CLASSROOM / CLOSED",x+6,51,false,x+9);
                hall.doors=new[]{hall.doors[0],new DoorPlacement(DoorPlacement.Side.South,PixelX(47))};rooms.Add(hall);
                // The small office faces the stair lobby: its door is on the lobby (north) wall, clear of the lobby's south wall.
                var small=new RoomPlacement("small_office",f==5?"ELECTRICAL OFFICE / CLOSED":f==3?"COMPUTER OFFICE / CLOSED":"FACULTY OFFICE / CLOSED",283,372,false,new DoorPlacement(DoorPlacement.Side.North,PixelX(-28.6f))); small.topPixel=622;small.bottomPixel=690;rooms.Add(small);
                RoomPlacement office;
                if(f==5)
                {
                    office=new RoomPlacement("large_office","ELECTRICAL DEPARTMENT OFFICE",PixelX(OfficeWestF5),PixelX(OfficeEastF5),true,new DoorPlacement(west,PixelZ(OfficeDoorZ)));
                    office.topPixel=PixelZ(OfficeNorthF5);office.bottomPixel=PixelZ(OfficeSouthF5);office.key="office_key";
                }
                else
                {
                    office=new RoomPlacement("large_office",f==3?"COMPUTER DEPARTMENT OFFICE / CLOSED":"FACULTY OFFICE / CLOSED",469,700,false,new DoorPlacement(west,611));
                    office.topPixel=594;office.bottomPixel=690;office.key="";
                }
                rooms.Add(office);
                floors[f==2?0:f==3?1:2]=new FloorPlacement{floor=f,rooms=rooms.ToArray()};
            }
            return floors;
        }
    }
}
