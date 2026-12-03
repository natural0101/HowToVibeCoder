// ROOT ONLY. External evaluated class; never add this QA installer to Assets.
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

public static class F4WallInstallTransaction
{
    static string Hash(string path) { using(var h=SHA256.Create())return BitConverter.ToString(h.ComputeHash(File.ReadAllBytes(path))).Replace("-","").ToLowerInvariant(); }
    static void Require(bool ok,string message){if(!ok)throw new InvalidOperationException(message);}
    static string Project=>Path.GetFullPath(Path.Combine(Application.dataPath,".."));
    static string Resolve(string rel) {
        string p=Path.GetFullPath(Path.Combine(Project,rel));
        Require(p.StartsWith(Project+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase),"Path escapes project");return p;
    }
    static JObject Manifest(string package) {
        var m=JObject.Parse(File.ReadAllText(Path.Combine(package,"manifest.json")));
        Require(Path.GetFullPath((string)m["project"])==Project,"Wrong project");return m;
    }
    static Transform[] Walls()=>UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsSortMode.None)
        .Where(t=>t.name=="f4_wall" && t.parent && t.parent.name=="Floor4_Architecture").ToArray();
    static string Key(Transform t)=>GlobalObjectId.GetGlobalObjectIdSlow(t.gameObject).ToString();
    static string Relative(Transform root,Transform t)=>t==root?".":Relative(root,t.parent)+"/"+t.GetSiblingIndex()+":"+t.name;
    static string StableComponent(Component c,params string[] omit) {
        var j=JObject.Parse(EditorJsonUtility.ToJson(c));
        foreach(string key in new[]{"m_GameObject","m_CorrespondingSourceObject","m_PrefabInstance","m_PrefabAsset"}.Concat(omit))j.Remove(key);
        return j.ToString(Formatting.None);
    }
    static float[] V(Vector3 v)=>new[]{v.x,v.y,v.z};
    static float[] Q(Quaternion v)=>new[]{v.x,v.y,v.z,v.w};
    static string Structure(Transform root)=>JsonConvert.SerializeObject(new {
        transforms=root.GetComponentsInChildren<Transform>(true).Select(t=>new {path=Relative(root,t),p=V(t.localPosition),r=Q(t.localRotation),s=V(t.localScale),active=t.gameObject.activeSelf,layer=t.gameObject.layer,flags=(int)GameObjectUtility.GetStaticEditorFlags(t.gameObject)}).ToArray(),
        colliders=root.GetComponentsInChildren<Collider>(true).Select(c=>new {path=Relative(root,c.transform),type=c.GetType().FullName,state=StableComponent(c)}).ToArray(),
        renderers=root.GetComponentsInChildren<Renderer>(true).Select(r=>new {path=Relative(root,r.transform),state=StableComponent(r,"m_Materials")}).ToArray()
    });
    sealed class State {public string key,structure;public Vector3 min,max;}
    static Bounds BoundsOf(Transform wall) {
        var rs=wall.GetComponentsInChildren<Renderer>(true);Require(rs.Length==1,"Expected one renderer per wall");return rs[0].bounds;
    }
    static State[] Capture()=>Walls().Select(t=>new State{key=Key(t),structure=Structure(t),min=BoundsOf(t).min,max=BoundsOf(t).max}).ToArray();
    static void VerifyStructure(State[] before) {
        var after=Walls().ToDictionary(Key);Require(after.Count==before.Length,"Wall count changed");
        foreach(var s in before) {
            Require(after.ContainsKey(s.key),"Scene instance identity changed");var t=after[s.key];
            Require(Structure(t)==s.structure,"Transform/collider/renderer settings changed: "+s.key);
            var b=BoundsOf(t);Require(Vector3.Distance(b.min,s.min)<.0001f && Vector3.Distance(b.max,s.max)<.0001f,"Wall bounds changed");
        }
    }
    static void CheckFiles(JObject m) {
        foreach(var f in m["trackedFiles"]){string p=Resolve((string)f["path"]);Require(File.Exists(p)&&Hash(p)==(string)f["sha256"],"Stale file guard: "+f["path"]);}
    }
    static void Scope(JObject m) {
        Require(!Application.isPlaying && !EditorApplication.isPlayingOrWillChangePlaymode,"Edit mode required");
        Require(SceneManager.sceneCount==1,"Close other scenes before installation");
        var scene=SceneManager.GetActiveScene();Require(scene.path==(string)m["scene"] && !scene.isDirty,"Expected clean saved F4 scene");
        Require(Walls().Length==(int)m["instanceCount"],"Wall count mismatch");
        foreach(var t in Walls())Require(PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(t.gameObject)==(string)m["model"],"Unexpected wall prefab");
        var backing=AssetDatabase.LoadAssetAtPath<Material>((string)m["material"]);
        Require(backing && !EditorUtility.IsDirty(backing),"Backing material missing/dirty");
    }
    public static object Check(string package) {
        var m=Manifest(package);Scope(m);CheckFiles(m);
        Require(Hash(Path.Combine(package,"candidate.glb"))==(string)m["candidateSha256"],"Candidate hash mismatch");
        return new{status="PREFLIGHT_PASS_NO_CHANGES",walls=Walls().Length,model=(string)m["model"],backupRequired=true};
    }
    static void ImportedContract(JObject m) {
        Require(AssetDatabase.AssetPathToGUID((string)m["model"])==(string)m["modelGuid"],"Model GUID changed");
        var prefab=AssetDatabase.LoadAssetAtPath<GameObject>((string)m["model"]);Require(prefab,"Imported prefab missing");
        var filters=prefab.GetComponentsInChildren<MeshFilter>(true);var rs=prefab.GetComponentsInChildren<Renderer>(true);
        Require(filters.Length==1 && rs.Length==1 && filters[0].sharedMesh,"Imported hierarchy changed");
        var mesh=filters[0].sharedMesh;
        Require(mesh.triangles.Length/3==(int)m["expectedTriangles"] && mesh.subMeshCount==3,"Wrong imported mesh topology");
        Require(rs[0].sharedMaterials.Select(x=>x?x.name:"").SequenceEqual(m["expectedMaterialNames"].Select(x=>(string)x)),"Imported material names/order drift");
    }
    static int RebindAndVerify(JObject m,bool repair) {
        var backing=AssetDatabase.LoadAssetAtPath<Material>((string)m["material"]);int rebound=0;
        foreach(var t in Walls()) {
            var mf=t.GetComponentsInChildren<MeshFilter>(true).Single();var r=t.GetComponentsInChildren<Renderer>(true).Single();
            var sourceMf=PrefabUtility.GetCorrespondingObjectFromSource(mf);var sourceR=PrefabUtility.GetCorrespondingObjectFromSource(r);
            Require(sourceMf && sourceR && sourceMf.sharedMesh,"Broken corresponding source binding");
            var sourceMaterials=sourceR.sharedMaterials;int slot=Array.FindIndex(sourceMaterials,x=>x && x.name=="Gunmetal anodized");
            Require(slot>=0 && sourceMaterials.Count(x=>x && x.name=="Gunmetal anodized")==1,"Backing slot ambiguous");
            if(repair) {
                // Remove stale mesh/material overrides only. Keep every placement, collider, shadow and unrelated override.
                var modifications=PrefabUtility.GetPropertyModifications(t.gameObject)??Array.Empty<PropertyModification>();
                var keep=modifications.Where(p=>p.propertyPath!="m_Mesh"
                    && !p.propertyPath.StartsWith("m_Materials",StringComparison.Ordinal)).ToList();
                Require(keep.All(p=>p.target),"Unrelated prefab override lost its source target");
                keep.Add(new PropertyModification{target=sourceR,propertyPath="m_Materials.Array.data["+slot+"]",objectReference=backing,value=""});
                PrefabUtility.SetPropertyModifications(t.gameObject,keep.ToArray());
            }
            Require(mf.sharedMesh==sourceMf.sharedMesh,"Stale scene mesh after rebind");
            Require(AssetDatabase.GetAssetPath(mf.sharedMesh)==(string)m["model"],"Mesh from unexpected asset");
            var expected=sourceMaterials.ToArray();expected[slot]=backing;
            Require(r.sharedMaterials.SequenceEqual(expected),"Material slot mapping differs from current source");
            var mods=PrefabUtility.GetPropertyModifications(t.gameObject)??Array.Empty<PropertyModification>();
            Require(!mods.Any(p=>p.propertyPath=="m_Mesh"),"Mesh override survived");
            var materialMods=mods.Where(p=>p.target==sourceR && p.propertyPath.StartsWith("m_Materials",StringComparison.Ordinal)).ToArray();
            Require(materialMods.Length==1 && materialMods[0].propertyPath=="m_Materials.Array.data["+slot+"]" && materialMods[0].objectReference==backing,"Unexpected material override");
            rebound++;
        }
        return rebound;
    }
    public static object Install(string package,string backup) {
        var m=Manifest(package);Check(package);
        backup=Path.GetFullPath(backup);
        Require(!backup.StartsWith(Project+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase),"Backup must be outside project");
        Require(!Directory.Exists(backup),"Use a fresh backup directory");
        var states=Capture();Directory.CreateDirectory(backup);
        // All touched scene/model/source and all guarded material/config files, including their metas, before any mutation.
        foreach(var f in m["trackedFiles"]) {
            string rel=(string)f["path"],dest=Path.Combine(backup,rel);Directory.CreateDirectory(Path.GetDirectoryName(dest));
            File.Copy(Resolve(rel),dest);Require(Hash(dest)==(string)f["sha256"],"Backup verification failed");
        }
        File.Copy(Path.Combine(package,"manifest.json"),Path.Combine(backup,"manifest.json"));
        File.WriteAllText(Path.Combine(backup,"wall-invariants.json"),JsonConvert.SerializeObject(states.Select(s=>new{s.key,s.structure,min=V(s.min),max=V(s.max)}),Formatting.Indented));
        string sourcePath=Resolve((string)m["source"]);byte[] sourceBytes=File.ReadAllBytes(sourcePath);
        string source=File.ReadAllText(sourcePath),normalized=source.Replace("\r\n","\n"),old=(string)m["oldFunction"],replacement=(string)m["newFunction"];
        Require(normalized.Split(new[]{old},StringSplitOptions.None).Length==2,"Native function guard mismatch");
        string updated=normalized.Replace(old,replacement);if(source.Contains("\r\n"))updated=updated.Replace("\n","\r\n");
        bool bom=sourceBytes.Length>=3 && sourceBytes[0]==239 && sourceBytes[1]==187 && sourceBytes[2]==191;
        try {
            File.Copy(Path.Combine(package,"candidate.glb"),Resolve((string)m["model"]),true);
            File.WriteAllText(sourcePath,updated,new UTF8Encoding(bom));
            AssetDatabase.ImportAsset((string)m["model"],ImportAssetOptions.ForceSynchronousImport|ImportAssetOptions.ForceUpdate);
            ImportedContract(m);
            EditorSceneManager.OpenScene((string)m["scene"],OpenSceneMode.Single);
            int count=RebindAndVerify(m,true);VerifyStructure(states);
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            Require(EditorSceneManager.SaveScene(SceneManager.GetActiveScene()),"Scene save failed");
            // Deliberate second reimport and disk reload: catch the stale-mesh failure mode before acceptance.
            AssetDatabase.ImportAsset((string)m["model"],ImportAssetOptions.ForceSynchronousImport|ImportAssetOptions.ForceUpdate);
            EditorSceneManager.OpenScene((string)m["scene"],OpenSceneMode.Single);
            ImportedContract(m);RebindAndVerify(m,false);VerifyStructure(states);
            foreach(var f in m["trackedFiles"].Where(x=>!(bool)x["mutated"]))Require(Hash(Resolve((string)f["path"]))==(string)f["sha256"],"Untouched guard changed: "+f["path"]);
            Require(Hash(Resolve((string)m["model"]))==(string)m["candidateSha256"],"Installed GLB hash mismatch");
            var result=new{status="INSTALLED_REIMPORT_RELOAD_VERIFIED",walls=count,meshOverrides=0,backingMappedBySourceName=true,transformsCollidersPreserved=true,backup,
                files=m["trackedFiles"].Select(f=>new{path=(string)f["path"],sha256=Hash(Resolve((string)f["path"]))}).ToArray()};
            File.WriteAllText(Path.Combine(backup,"install-receipt.json"),JsonConvert.SerializeObject(result,Formatting.Indented));return result;
        } catch(Exception failure) {
            try {
                foreach(var f in m["trackedFiles"]){string rel=(string)f["path"];File.Copy(Path.Combine(backup,rel),Resolve(rel),true);}
                AssetDatabase.ImportAsset((string)m["model"],ImportAssetOptions.ForceSynchronousImport|ImportAssetOptions.ForceUpdate);
                EditorSceneManager.OpenScene((string)m["scene"],OpenSceneMode.Single);CheckFiles(m);VerifyStructure(states);
                File.WriteAllText(Path.Combine(backup,"rollback-receipt.json"),JsonConvert.SerializeObject(new{status="ROLLED_BACK_VERIFIED",error=failure.ToString()},Formatting.Indented));
            } catch(Exception rollback) {throw new AggregateException("Install failed AND rollback needs root attention",failure,rollback);}
            throw new InvalidOperationException("Wall install failed; original files and scene restored",failure);
        }
    }
}

return F4WallInstallTransaction.Install("D:/Codex/2026-11-30/x20/work/review_repair/env03_security/safe_wall_package", "D:/Codex/2026-11-30/x20/work/review_repair/env03_security/safe_wall_package/backup_"+System.DateTime.UtcNow.ToString("yyyyMMdd_HHmmss"));
