from pathlib import Path
import bpy,json,collections
from mathutils import Vector
O=Path(__file__).parent
def collect(names,attribute):
    vertices=[];faces=[];weights=[];uvs=[];normals=[];regions=[];maps={}
    for name in names:
        ob=bpy.data.objects[name];remap={};cn=[x.vector.copy() for x in ob.data.corner_normals]
        for v,a in zip(ob.data.vertices,ob.data.attributes[attribute].data):
            if a.value not in maps:
                maps[a.value]=len(vertices);vertices.append(v.co.copy());weights.append({ob.vertex_groups[g.group].name:g.weight for g in v.groups})
            remap[v.index]=maps[a.value]
        for p in ob.data.polygons:
            faces.append(tuple(remap[i] for i in p.vertices));uvs.append([tuple(ob.data.uv_layers[0].data[i].uv) for i in p.loop_indices]);normals.append([cn[i] for i in p.loop_indices]);regions.append(name)
    return dict(v=vertices,f=faces,w=weights,uv=uvs,n=normals,region=regions)
def boundary(data):
    edges=collections.Counter(tuple(sorted((f[i],f[(i+1)%len(f)]))) for f in data['f'] for i in range(len(f)));adj=collections.defaultdict(list)
    for (a,b),c in edges.items():
        if c==1:adj[a].append(b);adj[b].append(a)
    todo=set(adj);loops=[]
    while todo:
        seed=min(todo);seq=[seed];prev=None;cur=seed
        while True:
            todo.discard(cur);ns=[x for x in adj[cur] if x!=prev]
            if not ns:break
            nxt=ns[0]
            if nxt==seed or nxt in seq:break
            seq.append(nxt);prev,cur=cur,nxt
        loops.append(seq)
    return loops,adj
def load():
    bpy.ops.wm.open_mainfile(filepath=str(O.parent/'hero_author_suit_v10/Hero_Suit3_Preview.blend'))
    front=collect(['MODULE_ShirtInsert','MODULE_ShirtCollar'],'WeldedSourceVertex')
    bpy.ops.wm.open_mainfile(filepath=str(O.parent/'hero_fullshirt_v11/Hero_FullShirt_Preview.blend'))
    full=collect(['MODULE_ShirtBody','MODULE_ShirtSleeve_L','MODULE_ShirtSleeve_R','MODULE_ShirtCuff_L','MODULE_ShirtCuff_R'],'ShirtWeldedSourceVertex')
    return front,full

if __name__=='__main__':
    front,full=load();loops,adj=boundary(full)
    rows=[]
    for seq in loops:
        p=[full['v'][i] for i in seq];rows.append({'count':len(seq),'non2':sum(len(adj[i])!=2 for i in seq),'bounds':[[min(q[k] for q in p),max(q[k] for q in p)] for k in range(3)],'frontLower':[(i,list(full['v'][i])) for i in seq if full['v'][i].y<0 and abs(full['v'][i].x)<.04 and full['v'][i].z<1.21]})
    (O/'graft_precheck.json').write_text(json.dumps(rows,indent=2));print(json.dumps(rows))
