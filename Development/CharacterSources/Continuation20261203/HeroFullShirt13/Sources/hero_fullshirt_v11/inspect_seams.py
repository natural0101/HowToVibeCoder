from pathlib import Path
import bpy,json,collections
O=Path(__file__).parent
def loops(vertices,faces):
    edges=collections.Counter(tuple(sorted((f[i],f[(i+1)%len(f)]))) for f in faces for i in range(len(f)))
    adj=collections.defaultdict(list)
    for (a,b),c in edges.items():
        if c==1:adj[a].append(b);adj[b].append(a)
    remaining=set(adj);result=[]
    while remaining:
        seed=min(remaining);seq=[seed];previous=None;current=seed
        while True:
            remaining.discard(current);options=[q for q in adj[current] if q!=previous]
            if not options:break
            nxt=options[0]
            if nxt==seed:break
            if nxt in seq:break
            seq.append(nxt);previous,current=current,nxt
        vv=[vertices[i] for i in seq]
        result.append({'length':len(seq),'nonDegree2':sum(len(adj[i])!=2 for i in seq),'ids':seq,'bounds':[[min(p[k] for p in vv),max(p[k] for p in vv)] for k in range(3)],'samples':[list(vertices[i]) for i in seq[::max(1,len(seq)//24)]]})
    return result
reports={}
for path,key in [(O.parent/'hero_author_suit_v10/Hero_Suit3_Preview.blend','v10'),(O/'Hero_FullShirt_Preview.blend','v11')]:
    bpy.ops.wm.open_mainfile(filepath=str(path));vertices=[];faces=[];maps={};attrs='WeldedSourceVertex' if key=='v10' else 'ShirtWeldedSourceVertex'
    for name in (['MODULE_ShirtInsert','MODULE_ShirtCollar'] if key=='v10' else ['MODULE_ShirtBody','MODULE_ShirtCollar','MODULE_ShirtSleeve_L','MODULE_ShirtSleeve_R','MODULE_ShirtCuff_L','MODULE_ShirtCuff_R']):
        ob=bpy.data.objects[name];remap={}
        for v,a in zip(ob.data.vertices,ob.data.attributes[attrs].data):
            if a.value not in maps:maps[a.value]=len(vertices);vertices.append(v.co.copy())
            remap[v.index]=maps[a.value]
        faces.extend(tuple(remap[i] for i in p.vertices) for p in ob.data.polygons)
    reports[key]=loops(vertices,faces)
(O/'seam_inspection.json').write_text(json.dumps(reports,indent=2));print(json.dumps(reports))
