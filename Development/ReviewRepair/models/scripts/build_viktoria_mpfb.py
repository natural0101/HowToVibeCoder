"""Clean MPFB head prototype. Staging only; no Unity modifications."""
import bpy, bmesh, importlib.util, math, json, inspect
import numpy as np
from pathlib import Path
from mathutils import Vector
from mathutils.bvhtree import BVHTree

ROOT=Path(__file__).parents[1]
source=ROOT.parents[1]/'baseline/3D_Handoff_Floor1/scripts/build_stylized_mpfb2_heads.py'
specmod=importlib.util.spec_from_file_location('mpfb_head_library',source)
lib=importlib.util.module_from_spec(specmod);specmod.loader.exec_module(lib)
original_load_target=lib.TargetService.load_target
def load_target_allow_negative(obj,path,*,weight=0.0,name=None):
    key=original_load_target(obj,path,weight=max(0,weight),name=name)
    if weight<0:key.slider_min=-1;key.value=weight
    return key
lib.TargetService.load_target=staticmethod(load_target_allow_negative)

def build_hair(head,lm,spec):
    mat=lib.make_solid_pbr_mat('Viktoria_ChestnutHair',(.18,.115,.095),roughness=.72)
    bvh=BVHTree.FromObject(head,bpy.context.evaluated_depsgraph_get())
    ctr=Vector(lm['head_ctr']);ctr.y+=.016
    verts=[];faces=[];rows=24;cols=96
    for r in range(rows+1):
        t=max(.003,r/rows)
        for c in range(cols):
            phi=c*2*math.pi/cols
            front=max(0,-math.sin(phi));back=max(0,math.sin(phi))
            edge=1.95-.52*front+.45*back+.12*math.cos(phi)*front+.012*math.sin(phi*17)
            theta=t*edge
            d=Vector((math.sin(theta)*math.cos(phi),math.sin(theta)*math.sin(phi),math.cos(theta)))
            loc,n,_,_=bvh.ray_cast(ctr,d,.3)
            if loc is None:loc=ctr+Vector((d.x*.075,d.y*.088,d.z*.098));n=d
            # One continuous scalp with longitudinal comb flow, shifted by a side part.
            longitudinal=math.atan2(loc.x,loc.z-ctr.z)
            backflow=(loc.y-ctr.y)/.10
            phase=longitudinal*18+backflow*2.7
            groove=(.5+.5*math.cos(phase))**2
            part=math.exp(-((longitudinal+.34+.10*backflow)/.055)**2)
            edge_fade=min(1,max(0,(1-t)/.10))
            sweep=.0004+edge_fade*(.003+.0035*groove-.002*part)
            verts.append(tuple(loc+n.normalized()*sweep))
    for r in range(rows):
        for c in range(cols):
            a=r*cols+c;b=r*cols+(c+1)%cols
            faces.append((a,a+cols,b+cols,b))
    me=bpy.data.meshes.new('SweptHairMesh');me.from_pydata(verts,[],faces);me.materials.append(mat)
    ob=bpy.data.objects.new('Viktoria_SweptHair',me);bpy.context.collection.objects.link(ob)
    for f in me.polygons:f.use_smooth=True
    lib.apply_subsurf_baked(ob,1)
    lib.apply_solidify_baked(ob,.001,offset=-1)
    bpy.ops.mesh.primitive_uv_sphere_add(segments=48,ring_count=24,location=(0,ctr.y+.097,ctr.z-.038))
    bun=bpy.context.object;bun.name='Viktoria_LowBun';bun.scale=(.044,.027,.035)
    bpy.ops.object.transform_apply(location=False,rotation=False,scale=True)
    bun.data.materials.append(mat)
    for f in bun.data.polygons:f.use_smooth=True
    bpy.ops.object.select_all(action='DESELECT');ob.select_set(True);bun.select_set(True);bpy.context.view_layer.objects.active=ob;bpy.ops.object.join()
    return ob

