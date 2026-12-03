from pathlib import Path
s=Path(__file__).parent
source=(s/'ImportClipProbe.cs').read_text(encoding='utf-8-sig')
for name,value in [('probe_original.cs','false'),('probe_time0.cs','true')]:
    (s/name).write_text(source+'\nreturn ViktoriaIdleImportProbe.Run('+value+');\n',encoding='utf-8')
compiler=(s.parent/'viktoria_v7b_install_v3/compile_only.py').read_text().replace("sources=[S/'MaterialSnapshot.cs',S/'AtomicInstall.cs',S/'AnimationRollbackCache.cs',S/'Installer.cs']","sources=[S/'ImportClipProbe.cs']")
(s/'compile_only.py').write_text(compiler,encoding='utf-8')
print('Two read-only root import/clone probes prepared; no installation.')
