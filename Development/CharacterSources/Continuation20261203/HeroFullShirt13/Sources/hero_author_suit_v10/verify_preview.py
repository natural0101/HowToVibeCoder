from pathlib import Path
import bpy,json,math,hashlib,collections
O=Path(__file__).parent
bpy.ops.wm.open_mainfile(filepath=str(O/'Hero_Suit3_Preview.blend'));rig=bpy.data.objects['Armature']
deps=bpy.context.evaluated_depsgraph_get();shared=collections.defaultdict(list);rows=[]
for o in bpy.data.objects:
    if not o.name.startswith('MODULE_') or o.type!='MESH' or 'source_license' not in o:continue
    me=o.data;ev=o.evaluated_get(deps);posed=ev.to_mesh()
    assert len(me.vertices)==len(posed.vertices)
    attr=me.attributes['WeldedSourceVertex']
    for v,a in zip(posed.vertices,attr.data):shared[a.value].append(v.co.copy())
    weights=[sum(g.weight for g in v.groups) for v in me.vertices]
    row={'module':o.name,'vertices':len(me.vertices),'faces':len(me.polygons),'degenerateFaces':sum(p.area<1e-14 for p in me.polygons),'posedDegenerateFaces':sum(p.area<1e-14 for p in posed.polygons),'weightMaxError':max(abs(w-1) for w in weights),'maxInfluences':max(len(v.groups) for v in me.vertices),'finite':all(math.isfinite(c) for v in posed.vertices for c in v.co),'hasUV':bool(me.uv_layers),'oneSharedRig':len(o.modifiers)==1 and o.modifiers[0].object==rig}
    rows.append(row);ev.to_mesh_clear()
seams=[v for v in shared.values() if len(v)>1];delta=max((p-pp[0]).length for pp in seams for p in pp)
assert delta==0
assert all(r['finite'] and r['hasUV'] and r['oneSharedRig'] and r['weightMaxError']<1e-5 and r['maxInfluences']<=4 for r in rows)
assert all(r['degenerateFaces']==0 and r['posedDegenerateFaces']==0 for r in rows)
report={'status':'CPU_PASS_VISUAL_PENDING','modules':rows,'moduleCount':len(rows),'rigBones':len(rig.data.bones),'posedSharedSeamVertices':len(seams),'posedSeamDeltaMax':delta,'blendSHA256':hashlib.sha256((O/'Hero_Suit3_Preview.blend').read_bytes()).hexdigest(),'sourceHashes':{p.name:hashlib.sha256(p.read_bytes()).hexdigest() for p in (O.parents[1]/'CC0Sources/toigo_male_suit_3').iterdir() if p.is_file()}}
(O/'cpu_check.json').write_text(json.dumps(report,indent=2));print(json.dumps({k:v for k,v in report.items() if k not in ['modules','sourceHashes']}))
