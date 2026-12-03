from pathlib import Path
import json,hashlib,shutil,os,ast
O=Path(__file__).parent;R=Path('C:/Users/se-20/.gemini/antigravity/scratch/HowToVibeCoder_Unity').resolve();D=(R/'Development/CharacterSources/Continuation20261203/HeroFullShirt13').resolve();assert D.is_relative_to(R/'Development/CharacterSources/Continuation20261203') and not D.exists()
D.mkdir(parents=True);provenance={};adaptations={}
def copy(src,rel):
    dest=D/rel;dest.parent.mkdir(parents=True,exist_ok=True);shutil.copy2(src,dest);provenance[rel]={'source':str(src),'sourceSHA256':hashlib.sha256(src.read_bytes()).hexdigest()}
def adapt(rel,old,new):
    p=D/rel;t=p.read_text(encoding='utf-8-sig');assert old in t,(rel,old);p.write_text(t.replace(old,new),encoding='utf-8');adaptations.setdefault(rel,[]).append('Repository-relative dependency path only')
rt=json.loads((O/'package/export_roundtrip.json').read_text());assert rt['pass'] and rt['boneCount']==49 and rt['moduleCount']==29 and rt['maxPosedSeamGapM']==0
for p in (O/'package').iterdir():
    if p.is_file() and p.suffix in {'.blend','.glb','.json'}:copy(p,p.name)
for folder in ['hero_fullshirt_v11','hero_fullshirt_v12','hero_fullshirt_v13']:
    for p in (O.parent/folder).iterdir():
        if p.is_file() and p.suffix in {'.blend','.py','.md','.json'} and p.name!='archive_package.py':copy(p,'Sources/'+folder+'/'+p.name)
copy(O/'archive_package.py','archive_package.py')
for name in ['Hero_Suit3_Preview.blend','source_mesh.py','fit_native.py','build_preview.py','verify_preview.py','root_review.py','run_root_review.py','source_uv_islands.json','native_fit.json','preview_receipt.json','cpu_check.json','HANDOFF.md']:
    copy(O.parent/'hero_author_suit_v10'/name,'Sources/hero_author_suit_v10/'+name)
research=O.parent/'hero_author_suit_v10/fullshirt_research'
for p in research.rglob('*'):
    if p.is_file() and p.suffix in {'.py','.json','.obj','.mhclo','.mhmat','.thumb'} and '__pycache__' not in p.parts:copy(p,'Sources/hero_author_suit_v10/fullshirt_research/'+p.relative_to(research).as_posix())
shared=R/'Development/CharacterSources/Continuation20261203/HeroAuthorSuit10'
copy(shared/'LICENSE_AND_ATTRIBUTION.md','LICENSE_AND_ATTRIBUTION.md')
for p in (shared/'SourceResearch/sources/clothes/toigo_male_suit_3').iterdir():
    if p.is_file():copy(p,'CC0Sources/toigo_male_suit_3/'+p.name)
for name in ['suits01.json','makehuman_system_assets.json']:copy(shared/'SourceResearch/sources/packs'/name,'CC0Sources/'+name)
copy(shared/'SourceResearch/source_download_receipt.json','CC0Sources/suit_download_receipt.json')
for v in ['hero_fullshirt_v11','hero_author_suit_v10']:
    adapt('Sources/'+v+'/fit_native.py',"O.parent.parent/'hero_rebuild'","O.parents[2]/'HeroAuthorSuit10/NativeBuilder'")
adapt('Sources/hero_author_suit_v10/source_mesh.py',"HERE.parent/'hero_tailoring_v9/source_research/sources/clothes/toigo_male_suit_3'","HERE.parents[1]/'CC0Sources/toigo_male_suit_3'")
adapt('Sources/hero_author_suit_v10/build_preview.py',"O.parent/'grip_candidate/review_shotgun_v8_complete/Hero_Shotgun_Review.blend'","O.parents[2]/'HeroAuthorSuit10/Inputs/Hero_Shotgun_Review_v8.blend'")
adapt('Sources/hero_author_suit_v10/verify_preview.py',"O.parent/'hero_tailoring_v9/source_research/sources/clothes/toigo_male_suit_3'","O.parents[1]/'CC0Sources/toigo_male_suit_3'")
for v in ['hero_fullshirt_v13']:
    for name in ['package_rest.py','verify_roundtrip.py']:
        adapt('Sources/'+v+'/'+name,"P=O/'package'","P=O.parents[1]")
views={}
for view,status in [('shotgun_right','GARMENT_PARTIAL_PASS'),('shotgun_left','REJECTED_TWO_SHIRT_LAYER_PENETRATIONS')]:
    p=Path(os.environ['TEMP'])/'teamon-codex-artifacts/vibecoder-hero-physicalcollar-v13-20261203'/(view+'.png');assert p.is_file();views[view]={'rootStatus':status,'evidencePath':str(p),'evidenceSHA256':hashlib.sha256(p.read_bytes()).hexdigest()}
