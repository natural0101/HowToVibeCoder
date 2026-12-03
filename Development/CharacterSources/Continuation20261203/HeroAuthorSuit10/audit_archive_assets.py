from pathlib import Path
import bpy,json
O=Path(__file__).parent
bpy.ops.wm.open_mainfile(filepath=str(O/'Hero_Suit3_Preview.blend'))
images=[]
for im in bpy.data.images:
    if im.source in {'GENERATED','VIEWER'}:continue
    images.append({'name':im.name,'filepath':im.filepath,'packed':bool(im.packed_file),'size':list(im.size),'users':im.users,'exists':Path(bpy.path.abspath(im.filepath)).is_file()})
print(json.dumps(images));(O/'archive_asset_audit.json').write_text(json.dumps(images,indent=2))
