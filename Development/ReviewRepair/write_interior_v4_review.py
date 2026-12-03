from pathlib import Path
import json, hashlib, struct, datetime

base=Path(r'C:\Users\se-20\AppData\Local\Temp\teamon-codex-artifacts\vibecoder-review-environment\interior-fill-v4')
observations={
'f2_alisa':'Lun portrait visible on separate reception laptop. Alisa and countertop readable. Brass nameplate dark but readable. Warm local light retained.',
'f2_arena':'Dial visible and unobstructed. Raised vestibule occluded from this distant camera by lower central ceiling; this alone is not physical intersection evidence. Ceiling fill soft and no detached bright discs.',
'f2_entry':'Warm corridor depth preserved. Upper right glass-frame top has dark jagged triangular shading/overlap like F4 polygraph; investigate shared glass frame geometry/material.',
'f2_intake':'Lun portrait present; reception desk and side routes readable. No visible screen-overlay defect.',
'f2_interview':'Room furniture, chair and actor readable. Narrow frame crops center view but is scene geometry, not broken capture.',
'f2_layout':'CAP-01 remains: camera above opaque ceiling. This frame is not interior/layout coverage.',
'f2_lounge':'Warm floor pools and soft ceiling return retained; room readable. Background actor faces wall; still frame alone does not establish AI defect.',
'f2_retro_sign':'Sign readable, no text overlap. Exit dial complete. Main low ceiling occludes upper facade from this viewpoint.',
'f2_title':'Previously clipped dial/crown physically visible in raised vestibule. Main title readable though dark.',
'f2_verdict':'Verdict sign clear. Portal door and podium readable. No obvious duplicate text.',
'f3_arena':'Ceiling recesses and walls readable with night identity retained. Exit sign dark but legible at this distance. Upper facade crown still intersects/hidden by main ceiling.',
'f3_cryo':'Walls no longer black void. Wall seams, cylinder forms, ceiling recess and floor visible. Functional equipment still sparse; lighting defect substantially improved.',
'f3_entry':'Overall room and workstations readable. Warm wall accents maintained. Broad ceiling return visible but subdued.',
'f3_kristina':'Face, jacket, hands readable with natural skin. Feet partly obscured by HUD, cannot certify exact floor contact from frame.',
'f3_servers':'Rack edges and ceiling recess readable. Distant elevator sign retains weak contrast. Glass appears transparent; no opaque obstruction seen.',
'f3_title':'Title and dial sharp; full upper portal crown still absent at low ceiling cut. This geometry issue separate from lighting.',
'f3_trading':'Strong improvement: recessed ceiling panels, vents, seams, floor and desk forms visible. Screens retain legibility; blue night character maintained.',
'f4_archive':'Cabinets readable, but uniform pale walls/ceiling flatten room. Broad bright ceiling pool between fittings remains.',
'f4_arena':'Room overfilled and low depth. Warden remains almost black silhouette against bright facade; investigate boss material/key independently.',
'f4_balcony':'All routes and stair locations readable, but almost uniform light-grey walls/ceiling make geometry flat. No walkability conclusion from still.',
'f4_entry':'Large ambient lift removes spatial hierarchy; walls, ceiling and portals similarly pale. Backfaces lifted successfully but room needs selective lighting rebalance.',
'f4_polygraph':'Strong ceiling pool remains. Closest vertical glass frame top contains dark jagged triangular patch. Requires geometry/normal/material investigation.',
'f4_title':'Sign and dial readable, full facade crown visible. Broad fill loses some relief but imported trim still apparent.',
'f4_viktoria':'Face and suit readable. Suit dark but retains folds. Floor contact obscured by desk/HUD; no exact grounding certification.'
}
frames=[]
for p in sorted(base.rglob('*.png')):
    raw=p.read_bytes(); w,h=struct.unpack('>II',raw[16:24])
    frames.append(dict(path=str(p),sha256=hashlib.sha256(raw).hexdigest(),width=w,height=h,personallyViewed=True,observation=observations[p.stem]))
assert len(frames)==len(observations)==24
report=dict(series='interior-fill-v4',reviewedUtc=datetime.datetime.now(datetime.timezone.utc).isoformat(),status='PARTIAL_NOT_RELEASE_CERTIFICATE',frames=frames,
conclusions=['F2 portal ceiling repair remains visually valid; no detached bright ceiling discs.', 'F3 dark wall and ceiling defects substantially improved across all seven views.', 'F4 ambient lift is excessive; reduce only F4 ambient and inspect local key/boss material separately.', 'CAP-01 roof capture, F3 upper portal crown, F4 ceiling pools and glass-frame top artifacts remain open.'],
limitations=['Static 1920x1080 screenshots do not certify genuine input, collision, performance, save/load, combat or campaign completion.', 'No Unity or project mutation performed by reviewer.'])
target=Path(__file__).with_name('interior_fill_v4_acceptance.json')
target.write_text(json.dumps(report,ensure_ascii=False,indent=2),encoding='utf-8')
print(json.dumps(dict(output=str(target),frames=len(frames),all1080p=all(f['width']==1920 and f['height']==1080 for f in frames)),ensure_ascii=False))
