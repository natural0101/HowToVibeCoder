using System;
using System.Collections.Generic;
using HowToVibeCoder.Player;
using HowToVibeCoder.Core;
using HowToVibeCoder.Entities;
using UnityEngine;

namespace HowToVibeCoder.Editor
{
    // A visibility-aware walking route across the actual Floor 1 colliders.
    // No baked navmesh, assumed doorway coordinates or teleport through an interlock.
    internal static class FloorRoutePilot
    {
        private const float Cell = .45f;
        private static readonly Vector2Int[] Neighbors = {
            Vector2Int.right,Vector2Int.left,Vector2Int.up,Vector2Int.down,
            new Vector2Int(1,1),new Vector2Int(-1,1),new Vector2Int(1,-1),new Vector2Int(-1,-1)
        };
        private static Collider[] solids=new Collider[64];
        private static Vector2Int Grid(Vector3 p) => new(Mathf.RoundToInt(p.x/Cell),Mathf.RoundToInt(p.z/Cell));
        private static Vector3 World(Vector2Int p) => new(p.x*Cell,.05f,p.y*Cell);

        private static bool Standable(Vector3 p,PlayerFPSController player)
        {
            if (VibeCoderManager.OverStairwell(p)) return false;
            int n;
            while ((n=Physics.OverlapCapsuleNonAlloc(p+Vector3.up*.66f,p+Vector3.up*1.40f,
                .33f,solids,~0,QueryTriggerInteraction.Ignore))==solids.Length)
                solids=new Collider[solids.Length*2];
            for(int i=0;i<n;i++)
                if (!solids[i].transform.IsChildOf(player.transform) &&
                    !solids[i].GetComponentInParent<HowToVibeCoder.Entities.VibeCoderNPC>() &&
                    !solids[i].GetComponentInParent<HowToVibeCoder.Entities.BugFrogNPC>()) return false;
            return true;
        }

        internal static List<Vector3> Plan(Component target,float reach=2.82f,List<Vector3> rejected=null)
        {
            if (!target || !target.gameObject.activeInHierarchy)
                throw new InvalidOperationException("Walking route requires an active target.");
            var player=PlayerFPSController.Instance;
            if (!player)
                throw new InvalidOperationException("Walking route requires a player.");
            var col=target.GetComponent<Collider>();
            if (!col || !col.enabled)
                col=Array.Find(target.GetComponentsInChildren<Collider>(), candidate => candidate && candidate.enabled);
            if (!col)
                throw new InvalidOperationException("Walking route target has no enabled collider: "+target.name);
            Physics.SyncTransforms();
            Vector3 focus=col.bounds.center;
            bool cabin=target is InteractableStation station && station.Kind==StationKind.NorthElevatorCabinEscape;
            return Search(player, foot =>
            {
                var eye = foot + Vector3.up * player.StandEyeY;
                var to = focus - eye;
                return (!cabin || InteractableStation.InsideNorthCabin(foot)) && to.sqrMagnitude<=reach*reach && to.sqrMagnitude>.55f &&
                    (rejected==null || !rejected.Exists(p=>(p-foot).sqrMagnitude<.32f)) && player.WorldRay(new Ray(eye,to.normalized),reach+.55f,out var hit)
                    && hit.transform.IsChildOf(target.transform);
            }, target.name+" at "+target.transform.position);
        }

        internal static List<Vector3> Retreat(Vector3 bait)
        {
            Physics.SyncTransforms();
            // Leave room for the controller's stop tolerance and the nearest grid point.
            return Search(PlayerFPSController.Instance, p =>
                VibeCoderManager.RetreatRemaining(Vector3.MoveTowards(p, bait, .45f), bait) <= 0f, "safe distance from "+bait);
        }

        private static List<Vector3> Search(PlayerFPSController player, Func<Vector3,bool> reached, string destination)
        {
            Vector2Int start=Grid(player.transform.position);
            var parents=new Dictionary<Vector2Int,Vector2Int>{{start,start}};
            var open=new Queue<Vector2Int>();open.Enqueue(start);
            var blocked=new HashSet<Vector2Int>();
            while(open.Count>0)
            {
                var here=open.Dequeue();Vector3 foot=World(here);
                if(reached(foot))
                {
                    var path=new List<Vector3>{foot};
                    while(here!=start){here=parents[here];path.Add(World(here));}
                    path.Reverse();return path;
                }
                foreach(var dir in Neighbors)
                {
                    var next=here+dir;
                    if(Mathf.Abs(next.x)>82 || Mathf.Abs(next.y)>82 || parents.ContainsKey(next) || blocked.Contains(next)) continue;
                    Vector3 point=World(next);
                    if(!Standable(point,player)){blocked.Add(next);continue;}
                    if(!Standable((point+foot)*.5f,player)) continue;
                    parents.Add(next,here);open.Enqueue(next);
                }
            }
            throw new InvalidOperationException("No physical walking route to "+destination+" from "+player.transform.position+" accessible cells="+parents.Count+" barriers="+string.Join(",",Array.ConvertAll(solids,c=>c?c.name:"")));
        }
    }
}