(D/'ROOT_REVIEW.json').write_text(json.dumps({'status':'RIGHT_PARTIAL_PASS_LEFT_REJECTED_PENDING_SHOULDER_AND_ARMPIT_LAYER_CORRECTION','observer':'root; reported through agent coordination','views':views,'candidateSHA256':hashlib.sha256((O/'Hero_PhysicalCollar_Preview.blend').read_bytes()).hexdigest(),'gripAccepted':False,'AssetsInstalled':False,'screenshotsCopied':False},indent=2))
dependencies={}
for rel in ['NativeBuilder/source.py','NativeBuilder/build_unity_hero_mpfb.py','Inputs/Hero_Shotgun_Review_v8.blend']:
    p=shared/rel;assert p.is_file();dependencies['../HeroAuthorSuit10/'+rel]=hashlib.sha256(p.read_bytes()).hexdigest()
(D/'SOURCE_DEPENDENCIES.json').write_text(json.dumps({'existingRepositorySiblingSources':dependencies,'comment':'Existing V10archive remains immutable; this package references its native anatomy generator and immutable v8identity/rig input.'},indent=2))
(D/'README.md').write_text('''# Hero full shirt13 — archived candidate, not installed

**Right garment view partially passes. Left view rejected:** two white shirt penetrations remain at the hero's right shoulder beside the jacket collar and right armpit above the elbow. Overall garment and grip are NOT accepted. Do not copy intoAssets. Correct those layers and obtain both fresh views before grip work.

`Hero_FullShirt13.blend` is an editable neutral/rest49-bone source. `Hero_FullShirt13.glb` is a skinned rest model, not a posed-only bake;29modules,136302triangles, no animations. Original reviewed posed source, hidden editable author sources and exact previous construction inputs are under `Sources/`. Source meshes, UV and skin data remain editable. Full anatomical reference is retained in the blend as hidden fitting anatomy, not exported as duplicate visible skin.

`modules_manifest.json` lists actual modules/materials/UV/skin data. Shirt body is one sewn editable garment region; collar is a separate physically thick closed volume. Further subdivision into per-sleeve output modules is not claimed. `V13_PoseProfile.json` retains the49-bone review pose and unchanged weapon matrix; grip remains rejected.

## Verified export roundtrip

`export_roundtrip.json`: all29modules imported; one skin with49bones, neutral source pose, normalized weights, zero unweighted vertices.490weighted shared source positions retain zero seam gap in rest and after actual source articulation. Imported surface deviations remain within the explicit mathematical displacement bound from the standard exporter's tiny-weight filtering, plus5micrometres numeric allowance.

Blender5.1's glTF exporter drops weights≤0.0001 and normalizes. Checks compare the documented expected weights, recording raw differences and pose displacement bounds separately. Neither source weights nor installed exporter were modified. This verifies transfer, not game performance or visual acceptance. General body deformation warnings remain documented.

## Sources and limits

CC0: Margaret Toigo/MRT Suit3 and MakeHuman system male_casualsuit03 (explicit September2020relicense). Raw OBJ/MHCLO/MHMAT/thumbs, author/license metadata and download receipts are included. NoCC-BY garment used. V11/V12input blends remain explicitly rejected intermediate sources, not accepted deliverables. The existing immutable sibling `HeroAuthorSuit10` supplies native anatomy generator and v8identity/rig input; exact paths/hashes are in `SOURCE_DEPENDENCIES.json`.

All image resources are packed in blends/GLB. No QA screenshots, caches orPYC are archived. CPU workers2threads/120seconds; root alone renders atCPU2threads/8samples/oneview/90seconds via prepared launchers. NoAssets, commit, push or release publication by this package.
''',encoding='utf-8')
for p in D.rglob('*.py'):ast.parse(p.read_text(encoding='utf-8-sig'),str(p))
files=[]
for p in sorted(D.rglob('*')):
    if not p.is_file():continue
    rel=p.relative_to(D).as_posix();assert p.suffix not in {'.pyc','.png','.jpg','.jpeg'} and '__pycache__' not in rel
    row={'path':rel,'bytes':p.stat().st_size,'sha256':hashlib.sha256(p.read_bytes()).hexdigest()}
    if rel in provenance:row.update(provenance[rel])
    if rel in adaptations:row['adaptations']=adaptations[rel]
    files.append(row)
(D/'SHA256_MANIFEST.json').write_text(json.dumps({'status':'RIGHT_PARTIAL_PASS_LEFT_REJECTED','fileCount':len(files),'totalBytes':sum(r['bytes'] for r in files),'files':files,'manifestExcludedFromOwnHash':True},indent=2))
for r in files:assert hashlib.sha256((D/r['path']).read_bytes()).hexdigest()==r['sha256']
print(json.dumps({'archive':str(D),'files':len(files),'bytes':sum(r['bytes'] for r in files),'verified':True,'status':'RIGHT_PARTIAL_PASS_LEFT_REJECTED'}))
