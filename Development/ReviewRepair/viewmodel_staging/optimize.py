import bpy,bmesh,json,sys,hashlib,struct,math
from pathlib import Path
P=Path(r'C:\Users\se-20\.gemini\antigravity\scratch\HowToVibeCoder_Unity')
S=Path(__file__).parent
(S/'models').mkdir(exist_ok=True)
def activate(o):
 bpy.ops.object.select_all(action='DESELECT');o.select_set(True);bpy.context.view_layer.objects.active=o
def atlas(o):
 activate(o)
 old=o.data.uv_layers.active.name
 original={}
 for m in o.data.materials:
  n=m.node_tree.nodes;bs=n.get('Principled BSDF');original[m.name]=tuple(bs.inputs['Base Color'].default_value)
  uv=n.new('ShaderNodeUVMap');uv.uv_map=old
  for node in list(n):
   if node.type=='TEX_COORD':
    for link in list(node.outputs['UV'].links):m.node_tree.links.new(uv.outputs['UV'],link.to_socket)
  for node in list(n):
   if node.type=='TEX_IMAGE' and not node.inputs['Vector'].is_linked:m.node_tree.links.new(uv.outputs['UV'],node.inputs['Vector'])
  # Clothing texture must remain neutral: runtime applies selected suit color.
  if m.name in ('crimson','lapel','nail'):
   link=bs.inputs['Base Color'].links
   if link:
    upstream=link[0].from_node
    images=[x for x in n if x.type=='TEX_IMAGE' and x.image and 'albedo' in x.image.name.lower()]
    if images:m.node_tree.links.new(images[0].outputs['Color'],bs.inputs['Base Color'])
   else:bs.inputs['Base Color'].default_value=(1,1,1,1)
 o.data.uv_layers.new(name='AtlasUV');o.data.uv_layers.active_index=len(o.data.uv_layers)-1
 bpy.ops.object.mode_set(mode='EDIT');bpy.ops.mesh.select_all(action='SELECT');bpy.ops.uv.smart_project(angle_limit=math.radians(70),island_margin=.012);bpy.ops.object.mode_set(mode='OBJECT')
 sc=bpy.context.scene;sc.render.engine='CYCLES';sc.cycles.samples=4;sc.render.bake.margin=6
 sc.render.bake.use_pass_direct=False;sc.render.bake.use_pass_indirect=False;sc.render.bake.use_pass_color=True
 albedo=bpy.data.images.new('fps_skin_baked_albedo',width=1024,height=1024,alpha=False)
 normal=bpy.data.images.new('FPS_detail_normal',width=512,height=512,alpha=False);normal.colorspace_settings.name='Non-Color'
 for image,typ in [(albedo,'DIFFUSE'),(normal,'NORMAL')]:
  for m in o.data.materials:
   node=m.node_tree.nodes.new('ShaderNodeTexImage');node.image=image;m.node_tree.nodes.active=node
  bpy.ops.object.bake(type=typ,uv_layer='AtlasUV')
  image.pack()
 for m in o.data.materials:
  oldbs=m.node_tree.nodes.get('Principled BSDF');rough=oldbs.inputs['Roughness'].default_value;metal=oldbs.inputs['Metallic'].default_value
  m.node_tree.nodes.clear();n=m.node_tree.nodes;out=n.new('ShaderNodeOutputMaterial');bs=n.new('ShaderNodeBsdfPrincipled');m.node_tree.links.new(bs.outputs['BSDF'],out.inputs['Surface'])
  bs.inputs['Roughness'].default_value=rough;bs.inputs['Metallic'].default_value=metal
  tex=n.new('ShaderNodeTexImage');tex.image=albedo;m.node_tree.links.new(tex.outputs['Color'],bs.inputs['Base Color'])
  if m.name in ('crimson','lapel','nail'):
   colors={'crimson':(.258,.0056,.0116,1),'lapel':(.117,.0037,.006,1),'nail':(.77,.49,.40,1)}
   mix=n.new('ShaderNodeMixRGB');mix.blend_type='MULTIPLY';mix.inputs[0].default_value=1;mix.inputs[2].default_value=colors[m.name]
   m.node_tree.links.new(tex.outputs['Color'],mix.inputs[1]);m.node_tree.links.new(mix.outputs[0],bs.inputs['Base Color'])
  texn=n.new('ShaderNodeTexImage');texn.image=normal;nm=n.new('ShaderNodeNormalMap');nm.inputs['Strength'].default_value=.22;m.node_tree.links.new(texn.outputs['Color'],nm.inputs['Color']);m.node_tree.links.new(nm.outputs['Normal'],bs.inputs['Normal'])
 # Drop source UVs only after baking: all output textures use the same atlas.
 for uv in list(o.data.uv_layers):
  if uv.name!='AtlasUV':o.data.uv_layers.remove(uv)
 o.data.uv_layers.active_index=0