def build_eyes(lm,spec):
    materials=[lib.make_solid_pbr_mat('Sclera',(.89,.875,.84),.5),lib.make_solid_pbr_mat('GrayBrownIris',(.27,.225,.17),.52),lib.make_solid_pbr_mat('Pupil',(.018,.014,.012),.52)]
    obs=[]
    for key in ('eye_l','eye_r'):
        ctr=Vector(lm[key]);rad=float(lm[key+'_rad'])*.98;ctr.y+=.0012
        bpy.ops.mesh.primitive_uv_sphere_add(segments=48,ring_count=32,radius=rad,location=ctr)
        ob=bpy.context.object;ob.name='Viktoria_'+key;ob.data.materials.append(materials[0]);obs.append(ob)
        for f in ob.data.polygons:f.use_smooth=True
        for name,ratio,mi in [('Iris',.62,1),('Pupil',.21,2)]:
            vs=[tuple(ctr+Vector((0,-rad-.000025*mi,0)))];fs=[]
            for ring in range(1,9):
                rr=rad*ratio*ring/8
                for j in range(64):
                    a=j*2*math.pi/64;vs.append(tuple(ctr+Vector((rr*math.cos(a),-math.sqrt(rad*rad-rr*rr)-.000025*mi,rr*math.sin(a)))))
            for j in range(64):fs.append((0,1+j,1+(j+1)%64))
            for ring in range(7):
                for j in range(64):
                    a=1+ring*64+j;b=1+ring*64+(j+1)%64;fs.append((a,a+64,b+64,b))
            me=bpy.data.meshes.new(name);me.from_pydata(vs,[],fs);me.materials.append(materials[mi]);o=bpy.data.objects.new(name,me);bpy.context.collection.objects.link(o);obs.append(o)
            for f in me.polygons:f.use_smooth=True
    bpy.ops.object.select_all(action='DESELECT')
    for o in obs:o.select_set(True)
    bpy.context.view_layer.objects.active=obs[0];bpy.ops.object.join();return obs[0]

bpy.ops.wm.read_factory_settings(use_empty=True)
spec=dict(lib.SPECS[2]);spec.update(id='viktoria',gender='female',has_3d_beard=False,glasses_style=None,skin_srgb=[.78,.62,.535],blush_srgb=[.81,.51,.45],lip_srgb=[.60,.35,.32],shadow_srgb=[.54,.37,.31],blush_strength=.20,brow_srgb=[.16,.10,.08],brow_arch=.003,brow_height=.015,brow_thick=.0018,brow_outer_lift=-.001,hair_root_srgb=[.18,.115,.095],hair_mid_srgb=[.24,.17,.13],hair_hi_srgb=[.30,.22,.17],neck_below_joint=.075)
spec['targets']=[('head','head-oval',.26),('chin','chin-width-decr',.13),('cheek','l-cheek-bones-incr',.20),('cheek','r-cheek-bones-incr',.20),('eyes','l-eye-scale-incr',.25),('eyes','r-eye-scale-incr',.25),('mouth','mouth-scale-horiz-decr',.10),('chin','chin-jaw-drop-decr',.10)]
spec['targets'] += [('expression/units/caucasian','mouth-compression',.35),('expression/units/caucasian','mouth-open',-.04),('mouth','mouth-angles-down',.15),('expression/units/caucasian','eye-left-closure',.08),('expression/units/caucasian','eye-right-closure',.08)]
spec.update(brow_thick=.0023,brow_height=.011,brow_arch=.002,brow_outer_lift=.001,brow_srgb=[.23,.155,.115],out_name='viktoria_mpfb.glb',src_glb=None,hair_style='swept_low_bun')
original_brows=lib.build_brows_and_lashes
def build_brows_only(head,lm,spec):
    # Native helper-lashes-1 describes the lower eyelid; keep clean lid topology.
    clean=dict(lm);clean['lash_l']=np.empty((0,3));clean['lash_r']=np.empty((0,3))
    brow=original_brows(head,clean,spec)
    yy,xx=np.mgrid[0:512,0:128].astype(np.float32);yy/=511;xx/=127
    variation=.92+.10*np.sin(yy*310+xx*19)+.05*np.sin(yy*751+xx*31)
    rgba=np.ones((512,128,4),dtype=np.float32);rgba[:,:,:3]=np.array([.24,.16,.12])*variation[:,:,None]
    mat=lib.make_textured_mat('Viktoria_BrowFibres',lib.pack_numpy_png('BrowFibres',rgba),roughness=.64)
    brow.data.materials.clear();brow.data.materials.append(mat)
    return brow
