using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Collections.Generic;
using HowToVibeCoder.Floor2;

public static class OfficeRoutineCpuTests
{
    static int checks;
    static void Check(bool ok,string name){if(!ok)throw new Exception("FAIL "+name);checks++;Console.WriteLine("PASS "+name);}
    static bool SegmentBox(OfficePoint a,OfficePoint b,float minX,float maxX,float minZ,float maxZ) {
        float t0=0,t1=1,dx=b.X-a.X,dz=b.Z-a.Z;
        bool Axis(float start,float delta,float min,float max) {
            if(Math.Abs(delta)<.000001f)return start>=min&&start<=max;
            float lo=(min-start)/delta,hi=(max-start)/delta;if(lo>hi){float swap=lo;lo=hi;hi=swap;}
            t0=Math.Max(t0,lo);t1=Math.Min(t1,hi);return t0<=t1;
        }
        return Axis(a.X,dx,minX,maxX)&&Axis(a.Z,dz,minZ,maxZ)&&t1>=0&&t0<=1;
    }
    static List<OfficePoint> Route(OfficePoint a,OfficePoint b,OfficeArea area,List<float[]> boxes) {
        bool Clear(OfficePoint p)=>!boxes.Any(q=>p.X>=q[0]&&p.X<=q[1]&&p.Z>=q[2]&&p.Z<=q[3]);
        bool Edge(OfficePoint p,OfficePoint q)=>!boxes.Any(r=>SegmentBox(p,q,r[0],r[1],r[2],r[3]));
        var path=Floor2OfficeRoute.Find(a,b,area,Clear,Edge);
        if(path.Count>0) {
            Check(path.Last().DistanceSquared(b)<.00001f,"Route reaches requested station");
            var from=a;foreach(var point in path){Check(Clear(point)&&Edge(from,point),"Whole route segment clears authored colliders");from=point;}
        }
        return path;
    }
    public static int Main(string[] args) {
        try {
            Check(!Floor2OfficeRoutine.CanAct(false,false,false,false),"Pause blocks activity");
            Check(!Floor2OfficeRoutine.CanAct(true,true,false,false),"Resolved blocks activity");
            Check(!Floor2OfficeRoutine.CanAct(true,false,true,false),"Subdued blocks activity");
            Check(!Floor2OfficeRoutine.CanAct(true,false,false,true),"Stun blocks activity");
            Check(Floor2OfficeRoutine.CanAct(true,false,false,false),"Playing unblocked employee can act");
            Check(!Floor2OfficeRoutine.CanEngage(1,false),"Nearby player behind solid glass cannot engage");
            Check(Floor2OfficeRoutine.CanEngage(10,true),"Existing encounter remains through clear open doorway");
            Check(!Floor2OfficeRoutine.CanEngage(14,true),"Far employee stays at work");
            Check(!Floor2OfficeRoutine.CanRelease(false,true)&&!Floor2OfficeRoutine.CanRelease(true,false),"Windup loses player or aim obstruction: no shot");
            Check(Floor2OfficeRoutine.CanRelease(true,true),"Visible unobstructed telegraph can release");
            var near=new OfficePoint(.01f,0);var waypoint=new OfficePoint(.20f,0);
            Check(!Floor2OfficeRoute.ReachedWaypoint(near,waypoint)&&Floor2OfficeRoute.StepDistance(near,waypoint,.8f,.05f)>0f,
                "Regression:0.19m remaining still advances toward0.12m waypoint radius");
            var chain=new[]{new OfficePoint(.2f,0),new OfficePoint(.4f,0),new OfficePoint(.6f,0)};int nextIndex=0,frames=0;
            while(nextIndex<chain.Length&&frames++<40) {
                while(nextIndex<chain.Length&&Floor2OfficeRoute.ReachedWaypoint(near,chain[nextIndex]))nextIndex++;
                if(nextIndex==chain.Length)break;
                float step=Floor2OfficeRoute.StepDistance(near,chain[nextIndex],.8f,.05f);near=new OfficePoint(near.X+step,0);
            }
            Check(nextIndex==chain.Length,"Regression: chained intermediate nodes advance without combat0.20m dead zone");
            Check(Floor2OfficeRoute.StepDistance(new OfficePoint(0,0),new OfficePoint(.03f,0),.8f,.1f)<=.030001f,"Routine step does not overshoot");
            Check(Floor2OfficeRoute.StepDistance(new OfficePoint(0,0),new OfficePoint(1,0),.8f,5f)<=.080001f,"Long frame remains bounded to0.10s movement");
            Check(Floor2OfficeRoute.StepDistance(near,waypoint,.8f,0f)==0f,"Zero-time routine step stays still");
            var bounds=new OfficeArea(-4,4,-4,4);var left=new OfficePoint(-2,-2);var right=new OfficePoint(2,-2);
            var doorway=new List<float[]>{new float[]{-.4f,.4f,-4,.5f},new float[]{-.4f,.4f,2,4}};
            var around=Route(left,right,bounds,doorway);Check(around.Count>=2,"Planner routes through actual opening, not through wall");
            Check(Route(left,right,bounds,new List<float[]>{new float[]{-.4f,.4f,-4,4}}).Count==0,"Sealed partition returns no route");
            Check(Route(left,new OfficePoint(0,0),bounds,new List<float[]>{new float[]{-.4f,.4f,-.4f,.4f}}).Count==0,"Occupied station never accepted");
            var document=JsonDocument.Parse(File.ReadAllText(args[0]));var obstacles=new List<float[]>();
            foreach(var o in document.RootElement.GetProperty("obstacles").EnumerateArray()) {
                var lo=o.GetProperty("min");var hi=o.GetProperty("max");
                obstacles.Add(new[]{lo[0].GetSingle()-.36f,hi[0].GetSingle()+.36f,lo[2].GetSingle()-.36f,hi[2].GetSingle()+.36f});
            }
            var homes=new[]{new OfficePoint(-18,8),new OfficePoint(13,8),new OfficePoint(21,3),new OfficePoint(-18,-16),new OfficePoint(13,-6)};
            var report=new List<object>();
            for(int role=0;role<5;role++) {
                var plan=Floor2OfficeRoutine.ForRole(role);var current=homes[role];
                for(int visit=0;visit<=plan.Stops.Length;visit++) {
                    var stop=plan.Stops[visit%plan.Stops.Length];
                    Check(stop.Seconds>=14,"Intentional dwell, no restless pacing");
                    var path=Route(current,stop.Position,plan.Area,obstacles);
                    Check(path.Count>0,"Serialized F2 map route role"+role+" to "+stop.Activity);
                    report.Add(new{role,activity=stop.Activity,waypoints=path.Select(p=>new[]{p.X,p.Z}).ToArray()});current=stop.Position;
                }
            }
            File.WriteAllText(args[1],JsonSerializer.Serialize(new{status="PASS",checks,method="PURE_CSHARP_POLICY_AND_AUTHORED_BOX_MAP",routes=report},new JsonSerializerOptions{WriteIndented=true}));
            Console.WriteLine("ALL PASS "+checks);return 0;
        }catch(Exception e){Console.Error.WriteLine(e);return 1;}
    }
}
