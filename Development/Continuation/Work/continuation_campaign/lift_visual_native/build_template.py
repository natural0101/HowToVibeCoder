from pathlib import Path
import json,hashlib,shutil
B=Path(__file__).parent;R=Path('C:/Users/se-20/.gemini/antigravity/scratch/HowToVibeCoder_Unity')
base=(B.parent/'prelift_f2_093303/BoundedCampaignInputDriver.cs').read_text(encoding='utf-8-sig')
source=base.replace('b0840fe4617192e7094cf878e8f41dbbf6b1ba55bf64d4e0c41a5cdf3e2ee1a9','EXACT_GENUINE_F2_PRELIFT_SHA')
source=source.replace('        public PostBossRefillRecord postBossRefill = new();','        public PostBossRefillRecord postBossRefill = new();\n        public List<LiftVisualRecord> liftVisuals = new();')
a=source.index('        if (!D2 || !D2.Boss || !D2.Boss.Active',source.index('    IEnumerator BoundedCampaign()'));z=source.index('    [Serializable] public sealed class PostBossSnapshot',a)
flow='''        if (!D2 || !D2.Boss || D2.Boss.Active || !D2.Boss.Defeated || D2.Verdict == 0 || G.CurrentFloor != 2 || CampaignLiftTransition.IsActive)
            throw new InvalidOperationException("Lift visual acceptance requires genuine defeated/verdict F2 before departure");
        postBossObservation=true;
        liftCaptureArmed=true;
        yield return Stage("Native F2 to F3 lift indicator visual",55,Travel(3));
        liftCaptureArmed=false;
        if (report.liftVisuals.Count!=3 || !new[]{"departure","moving","arrival"}.All(p=>liftCapturedStages.Contains(p)))
            throw new InvalidOperationException("Native lift did not provide all three actual indicator phases");
        if (report.liftVisuals.Any(r=>r.pngs.Count!=2 || r.widths[0]!=1920 || r.heights[0]!=1080 || r.widths[1]!=1280 || r.heights[1]!=720))
            throw new InvalidOperationException("Lift visual evidence lacks both requested native render resolutions");
        Shot("lift-arrived-floor",true);yield return null;Finish("PASS",null);
    }
'''
source=source[:a]+flow+source[z:]
observer=(B/'NativeLiftVisualObserver.fragment.cs').read_text(encoding='utf-8-sig')
reader=(B.parent/'lift_indicator_clip/read_indicator.cs').read_text(encoding='utf-8-sig');shutil.copy2(B.parent/'lift_indicator_clip/read_indicator.cs',B/'read_indicator.cs')
reader=reader[reader.index('var root ='):]
source=source.replace('    void Shot(string name, bool force = false)',observer+'\n    object ReadNativeIndicator()\n    {\n'+reader+'\n    }\n    void Shot(string name, bool force = false)')
(B/'NativeLiftTemplate.cs').write_text(source,encoding='utf-8')
paths=['Assets/Scripts/Runtime/Core/CampaignLiftTransition.cs','Library/PackageCache/com.unity.pipeline@c0af79690db1/Editor/Commands/Capture/CaptureCommands.cs']
hashes={p:hashlib.sha256((R/p).read_bytes()).hexdigest() for p in paths}
assert hashes[paths[0]]=='08b6e90ca918f9aec2715035c04b69bc51bc0445c2450b046c8b644871f96006'
assert hashes[paths[1]]=='d7c81d6316f342885a8bf27323140fd868eb60b49dc3a5ee2f0a906ffab49071'
(B/'source_guards.json').write_text(json.dumps({'source_sha256':hashes,'indicator_local_z':-4.32,'read_indicator_sha256':hashlib.sha256((B/'read_indicator.cs').read_bytes()).hexdigest(),'capture_contract':'Installed Pipeline CaptureGameView(width,height,LiftPassengerCamera,path,false,0,camera,false). True requested camera render resolution; targettexture restored; no screen upscale.','parent':'NO_ELIGIBLE_PARENT_YET','launch_manifest_issued':False},indent=2)+'\n',encoding='utf-8')
print('Native lift template built; parent guard deliberately unresolved; no launch manifest.')