names=sys.argv[sys.argv.index('--')+1:]
if names==['all']:
 names=[p.stem for p in (P/'Assets/Models/Weapons').glob('*.glb') if p.stem.startswith(('fps_','weapon_'))]
for name in names:
 bpy.ops.wm.read_factory_settings(use_empty=True)
 orig=P/'Assets/Models/Weapons'/(name+'.glb');src=S/'raw'/(name+'.glb')
 if not src.exists():src=orig
 bpy.ops.import_scene.gltf(filepath=str(src))
 objs=[o for o in bpy.context.scene.objects if o.type=='MESH']
 before=sum(len(o.data.polygons) for o in objs)
 if name=='weapon_belt_90s':
  for im in bpy.data.images:
   limit=256 if any(k in im.name.lower() for k in ('orm','rough','metal')) else 512
   if im.size[0]>limit or im.size[1]>limit:im.scale(limit,limit);im.pack()
 for m in bpy.data.materials:m.use_backface_culling=True
 if name.startswith('fps_'):
  for o in objs:
   bm=bmesh.new();bm.from_mesh(o.data);bmesh.ops.remove_doubles(bm,verts=bm.verts,dist=.000001);bmesh.ops.recalc_face_normals(bm,faces=bm.faces);bm.to_mesh(o.data);bm.free()
  total=0
  for o in objs:o.data.calc_loop_triangles();total+=len(o.data.loop_triangles)
  ratio=min(1,24000/total)
  for o in objs:
   activate(o);mod=o.modifiers.new('Viewmodel geometric budget','DECIMATE');mod.ratio=ratio
   bpy.ops.object.modifier_apply(modifier=mod.name)
 if name in ('fps_hands_belt','fps_hands_solder'):atlas(objs[0])
 bpy.ops.object.select_all(action='SELECT')
 dest=S/'models'/(name+'.glb');bpy.ops.export_scene.gltf(filepath=str(dest),export_format='GLB',use_selection=True,export_animations=False)
 b=dest.read_bytes();j=json.loads(b[20:20+struct.unpack_from('<I',b,12)[0]])
 # glTF exporter does not retain every node-multiply factor; author exact factors.
 if name in ('fps_hands_belt','fps_hands_solder'):
  for m in j['materials']:
   pbr=m['pbrMetallicRoughness']
   # The solder grip's overlapping atlas bakes nail shadows into the thumb.
   # Let the player complexion drive these surfaces, keeping the suit atlas intact.
   if name=='fps_hands_solder' and m['name'] in ('fps_skin','nail'):
    pbr.pop('baseColorTexture',None)
    if m['name']=='fps_skin':pbr['baseColorFactor']=[.76,.46,.32,1]
   if m['name'] in ('crimson','lapel','nail'):
    pbr['baseColorFactor']={'crimson':[.258,.0056,.0116,1],'lapel':[.117,.0037,.006,1],'nail':[.77,.49,.40,1]}[m['name']]
   if m['name'] in ('crimson','lapel','ivory','fps_skin'):pbr['roughnessFactor']=.72
  uniq=[];remap={}
  for i,t in enumerate(j['textures']):
   if t not in uniq:uniq.append(t)
   remap[i]=uniq.index(t)
  for m in j['materials']:
   for container in [m,m.get('pbrMetallicRoughness',{})]:
    for k,v in container.items():
     if k.endswith('Texture') and isinstance(v,dict):v['index']=remap[v['index']]
  j['textures']=uniq
  tail=b[20+struct.unpack_from('<I',b,12)[0]:]
  jb=json.dumps(j,separators=(',',':')).encode();jb+=b' '*((-len(jb))%4)
  b=struct.pack('<4sII',b'glTF',2,20+len(jb)+len(tail))+struct.pack('<I4s',len(jb),b'JSON')+jb+tail;dest.write_bytes(b)
 count=sum(j['accessors'][p['indices']]['count']//3 for m in j['meshes'] for p in m['primitives'])
 report=dict(name=name,source=str(orig.relative_to(P)),sourceSHA=hashlib.sha256(orig.read_bytes()).hexdigest(),sha256=hashlib.sha256(b).hexdigest(),bytes=len(b),triangles=count,images=len(j.get('images',[])),singleSided=not any(m.get('doubleSided',False) for m in j['materials']))
 (S/'models'/(name+'.json')).write_text(json.dumps(report,indent=2));print('OPTIMIZED',report,flush=True)
