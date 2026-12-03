import bpy,numpy as np
from pathlib import Path
root=Path(__file__).parents[1];name='f3_boss_leviathan_lod1';bpy.ops.wm.read_factory_settings(use_empty=True);bpy.ops.import_scene.gltf(filepath=str(root/'candidates/leviathan_native_lod'/(name+'.glb')));images=set()
for mat in bpy.data.materials:
 if mat.use_nodes:
  p=next((n for n in mat.node_tree.nodes if n.type=='BSDF_PRINCIPLED'),None)
  if p and p.inputs['Base Color'].is_linked:
   node=p.inputs['Base Color'].links[0].from_node
   if node.type=='TEX_IMAGE':images.add(node.image)
for im in images:
 w,h=im.size;a=np.empty(w*h*4,dtype=np.float32);im.pixels.foreach_get(a);a=a.reshape(h,w,4);r=a[:,:,0].copy();g=a[:,:,1].copy();b=a[:,:,2].copy();blue=(b>r*1.3)&(b>g*1.03)&(b>.07);lum=(r*.2126+g*.7152+b*.0722)
 for i,factor in enumerate([1.2,.78,.40]):a[:,:,i][blue]=lum[blue]*factor
 red=(r>g*1.8)&(r>b*1.6)&(r-g>.2);a[:,:,0][red]=r[red]*.72;a[:,:,1][red]=g[red]+r[red]*.12;a[:,:,2][red]=b[red]+r[red]*.045
 im.pixels.foreach_set(a.ravel());im.update();im.pack();print('PALETTE',im.name,int(blue.sum()),int(red.sum()))
for m in bpy.data.materials:m.use_backface_culling=True
bpy.ops.object.select_all(action='DESELECT')
for ob in bpy.context.scene.objects:
 if ob.type=='ARMATURE' or ob.type=='MESH' and ob.visible_get():ob.select_set(True)
out=root/'candidates/leviathan_lod_final';out.mkdir(exist_ok=True);bpy.ops.export_scene.gltf(filepath=str(out/(name+'.glb')),export_format='GLB',use_selection=True,export_animations=True,export_force_sampling=True)