# Skin of a woman with a low bun has no painted barber fade on temples or nape.
bake_src=inspect.getsource(lib.bake_stylized_skin_texture)
start=bake_src.index('    hroot = ');end=bake_src.index('    for vi in lips_set:',start)
exec(bake_src[:start]+bake_src[end:],lib.__dict__)
lib.build_icosphere_stylized_hair=build_hair;lib.build_eyes=build_eyes;lib.build_brows_and_lashes=build_brows_only
parts,lm=lib.build_mpfb2_male_head_assembly(spec)
head=parts[0]
# Replace the shoulder remnant with one regular neck boundary seated inside a collar.
bm=bmesh.new();bm.from_mesh(head.data);cut_z=float(lm['neck_joint'][2])+.012
bmesh.ops.bisect_plane(bm,geom=list(bm.verts)+list(bm.edges)+list(bm.faces),dist=.000001,plane_co=(0,0,cut_z),plane_no=(0,0,1),clear_inner=True)
rim=[e for e in bm.edges if e.is_boundary and all(abs(v.co.z-cut_z)<.00001 for v in e.verts)]
extension=bmesh.ops.extrude_edge_only(bm,edges=rim)
for v in extension['geom']:
    if isinstance(v,bmesh.types.BMVert):v.co.z=cut_z-.065
bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces));bm.to_mesh(head.data);bm.free()
lib.apply_subsurf_baked(head,2)
# Preserve topology metadata and normalize to assembly coordinate convention.
zmin=min(v.co.z for v in head.data.vertices);zmax=max(v.co.z for v in head.data.vertices)
scale=.86/(zmax-zmin);offset=Vector((0,float(lm['neck_joint'][1]),(zmax+zmin)/2))
for ob in parts:
    bpy.ops.object.select_all(action='DESELECT');ob.select_set(True);bpy.context.view_layer.objects.active=ob;bpy.ops.object.transform_apply(location=True,rotation=True,scale=True)
    for v in ob.data.vertices:v.co=(v.co-offset)*scale
    ob.vertex_groups.clear()
out=ROOT/'candidates/viktoria_mpfb';out.mkdir(parents=True,exist_ok=True)
bpy.ops.object.select_all(action='DESELECT')
for ob in parts:ob.select_set(True)
bpy.ops.wm.save_as_mainfile(filepath=str(out/'viktoria_mpfb.blend'))
bpy.ops.export_scene.gltf(filepath=str(out/'viktoria_mpfb.glb'),export_format='GLB',use_selection=True,export_animations=False)
(out/'modules').mkdir(exist_ok=True)
for index,ob in enumerate(parts):
    bpy.ops.object.select_all(action='DESELECT');ob.select_set(True)
    bpy.ops.export_scene.gltf(filepath=str(out/'modules'/(['head_skin','mouth_inner','eyes','brows','hair'][index]+'.glb')),export_format='GLB',use_selection=True,export_animations=False)
(out/'recipe.json').write_text(json.dumps({'source':'MPFB2 parametric topology','spec':spec,'landmarks':{k:np.asarray(v).tolist() for k,v in lm.items()}},indent=2,default=str))
print('MPFB_HEAD_COMPLETE',out)
