from pathlib import Path
import json,hashlib,shutil,os,ast
O=Path(__file__).parent;R=Path('C:/Users/se-20/.gemini/antigravity/scratch/HowToVibeCoder_Unity').resolve();D=R/'Development/CharacterSources/Continuation20261203/HeroFullShirt14Grip16'
assert not D.exists();D.mkdir(parents=True);provenance={};adaptations={}
def sha(p):return hashlib.sha256(p.read_bytes()).hexdigest()
def copy(src,rel):
    dest=D/rel;dest.parent.mkdir(parents=True,exist_ok=True);shutil.copy2(src,dest);provenance[rel]={'source':str(src),'sourceSHA256':sha(src)}
def adapt(rel,old,new):
    p=D/rel;t=p.read_text(encoding='utf-8-sig');assert old in t,(rel,old);p.write_text(t.replace(old,new),encoding='utf-8');adaptations.setdefault(rel,[]).append('Repository-relative dependency path only')
v14=O.parent/'hero_fullshirt_v14'
assert json.loads((v14/'package/export_roundtrip.json').read_text())['pass']
assert json.loads((O/'reload_verification.json').read_text())['pass']
assert json.loads((O/'package/animation_roundtrip.json').read_text())['pass']
for folder,out in [(v14/'package','Neutral'),(O/'package','ShotgunPose')]:
    for p in folder.iterdir():
        if p.is_file() and p.suffix in {'.blend','.glb','.json'}:copy(p,out+'/'+p.name)
for folder in [v14,O]:
    for p in folder.iterdir():
        if p.is_file() and p.suffix in {'.blend','.py','.json','.md'} and p.name!='archive_package.py':copy(p,'Sources/'+folder.name+'/'+p.name)
copy(O/'archive_package.py','archive_package.py')
prior=R/'Development/CharacterSources/Continuation20261203/HeroFullShirt13'
copy(prior/'LICENSE_AND_ATTRIBUTION.md','LICENSE_AND_ATTRIBUTION.md')
dependencies={}
for rel in ['SHA256_MANIFEST.json','Sources/hero_fullshirt_v13/Hero_PhysicalCollar_Preview.blend','LICENSE_AND_ATTRIBUTION.md','SOURCE_DEPENDENCIES.json']:
    dependencies['../HeroFullShirt13/'+rel]=sha(prior/rel)
for name in ['diagnose_layers.py','fix_layers.py']:
    adapt('Sources/hero_fullshirt_v14/'+name,"O.parent/'hero_fullshirt_v13/Hero_PhysicalCollar_Preview.blend'","O.parents[2]/'HeroFullShirt13/Sources/hero_fullshirt_v13/Hero_PhysicalCollar_Preview.blend'")
for name in ['package_rest.py','verify_roundtrip.py']:
    adapt('Sources/hero_fullshirt_v14/'+name,"P=O/'package'","P=O.parents[1]/'Neutral'")
for name in ['package_pose.py','verify_animation.py']:
    adapt('Sources/hero_grip_v16/'+name,"P=O/'package'","P=O.parents[1]/'ShotgunPose'")
adapt('Sources/hero_grip_v16/package_pose.py',"O.parent/'hero_fullshirt_v14/package/Hero_FullShirt14.glb'","O.parents[1]/'Neutral/Hero_FullShirt14.glb'")
(D/'SOURCE_DEPENDENCIES.json').write_text(json.dumps({'existingRepositorySiblingSources':dependencies,'comment':'V13 immutable archive includes complete V11-V13 construction, CC0 originals/provenance, and exact HeroAuthorSuit10 native identity dependency. New package contains all V14/V16 edits and editable final sources.'},indent=2))
views={}
for view in ['shotgun_left','shotgun_right']:
    p=Path(os.environ['TEMP'])/'teamon-codex-artifacts/vibecoder-hero-supportgrip-v16-20261203'/(view+'.png');assert p.is_file()
    views[view]={'rootStatus':'CANDIDATE_VISUAL_PASS','workerAlsoViewed':True,'evidencePath':str(p),'evidenceSHA256':sha(p)}
