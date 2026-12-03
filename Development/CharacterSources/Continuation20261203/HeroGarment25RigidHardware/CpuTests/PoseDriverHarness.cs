using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HowToVibeCoder.Player;
using UnityEngine;

static class PoseDriverHarness
{
    static int checks;
    static string json;
    static HeroWeaponPoseDriver.Profile profile;
    static void Check(bool ok,string message){checks++;if(!ok)throw new Exception(message);}
    static float Error(Quaternion a,Quaternion b)
    {
        float plus=Math.Max(Math.Max(Math.Abs(a.x-b.x),Math.Abs(a.y-b.y)),Math.Max(Math.Abs(a.z-b.z),Math.Abs(a.w-b.w)));
        float minus=Math.Max(Math.Max(Math.Abs(a.x+b.x),Math.Abs(a.y+b.y)),Math.Max(Math.Abs(a.z+b.z),Math.Abs(a.w+b.w)));
        return Math.Min(plus,minus);
    }
    static (GameObject,Dictionary<string,Transform>) Rig(bool importedRoot = false)
    {
        var root=new GameObject("Hero90s_Unity");var map=new Dictionary<string,Transform>();
        var arm=importedRoot?root:new GameObject("Armature");
        if(!importedRoot)arm.transform.SetParent(root.transform,false);map.Add("Armature",arm.transform);
        foreach(var b in profile.bones)
        {
            var go=new GameObject(b.name);go.transform.SetParent(map[b.parent],false);
            go.transform.localPosition=b.restPosition;go.transform.localRotation=b.restRotation;map.Add(b.name,go.transform);
        }
        foreach(var n in profile.modules){var go=new GameObject(n);go.transform.SetParent(arm.transform,false);map.Add(n,go.transform);}
        var socket=new GameObject("Socket_Weapon_R");socket.transform.SetParent(map["RightHand"],false);map.Add(socket.name,socket.transform);
        var skin=map[profile.modules[0]].gameObject.Add<SkinnedMeshRenderer>();skin.bones=profile.bones.Select(b=>map[b.name]).ToArray();skin.sharedMesh=new Mesh{bindposes=new Matrix4x4[49]};
        return (root,map);
    }
    static HeroWeaponPoseDriver Create(GameObject root,Dictionary<string,Transform> map)
    {
        Check(HeroWeaponPoseDriver.TryCreate(root,map["Socket_Weapon_R"],json,out var driver,out var error),error);
        Check(driver.DrivenBoneCount==36,"Wrong driven count");return driver;
    }
    static void Reject(Action<GameObject,Dictionary<string,Transform>> mutate,string label)
    {
        var(root,map)=Rig();mutate(root,map);
        Check(!HeroWeaponPoseDriver.TryCreate(root,map["Socket_Weapon_R"],json,out var driver,out _),label);
        Check(driver==null,label+" published driver");
    }
    public static int Main(string[] args)
    {
        json=File.ReadAllText(args[0]);profile=JsonUtility.FromJson<HeroWeaponPoseDriver.Profile>(json);
        // The glTF importer exposes Armature as the prefab root. RuntimeModelLoader renames it.
        var (imported, importedMap)=Rig(true);var importedDriver=Create(imported,importedMap);
        Check(importedMap["Hips"].parent==imported.transform,"Fixture not actual imported-root hierarchy");
        importedDriver.Apply(true,35,1);importedDriver.Release();
        foreach(var b in profile.bones)Check(Error(importedMap[b.name].localRotation,b.restRotation)<1e-6,"Imported-root reset "+b.name);
        var (badRoot,badMap)=Rig(true);var wrongParent=new GameObject("WrongRoot");wrongParent.transform.SetParent(badRoot.transform,false);
        badMap["Hips"].SetParent(wrongParent.transform,false);
        Check(!HeroWeaponPoseDriver.TryCreate(badRoot,badMap["Socket_Weapon_R"],json,out _,out _),"Unrelated renamed parent accepted");
        var (badSpine,spineMap)=Rig(true);spineMap["Spine"].SetParent(badSpine.transform,false);
        Check(!HeroWeaponPoseDriver.TryCreate(badSpine,spineMap["Socket_Weapon_R"],json,out _,out _),"Root exception leaked to Spine");
        var(root,map)=Rig();var driver=Create(root,map);
        Check(!driver.IsActive,"Initialization changed wardrobe pose");
        foreach(var b in profile.bones)Check(Error(map[b.name].localRotation,b.restRotation)<1e-6f,"Initialization mutated "+b.name);
        Check(!driver.Apply(false,0,1),"Idle acquired pose");
        var weapon=new GameObject("weapon_shotgun_90s");driver.MountShotgun(weapon.transform);
        Check(weapon.transform.parent==map["Socket_Weapon_R"],"Weapon wrong parent");
        Check((weapon.transform.localPosition-profile.mountPosition).sqrMagnitude<1e-12,"Weapon mount position");
        Check(Error(weapon.transform.localRotation,profile.mountRotation)<1e-7,"Weapon mount quaternion");
        Check((weapon.transform.localScale-Vector3.one).sqrMagnitude==0,"Weapon scaled");
        Check(driver.Apply(true,0,1),"Shotgun not active");
        foreach(var b in profile.bones)
        {
            var target=b.driven?b.restRotation*b.rotationDelta:b.restRotation;
            Check(Error(map[b.name].localRotation,target)<1e-6,"Pose target "+b.name);
            Check((map[b.name].localPosition-b.restPosition).sqrMagnitude<1e-12,"Bone translation changed");
            Check((map[b.name].localScale-Vector3.one).sqrMagnitude==0,"Bone stretched");
        }
        var relative=weapon.transform.InverseTransformPoint(map["LeftHand"].position);
        var relativeRotation=Quaternion.Inverse(weapon.transform.rotation)*map["LeftHand"].rotation;
        root.transform.localRotation=Quaternion.AngleAxis(53,new Vector3(0,1,0));
        foreach(float pitch in new[]{-45f,0f,45f,180f})
        {
            driver.Apply(true,pitch,1);
            Check((weapon.transform.InverseTransformPoint(map["LeftHand"].position)-relative).sqrMagnitude<1e-10,"Left contact moves relative to gun during aim");
            Check(Error(Quaternion.Inverse(weapon.transform.rotation)*map["LeftHand"].rotation,relativeRotation)<1e-5,"Left wrist twists during aim");
        }
        driver.Release();Check(!driver.IsActive,"Release active flag");
        foreach(var b in profile.bones)Check(Error(map[b.name].localRotation,b.restRotation)<1e-6,"Release failed "+b.name);
        // A second release must not overwrite the next owner's legacy arm pose.
        var legacy=Quaternion.AngleAxis(20,Vector3.right)*map["LeftHand"].localRotation;map["LeftHand"].localRotation=legacy;
        driver.Release();Check(Error(map["LeftHand"].localRotation,legacy)<1e-6,"Inactive release fights legacy owner");
        foreach(var state in new[]{"bare","uzi","net","belt","solder","downed","carry","emote","disabled"})
        {
            driver.Apply(true,20,1);Check(!driver.Apply(false,0,1),"Exit "+state);
            foreach(var b in profile.bones.Where(b=>b.driven))Check(Error(map[b.name].localRotation,b.restRotation)<1e-6,"Finger/arm leak after "+state);
        }
        Reject((r,m)=>m["LeftIndexDistal"].gameObject.name="Missing","Missing finger");
        Reject((r,m)=>{var d=new GameObject("LeftHand");d.transform.SetParent(r.transform,false);},"Duplicate joint");
        Reject((r,m)=>m["MODULE_ShirtSleeve_L"].gameObject.name="MissingSleeve","Missing semantic sleeve");
        Reject((r,m)=>m["LeftHand"].localRotation=Quaternion.AngleAxis(45,Vector3.right)*m["LeftHand"].localRotation,"Wrong rest pose");
        Reject((r,m)=>m["LeftHand"].localScale=new Vector3(2,1,1),"Scaled anatomy");
        Reject((r,m)=>r.Add<Animator>().runtimeAnimatorController=new object(),"Animator conflict");
        Reject((r,m)=>r.Add<Animation>().clips=1,"Legacy action conflict");
        Reject((r,m)=>m[profile.modules[0]].gameObject.GetComponentsInChildren<SkinnedMeshRenderer>(true)[0].bones[0]=new GameObject("OtherRig").transform,"Foreign skeleton");
        Check(!HeroWeaponPoseDriver.TryCreate(root,map["Socket_Weapon_R"],"{}",out _,out _),"Malformed schema accepted");
        Console.WriteLine("PASS "+checks+" checks; actual driver under managed Unity test adapter, not Unity acceptance.");return 0;
    }
}
