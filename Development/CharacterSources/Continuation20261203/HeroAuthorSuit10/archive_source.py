"""Explicitly scoped source archive. Never commits or writes Assets."""
from pathlib import Path
import json,hashlib,shutil,ast,os
S=Path(__file__).parent
R=Path('C:/Users/se-20/.gemini/antigravity/scratch/HowToVibeCoder_Unity').resolve()
D=(R/'Development/CharacterSources/Continuation20261203/HeroAuthorSuit10').resolve()
assert D.is_relative_to(R/'Development/CharacterSources/Continuation20261203')
assert not D.exists(), 'Refuse to overwrite an existing archive'
D.mkdir(parents=True)
research=S.parent/'hero_tailoring_v9/source_research'
sources={};changes={}
def copy(src,rel):
    dest=D/rel;dest.parent.mkdir(parents=True,exist_ok=True);shutil.copy2(src,dest)
    sources[rel]={'source':str(src),'sourceSHA256':hashlib.sha256(src.read_bytes()).hexdigest()}
def adapt(rel,old,new):
    p=D/rel;t=p.read_text(encoding='utf-8-sig');assert old in t,(rel,old)
    p.write_text(t.replace(old,new),encoding='utf-8');changes.setdefault(rel,[]).append('Archive-relative dependency path')

for p in sorted(S.iterdir()):
    if p.is_file() and p.suffix in {'.py','.md','.json','.blend'} and p.name!='archive_source.py':copy(p,p.name)
copy(S/'archive_source.py','archive_source.py')
for name in ['RECOMMENDATION.md','topology_sources.json','source_download_receipt.json','system_download_receipt.json','suits01_entries.json','analyze_sources.py','fetch_selected.py','fetch_system_selected.py','inspect_pack.py']:
    copy(research/name,'SourceResearch/'+name)
for name in ['toigo_male_suit_3','toigo_male_suit_tie_and_jacket','male_elegantsuit01','male_casualsuit05']:
    folder=research/'sources/clothes'/name
    mh=next(folder.glob('*.mhclo'));header=mh.read_text(errors='replace').split('verts 0')[0]
    assert 'CC0' in header,(name,'CC0 evidence missing')
    for p in sorted(folder.iterdir()):
        if p.is_file() and p.suffix in {'.obj','.mhclo','.mhmat','.thumb'}:copy(p,'SourceResearch/sources/clothes/'+name+'/'+p.name)
for name in ['suits01.json','makehuman_system_assets.json']:
    copy(research/'sources/packs'/name,'SourceResearch/sources/packs/'+name)
copy(S.parent/'grip_candidate/review_shotgun_v8_complete/Hero_Shotgun_Review.blend','Inputs/Hero_Shotgun_Review_v8.blend')
copy(S.parent.parent/'hero_rebuild/source.py','NativeBuilder/source.py')
copy(Path('C:/Users/se-20/.gemini/antigravity/scratch/HowToVibeCoder/scratch/build_unity_hero_mpfb.py'),'NativeBuilder/build_unity_hero_mpfb.py')
adapt('source_mesh.py',"HERE.parent/'hero_tailoring_v9/source_research/sources/clothes/toigo_male_suit_3'","HERE/'SourceResearch/sources/clothes/toigo_male_suit_3'")
adapt('fit_native.py',"O.parent.parent/'hero_rebuild'","O/'NativeBuilder'")
for name in ['build_preview.py','inspect_current.py']:
    adapt(name,"O.parent/'grip_candidate/review_shotgun_v8_complete/Hero_Shotgun_Review.blend'","O/'Inputs/Hero_Shotgun_Review_v8.blend'")
adapt('verify_preview.py',"O.parent/'hero_tailoring_v9/source_research/sources/clothes/toigo_male_suit_3'","O/'SourceResearch/sources/clothes/toigo_male_suit_3'")
adapter=D/'NativeBuilder/source.py';t=adapter.read_text();line=next(x for x in t.splitlines() if x.startswith('ORIGINAL='));t=t.replace(line,"ORIGINAL=S/'build_unity_hero_mpfb.py'");adapter.write_text(t);changes['NativeBuilder/source.py']=['Archive-relative original builder dependency']

