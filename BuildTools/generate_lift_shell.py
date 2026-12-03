from pathlib import Path
import os,json
P=Path(r'C:\Users\se-20\.gemini\antigravity\scratch\HowToVibeCoder_Unity')
exec(compile((P/'BuildTools/generate_cad_peripherals.py').read_text(encoding='utf-8').split('\nSPECS=')[0],str(P/'BuildTools/generate_cad_peripherals.py'),'exec'))
OUT=Path(r'D:\Codex\2026-11-30\x20\work\staging\upper_lifts')
bpy.ops.wm.read_factory_settings(use_empty=True)
wall=mat('Lift structural warm satin',(99,94,83),.2,.65)
floor=mat('Lift charcoal stone substrate',(35,34,32),.04,.56)
def block(name,p,s,m):return box(name,(p[0],-p[2],p[1]),(s[0],s[2],s[1]),m,0)
block('Continuous lift floor',(0,.03,-2.25),(8.56,.16,4.6),floor)
block('Continuous lift ceiling',(0,3.51,-2.25),(8.56,.12,4.6),wall)
block('Lift rear structural wall',(0,1.73,.08),(8.56,3.46,.12),wall)
for side in [-1,1]:
 block('Lift side structural wall',(side*4.31,1.73,-2.25),(.12,3.46,4.6),wall)
 block('Lift front door pocket',(side*2.75,1.73,-4.47),(3.06,3.46,.12),wall)
block('Lift front transom',(0,3.0,-4.47),(2.44,.94,.12),wall)
objects=[o for o in bpy.context.scene.objects if o.type=='MESH']
bpy.ops.object.select_all(action='SELECT');bpy.context.view_layer.objects.active=objects[0];bpy.ops.object.join();o=bpy.context.object;o.name='elevator_cabin_upper_shell'
bpy.ops.object.transform_apply(location=True,rotation=True,scale=True)
bm=bmesh.new();bm.from_mesh(o.data);bad=sum(not e.is_manifold for e in bm.edges);bm.free();assert bad==0
path=OUT/'elevator_cabin_upper_shell.glb';bpy.ops.export_scene.gltf(filepath=str(path),export_format='GLB',use_selection=True,export_apply=True)
o.data.calc_loop_triangles();(OUT/'shell_metrics.json').write_text(json.dumps({'triangles':len(o.data.loop_triangles),'nonManifoldEdges':bad,'uvLayers':len(o.data.uv_layers),'doorOpeningWidth':2.44,'doorOpeningHeight':2.53,'bytes':path.stat().st_size},indent=2))
