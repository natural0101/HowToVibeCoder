from pathlib import Path
import json, collections
HERE=Path(__file__).parent
SOURCE=HERE.parent/'hero_author_suit_v10/fullshirt_research/sources/clothes/male_casualsuit03'

def load():
    vertices=[]; uvs=[]; faces=[]; face_uv=[]
    for line in (SOURCE/'male_casualsuit03.obj').read_text().splitlines():
        q=line.split()
        if not q: continue
        if q[0]=='v': vertices.append(tuple(map(float,q[1:4])))
        elif q[0]=='vt': uvs.append(tuple(map(float,q[1:3])))
        elif q[0]=='f':
            faces.append([int(x.split('/')[0])-1 for x in q[1:]])
            face_uv.append([int(x.split('/')[1])-1 for x in q[1:]])
    return vertices,uvs,faces,face_uv

def components(faces, count):
    parent=list(range(count))
    def root(i):
        while parent[i]!=i: parent[i]=parent[parent[i]]; i=parent[i]
        return i
    for f in faces:
        for i in f[1:]: parent[root(i)]=root(f[0])
    groups=collections.defaultdict(list)
    for i in range(count): groups[root(i)].append(i)
    return sorted(groups.values(),key=lambda x:(-len(x),x[0]))

if __name__=='__main__':
    v,uv,f,fu=load(); groups=components(f,len(v)); ug=components(fu,len(uv)); rows=[]
    for idx,ids in enumerate(ug):
        fs=[i for i,face in enumerate(fu) if face[0] in set(ids)]
        vi=sorted(set(x for i in fs for x in f[i])); vv=[v[i] for i in vi]
        if not vv: continue
        rows.append(dict(island=idx,faces=fs,count=len(fs),vertices=len(vi),bounds=[[min(p[k] for p in vv),max(p[k] for p in vv)] for k in range(3)]))
    (HERE/'source_uv_islands.json').write_text(json.dumps(rows,indent=2))
    print(json.dumps([{k:val for k,val in r.items() if k!='faces'} for r in rows],indent=2))
