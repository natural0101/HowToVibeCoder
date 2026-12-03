from pathlib import Path
import bpy
S=Path(__file__).parent
source=Path(r'C:\Users\se-20\.gemini\antigravity\scratch\HowToVibeCoder\generate_anatomy.py')
t=source.read_text(encoding='utf-8')
old='''        ids = sorted({i for face in faces for i in face})'''
new='''        if kind == "fps_shotgun" and side == "r":
            # Cut proximal forearm in bind space. A posed-space plane intersects
            # curled fingers and was severing the middle/ring/pinky phalanges.
            faces = [f for f in faces if all((REST[i]-wrist).dot(axis)>-.025 for i in f)]
        ids = sorted({i for face in faces for i in face})'''
assert t.count(old)==1;t=t.replace(old,new)
old='''                bmesh.ops.bisect_plane(bm,geom=geom,plane_co=plane,plane_no=normal,clear_inner=True)'''
new='''                if not (kind == "fps_shotgun" and side == "r"):
                    bmesh.ops.bisect_plane(bm,geom=geom,plane_co=plane,plane_no=normal,clear_inner=True)'''
assert t.count(old)==1;t=t.replace(old,new)
# Keep source assets read-only and direct only the final export into this stage.
t=t.replace('str(OUT/(filename+".glb"))','str(STAGED_OUT/(filename+".glb"))')
g={'__file__':str(source),'__name__':'staged_anatomy','STAGED_OUT':S/'raw'}
(S/'raw').mkdir(exist_ok=True)
exec(compile(t,str(source),'exec'),g)
g['export']('fps_shotgun','fps_hands_shotgun')
print('STAGED_SHOTGUN_REBUILT')
