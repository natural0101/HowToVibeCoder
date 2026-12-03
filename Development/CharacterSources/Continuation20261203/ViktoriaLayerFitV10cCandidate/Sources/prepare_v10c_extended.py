from pathlib import Path
import json
s=Path(__file__).parent
c=(s/'CandidateCaptureV10c.cs').read_text().replace('ViktoriaCandidateCaptureV10c','ViktoriaCandidateCaptureV10cExtended')
c=c.replace('float idleSeconds,string output)', 'float idleSeconds,string output,string pose="idle")')
c=c.replace('view=="cuff_threequarter"),','view=="cuff_threequarter" || view=="cuff_threequarter_left" || view=="collar_threequarter_left"),')
c=c.replace('bool collar=view=="collar_threequarter";', 'bool collar=view.StartsWith("collar_threequarter",StringComparison.Ordinal);bool cuff=view.StartsWith("cuff_threequarter",StringComparison.Ordinal);')
c=c.replace('if(view=="cuff_threequarter")aim=BoundsOf(skins.Where(s=>s.name=="Shirt_Cuff_R")).center;', 'if(cuff)aim=BoundsOf(skins.Where(s=>s.name==(view.EndsWith("left",StringComparison.Ordinal)?"Shirt_Cuff_L":"Shirt_Cuff_R"))).center;')
c=c.replace('view=="cuff_threequarter"?.33f','cuff?.33f').replace('view=="cuff_threequarter"?Vector3.down','cuff?Vector3.down')
hook='            // Disable LOD evaluation temporarily'
assert hook in c
posecode='''            Need(pose=="idle" || pose=="wrist_flex30" || pose=="wrist_extend30" || pose=="wrist_twist25" || pose=="collar_extreme","Unknown explicit deformation pose");
            var bones=skins.SelectMany(s=>s.bones).Distinct().ToArray();
            Action<string,float,Vector3> rotate=(name,angle,axis)=>{var bone=bones.Single(b=>b.name==name);bone.localRotation=bone.localRotation*Quaternion.AngleAxis(angle,axis);};
            if(pose.StartsWith("wrist_",StringComparison.Ordinal)){foreach(var handSide in new[]{"Left","Right"})rotate(handSide+"Hand",pose=="wrist_flex30"?30:pose=="wrist_extend30"?-30:25,pose=="wrist_twist25"?Vector3.up:Vector3.right);}
            if(pose=="collar_extreme"){rotate("Head",35,Vector3.up);rotate("LeftUpperArm",-45,Vector3.right);rotate("LeftLowerArm",-30,Vector3.right);rotate("RightUpperArm",-20,Vector3.right);}
'''
c=c.replace(hook,posecode+hook).replace('output,view,lod,forcedRendererLevelForGeometryReview','output,view,lod,pose,forcedRendererLevelForGeometryReview')
c=c.replace('status="CAPTURED_TRANSIENT_V10C_OVERLAY_PIXELS_REVIEW_PENDING"','status=lod==0?"CAPTURED_TRANSIENT_V10C_LOD0_PIXELS_REVIEW_PENDING":"CAPTURED_INSTALLED_V7B_LOD_COMPARATOR_NOT_V10C"')
(s/'CandidateCaptureV10cExtended.cs').write_text(c)
t=(s/'ScopedV10cPreview.cs').read_text().replace('ViktoriaScopedV10cPreview','ViktoriaScopedV10cExtended').replace('ViktoriaCandidateCaptureV10c','ViktoriaCandidateCaptureV10cExtended').replace('Run(string view,string output)', 'Run(string view,string output,float idleSeconds=0f,string pose="idle",int lod=0)')
t=t.replace('  var patch=JsonConvert', '  Need(lod>=0 && lod<3,"Explicit LOD required");\n  var patch=JsonConvert')
t=t.replace('for(int m=0;m<6;m++)','for(int m=0;lod==0 && m<6;m++)').replace('Capture(view,0,0f,output)','Capture(view,lod,idleSeconds,output,pose)')
t=t.replace('status="TRANSIENT_V10C_SIX_MESH_CANDIDATE_PIXELS_REVIEW_PENDING"','status=lod==0?"TRANSIENT_V10C_SIX_MESH_CANDIDATE_PIXELS_REVIEW_PENDING":"INSTALLED_V7B_LOD_COMPARATOR_NOT_V10C"').replace('Unchanged=true,view,capture','Unchanged=true,view,lod,pose,capture')
guards='''  Need(Hash("C:/Users/se-20/.gemini/antigravity/scratch/HowToVibeCoder_Unity/Assets/Scenes/Floor4_Security.unity")=="6fc02f6fa633b4fb37858b17be7c1b0254b8e97767549a4463e11a91d37ca384","Cleaned scene hash changed");
  Need(Hash("C:/Users/se-20/.gemini/antigravity/scratch/HowToVibeCoder_Unity/Assets/Models/Floor4_Characters/f4_hr_viktoria_lod1.glb")=="b9e84ee3d0b95059d9cf84bfbe68ddad849ff031d24f60a87ab266b3b0099456","Installed LOD1 changed");
  Need(Hash("C:/Users/se-20/.gemini/antigravity/scratch/HowToVibeCoder_Unity/Assets/Models/Floor4_Characters/f4_hr_viktoria_lod2.glb")=="04ee072a73f832172c40eb19ca376bc7e9edc2a74e4d4867895ac770ef423412","Installed LOD2 changed");
'''
t=t.replace('  Need(Application.isPlaying',guards+'  Need(Application.isPlaying')
(s/'ScopedV10cExtended.cs').write_text(t)
text=c+'\n'+t;imports='\n'.join(dict.fromkeys(l for l in text.splitlines() if l.startswith('using ')));bodies='\n'.join(l for l in text.splitlines() if not l.startswith('using '))
cases=[('left_cuff','cuff_threequarter_left',0,'idle',0),('left_collar','collar_threequarter_left',0,'idle',0),('profile','full_side',0,'idle',0),('cuff_flex','cuff_threequarter',0,'wrist_flex30',0),('cuff_extend','cuff_threequarter_left',0,'wrist_extend30',0),('cuff_twist','cuff_threequarter',0,'wrist_twist25',0),('collar_extreme','collar_threequarter',0,'collar_extreme',0),('idle_mid','full_threequarter_left',1.5,'idle',0),('lod1_baseline','full_threequarter_left',0,'idle',1),('lod2_baseline','full_threequarter_left',0,'idle',2)]
names=[]
for label,view,time,pose,lod in cases:
 name='preview_v10c_ext_'+label+'.cs';names.append(name)
 (s/name).write_text(imports+'\n'+bodies+'\nreturn ViktoriaScopedV10cExtended.Run("'+view+'","C:/Users/se-20/AppData/Local/Temp/teamon-codex-artifacts/vibecoder-review-characters/viktoria-v7b-installed/v10c_ext_'+label+'.png",'+str(time)+'f,"'+pose+'",'+str(lod)+');\n')
