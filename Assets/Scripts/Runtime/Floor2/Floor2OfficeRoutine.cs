using System;
using System.Collections.Generic;

namespace HowToVibeCoder.Floor2
{
    // Engine-independent office intentions and bounded routing. Physics supplies clearance at runtime.
    internal readonly struct OfficePoint
    {
        public readonly float X, Z;
        public OfficePoint(float x,float z){X=x;Z=z;}
        public float DistanceSquared(OfficePoint b){float x=X-b.X,z=Z-b.Z;return x*x+z*z;}
    }
    internal readonly struct OfficeArea
    {
        public readonly float MinX,MaxX,MinZ,MaxZ;
        public OfficeArea(float minX,float maxX,float minZ,float maxZ){MinX=minX;MaxX=maxX;MinZ=minZ;MaxZ=maxZ;}
        public bool Contains(OfficePoint p)=>p.X>=MinX && p.X<=MaxX && p.Z>=MinZ && p.Z<=MaxZ;
        public OfficeArea Include(OfficePoint p,float margin=.5f)=>new OfficeArea(Math.Min(MinX,p.X-margin),Math.Max(MaxX,p.X+margin),Math.Min(MinZ,p.Z-margin),Math.Max(MaxZ,p.Z+margin));
    }
    internal enum OfficeGesture { None, Typing, Coffee, WatchingFrog, InspectingBait }

