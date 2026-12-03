"""Read-only source/ray/UV diagnosis at actual root wardrobe camera coordinates."""
from pathlib import Path
import bpy,json,math,collections,numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
O=Path(__file__).parent
bpy.ops.wm.open_mainfile(filepath=str(O/'review_r4/Hero_Garment20_Neutral.blend'))
objects={}
for ob in bpy.data.objects:
    if ob.type=='MESH' and ob.name.startswith('MODULE_'):
        me=ob.data;me.calc_loop_triangles()
        objects[ob.name]=(ob,BVHTree.FromPolygons([ob.matrix_world@v.co for v in me.vertices],[tuple(t.vertices) for t in me.loop_triangles],all_triangles=True))
camera=Vector((0,-2.1,1.43));forward=(Vector((0,0,1.35))-camera).normalized();right=forward.cross(Vector((0,0,1))).normalized();up=right.cross(forward)
def trace(x,y):
    tx=((x+.5)/1600*2-1)*math.tan(math.radians(17))*4/3;ty=(1-(y+.5)/1200*2)*math.tan(math.radians(17))
    direction=(forward+right*tx+up*ty).normalized();hits=[]
    for name,(ob,tree) in objects.items():
        origin=camera.copy();travel=0
        for attempt in range(8):
            hit,n,ti,d=tree.ray_cast(origin,direction,5-travel)
            if hit is None:break
            travel+=d
            if n.dot(direction)<0:
                tri=ob.data.loop_triangles[ti];material=ob.data.materials[tri.material_index].name
                hits.append({'object':name,'distance':travel,'point':list(hit),'face':tri.polygon_index,'triangle':ti,'geometricNormal':list(n),'material':material});break
            origin=hit+direction*.000001;travel+=.000001
    hits.sort(key=lambda r:r['distance'])
    return {'pixel':[x,y],'hits':hits[:3]}
regions={
 'right_underarm':[trace(x,y) for x in range(630,653,2) for y in range(665,700,2)],
 'center_light_slit':[trace(x,y) for x in range(785,800) for y in range(920,945)],
 'neck':[trace(x,y) for x in range(772,829,4) for y in range(465,509,4)]}
summary={name:dict(collections.Counter(r['hits'][0]['object'] if r['hits'] else 'BACKGROUND' for r in rows)) for name,rows in regions.items()}
head=bpy.data.objects['MODULE_Head'];me=head.data;ni=next(i for i,m in enumerate(me.materials) if m.name.startswith('Mat_Hero_Skin_Neck'))
triangles=[t for t in me.loop_triangles if t.material_index==ni];uv=me.uv_layers.active.data
areas=[]
for t in triangles:
    a,b,c=[uv[i].uv for i in t.loops];areas.append(abs((b.x-a.x)*(c.y-a.y)-(b.y-a.y)*(c.x-a.x))*.5)
skin_nodes=[n for n in me.materials[ni].node_tree.nodes if n.type=='TEX_IMAGE' and n.image and 'nrm' not in n.image.name]
im=skin_nodes[0].image;pixels=np.array(im.pixels[:],dtype=float).reshape(im.size[1],im.size[0],4)
ring=collections.defaultdict(list)
for t in triangles:
    for li in t.loops:
        v=me.vertices[me.loops[li].vertex_index];p=uv[li].uv
        x=min(im.size[0]-1,max(0,int(p.x*im.size[0])));y=min(im.size[1]-1,max(0,int(p.y*im.size[1])))
        ring[tuple(round(c,6) for c in v.co)].append({'uv':list(p),'rgb':pixels[y,x,:3].tolist(),'normal':list(me.corner_normals[li].vector)})
neck={'triangles':len(triangles),'zeroUvAreaTriangles':sum(a<1e-12 for a in areas),'uvAreaMax':max(areas),'texture':im.name,'vertexSamples':[{'position':pos,**rows[0]} for pos,rows in ring.items()]}
report={'camera':'Exact source-space equivalent of root wardrobe_neutral_front Capture camera, assuming canonical root TRS','hitSummary':summary,'regions':regions,'neck':neck}
(O/'unity_v3_pixel_diagnosis.json').write_text(json.dumps(report,indent=2))
print(json.dumps({'hitSummary':summary,'neck':{k:v for k,v in neck.items() if k!='vertexSamples'}},indent=2))
print('Slit hits',json.dumps([r for r in regions['center_light_slit'] if r['hits'] and 'Button' in r['hits'][0]['object']][:3]))
