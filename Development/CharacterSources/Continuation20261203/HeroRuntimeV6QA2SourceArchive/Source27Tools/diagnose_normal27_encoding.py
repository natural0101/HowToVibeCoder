from pathlib import Path
script=Path(__file__).with_name('finish_neck27.py');text=script.read_text()
text=text.replace('me.normals_split_custom_set(result.tolist())','me.normals_split_custom_set(result.tolist())\npre_restore=np.array([n.vector[:] for n in me.corner_normals])')
text=text.replace(" assert jumps[near].max()<1.0,continuity[-1]"," print('RING',continuity[-1])")
where="bpy.ops.wm.save_as_mainfile(filepath=str(out));"
probe="""print('ENCODEERROR_PRE',float(np.linalg.norm(pre_restore-result,axis=1).max()))
print('ENCODEERROR_POST',float(np.linalg.norm(actual-result,axis=1).max()))
for li in np.argsort(np.linalg.norm(actual-result,axis=1))[-12:]:
 print('BAD',int(li),int(me.loops[int(li)].vertex_index),geometry[me.loops[int(li)].vertex_index].tolist(),result[li].tolist(),pre_restore[li].tolist(),actual[li].tolist(),bool(changed[li]))
raise SystemExit(0)
"""
text=text.replace(where,probe+where)
exec(compile(text,str(script),'exec'))
