using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Text.Json;
using System.Collections.Generic;
using HowToVibeCoder.Floor2;

public static class RouteCostBench
{
    static List<float[]> boxes=new();static int clearCalls,edgeCalls,capsuleEquivalentCalls;
    static bool SegmentBox(OfficePoint a,OfficePoint b,float[] q) {
        float low=0,high=1,dx=b.X-a.X,dz=b.Z-a.Z;
        bool Axis(float start,float delta,float min,float max) {
            if(Math.Abs(delta)<.000001f)return start>=min&&start<=max;
            float lo=(min-start)/delta,hi=(max-start)/delta;if(lo>hi){float swap=lo;lo=hi;hi=swap;}
            low=Math.Max(low,lo);high=Math.Min(high,hi);return low<=high;
        }
        return Axis(a.X,dx,q[0],q[1])&&Axis(a.Z,dz,q[2],q[3])&&high>=0&&low<=1;
    }
    static bool Clear(OfficePoint p) {
        clearCalls++;foreach(var b in boxes)if(p.X>=b[0]&&p.X<=b[1]&&p.Z>=b[2]&&p.Z<=b[3])return false;return true;
    }
    static bool Edge(OfficePoint p,OfficePoint q) {
        edgeCalls++;if(p.DistanceSquared(q)<.001f*.001f)return true;
        capsuleEquivalentCalls++;foreach(var b in boxes)if(SegmentBox(p,q,b))return false;return true;
    }
    sealed class Case {
        public int Role;public string Leg;public OfficePoint Start,Goal;public OfficeArea Area;
    }
    static List<OfficePoint> Run(Case c) {
        clearCalls=edgeCalls=capsuleEquivalentCalls=0;Floor2OfficeRoute.LastGridCells=Floor2OfficeRoute.LastDequeued=Floor2OfficeRoute.LastEnqueued=0;
        // The real employee skips Find when already at the station.
        return c.Start.DistanceSquared(c.Goal)<=.2f*.2f?new List<OfficePoint>():Floor2OfficeRoute.Find(c.Start,c.Goal,c.Area.Include(c.Start),Clear,Edge);
    }
    static double Percentile(double[] v,double q)=>v[Math.Min(v.Length-1,(int)Math.Ceiling(q*v.Length)-1)];
    public static int Main(string[] args) {
        using(var document=JsonDocument.Parse(File.ReadAllText(args[0])))foreach(var o in document.RootElement.GetProperty("obstacles").EnumerateArray()) {
            var lo=o.GetProperty("min");var hi=o.GetProperty("max");boxes.Add(new[]{lo[0].GetSingle()-.36f,hi[0].GetSingle()+.36f,lo[2].GetSingle()-.36f,hi[2].GetSingle()+.36f});
        }
        var homes=new[]{new OfficePoint(-18,8),new OfficePoint(13,8),new OfficePoint(21,3),new OfficePoint(-18,-16),new OfficePoint(13,-6)};
        var cases=new List<Case>();
        for(int role=0;role<5;role++) {
            var plan=Floor2OfficeRoutine.ForRole(role);
            cases.Add(new Case{Role=role,Leg="spawn_to_first",Start=homes[role],Goal=plan.Stops[0].Position,Area=plan.Area});
            for(int i=0;i<plan.Stops.Length;i++)cases.Add(new Case{Role=role,Leg=plan.Stops[i].Activity+" -> "+plan.Stops[(i+1)%plan.Stops.Length].Activity,
                Start=plan.Stops[i].Position,Goal=plan.Stops[(i+1)%plan.Stops.Length].Position,Area=plan.Area});
        }
        var results=new List<object>();var worstByRole=new Dictionary<int,Case>();var maxQueries=new Dictionary<int,int>();
        foreach(var c in cases) {
            var path=Run(c);int clear=clearCalls,edge=edgeCalls,physics=clearCalls+capsuleEquivalentCalls,grid=Floor2OfficeRoute.LastGridCells,expanded=Floor2OfficeRoute.LastDequeued,enqueued=Floor2OfficeRoute.LastEnqueued;
            if(c.Start.DistanceSquared(c.Goal)>.04f && path.Count==0)throw new Exception("Route missing: "+c.Leg);
            if(!maxQueries.ContainsKey(c.Role)||physics>maxQueries[c.Role]){maxQueries[c.Role]=physics;worstByRole[c.Role]=c;}
            for(int i=0;i<15;i++)Run(c);
            var times=new double[120];long allocatedBefore=GC.GetAllocatedBytesForCurrentThread();
            for(int i=0;i<times.Length;i++){var watch=Stopwatch.StartNew();Run(c);watch.Stop();times[i]=watch.Elapsed.TotalMilliseconds;}
            long allocated=(GC.GetAllocatedBytesForCurrentThread()-allocatedBefore)/times.Length;Array.Sort(times);
            results.Add(new{role=c.Role,leg=c.Leg,start=new[]{c.Start.X,c.Start.Z},goal=new[]{c.Goal.X,c.Goal.Z},gridCells=grid,expandedNodes=expanded,enqueuedNodes=enqueued,
                overlapEquivalentCalls=clear,edgePredicateCalls=edge,capsuleEquivalentCalls=physics-clear,totalPhysicsEquivalentCalls=physics,waypoints=path.Count,
                cpuMedianMs=Percentile(times,.5),cpuP95Ms=Percentile(times,.95),cpuMaxMs=times.Last(),allocatedBytesPerCallIncludingStopwatch=allocated});
        }
        var batch=new double[120];for(int i=0;i<batch.Length;i++){var watch=Stopwatch.StartNew();foreach(var c in worstByRole.Values)Run(c);watch.Stop();batch[i]=watch.Elapsed.TotalMilliseconds;}Array.Sort(batch);
        var output=new{status="MEASURED_CPU_ONLY",runtime=System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription,sceneBoxCount=boxes.Count,
            measurementsPerLeg=120,warmupPerLeg=15,instrumentation="Only grid/dequeue/enqueue counters injected into a staging COPY of the exact route helper. No runtime source edits.",
            costBoundary="CPU wall-clock includes managed scanning of the inflated serialized AABBs. No Unity Physics/PhysX, GPU, renderer or main-thread frame cost measured; timings cannot predict Unity physics cost.",
            results,worstNominalFiveRoleBatch=new{totalPhysicsEquivalentCalls=maxQueries.Values.Sum(),medianMs=Percentile(batch,.5),p95Ms=Percentile(batch,.95),maxMs=batch.Last()},
            theoreticalCap=new{maxGridCells=4096,clearQueryUpperBound=4097,edgeQueryConservativeUpperBound=6*4096+32,note="Exceptional save/lure/dynamic blocker states may expand far beyond nominal duty legs; this is a conservative combinatorial bound, not an observed workload."}};
        File.WriteAllText(args[1],JsonSerializer.Serialize(output,new JsonSerializerOptions{WriteIndented=true}));Console.WriteLine(JsonSerializer.Serialize(output));return 0;
    }
}
