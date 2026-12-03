// Read-only live geometry query. Root runs after native Continue from successful080516,
// preferably paused immediately. No movement, health, AI, save or scene mutation.
using System;
using System.Linq;
using UnityEngine;
using HowToVibeCoder.Player;
using HowToVibeCoder.Core;
using HowToVibeCoder.Entities;
var player=PlayerFPSController.Instance;
if(!player || !GameStateManager.Instance.HasStartedShift)throw new InvalidOperationException("Native Continue must complete before probe");
var cc=player.GetComponent<CharacterController>();
var actual=player.transform.position;
var foot=new Vector3(actual.x,.08f,actual.z);
float[] V(Vector3 p)=>new[]{p.x,p.y,p.z};
bool Own(Collider c)=>c.transform.IsChildOf(player.transform);
string PathOf(Transform t)=>t.parent?PathOf(t.parent)+"/"+t.name:t.name;
object[] Hits(Vector3 from,Vector3 to)
{
    float r=cc.radius+.015f;var delta=to-from;delta.y=0;
    return Physics.CapsuleCastAll(from+Vector3.up*(r+.08f),from+Vector3.up*(cc.height-r),r,delta.normalized,delta.magnitude,~0,QueryTriggerInteraction.Ignore)
        .Where(h=>!Own(h.collider)).OrderBy(h=>h.distance).Select(h=>(object)new{path=PathOf(h.collider.transform),type=h.collider.GetType().Name,h.distance,normal=V(h.normal),boundsCenter=V(h.collider.bounds.center),boundsSize=V(h.collider.bounds.size),boss=!!h.collider.GetComponentInParent<ElevatorBossController>(),npc=!!h.collider.GetComponentInParent<VibeCoderNPC>()}).ToArray();
}
object Point(Vector3 point)
{
    float r=cc.radius+.03f;
    var overlap=Physics.OverlapCapsule(point+Vector3.up*(r+.08f),point+Vector3.up*(cc.height-r),r,~0,QueryTriggerInteraction.Ignore).Where(c=>!Own(c)).Select(c=>PathOf(c.transform)).ToArray();
    var floor=Physics.RaycastAll(point+Vector3.up*.18f,Vector3.down,.45f,~0,QueryTriggerInteraction.Ignore).Where(h=>!Own(h.collider)&&h.normal.y>.7f).Select(h=>new{path=PathOf(h.collider.transform),h.distance,normal=V(h.normal)}).ToArray();
    return new{position=V(point),overlap,floor};
}
var boss=ElevatorBossController.Instance;
return new {
    screen=GameStateManager.Instance.CurrentScreen.ToString(),health=player.Health,position=V(actual),radius=cc.radius,height=cc.height,center=V(cc.center),cc.isGrounded,flags=cc.collisionFlags.ToString(),
    boss=boss?new{position=V(boss.transform.position),state=boss.State.ToString(),boss.Hp,boss.ShieldHp}:null,
    direct=new[]{-2.4f,0f,2.4f}.Select(x=>{var destination=new Vector3(x,0,-6.3f);var delta=destination-foot;delta.y=0;var end=foot+delta.normalized*.6f;return new{destination=V(destination),fromActual=Hits(actual,actual+delta.normalized*.6f),fromGround=Hits(foot,end)};}).ToArray(),
    radial=Enumerable.Range(0,16).Select(i=>{float angle=i*22.5f*Mathf.Deg2Rad;var direction=new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle));return new{angle=i*22.5f,probes=new[]{.45f,.75f,1.05f,1.8f}.Select(d=>new{distance=d,hits=Hits(foot,foot+direction*d),point=Point(foot+direction*d)}).ToArray()};}).ToArray(),
    nearby=Physics.OverlapSphere(foot+Vector3.up,2.5f,~0,QueryTriggerInteraction.Ignore).Where(c=>!Own(c)).Select(c=>new{path=PathOf(c.transform),type=c.GetType().Name,center=V(c.bounds.center),size=V(c.bounds.size)}).ToArray(),
    threats=UnityEngine.Object.FindObjectsByType<VibeCoderNPC>(FindObjectsSortMode.None).Where(n=>n&&n.isActiveAndEnabled&&n.State==CoderAIState.Combat&&n.Health>0).Select(n=>new{n.name,n.IsEnforcer,n.IsGuru,n.Health,position=V(n.transform.position),distance=Vector3.Distance(actual,n.transform.position)}).OrderBy(n=>n.distance).Take(12).ToArray()
};
