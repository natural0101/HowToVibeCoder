from pathlib import Path
s=Path(__file__).parent
d=(s/'ActualPoseDump.cs').read_text().replace('ViktoriaActualPoseDump','ViktoriaActualPoseDumpV10c').replace('Dump(string output)','Dump(string output,float idleSeconds,string pose)')
d=d.replace('using UnityEngine.SceneManagement;','using UnityEngine.SceneManagement;\nusing Newtonsoft.Json;')
d=d.replace('animator.Play(state.fullPathHash,0,0);','animator.Play(state.fullPathHash,0,idleSeconds/3f);')
d=d.replace('"Hand_L","Hand_R"','"Hand_L","Hand_R","Shirt_CollarStand","Shirt_CollarLeaf_L","Shirt_CollarLeaf_R","Jacket_Lapel_L","Jacket_Lapel_R","Trousers"').replace('skins.Length!=9','skins.Length!=names.Length').replace('Nine exact cloth/anatomy modules required','Exact cloth/anatomy modules required')
capture=(s/'CandidateCaptureV10cExtended.cs').read_text();start=capture.index('            Need(pose==');end=capture.index('            // Disable LOD',start);posecode=capture[start:end].replace('Need(pose==','if(!(pose==').replace(',"Unknown explicit deformation pose");', '))throw new InvalidOperationException("Unknown explicit deformation pose");')
# The extracted capture block uses a local helper only for the pose guard; bone rotation is identical.
assert 'Need(' not in posecode
d=d.replace('   using(var stream=File.Create(output))',posecode+'\n   var firstSkin=skins[0];var worldSkinMatrices=firstSkin.bones.Select((b,i)=>b.localToWorldMatrix*firstSkin.sharedMesh.bindposes[i]).Select(m=>Enumerable.Range(0,16).Select(k=>m[k]).ToArray()).ToArray();\n   File.WriteAllText(Path.ChangeExtension(output,"skin.json"),JsonConvert.SerializeObject(new{idleSeconds,pose,jointNames=firstSkin.bones.Select(b=>b.name).ToArray(),worldSkinMatrices,unityColumnMajorMatrix=true},Formatting.Indented));\n   using(var stream=File.Create(output))')
d=d.replace('status="ACTUAL_V9_POSED_MESH_DUMP_IDLE0"','status="ACTUAL_V10C_POSED_MESH_DUMP"').replace('output,modules=rows','output,idleSeconds,pose,modules=rows')
(s/'ActualPoseDumpV10c.cs').write_text(d)
t=(s/'ScopedV10cExtended.cs').read_text().replace('ViktoriaScopedV10cExtended','ViktoriaScopedV10cExactDump').replace('capture=ViktoriaCandidateCaptureV10cExtended.Capture(view,lod,idleSeconds,output,pose);','capture=ViktoriaActualPoseDumpV10c.Dump(output,idleSeconds,pose);').replace('Need(lod>=0 && lod<3,"Explicit LOD required");','Need(lod==0,"Exact V10cLOD0 dump only");')
(s/'ScopedV10cExactDump.cs').write_text(t)
text=d+'\n'+t;imports='\n'.join(dict.fromkeys(l for l in text.splitlines() if l.startswith('using ')));bodies='\n'.join(l for l in text.splitlines() if not l.startswith('using '))
names=[]
for label,time,pose in [('extreme',0,'collar_extreme'),('idle_mid',1.5,'idle')]:
 name='dump_v10c_'+label+'_pose.cs';names.append(name);(s/name).write_text(imports+'\n'+bodies+'\nreturn ViktoriaScopedV10cExactDump.Run("'+label+'","'+s.as_posix()+'/v10c_'+label+'_actual_pose.bin",'+str(time)+'f,"'+pose+'",0);\n')
phase=(s/'run_v9_actual_pose_phase.py').read_text();start=phase.index('allowed=');end=phase.index('phase_start=',start);phase=phase[:start]+'allowed='+repr(set(names))+'\nviews=sys.argv[1:] or '+repr(names)+'\n'+phase[end:];phase=phase.replace('v9_actual_pose_phase_receipt','v10c_exact_pose_phase_receipt').replace('TRANSIENT_NORMAL_AB_CAPTURED_REVIEW_PENDING','V10C_EXACT_POSE_DUMPED_DIAGNOSIS_PENDING');(s/'run_v10c_exact_pose_phase.py').write_text(phase)
(s/'compile_v10c_exact_dump.py').write_text((s/'compile_v9_dump.py').read_text().replace('ScopedV9Dump.cs','ScopedV10cExactDump.cs').replace('ActualPoseDump.cs','ActualPoseDumpV10c.cs').replace('compile_receipt.json','v10c_exact_dump_compile_receipt.json'))
print('Exact two-pose V10c dump prepared; root only')
