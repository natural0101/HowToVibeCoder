from pathlib import Path
import runpy,bpy,json
S=Path(__file__).parent
g=runpy.run_path(str(S/'source.py'));globals().update({k:v for k,v in g.items() if not k.startswith('__')})
body,joints=build_mpfb_hero()
head,hands,info=extract_clean_head_and_hands(body,joints)
# Actual MPFB quad topology, subdivided once, preserves five continuous digits.
add_subsurf_and_apply(hands,1)
eyes=build_eyes_and_brows(head,joints)
hair=build_clean_swept_90s_hair(head,eyes['eye_center_z'])
lower=build_trousers_and_oxfords(body,joints)
acc=build_hand_accessories(hands,joints)
rig,sockets,socketinfo=build_unity_humanoid_rig(joints,info,eyes,hair,head)
body.hide_render=True;body.hide_set(True)
def names(x):
 if isinstance(x,dict):return {k:names(v) for k,v in x.items()}
 if isinstance(x,list):return [names(v) for v in x]
 if isinstance(x,bpy.types.Object):return x.name
 return x
data=dict(joints={n:[[float(c) for c in h],[float(c) for c in t],[list(row) for row in rot]] for n,(h,t,rot) in joints.items()},headinfo=info,head=head.name,hands=hands.name,body=body.name,eyes=names(eyes),hair=names(hair),lower=names(lower),accessories=names(acc),rig=rig.name,sockets=names(sockets),socketinfo=socketinfo)
(S/'base.json').write_text(json.dumps(data,indent=2,default=lambda v:list(v)))
bpy.ops.wm.save_as_mainfile(filepath=str(S/'anatomy.blend'))
print('MPFB_ANATOMY_READY')
