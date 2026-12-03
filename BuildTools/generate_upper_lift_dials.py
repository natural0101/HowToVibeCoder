from pathlib import Path
import json, struct, math, hashlib
import numpy as np
from PIL import Image, ImageDraw, ImageFont

P=Path(r'C:\Users\se-20\.gemini\antigravity\scratch\HowToVibeCoder_Unity')
S=Path(__file__).parent
S.mkdir(exist_ok=True,parents=True)
src=P/'Assets/Models/Environment/elevator_lobby_facade_upper_clean.glb'
blob=src.read_bytes();jslen=struct.unpack_from('<I',blob,12)[0]
original=json.loads(blob[20:20+jslen]);binary=blob[28+jslen:]
report=[]
def dial(floor):
    # Parametric face, rebuilt from geometric tick positions; no baked floor-01 highlight.
    im=Image.new('RGB',(2048,1024),(240,233,216));d=ImageDraw.Draw(im)
    cx,cy=1024,963
    ink=(53,43,31);gold=(179,146,86);line=(112,91,54)
    for r,w in [(900,8),(856,3),(584,3),(300,3)]:
        d.arc((cx-r,cy-r,cx+r,cy+r),180,360,fill=gold if r!=856 else line,width=w)
    for t in range(61):
        a=math.radians(180-t*3)
        r0=800 if t%5==0 else 825
        d.line([(cx+r0*math.cos(a),cy-r0*math.sin(a)),(cx+855*math.cos(a),cy-855*math.sin(a))],fill=line if t%5==0 else gold,width=5 if t%5==0 else 2)
    font=ImageFont.truetype(r'C:\Windows\Fonts\arialbd.ttf',66)
    for f in range(1,13):
        a=math.radians(171-(f-1)*162/11)
        x,y=cx+710*math.cos(a),cy-710*math.sin(a)
        if f==floor:d.ellipse((x-62,y-62,x+62,y+62),fill=(234,201,133),outline=line,width=4)
        d.text((x,y),f'{f:02}',font=font,fill=ink,anchor='mm')
    # Numeric-only face is identical across languages.
    out=S/f'lift_dial_{floor:02}.png';im.save(out)
    return out

for floor in (3,4):
    j=json.loads(json.dumps(original));data=bytearray(binary)
    attrs=j['meshes'][5]['primitives'][0]['attributes']
    def array(key):
        a=j['accessors'][attrs[key]];v=j['bufferViews'][a['bufferView']]
        assert not v.get('byteStride') or v['byteStride']==12
        return np.frombuffer(data,dtype='<f4',count=a['count']*3,offset=v.get('byteOffset',0)+a.get('byteOffset',0)).reshape(-1,3)
    p=array('POSITION')
    mask=(p[:,0]>-.555)&(p[:,0]<.063)&(p[:,1]>3.797)&(p[:,1]<3.918)&(p[:,2]>.741)&(p[:,2]<.771)
    assert int(mask.sum())==24
    # Needle was authored at 171 degrees with its pivot at y=3.825 m.
    angle=math.radians(-(floor-1)*162/11);c,s=math.cos(angle),math.sin(angle)
    rotation=np.array([[c,-s],[s,c]],dtype=np.float32)
    xy=p[mask,:2].copy();xy[:,1]-=3.825;xy=xy@rotation.T;xy[:,1]+=3.825;p[mask,:2]=xy
    normals=array('NORMAL');normals[mask,:2]=normals[mask,:2]@rotation.T
    texture=dial(floor)
    for i in (2,3):j['images'][i]={'uri':f'../../Textures/Upper/{texture.name}','mimeType':'image/png','name':f'dial_floor_{floor:02}'}
    # Keep every original mesh, UV, material and texture path except needle coordinates and dial art.
    encoded=json.dumps(j,separators=(',',':'),ensure_ascii=False).encode();encoded+=b' '*((-len(encoded))%4)
    output=struct.pack('<III',0x46546c67,2,28+len(encoded)+len(data))+struct.pack('<I4s',len(encoded),b'JSON')+encoded+struct.pack('<I4s',len(data),b'BIN\0')+data
    target=S/f'elevator_lobby_facade_floor{floor}.glb';target.write_bytes(output)
    report.append(dict(floor=floor,needleVertices=24,needleAngle=171-(floor-1)*162/11,bytes=len(output)))
(S/'dial_metrics.json').write_text(json.dumps(report,indent=2))
print(json.dumps(report))
