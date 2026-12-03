from pathlib import Path
import json
s=Path(__file__).parent;src=s.parent/'viktoria_hem_collar_review';m=json.loads((s/'manifest.json').read_text());c=(src/'CandidateCaptureV11d.cs').read_text().replace('ViktoriaCandidateCaptureV11d','ViktoriaInstalledV11dCapture').replace('lod==0?"CAPTURED_TRANSIENT_V11D_LOD0_PIXELS_REVIEW_PENDING":"CAPTURED_INSTALLED_V7B_LOD_COMPARATOR_NOT_V11D"','"CAPTURED_INSTALLED_V11D_PIXELS_REVIEW_PENDING"');(s/'InstalledCapture.cs').write_text(c)
guards='\n'.join('if(Hash("'+m['project']+'/'+r['target']+'")!="'+r['sha256']+'") throw new System.Exception("Installed V11d source changed");' for r in m['models'])
guardclass='public static class V11dInstalledGuard {static string Hash(string p){using(var h=System.Security.Cryptography.SHA256.Create())return BitConverter.ToString(h.ComputeHash(File.ReadAllBytes(p))).Replace("-","").ToLowerInvariant();}public static void Check(){'+guards+'}}'
(s/'InstalledGuard.cs').write_text('using System;\nusing System.IO;\n'+guardclass)
names=[]
for lod in [0,1,2]:
 for label,view,time,pose in [('collar_extreme','collar_threequarter',0,'collar_extreme'),('hem_mid','hem_threequarter',1.5,'idle'),('idle_mid','full_threequarter_left',1.5,'idle')]:
  name=f'capture_installed_v11d_lod{lod}_{label}.cs';names.append(name);(s/name).write_text(c+'\n'+guardclass+f'\nV11dInstalledGuard.Check();return ViktoriaInstalledV11dCapture.Capture("{view}",{lod},{time}f,"C:/Users/se-20/AppData/Local/Temp/teamon-codex-artifacts/vibecoder-review-characters/viktoria-v7b-installed/installed_v11d_lod{lod}_{label}.png","{pose}");')
 phase=(src/'run_v11d_preview_phase.py').read_text();start=phase.index('allowed=');end=phase.index('phase_start=',start);phase=phase[:start]+'allowed='+repr(set(names[-3:]))+'\nviews=sys.argv[1:] or '+repr(names[-3:])+'\nif not 1<=len(views)<=3:raise ValueError("Maximum3views")\n'+phase[end:];phase=phase.replace('v11d_preview_phase_receipt',f'installed_v11d_lod{lod}_review_receipt').replace('TRANSIENT_V11D_CAPTURED_REVIEW_PENDING','INSTALLED_V11D_CAPTURED_REVIEW_PENDING');(s/f'run_installed_lod{lod}_review.py').write_text(phase)
print('INSTALLED_REVIEW_READY_NO_UNITY_STARTED')
