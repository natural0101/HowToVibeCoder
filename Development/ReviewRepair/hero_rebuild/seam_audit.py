import bpy,bmesh,collections
bpy.ops.wm.open_mainfile(filepath='D:/Codex/2026-11-30/x20/work/review_repair/hero_rebuild/Hero90s_Tailored.blend')
o=bpy.data.objects['Hero90s_Mesh'];m=o.data
for key in ['Mat_Hero_Hair','Mat_Hero_Skin']:
 bm=bmesh.new();bm.from_mesh(m);bmesh.ops.delete(bm,geom=[f for f in bm.faces if m.materials[f.material_index].name!=key],context='FACES');bmesh.ops.delete(bm,geom=[v for v in bm.verts if not v.link_faces],context='VERTS')
 print(key,'verts',len(bm.verts),'boundary',sum(v.is_boundary for v in bm.verts),'boundaryz',collections.Counter(round(v.co.z,2) for v in bm.verts if v.is_boundary).most_common(10));bmesh.ops.remove_doubles(bm,verts=list(bm.verts),dist=.0002);print('after weld',len(bm.verts),'boundary',sum(v.is_boundary for v in bm.verts),collections.Counter(round(v.co.z,2) for v in bm.verts if v.is_boundary).most_common(10));bm.free()
