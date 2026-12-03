from pathlib import Path
import json,shutil,difflib
stage=Path(__file__).parent
project=Path(r'C:\Users\se-20\.gemini\antigravity\scratch\HowToVibeCoder_Unity')
(stage/'Editor').mkdir(parents=True,exist_ok=True)
patches=[]
name='UpperFloorTaskLightingBuilder.cs'
source=project/'Assets/Scripts/Editor'/name
before=source.read_text(encoding='utf-8-sig');s=before
def replace(old,new):
    global s
    if s.count(old)!=1:raise RuntimeError('Expected unique block: '+old[:100])
    patches.append(dict(target=str(source),old=old,new=new));s=s.replace(old,new)
replace('using UnityEditor;','using UnityEditor;\nusing System;\nusing System.Collections.Generic;\nusing System.Linq;\nusing Object = UnityEngine.Object;')
replace('''            var root=new GameObject("Floor"+floor+"_LocalTaskLighting").transform;''','''            var root=new GameObject("Floor"+floor+"_LocalTaskLighting").transform;
            ReadActualDiffusers();''')
replace('''                foreach(float x in new[]{-20f,-15f,-10f})foreach(float z in new[]{13f,7f,1f})
                    Spot(root,"TradingTask",new Vector3(x,4.45f,z),new Vector3(x,.75f,z),
                        new Color(1,.94f,.84f),20,8,80,true);''','''                foreach(float x in new[]{-20f,-15f,-10f})foreach(float z in new[]{13f,7f,1f})
                {
                    var target=new Vector3(x,.82f,z-.8f);
                    // Outer keys sit below the actual luminous strip. The middle three are softer cross-fill;
                    // keep their X=-15 identity for the root-owned four-map shadow budget.
                    var origin=x==-15f ? new Vector3(x,4.56f,z-.8f) : DiffuserBelow(target,4,5);
                    Spot(root,"TradingTask",origin,target,new Color(1,.95f,.86f),x==-15f?20:28,7,62,true);
                }''')
replace('''new Vector3(-6.5f,3.7f,13.2f),new Vector3(-8,1.35f,16),
                    new Color(.90f,.95f,1),12,5.5f,55,true''','''new Vector3(-6.5f,2.9f,13.4f),new Vector3(-8,1.58f,16),
                    new Color(.90f,.95f,1),24,5.2f,48,true''')
replace('''                foreach(float x in new[]{16f,20f,24f})
                    Spot(root,"ArchiveServiceTask",new Vector3(x,3.22f,-13),new Vector3(x,1f,-13),
                        new Color(.96f,.95f,.89f),7,5.5f,90,false);''','''                // Cabinet normals face +Z. Aim from the aisle in front, not down behind each cabinet bank.
                foreach(float x in new[]{16f,20f,24f})foreach(float rowZ in new[]{-9f,-17.5f})
                {
                    var target=new Vector3(x,1.28f,rowZ+.37f);
                    Spot(root,"ArchiveCabinetTask",DiffuserBelow(new Vector3(x,0,rowZ+1.5f),3,4),target,
                        new Color(.91f,.96f,1),14,5.5f,78,false);
                }
                foreach(float x in new[]{17f,22f})
                {
                    var target=new Vector3(x,.96f,-13);
                    Spot(root,"ArchiveServiceTask",DiffuserBelow(target,3,4),target,
                        new Color(1,.96f,.87f),12,5.5f,68,false);
                }
                Spot(root,"ArchiveCeilingReturn",new Vector3(20,1.3f,-13),new Vector3(20,3.4f,-13),
                    new Color(.92f,.96f,1),1.6f,3.5f,110,false);''')
replace('new Color(1f,.91f,.77f),18,8,75,false','new Color(1f,.91f,.77f),28,8,75,false')
replace('if(light.name=="CeilingLight")light.intensity=6;','if(light.name=="CeilingLight")light.intensity=3;')
replace('''                Spot(root,"PolygraphTask",new Vector3(-20,3.13f,-6.8f),new Vector3(-20,.75f,-7),
                    new Color(.93f,.96f,1),7,5.5f,92,true);''','''                foreach(float x in new[]{-20f,-16f})
                {
                    var target=new Vector3(x,.86f,-7);
                    Spot(root,"PolygraphTask",DiffuserBelow(target,3,4),target,
                        new Color(.93f,.96f,1),16,5.5f,70,false);
                }
                // Small local return from the light tabletops; no global ambient/exposure lift.
                Spot(root,"PolygraphCeilingReturn",new Vector3(-18.5f,1.4f,-7.2f),new Vector3(-18.5f,3.3f,-7.2f),
                    new Color(.93f,.96f,1),1.2f,3,115,false);''')