(D/'ROOT_REVIEW.json').write_text(json.dumps({'status':'CANDIDATE_VISUAL_PASS_RUNTIME_PENDING','observer':'root; both fresh V16 images after reload; worker independently viewed both','views':views,'candidateSHA256':sha(O/'Hero_SupportGrip_ContactPreview.blend'),'garmentLayersPass':True,'supportGripCandidatePass':True,'AssetsInstalled':False,'runtimeAccepted':False,'screenshotsCopied':False},indent=2))
(D/'README.md').write_text('''# Hero full shirt14 and support grip16

**CANDIDATE VISUAL PASS; runtime and standalone pending.** Root viewed both fresh V16left/right images after the final semantic split and pose edit. Collar/body/layers and supporting grip passed the candidate gate. This archive is not an installed or gameplay-accepted character.

## Editable model and pose

- `Neutral/Hero_FullShirt14.blend` and `.glb`: neutral/rest character,49bones,33semantic modules,136302triangles. Never use a posed-only GLB as the hero.
- `Sources/hero_grip_v16/Hero_SupportGrip_ContactPreview.blend`: exact frozen visual candidate, all editable rig/garment/anatomical reference data retained. The complete sewn shirt stays hidden as an authoring source.
- `ShotgunPose/Hero_SupportGrip16_Animated.blend/.glb`: one newly keyed skeletal action, not a static baked replacement.
- `ShotgunPose/Shotgun_SupportGrip16_Profile.json`:49exporter-derived Unity rotation deltas plus fixed weapon matrix. Neutral model identity is SHA-linked.

Shirt has separate torso, left/right sleeves, left/right cuffs and physical collar; jacket already has separate authored body/sleeves/lapels/collar/pockets/buttons. Source topology, UV and skin remain editable. No duplicate visible body under clothing; full anatomy retained hidden as fitting reference.

## Evidence and limits

V14 neutral export/reimport passed49bones/33modules/all738shared weighted source positions, rest and posed seam gap0. No unweighted vertices. glTF exporter drops tiny weights≤0.0001 and renormalizes; actual changes and mathematical displacement bounds recorded. Semantic split preserves positions and weights exactly, copies source corner normals; Blender re-encoding produces measured maximum vector delta0.001178821 (~0.068degrees), not bit-exact normals.

V16 reload plus frames1/2/1 pose delta0. Original review action retained as historical source but detached from preview rig, preventing the V15reset defect. New animated GLB independently reimported with its own action; all33surfaces within exporter pruning bound+5micrometre numeric allowance. Max measured surface error14.75micrometres. Wrist forearm-to-palm angle17.66degrees. No vertex warping, bone-length editing, weapon movement or garment geometry change during grip work.

CPU hand contact reports no vertex deeper than2mm; max suspected overlap1.74mm. Visual candidate passed, but recoil/aiming/walking/downed/emotes/weapon switch and other weapons remain unaccepted. Inherited body deformation warnings remain applicable. Module count is not Unity renderer/draw-call count: multi-material primitives may produce additional renderer sections.

Sources retain their historical creation-time statuses. `ROOT_REVIEW.json` records the later visual gate and current acceptance boundary. All screenshots remain in TEMP; only paths/hashes retained. NoAssets edits, Unity launch, commit, push or release by this worker.

## Provenance

CC0 authored garments: Margaret Toigo/MRT Suit3 and MakeHuman system male_casualsuit03, including the latter's explicit September2020relicense. Full original meshes, UV/material metadata and acquisition receipts are preserved in immutable sibling `HeroFullShirt13`; its native anatomy/identity chain points to immutable sibling `HeroAuthorSuit10`. `SOURCE_DEPENDENCIES.json` SHA-links these existing repository sources. This avoids duplicating unchanged source archives while preserving reconstruction inputs.

Worker CPUgeometry2threads/hard120s. Root-only CPUrender2threads/8samples/oneview/hard90s. NoGPU jobs. Installed model, runtime verification, exact Windows EXE and installer are separate gates.
''',encoding='utf-8')
for p in D.rglob('*.py'):ast.parse(p.read_text(encoding='utf-8-sig'),str(p))
rows=[]
for p in sorted(D.rglob('*')):
    if not p.is_file():continue
    rel=p.relative_to(D).as_posix();assert p.suffix not in {'.pyc','.png','.jpg','.jpeg'} and '__pycache__' not in rel
    row={'path':rel,'bytes':p.stat().st_size,'sha256':sha(p)}
    if rel in provenance:row.update(provenance[rel])
    if rel in adaptations:row['adaptations']=adaptations[rel]
    rows.append(row)
(D/'SHA256_MANIFEST.json').write_text(json.dumps({'status':'CANDIDATE_VISUAL_PASS_RUNTIME_PENDING','fileCount':len(rows),'totalBytes':sum(r['bytes'] for r in rows),'files':rows,'manifestExcludedFromOwnHash':True},indent=2))
for r in rows:assert sha(D/r['path'])==r['sha256']
print(json.dumps({'archive':str(D),'files':len(rows),'bytes':sum(r['bytes'] for r in rows),'verified':True,'status':'CANDIDATE_VISUAL_PASS_RUNTIME_PENDING'}))
