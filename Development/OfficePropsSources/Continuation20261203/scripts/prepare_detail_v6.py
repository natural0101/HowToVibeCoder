from pathlib import Path
s=Path('topology_v6_lod0.py').read_text();s=s.replace("out.append({'level'", "cross=np.cross(v[f[:,1]]-v[f[:,0]],v[f[:,2]]-v[f[:,0]]);area=np.linalg.norm(cross,axis=1)\n uf,cnt=np.unique(np.sort(w,axis=1),axis=0,return_counts=True)\n print('DETAIL',{'zero_area':int((area<1e-12).sum()),'duplicate_welded_faces':int((cnt-1).sum()),'vertices':len(v),'welded_vertices':len(np.unique(ix)),'area':float(area.sum())})\n out.append({'level'")
Path('detail_v6.py').write_text(s)