replace('''new Vector3(-11.5f,3.7f,12.2f),new Vector3(-13,1.35f,15),
                    new Color(.90f,.95f,1),10,5.5f,55,true''','''new Vector3(-11.5f,2.95f,12.4f),new Vector3(-13,1.60f,15),
                    new Color(.90f,.95f,1),22,5.2f,48,true''')
replace('''                foreach(int side in new[]{-1,1})foreach(float z in new[]{12f,-6f})
                    Spot(root,"SecurityWorkstation",new Vector3(side*14,z<0?3.15f:6.8f,z),new Vector3(side*16,.75f,z),
                        new Color(.90f,.96f,1),z<0?7:32,z<0?6:11,90,true);''','''                foreach(int side in new[]{-1,1})
                    Spot(root,"SecurityWorkstation",new Vector3(side*14,6.8f,12),new Vector3(side*16,.75f,12),
                        new Color(.90f,.96f,1),32,11,90,true);''')
replace('''        static void Spot(Transform parent''','''        static readonly List<Bounds> diffusers=new();
        static void ReadActualDiffusers()
        {
            diffusers.Clear();
            foreach(var renderer in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                var filter=renderer.GetComponent<MeshFilter>();if(!filter || !filter.sharedMesh)continue;
                var mesh=filter.sharedMesh;var materials=renderer.sharedMaterials;
                for(int slot=0;slot<Mathf.Min(materials.Length,mesh.subMeshCount);slot++)
                {
                    if(!materials[slot] || materials[slot].name!="Recessed linear diffuser")continue;
                    var local=mesh.GetSubMesh(slot).bounds;bool first=true;Bounds world=default;
                    for(int i=0;i<8;i++)
                    {
                        var p=renderer.transform.TransformPoint(new Vector3((i&1)==0?local.min.x:local.max.x,(i&2)==0?local.min.y:local.max.y,(i&4)==0?local.min.z:local.max.z));
                        if(first){world=new Bounds(p,Vector3.zero);first=false;}else world.Encapsulate(p);
                    }
                    if(world.size.y>.06f || Mathf.Max(world.size.x,world.size.z)<1f)
                        throw new InvalidOperationException("Imported diffuser submesh bounds are not a thin luminous strip: "+renderer.name+" "+world);
                    diffusers.Add(world);
                }
            }
            if(diffusers.Count==0)throw new InvalidOperationException("No actual ceiling diffuser submeshes found");
            Debug.Log("TASK_LIGHTING actualDiffusers="+diffusers.Count+" origins=80mm below imported luminous face; exposure unchanged");
        }
        static Vector3 DiffuserBelow(Vector3 target,float minimumHeight,float maximumHeight)
        {
            var candidates=diffusers.Where(b=>b.center.y>minimumHeight && b.center.y<maximumHeight)
                .OrderBy(b=>new Vector2(b.center.x-target.x,b.center.z-target.z).sqrMagnitude).ToArray();
            if(candidates.Length==0)throw new InvalidOperationException("No real fixture at required room height near "+target);
            var bounds=candidates[0];
            if(new Vector2(bounds.center.x-target.x,bounds.center.z-target.z).magnitude>4f)
                throw new InvalidOperationException("Task surface is more than 4m from a real fixture: "+target);
            return new Vector3(bounds.center.x,bounds.min.y-.08f,bounds.center.z);
        }
        static void Spot(Transform parent''')
(stage/'Editor'/name).write_text(s,encoding='utf-8')
(stage/(name+'.diff')).write_text(''.join(difflib.unified_diff(before.splitlines(True),s.splitlines(True),fromfile='live/'+name,tofile='staged/'+name)),encoding='utf-8')
name='DepartmentEnvironmentFitoutBuilder.cs';source=project/'Assets/Scripts/Editor'/name
before=source.read_text(encoding='utf-8-sig');s=before
replace('CeilingTile(asset,parent,new Vector3(x,3.45f,z),z==-12);','CeilingTile(asset,parent,new Vector3(x,3.45f,z),true);')
(stage/'Editor'/name).write_text(s,encoding='utf-8')
(stage/(name+'.diff')).write_text(''.join(difflib.unified_diff(before.splitlines(True),s.splitlines(True),fromfile='live/'+name,tofile='staged/'+name)),encoding='utf-8')
(stage/'patches.json').write_text(json.dumps(patches,indent=2),encoding='utf-8')
shutil.copyfile(stage.parent/'model_audit/compile_staged.py',stage/'compile_staged.py')
print('Staged',len(patches),'unique patches in two sources; no live writes.')