phase=(s/'run_v10c_preview_phase.py').read_text();start=phase.index('allowed=');end=phase.index('phase_start=',start)
phase=phase[:start]+'allowed='+repr(set(names))+'\nviews=sys.argv[1:] or '+repr(names[:3])+'\nif not 1<=len(views)<=3:raise ValueError("Maximum3views per bounded phase")\n'+phase[end:]
phase=phase.replace('v10c_preview_phase_receipt.json','v10c_extended_phase_receipt.json')
(s/'run_v10c_extended_phase.py').write_text(phase)
(s/'compile_v10c_extended.py').write_text((s/'compile_v10c_preview.py').read_text().replace('CandidateCaptureV10c.cs','CandidateCaptureV10cExtended.cs').replace('ScopedV10cPreview.cs','ScopedV10cExtended.cs').replace('v10c_compile_receipt','v10c_extended_compile_receipt'))
(s/'v10c_extended_cases.json').write_text(json.dumps({'candidateLOD0Only':True,'LOD1And2AreInstalledV7bComparisonNotV10c':True,'maximumViewsPerPhase':3,'cases':[dict(zip(['label','view','idleSeconds','pose','lod'],case)) for case in cases]},indent=2))
print('Extended guards prepared; LOD1/2 explicitly installed V7b comparator only; max3views/phase')
