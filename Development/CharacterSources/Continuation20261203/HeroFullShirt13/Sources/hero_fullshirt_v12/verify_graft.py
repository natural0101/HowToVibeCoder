from pathlib import Path
import bpy,json,collections,hashlib,math
O=Path(__file__).parent
bpy.ops.wm.open_mainfile(filepath=str(O/'Hero_SewnShirt_Preview.blend'));ob=bpy.data.objects['MODULE_FullShirt_Sewn'];me=ob.data
edges=collections.defaultdict(list);used=set();adj=collections.defaultdict(set)
for p in me.polygons:
    f=list(p.vertices);used.update(f)
    for i,a in enumerate(f):
        b=f[(i+1)%len(f)];edges[tuple(sorted((a,b)))].append((a,b));adj[a].add(b);adj[b].add(a)
todo=set(used);components=[]
while todo:
    stack=[next(iter(todo))];count=0
    while stack:
        i=stack.pop()
        if i not in todo:continue
        todo.remove(i);count+=1;stack.extend(adj[i])
    components.append(count)
deps=bpy.context.evaluated_depsgraph_get();ev=ob.evaluated_get(deps);posed=ev.to_mesh()
labels=json.loads(ob['pattern_labels']);face_edges=collections.defaultdict(list)
for p,a in zip(me.polygons,me.attributes['PatternPiece'].data):
    for i,x in enumerate(p.vertices):face_edges[tuple(sorted((x,p.vertices[(i+1)%len(p.vertices)])))].append(labels[a.value])
print('CONFLICT_REGIONS',dict(collections.Counter(tuple(face_edges[e]) for e,v in edges.items() if len(v)==2 and v[0]==v[1])))
r={'connectedComponents':components,'looseVertices':len(me.vertices)-len(used),'nonmanifoldEdges':sum(len(v)>2 for v in edges.values()),'windingConflicts':sum(len(v)==2 and v[0]==v[1] for v in edges.values()),'boundaryEdges':sum(len(v)==1 for v in edges.values()),'degenerateRest':sum(p.area<1e-14 for p in me.polygons),'degeneratePosed':sum(p.area<1e-14 for p in posed.polygons),'finite':all(math.isfinite(c) for v in posed.vertices for c in v.co),'weightMaxError':max(abs(sum(g.weight for g in v.groups)-1) for v in me.vertices),'maxInfluences':max(len(v.groups) for v in me.vertices),'blendSHA256':hashlib.sha256((O/'Hero_SewnShirt_Preview.blend').read_bytes()).hexdigest()}
ev.to_mesh_clear();(O/'cpu_check.json').write_text(json.dumps(r,indent=2));print(json.dumps(r))
assert len(components)==1 and r['looseVertices']==r['nonmanifoldEdges']==r['windingConflicts']==r['degenerateRest']==r['degeneratePosed']==0
assert r['finite'] and r['weightMaxError']<1e-5 and r['maxInfluences']<=4
