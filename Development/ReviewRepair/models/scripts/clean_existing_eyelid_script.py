from pathlib import Path
p=Path('work/review_repair/models/scripts/rebuild_spherical_eyes.py');s=p.read_text();s=s.replace('import bpy,bmesh,math','import bpy,bmesh,math,numpy as np')
a=s.index('for sign in [-1,1]:\n center=')
new='''# Replace neutral-grey reconstruction smears on the existing eyelid only.
lidskin=material('EyelidSkin',(.49,.285,.23),.66);body.data.materials.append(lidskin);mi=len(body.data.materials)-1
tex=next(n for n in body.data.materials[0].node_tree.nodes if n.type=='BSDF_PRINCIPLED').inputs['Base Color'].links[0].from_node.image;tw,th=tex.size;px=np.empty(tw*th*4,dtype=np.float32);tex.pixels.foreach_get(px);px=px.reshape(th,tw,4)
for f in body.data.polygons:
 p=f.center
 if p.y>-.22 or ((abs(p.x)-.101)/.056)**2+((p.z-.092)/.026)**2>1:continue
 cs=[]
 for li in f.loop_indices:u,v=body.data.uv_layers.active.data[li].uv;cs.append(px[int(v*th)%th,int(u*tw)%tw,:3])
 c=np.mean(cs,axis=0)
 if c.max()-c.min()<.12 and c.mean()<.42:f.material_index=mi
'''
s=s[:a]+new+s[a:];p.write_text(s)
