from pathlib import Path
p=Path('work/review_repair/models/scripts/rebuild_spherical_eyes.py');s=p.read_text();s=s.replace('import bpy,bmesh,math','import bpy,bmesh,math,numpy as np');a=s.index('for sign in [-1,1]:\n center=');s=s[:a]+'''lidmat=material('SoftBrownUpperLid',(.038,.018,.012),.8);body.data.materials.append(lidmat);mi=len(body.data.materials)-1
tex=next(n for n in body.data.materials[0].node_tree.nodes if n.type=='BSDF_PRINCIPLED').inputs['Base Color'].links[0].from_node.image;tw,th=tex.size;px=np.empty(tw*th*4,dtype=np.float32);tex.pixels.foreach_get(px);px=px.reshape(th,tw,4);bm=bmesh.new();bm.from_mesh(body.data);uv=bm.loops.layers.uv.active;lidfaces=[]
for f in bm.faces:
 p=f.calc_center_median()
 if p.y>-.22 or ((abs(p.x)-.101)/.056)**2+((p.z-.092)/.026)**2>1:continue
 cs=[]
 for l in f.loops:u,v=l[uv].uv;cs.append(px[int(v*th)%th,int(u*tw)%tw,:3])
 c=np.mean(cs,axis=0)
 if c.max()-c.min()<.12 and c.mean()<.42:f.material_index=mi;lidfaces.append(f)
edges=list({e for f in lidfaces for e in f.edges});bmesh.ops.subdivide_edges(bm,edges=edges,cuts=2,use_grid_fill=True,smooth=.3)
for f in bm.faces:f.smooth=True
bm.to_mesh(body.data);bm.free()
''' +s[a:];p.write_text(s)
