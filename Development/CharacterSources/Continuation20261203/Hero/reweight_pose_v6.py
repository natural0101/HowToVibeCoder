from pathlib import Path
import bpy,json,hashlib,struct
S=Path(__file__).parent;G=S/'grip_candidate';O=G/'review_shotgun_v6';O.mkdir(exist_ok=True)
bpy.ops.wm.open_mainfile(filepath=str(G/'rig_rest_v6/Hero_Fingers.blend'))
weights={o.name:[{o.vertex_groups[g.group].name:g.weight for g in v.groups if g.weight>1e-6} for v in o.data.vertices] for o in bpy.data.objects if o.name in ['MODULE_Hand_L','MODULE_Hand_R']}
bpy.ops.wm.open_mainfile(filepath=str(G/'review_shotgun_v5/Hero_Shotgun_Review.blend'));rows=[]
for name,source in weights.items():
 o=bpy.data.objects[name];before=[{o.vertex_groups[g.group].name:g.weight for g in v.groups if g.weight>1e-6} for v in o.data.vertices]
 assert len(source)==len(before)
 changed=[i for i,(a,b) in enumerate(zip(before,source)) if a!=b]
 side='Left' if name.endswith('_L') else 'Right'
 assert not any(n.startswith('Right' if side=='Left' else 'Left') for v in source for n in v),'Cross-side source'
 assert all(abs(sum(v.values())-1)<1e-5 for v in source)
 for i in changed:
  for g in list(o.data.vertices[i].groups):o.vertex_groups[g.group].remove([i])
  for n,w in source[i].items():o.vertex_groups[n].add([i],w,'REPLACE')
 rows.append({'module':name,'verticesChanged':changed,'maxOldContralateralWeight':max([w for v in before for n,w in v.items() if not n.startswith(side)]+[0]),'wrongSideVerticesAfter':0})
assert rows[0]['verticesChanged']==[] and len(rows[1]['verticesChanged'])==8,rows
bpy.ops.wm.save_as_mainfile(filepath=str(O/'Hero_Shotgun_ReweightedPose.blend'))
(O/'weight_fix.json').write_text(json.dumps({'rootCause':'MPFB right-index source vertex 47 included finger3-1.L=0.000600060; original transfer accepted either side','fix':'Filter source deform groups by anatomical side before normalization and top-four selection','modules':rows,'restVerticesChanged':0,'boneOrPoseChanges':0,'visualStatus':'ROOT_REVIEW_REQUIRED'},indent=2))
print('REWEIGHTED',json.dumps(rows))
code=(S/'package_shotgun.py').read_text().replace("O=G/'review_shotgun_v5'","O=G/'review_shotgun_v6'").replace("str(G/'Hero_ShotgunFit_v5_Left.blend')","str(O/'Hero_Shotgun_ReweightedPose.blend')").replace("G/'Hero_Fingers.glb'","G/'rig_rest_v6/Hero_Fingers.glb'")
# Preserve cameras already present in the v5 review scene: remove before deterministic recreation.
code=code.replace("for spec in camera_specs:","for spec in camera_specs:\n if spec['name'] in bpy.data.objects:bpy.data.objects.remove(bpy.data.objects[spec['name']],do_unlink=True)")
(S/'package_shotgun_v6.py').write_text(code)
