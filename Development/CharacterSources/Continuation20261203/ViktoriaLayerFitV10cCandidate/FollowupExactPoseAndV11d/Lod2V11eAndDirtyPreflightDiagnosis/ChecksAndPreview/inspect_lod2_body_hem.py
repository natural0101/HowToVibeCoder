from pathlib import Path
import bpy,json,math
from mathutils import Vector
s=Path(__file__).parent;base=s.parents[1]/'models/candidates';rows=[]
for lod in [0,1,2]:
 folder=base/('viktoria_inner_shirt_fit_v11d_20261203' if lod==0 else 'viktoria_inner_shirt_fit_v11d_lods_20261203');bpy.ops.wm.open_mainfile(filepath=str(folder/f'Viktoria_LOD{lod}_Idle.blend'));o=bpy.data.objects['Jacket_Body'];o.data.calc_loop_triangles();bad=[];border=[]
 for p in o.data.polygons:
  if abs(p.normal.z)>.3:continue
  for li in p.loop_indices:
   vi=o.data.loops[li].vertex_index;v=o.data.vertices[vi];n=o.data.corner_normals[li].vector;angle=math.degrees(n.angle(p.normal,0))
   if v.co.z<1.035:
    row={'vertex':vi,'loop':li,'face':p.index,'position':list(v.co),'normal':list(n),'faceNormal':list(p.normal),'angleDeg':angle}
    if angle>25:bad.append(row)
    if v.co.z<.938:border.append(row)
 rows.append({'lod':lod,'badLowerSideCorners':len(bad),'bad':bad,'lowerBorderCorners':len(border),'lowerBorderHeightRange':[min(r['position'][2] for r in border),max(r['position'][2] for r in border)]})
(s/'lod2_body_hem_source_diagnosis.json').write_text(json.dumps(rows,indent=2));print(json.dumps([{k:v for k,v in r.items() if k!='bad'} for r in rows]))
