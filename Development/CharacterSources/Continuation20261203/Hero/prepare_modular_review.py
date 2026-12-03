from pathlib import Path
S=Path(__file__).parent
p=(S/'root_assembled_review.py').read_text().replace('viktoria_assembled_v4_20261203/f4_hr_viktoria_v4.blend','viktoria_tailored_modular_v1_20261203/Viktoria_Tailored_Modular.blend').replace('vibecoder-characters-20261203','vibecoder-viktoria-modular-v1-20261203')
p=p.replace("'assembled_turn'","'modular_deform'").replace("'assembled_front'","'modular_front'").replace("'assembled_profile'","'modular_profile'").replace("'assembled_full'","'modular_full'")
needle="b.rotation_quaternion=Quaternion(axis,math.radians(35));bpy.context.view_layer.update()"
p=p.replace(needle,needle+"\n for name,angle in [('LeftUpperArm',-45),('LeftLowerArm',-30),('RightUpperArm',-20)]:\n  b=rig.pose.bones[name];axis=b.matrix.to_3x3().inverted()@Vector((1,0,0));b.rotation_mode='QUATERNION';b.rotation_quaternion=Quaternion(axis,math.radians(angle));bpy.context.view_layer.update()")
(S/'root_viktoria_modular_review.py').write_text(p)
p=(S/'run_root_assembled_review.py').read_text().replace("with_name('root_assembled_review.py')","with_name('root_viktoria_modular_review.py')").replace("{'assembled_front','assembled_profile','assembled_turn','assembled_full'}","{'modular_front','modular_profile','modular_deform','modular_full'}")
(S/'run_root_viktoria_modular_review.py').write_text(p)