shot=Path(os.environ['TEMP'])/'teamon-codex-artifacts/vibecoder-hero-author-suit-v10-20261203/shotgun_left.png'
review={'observer':'root','reportSource':'Root collaboration message; archiver does not claim independent visual review','candidateSHA256':hashlib.sha256((S/'Hero_Suit3_Preview.blend').read_bytes()).hexdigest(),'view':'shotgun_left','status':'GARMENT_PARTIAL_PASS_ONE_VIEW','observation':'Significant suit improvement; lapels, collar and chest no longer have previous torn white protrusions.','unaccepted':['Full standalone shirt incomplete','Opposite/revealing angles','Runtime deformation and Unity acceptance','Grip visually wrong; separate task'],'assetsInstalled':False,'screenshotsArchived':False,'screenshotPath':str(shot),'screenshotSHA256':hashlib.sha256(shot.read_bytes()).hexdigest() if shot.is_file() else None}
(D/'ROOT_REVIEW.json').write_text(json.dumps(review,indent=2))
(D/'README.md').write_text('''# Hero author suit10 — partial visual pass, incomplete character

Root reviewed the fresh `shotgun_left` image: substantial garment improvement, no previous torn white protrusions on lapels, collar or chest. **Only this garment view passes.** Full shirt, opposite angle and runtime acceptance remain open. Grip remains visually wrong and belongs to a separate task. No Assets installation or GLB package.

`ROOT_REVIEW.json` is the latest status; original CPU receipts and handoff describe the earlier pre-review checkpoint and are retained as evidence. The preview blend is byte-identical to the reviewed staging file. All11 image resources are packed inside it. Old/rejected sources were not deleted.

## Contents

- `Hero_Suit3_Preview.blend`: editable control cage and25derived garment modules on unchanged49-bone hero/shotgun pose.
- Original author cage:8527vertices/8125quads; global subdivision before partition preserves479seam vertices exactly in the current pose.
- `Inputs/Hero_Shotgun_Review_v8.blend`: immutable identity/rig/pose input, not an accepted old garment.
- `NativeBuilder/`: exact anatomy generator plus relative-path adapter; reconstructed13380body vertices match the current reference exactly.
- `SourceResearch/`: untouched CC0 OBJ/MHCLO/MHMAT/official thumbnails, source metadata, download receipts and research. No CC-BY garment assets included. Official thumbnails are source assets, not QA screenshots.
- Build/check/root-review scripts use archive-relative dependencies. Requires the established Blender5.1/MPFB environment. Native fit output is retained so reconstruction does not require network.
- `SHA256_MANIFEST.json`: per-file SHA256, source hashes and path-only adaptations. The manifest excludes itself.

## Resource and review contract

Worker scripts: CPU geometry only,2threads,120seconds hard limit. Root alone renders, one view per invocation, CPU2threads/8samples/90seconds via `run_root_review.py shotgun_left` or `shotgun_right`; output goes to TEMP. No local GPU, Unity or release publication by this archive.

## Remaining garment work

Suit3's shirt is an insert/collar, not a removable full back-and-sleeves garment. Next work must use an adequately licensed CC0 pattern with underlap, preserve anatomy and the partially accepted jacket's outer geometry, then pass a fresh root visual gate. Do not reinterpret a successful CPU check as character acceptance.
''',encoding='utf-8')
(D/'LICENSE_AND_ATTRIBUTION.md').write_text('''# Garment source licenses and attribution

Primary source: **Margaret Toigo / MRT, Men's Suit3 (`toigo_male_suit_3`), CC0**.

Official catalog: https://static.makehumancommunity.org/assets/assetpacks/suits01.html

Official archive: https://files.makehumancommunity.org/asset_packs/suits01/suits01_cc0.zip

Original MHCLO header and `SourceResearch/sources/packs/suits01.json` both state CC0. Source mesh, correspondence, material metadata and official thumbnail are unchanged. Author topology, UV and garment design are used; fitting, skin transfer and editable module partition are project adaptations. CC0 does not require attribution, but it is retained for provenance.

Research alternative `toigo_male_suit_tie_and_jacket` is from the same author/CC0 pack. System alternatives `male_elegantsuit01` and `male_casualsuit05` include their original2020CC0 relicensing headers and official system-assets metadata/download receipt. They are research sources, not installed garments.

Research notes discuss rejected CC-BY alternatives; their garment files are deliberately absent. No assertion of an unspecified CC-BY version is made. CC0 applies to identified garment assets; it does not relicense the whole game, hero identity, weapon or upstream generator code.
''',encoding='utf-8')
for p in D.rglob('*.py'):ast.parse(p.read_text(encoding='utf-8-sig'),str(p))
assert all(x['packed'] for x in json.loads((D/'archive_asset_audit.json').read_text()))
assert hashlib.sha256((D/'Hero_Suit3_Preview.blend').read_bytes()).hexdigest()==review['candidateSHA256']
files=[]
for p in sorted(D.rglob('*')):
    if not p.is_file():continue
    rel=p.relative_to(D).as_posix();assert p.suffix not in {'.pyc','.png','.jpg','.jpeg'} and '__pycache__' not in rel
    row={'path':rel,'bytes':p.stat().st_size,'sha256':hashlib.sha256(p.read_bytes()).hexdigest()}
    if rel in sources:row.update(sources[rel])
    if rel in changes:row['adaptations']=changes[rel]
    files.append(row)
manifest={'status':'GARMENT_PARTIAL_PASS_ONE_VIEW_FULL_SHIRT_INCOMPLETE','files':files,'fileCount':len(files),'totalBytes':sum(r['bytes'] for r in files),'scope':'Only HeroAuthorSuit10 directory, no Assets, no commit/push','excluded':['Caches','PYC','QA screenshots','CC-BY garment files'],'sourceChanges':'None; archive path adaptations only','manifestExcludedFromOwnHash':True}
(D/'SHA256_MANIFEST.json').write_text(json.dumps(manifest,indent=2))
for r in files:assert hashlib.sha256((D/r['path']).read_bytes()).hexdigest()==r['sha256']
print(json.dumps({'archive':str(D),'files':len(files),'bytes':manifest['totalBytes'],'verified':True,'status':manifest['status']}))
