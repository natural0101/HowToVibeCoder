from pathlib import Path
import os,json
P=Path(r'C:\Users\se-20\.gemini\antigravity\scratch\HowToVibeCoder_Unity')
exec(compile((P/'BuildTools/generate_cad_peripherals.py').read_text(encoding='utf-8').split('\nSPECS=')[0],str(P/'BuildTools/generate_cad_peripherals.py'),'exec'))
S=Path(r'D:\Codex\2026-11-30\x20\work\staging\upper_final')
report=[]
for floor in (3,4):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    height=4.8 if floor==3 else 7.2
    wall=mat('Graphite closure' if floor==3 else 'Ceramic security closure',(37,44,49) if floor==3 else (205,218,222),.12,.65)
    roof=mat('Ceiling closure',(35,43,48) if floor==3 else (195,208,215),.05,.68)
    boxes=[]
    def block(name,p,s,m):
        boxes.append(dict(name=name,center=p,size=s))
        return box(name,(p[0],-p[2],p[1]),(s[0],s[2],s[1]),m,0)
    for side in (-1,1):
        # Roof was two metres short at both F4 end walls; these slabs overlap the old edge.
        if floor==4:block('Full depth roof closure',(0,height+.035,side*23.02),(52.2,.15,2.2),roof)
        # Upper cornice overlaps the end wall and roof; no exposed sky band remains.
        block('End wall upper closure',(0,height-.15,side*24),(52.2,.42,.24),wall)
        block('Side wall upper closure',(side*26,height-.15,0),(.24,.42,48.2),wall)
        # Close only above the cabin ceiling, preserving the complete walking opening below.
        block('Lift head closure',(0,(3.46+height)/2,side*24),(8.88,height-3.46+.04,.25),wall)
        for xside in (-1,1):
            block('Lift side reveal',(xside*4.38,height/2,side*23.45),(.20,height+.04,1.35),wall)
    objects=[o for o in bpy.context.scene.objects if o.type=='MESH']
    bpy.ops.object.select_all(action='SELECT');bpy.context.view_layer.objects.active=objects[0];bpy.ops.object.join();o=bpy.context.object;o.name=f'f{floor}_wall_closure'
    bpy.ops.object.transform_apply(location=True,rotation=True,scale=True)
    bm=bmesh.new();bm.from_mesh(o.data);bad=sum(not e.is_manifold for e in bm.edges);bm.free();assert bad==0
    path=S/f'f{floor}_wall_closure.glb';bpy.ops.export_scene.gltf(filepath=str(path),export_format='GLB',use_selection=True,export_apply=True)
    o.data.calc_loop_triangles();report.append(dict(floor=floor,triangles=len(o.data.loop_triangles),nonManifoldEdges=bad,uvLayers=len(o.data.uv_layers),bytes=path.stat().st_size,boxes=boxes))
(S/'closure_metrics.json').write_text(json.dumps(report,indent=2))
print('CLOSURE_COMPLETE')
