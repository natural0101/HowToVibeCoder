from pathlib import Path
p=Path('work/review_repair/models/scripts/rebuild_spherical_eyes.py');s=p.read_text();a=s.index('for v in bm.verts:\n p=v.co');b=s.index('bmesh.ops.recalc_face_normals',a)
s=s[:a]+'''for sign in [-1,1]:
 cx=sign*.101;candidates={v for v in bm.verts if v.co.y<-.15 and abs(v.co.x-cx)<.07 and .05<v.co.z<.14 and any(e.is_boundary for e in v.link_edges)};components=[]
 while candidates:
  seed=candidates.pop();component={seed};stack=[seed]
  while stack:
   v=stack.pop()
   for e in v.link_edges:
    if not e.is_boundary:continue
    q=e.other_vert(v)
    if q in candidates:candidates.remove(q);component.add(q);stack.append(q)
  components.append(component)
 exterior=min((c for c in components if len(c)>3),key=lambda c:min(v.co.y for v in c))
 print('EXTERIOR_RIM',sign,len(exterior))
 for v in exterior:
  p=v.co;dx=p.x-cx;dz=p.z-.090;a=math.atan2(dz/.0145,dx/.043);dx=.043*math.cos(a);dz=.0145*math.sin(a);p.x=cx+dx;p.z=.090+dz;p.y=-.245-math.sqrt(max(.00001,.046**2-dx**2-(dz-.002)**2))-.0015
''' +s[b:];p.write_text(s)
