"""Scoped accessory skin repair over the frozen accepted cuff/cloth source."""
from pathlib import Path
import bpy,json,hashlib,struct
from mathutils import Vector
O=Path(__file__).parent
bpy.ops.wm.open_mainfile(filepath=str(O/'review_r3/Hero_Garment19_Neutral.blend'))
def signature(ob,skin=True):
    h=hashlib.sha256()
    for v in ob.data.vertices:
        h.update(struct.pack('<3f',*v.co))
        if skin:
            for g in v.groups:h.update((ob.vertex_groups[g.group].name+':'+repr(g.weight)).encode())
    for face in ob.data.polygons:h.update(str(tuple(face.vertices)).encode())
    for n in ob.data.corner_normals:h.update(struct.pack('<3f',*n.vector))
    for layer in ob.data.uv_layers:
        for uv in layer.data:h.update(struct.pack('<2f',*uv.uv))
    return h.hexdigest()
modules=[o for o in bpy.data.objects if o.type=='MESH' and o.name.startswith('MODULE_')]
geometry={o.name:signature(o,False) for o in modules}
cloth={o.name:signature(o) for o in modules if o.name.startswith('MODULE_Shirt')}
changes={}
def assign(ob,v,w):
    for g in list(v.groups):ob.vertex_groups[g.group].remove([v.index])
    for name,value in w.items():
        if value>1e-8:ob.vertex_groups[name].add([v.index],value,'REPLACE')
for index in range(1,7):
    ob=bpy.data.objects['MODULE_Button_'+str(index)];bone=('Left' if index<=3 else 'Right')+'LowerArm'
    for vertex in ob.data.vertices:assign(ob,vertex,{bone:1.0})
    changes[ob.name]=len(ob.data.vertices)
for name in ['MODULE_BreastPocket','MODULE_JacketBody']:
    ob=bpy.data.objects[name];changed=0
    for vertex in ob.data.vertices:
        w={ob.vertex_groups[g.group].name:g.weight for g in vertex.groups}
        if name=='MODULE_BreastPocket':strength=1.0
        else:
            d=vertex.co-Vector((.073,-.085,1.274))
            radius=max(abs(d.x)/.058,abs(d.y)/.040,abs(d.z)/.055)
            strength=max(0,min(1,(1.6-radius)/.6));strength=strength*strength*(3-2*strength)
        moved=0
        for bone in list(w):
            if bone.endswith(('UpperArm','LowerArm','Hand')):
                amount=w[bone]*strength;w[bone]-=amount;moved+=amount
        if moved>1e-8:
            w['Chest']=w.get('Chest',0)+moved
            assign(ob,vertex,w);changed+=1
    changes[name]=changed
assert all(signature(o,False)==geometry[o.name] for o in modules)
assert all(signature(bpy.data.objects[name])==value for name,value in cloth.items())
bpy.ops.wm.save_as_mainfile(filepath=str(O/'Hero_Garment20_Neutral.blend'))
report={'status':'ROOT_LEFT_RIGHT_PIXEL_REVIEW_PENDING','weightChanges':changes,'allGeometryNormalsUVUnchanged':True,'shirtClothIncludingCuffsBitExact':True,'clothSignatures':cloth,'moduleCount':33,'bones':49}
(O/'detail20_receipt.json').write_text(json.dumps(report,indent=2));print(json.dumps({k:v for k,v in report.items() if k!='clothSignatures'}))
