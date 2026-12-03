// Read-only queries at the observed failure location. Does not move the player or alter the scene.
using System;
using System.Linq;
using UnityEngine;
using HowToVibeCoder.Player;
var player=PlayerFPSController.Instance;
if(!player)throw new InvalidOperationException("Floor1 player required");
var cc=player.GetComponent<CharacterController>();
var from=new Vector3(-14.4738741f,.08f,-16.3252754f);
float physical=cc.radius,padded=physical+.015f;
bool Own(Collider c)=>c.transform.IsChildOf(player.transform);
Vector3 Lower(Vector3 p,float r)=>p+Vector3.up*(r+.08f);
Vector3 Upper(Vector3 p,float r)=>p+Vector3.up*(cc.height-r);
Collider[] Overlaps(Vector3 p,float r)=>Physics.OverlapCapsule(Lower(p,r),Upper(p,r),r,~0,QueryTriggerInteraction.Ignore).Where(c=>!Own(c)).ToArray();
RaycastHit[] Cast(Vector3 p,Vector3 dir,float length,float r)=>Physics.CapsuleCastAll(Lower(p,r),Upper(p,r),r,dir,length,~0,QueryTriggerInteraction.Ignore).Where(h=>!Own(h.collider)).ToArray();
var initial=Overlaps(from,padded);var bodyOverlap=Overlaps(from,physical);
return new {
    position=new[]{from.x,from.y,from.z},physical,padded,
    initialPadding=initial.Select(c=>c.name).ToArray(),physicalStartOverlaps=bodyOverlap.Select(c=>c.name).ToArray(),
    directions=Enumerable.Range(0,16).Select(i=>{
        float angle=i*22.5f*Mathf.Deg2Rad,length=1.05f;var direction=new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle));var to=from+direction*length;
        var old=Cast(from,direction,length,padded);var body=Cast(from,direction,length,physical);var endpoint=Overlaps(to,padded);var reverse=Cast(to,-direction,length,padded);
        bool allowed=old.Length==0 || initial.Length>0&&old.All(h=>h.distance<=.001f&&initial.Contains(h.collider))&&bodyOverlap.Length==0&&body.Length==0&&endpoint.Length==0&&reverse.All(h=>initial.Contains(h.collider)&&h.distance>=length-.045f);
        return new{angle=i*22.5f,allowed,old=old.Select(h=>new{name=h.collider.name,h.distance}).ToArray(),body=body.Select(h=>new{name=h.collider.name,h.distance}).ToArray(),endpoint=endpoint.Select(c=>c.name).ToArray(),reverse=reverse.Select(h=>new{name=h.collider.name,h.distance}).ToArray()};
    }).ToArray()
};