    internal readonly struct OfficeStop
    {
        public readonly string Activity;public readonly OfficePoint Position,LookAt;public readonly float Seconds;
        public readonly OfficeGesture Gesture;
        public OfficeStop(string activity,float x,float z,float lookX,float lookZ,float seconds, OfficeGesture gesture = OfficeGesture.None)
        {
            Activity = activity; Position = new OfficePoint(x,z); LookAt = new OfficePoint(lookX,lookZ);
            Seconds = seconds; Gesture = gesture;
        }
        public bool IsOccupiedBy(OfficePoint employee) => Position.DistanceSquared(employee) <= .20f * .20f;
    }
    internal sealed class Floor2OfficeRoutine
    {
        public const float VisitorNoticeDistance = 16f;
        public const float VisitorResetDistance = 18f;
        public readonly OfficeArea Area;
        public readonly OfficeStop[] Stops;
        public readonly float AttentionSeconds;
        Floor2OfficeRoutine(OfficeArea area, float attentionSeconds, params OfficeStop[] stops)
        {
            Area = area;
            AttentionSeconds = attentionSeconds;
            Stops = stops;
        }
        // Existing authored roles: no new NPCs, room edits, props or quest data.
        public static Floor2OfficeRoutine ForRole(int role)=>role switch
        {
            0=>new Floor2OfficeRoutine(new OfficeArea(-23.3f,-4.7f,4.7f,17.1f), 1.4f,
                new OfficeStop("Intake paperwork",-14,11.3f,-12,10,38, OfficeGesture.Typing),new OfficeStop("Coffee break",-18,8,-18,9,24, OfficeGesture.Coffee)),
            1=>new Floor2OfficeRoutine(new OfficeArea(4.7f,23.3f,2.7f,17.2f), 2f,
                new OfficeStop("Pitch table",13,8,13,6,42),new OfficeStop("Coffee break",19,9.7f,19,11,18, OfficeGesture.Coffee)),
            2=>new Floor2OfficeRoutine(new OfficeArea(18.5f,23.3f,2.7f,4.0f), .8f,
                new OfficeStop("Design review",21,3,20.7f,5,50, OfficeGesture.Typing)),
            3=>new Floor2OfficeRoutine(new OfficeArea(-23.3f,-8.7f,-23.3f,-14.7f), 2.8f,
                new OfficeStop("Team lead rest",-18,-16,-18.4f,-18,48),new OfficeStop("Inspect meeting table",-19,-20.8f,-19,-19.5f,14)),
            _=>new Floor2OfficeRoutine(new OfficeArea(10.5f,15.5f,-7.5f,-3.5f), 0f,
                new OfficeStop("Laptop work",13,-6,13,-6.8f,44, OfficeGesture.Typing),new OfficeStop("Interview check-in",13,-4.5f,13,-3,24))
        };
        public static bool CanAct(bool playing,bool resolved,bool subdued,bool stunned)=>playing&&!resolved&&!subdued&&!stunned;
        // A calm collector may watch the staff from the aisle. Moving closer,
        // sprinting or disturbing an employee restores normal encounter rules.
        public static bool CanEngage(float distance, bool clearSight, bool quietVisitor, bool alert) =>
            clearSight && distance < (quietVisitor && !alert ? 4f : 13f);
        public static bool CanRelease(bool clearSight,bool clearAimedShot)=>clearSight && clearAimedShot;
    }
    internal static class Floor2OfficeRoute
    {
        const float Cell=.5f;
        public const float LureRadius=1.5f;
        public static bool ReachedWaypoint(OfficePoint at,OfficePoint waypoint)=>at.DistanceSquared(waypoint)<.12f*.12f;
        public static float StepDistance(OfficePoint from,OfficePoint to,float speed,float dt)
        {
            if(speed<=0f || dt<=0f)return 0f;
            // No combat stopping radius here: intermediate nodes must remain reachable inside0.20m.
            return (float)Math.Min(Math.Sqrt(from.DistanceSquared(to)),speed*Math.Min(dt,.10f));
        }
        public static List<OfficePoint> Find(OfficePoint start,OfficePoint goal,OfficeArea area,
            Func<OfficePoint,bool> clear,Func<OfficePoint,OfficePoint,bool> edge, bool approachBlockedLure=false)
        {
            var empty=new List<OfficePoint>();
            if(!area.Contains(start)||!area.Contains(goal))return empty;
            bool exact=clear(goal);
            if(!exact&&!approachBlockedLure)return empty;
            if(exact&&edge(start,goal))return new List<OfficePoint>{goal};
            int width=(int)Math.Floor((area.MaxX-area.MinX)/Cell)+1,height=(int)Math.Floor((area.MaxZ-area.MinZ)/Cell)+1;
            if(width<1 || height<1 || (long)width*height>4096)return empty;
            OfficePoint Point(int id)=>new OfficePoint(area.MinX+(id%width)*Cell,area.MinZ+(id/width)*Cell);
            var parent=new int[width*height];var visited=new bool[parent.Length];var occupancy=new byte[parent.Length];var queue=new Queue<int>();
            bool ClearNode(int id){if(occupancy[id]==0)occupancy[id]=(byte)(clear(Point(id))?1:2);return occupancy[id]==1;}
            // Start from every nearby safe grid node reachable from the exact current foot position.
            for(int id=0;id<parent.Length;id++)if(Point(id).DistanceSquared(start)<=.8f*.8f && ClearNode(id) && edge(start,Point(id)))
            {visited[id]=true;parent[id]=-1;queue.Enqueue(id);}
            int reached=-1;var dx=new[]{1,-1,0,0};var dz=new[]{0,0,1,-1};
            while(queue.Count>0) {
                int id=queue.Dequeue();var point=Point(id);
                // A lure on a counter has no standing clearance. End at the first
                // reachable grid cell nearby, never append the solid counter itself.
                if(exact ? point.DistanceSquared(goal)<=.8f*.8f && edge(point,goal)
                         : point.DistanceSquared(goal)<=LureRadius*LureRadius){reached=id;break;}
                int x=id%width,z=id/width;
                for(int d=0;d<4;d++) {
                    int nx=x+dx[d],nz=z+dz[d];if(nx<0||nx>=width||nz<0||nz>=height)continue;
                    int next=nz*width+nx;if(visited[next])continue;
                    var target=Point(next);if(!ClearNode(next)||!edge(point,target))continue;
                    visited[next]=true;parent[next]=id;queue.Enqueue(next);
                }
            }
            if(reached<0)return empty;
            var raw=new List<OfficePoint>();if(exact)raw.Add(goal);
            for(int id=reached;id>=0;id=parent[id])raw.Add(Point(id));raw.Reverse();
            // Only shortcut when the SAME full-body clearance predicate accepts the whole segment.
            var path=new List<OfficePoint>();var from=start;int index=0;
            while(index<raw.Count) {
                int last=index;for(int j=index+1;j<raw.Count;j++){if(!edge(from,raw[j]))break;last=j;}
                path.Add(raw[last]);from=raw[last];index=last+1;
            }
            return path;
        }
    }
}
