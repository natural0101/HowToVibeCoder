from pathlib import Path
import json,collections
O=Path(__file__).parent
reports=[]
for p in (O/'sources/clothes').glob('*/*.obj'):
 vs=[];faces=[];groups=collections.Counter();g='(default)';mats=collections.Counter()
 for line in p.read_text(errors='replace').splitlines():
  a=line.split()
  if not a:continue
  if a[0]=='v':vs.append(tuple(map(float,a[1:4])))
  elif a[0]=='g':g=' '.join(a[1:])
  elif a[0]=='f':
   f=[int(q.split('/')[0])-1 for q in a[1:]];faces.append(f);groups[g]+=1
  elif a[0] in ['o','usemtl']:mats[line]+=1
 parent=list(range(len(vs)))
 def root(x):
  while parent[x]!=x:parent[x]=parent[parent[x]];x=parent[x]
  return x
 for f in faces:
  for v in f[1:]:parent[root(v)]=root(f[0])
 comp=collections.defaultdict(list)
 for i in range(len(vs)):comp[root(i)].append(i)
 rows=[]
 for ids in sorted(comp.values(),key=len,reverse=True):
  vv=[vs[i] for i in ids];rows.append({'vertices':len(ids),'seed':ids[0],'bounds':[[min(p[k] for p in vv),max(p[k] for p in vv)] for k in range(3)]})
 mh=list(p.parent.glob('*.mhclo'))[0];header=mh.read_text(errors='replace').split('verts 0')[0]
 r={'asset':p.parent.name,'obj':p.name,'vertices':len(vs),'polygons':len(faces),'triangles':sum(len(f)-2 for f in faces),'face_sizes':dict(collections.Counter(map(len,faces))),'groups':dict(groups),'objects_materials':dict(mats),'components':rows,'mhclo_header':header};reports.append(r)
 thumb=list(p.parent.glob('*.thumb'))[0];(O/(p.parent.name+'.png')).write_bytes(thumb.read_bytes())
print(json.dumps(reports,indent=2));(O/'topology_sources.json').write_text(json.dumps(reports,indent=2))
