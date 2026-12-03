"""Prepare v4 from frozen v3: zero-origin candidate and outer closed-Editor recovery."""
from pathlib import Path
import json,hashlib
s=Path(__file__).parent;v3=s.parent/'viktoria_v7b_install_v3';timing=s.parent/'viktoria_idle_time0'
sha=lambda p:hashlib.sha256(p.read_bytes()).hexdigest()
assert sha(v3/'Installer.cs')=='ec684236ecd66456085b79d1322b2283a882e86f11957c4f5442187d8208719c'
manifest=json.loads((v3/'manifest.json').read_text());proof=json.loads((timing/'time0_receipt.json').read_text())
assert sha(Path(proof['output']))==proof['sha256']
original=json.loads((timing/'import_20261203_080601_398_original/result.json').read_text())
corrected=json.loads((timing/'import_20261203_080603_281_time0/result.json').read_text())
assert original['status']=='ORIGINAL_OFFSET_FAILURE_REPRODUCED' and corrected['status']=='TIME0_IMPORTED_CLONE_THREE_SECOND_LOOP_PASS'
assert original['persistentWrites'] is False and corrected['persistentWrites'] is False
assert corrected['imported']['length']==corrected['loop']['length']==3 and corrected['loop']['loopTime']
assert corrected['sourceSha256']==proof['sha256']
manifest['models'][0]['source']=Path(proof['output']).as_posix();manifest['models'][0]['sha256']=proof['sha256']
manifest['installerRevision']='v4-time0-and-closed-editor-recovery'
manifest['revisionScope']='V3 rig/anchor guards retained. Only LOD0 input timeline starts at0. Failed transactions are restored only by bounded root launcher after Editor exits; no cache-unload gate.'
manifest['timingProof']={'originalSha256':proof['sourceSha256'],'time0Sha256':proof['sha256'],'sourceAndCloneLengthSeconds':3,'copySerializedExactCurvesVerified':True}
(s/'manifest.json').write_text(json.dumps(manifest,indent=2)+'\n')
text=(v3/'Installer.cs').read_text(encoding='utf-8-sig').replace('public static class ViktoriaV7bInstallerV3','public static class ViktoriaV7bInstallerV4').replace('ViktoriaAnimationRollbackCache.Capture','ViktoriaAnimationState.Capture')
start=text.index('        } catch (Exception failure) {',text.index('public static object Install('));end=text.index('    public static object Verify()',start)
text=text[:start]+'''        } catch (Exception failure) {
            // Native animation edits can serialize during shutdown. The outer bounded root launcher
            // closes Editor first, then restores exactly this manifest and verifies every file hash.
            File.WriteAllText(Path.Combine(backup, "closed-editor-restore-required.json"), JsonConvert.SerializeObject(new { status = "INSTALL_FAILED_CLOSE_EDITOR_THEN_RESTORE", backup, error = failure.ToString(), noInEditorRollbackAttempt = true }, Formatting.Indented));
            throw new InvalidOperationException("Install failed; close private Editor so root wrapper restores exact backup: " + backup, failure);
        }
    }
'''+text[end:]
needle='''            File.WriteAllText(Path.Combine(backup, "install-receipt.json"), JsonConvert.SerializeObject(receipt, Formatting.Indented)); return receipt;'''
assert text.count(needle)==1
text=text.replace(needle,'''            File.WriteAllText(Path.Combine(backup, "installed-files.json"), JsonConvert.SerializeObject(touched.ToDictionary(p => p, p => File.Exists(Resolve(p)) ? Hash(Resolve(p)) : null), Formatting.Indented));
            File.WriteAllText(Path.Combine(backup, "install-receipt.json"), JsonConvert.SerializeObject(receipt, Formatting.Indented)); return receipt;''')
(s/'Installer.cs').write_text(text,encoding='utf-8')
state=(v3/'AnimationRollbackCache.cs').read_text(encoding='utf-8-sig');state=state[:state.index('    public static object Release(')]+'}\n';state=state.replace('ViktoriaAnimationRollbackCache','ViktoriaAnimationState').replace('// Staging helper for a future versioned installer. Not invoked by unpack_probe.cs.','// Read-only pretransaction animation snapshot; no unload, import or restore operations.')
(s/'AnimationState.cs').write_text(state,encoding='utf-8')
for name in ['MaterialSnapshot.cs','AtomicInstall.cs']:
    content=(v3/name).read_text(encoding='utf-8-sig')
    if name=='AtomicInstall.cs':content=content.replace(v3.as_posix(),s.as_posix()).replace('ViktoriaV7bInstallerV3.','ViktoriaV7bInstallerV4.')
    (s/name).write_text(content,encoding='utf-8')
for name in ['restore_closed_editor.py','verify_post_exit.py']:(s/name).write_bytes((v3/name).read_bytes())
files=[s/'Installer.cs',s/'MaterialSnapshot.cs',s/'AtomicInstall.cs',s/'AnimationState.cs'];imports=[];bodies=[]
for path in files:
    lines=path.read_text().splitlines()
    for line in lines:
        if line.startswith('using ') and line not in imports:imports.append(line)
    bodies.append('\n'.join(line for line in lines if not line.startswith('using ')))
combined='\n'.join(imports)+'\n'+'\n'.join(bodies)
for filename,mode in [('atomic_check.cs','false'),('atomic_install.cs','true')]:
    (s/filename).write_text(combined+'\nreturn ViktoriaAtomicInstall.Run('+mode+');\n',encoding='utf-8')
(s/'verify.cs').write_text(combined+'\nreturn ViktoriaV7bInstallerV4.Verify();\n',encoding='utf-8')
compiler=(v3/'compile_only.py').read_text().replace("sources=[S/'MaterialSnapshot.cs',S/'AtomicInstall.cs',S/'AnimationRollbackCache.cs',S/'Installer.cs']","sources=[S/'MaterialSnapshot.cs',S/'AtomicInstall.cs',S/'AnimationState.cs',S/'Installer.cs']")
(s/'compile_only.py').write_text(compiler,encoding='utf-8')
(s/'source_receipt.json').write_text(json.dumps({'status':'PREPARED_NOT_EXECUTED','v3InstallerSha256':sha(v3/'Installer.cs'),'v4InstallerSha256':sha(s/'Installer.cs'),'guardEntriesUnchanged':manifest['guards']==json.loads((v3/'manifest.json').read_text())['guards'],'files':{p.name:sha(p) for p in files},'timingRegression':manifest['timingProof']},indent=2))
print('V4 prepared; strict guards unchanged; root wrapper required for failure recovery.')
