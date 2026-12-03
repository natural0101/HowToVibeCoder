"""Rebuild identical native hm08, fit original CC0 topology before native pose.
CPU geometry only; no rendering, export, Assets mutation or protected identity edits.
"""
from pathlib import Path
import bpy,json,runpy,ast,sys
from mathutils import Vector
from bl_ext.blender_org.mpfb.entities.clothes.mhclo import Mhclo
from bl_ext.blender_org.mpfb.services.clothesservice import ClothesService
O=Path(__file__).parent;sys.path.insert(0,str(O))
from source_mesh import load,SOURCE
R=O.parents[2]/'HeroAuthorSuit10/NativeBuilder'
H=runpy.run_path(str(R/'source.py'))
raw,uv,faces,face_uv=load(); state={}

def fit(human,rig):
    me=bpy.data.meshes.new('AuthorSuit3');me.from_pydata([(x,-z,y) for x,y,z in raw],[],faces);me.update()
    ob=bpy.data.objects.new('AuthorSuit3',me);bpy.context.scene.collection.objects.link(ob)
    layer=me.uv_layers.new(name='AuthorUV')
    for p,indices in zip(me.polygons,face_uv):
        for li,ui in zip(p.loop_indices,indices): layer.data[li].uv=uv[ui]
    mh=Mhclo();mh.load(str(SOURCE/'male_casualsuit03.mhclo'));mh.clothes=ob
    assert len(mh.verts)==len(raw)==len(raw)
    ClothesService.fit_clothes_to_human(ob,human,mh,set_parent=False)
    ClothesService.interpolate_weights(human,ob,rig,mh)
    mod=ob.modifiers.new('NativeMPFBPose','ARMATURE');mod.object=rig
    state['cloth']=ob
    state['native_vertices']=len(human.data.vertices)
    state['native_armature']=len(rig.data.bones)

def bake(human,rig):
    bpy.context.view_layer.update();ob=state['cloth'];ev=ob.evaluated_get(bpy.context.evaluated_depsgraph_get());me=ev.to_mesh()
    state['points']=[v.co.copy() for v in me.vertices];ev.to_mesh_clear()
    state['native_cloth_weights']=[{ob.vertex_groups[g.group].name:g.weight for g in v.groups} for v in ob.data.vertices]
    ob.modifiers.clear()

def transform(fn): state['points']=[fn(p) for p in state['points']]

def finish(pivot,boost):
    for p in state['points']:
        if p.z>pivot.z-.03:
            w=max(0,min(1,(p.z-(pivot.z-.03))/.065));w=w*w*(3-2*w);d=p-pivot
            p[:]=pivot+Vector((d.x*(1+(boost-1)*w),d.y*(1+(boost-1)*.88*w),d.z*(1+(boost-1)*.74*w)))

text=H['text']
text=text.replace('rig = HumanService.add_builtin_rig(human, "default")','rig = HumanService.add_builtin_rig(human, "default")\n    _fit_author(human, rig)')
text=text.replace('bpy.data.objects.remove(human, do_unlink=True)','_bake_author(human, rig)\n    bpy.data.objects.remove(human, do_unlink=True)')
text=text.replace('    # Subtle heroic head scale', '    _transform_author(xform_pt)\n\n    # Subtle heroic head scale')
text=text.replace('    body_obj.data.update()\n    set_smooth(body_obj)\n    return body_obj, joints','    _finish_author(neck_pivot, head_boost)\n    body_obj.data.update()\n    set_smooth(body_obj)\n    return body_obj, joints')
tree=ast.parse(text);tree.body=[n for n in tree.body if isinstance(n,ast.FunctionDef) and n.name=='build_mpfb_hero']
H.update(_fit_author=fit,_bake_author=bake,_transform_author=transform,_finish_author=finish)
exec(compile(tree,'author_native_fit','exec'),H)
body,joints=H['build_mpfb_hero']()
ob=state['cloth']
for v,p in zip(ob.data.vertices,state['points']):v.co=p
report={'source':'MakeHuman system male_casualsuit03','license':'CC0','nativeBaseVertices':state['native_vertices'],'nativeRigBones':state['native_armature'],'clothVertices':len(raw),'quads':len(faces),'points':[list(p) for p in state['points']],'body':[list(v.co) for v in body.data.vertices],'nativeWeights':state['native_cloth_weights']}
(O/'native_fit.json').write_text(json.dumps(report,separators=(',',':')))
print('NATIVE_FITTING_COMPLETE',len(raw),len(body.data.vertices))
