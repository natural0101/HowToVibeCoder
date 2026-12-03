"""CPU-only GLB packaging: preserve topology/UV/normals, normalize scale and cloth."""
from pathlib import Path
import io,json,struct,hashlib
import numpy as np
from PIL import Image

root=Path('work/colab/office_props_20261203/clean_atlas_v7')
root.mkdir(exist_ok=True)
reports=[]
for level in range(3):
    source=root/f'cloud_clean_LOD{level}.glb'
    raw=source.read_bytes();jsize=struct.unpack_from('<I',raw,12)[0]
    d=json.loads(raw[20:20+jsize]);binary=bytearray(raw[28+jsize:])
    for node in d['nodes']:
        assert node.get('matrix',[1,0,0,0,0,1,0,0,0,0,1,0,0,0,0,1])==[1,0,0,0,0,1,0,0,0,0,1,0,0,0,0,1]
        assert 'translation' not in node and 'scale' not in node and 'rotation' not in node
    primitives=[p for m in d['meshes'] for p in m['primitives']]
    assert len(primitives)==1
    primitive=primitives[0];acc=d['accessors'][primitive['attributes']['POSITION']]
    view=d['bufferViews'][acc['bufferView']]
    assert acc['componentType']==5126 and acc['type']=='VEC3' and 'byteStride' not in view
    vertices=np.frombuffer(binary,dtype='<f4',count=acc['count']*3,offset=view.get('byteOffset',0)+acc.get('byteOffset',0)).reshape(-1,3)
    lo=vertices.min(axis=0).copy();hi=vertices.max(axis=0).copy();scale=.874/(hi[1]-lo[1])
    vertices-=np.array([(lo[0]+hi[0])/2,lo[1],(lo[2]+hi[2])/2],dtype='<f4');vertices*=scale
    acc['min']=vertices.min(axis=0).tolist();acc['max']=vertices.max(axis=0).tolist()
    material=d['materials'][primitive['material']]
    pbr=material['pbrMetallicRoughness'];texture_index=pbr['baseColorTexture']['index']
    texture=d['textures'][texture_index];img=d['images'][texture['source']]
    image_view=d['bufferViews'][img['bufferView']]
    image=Image.open(io.BytesIO(binary[image_view.get('byteOffset',0):image_view.get('byteOffset',0)+image_view['byteLength']])).convert('RGB')
    assert image.width==(2048 if level==0 else 1024)
    jpeg=io.BytesIO();image.save(jpeg,format='JPEG',quality=94,subsampling=0)
    discard={im['bufferView'] for im in d['images']}
    output=bytearray();views=[];mapping={}
    for i,bv in enumerate(d['bufferViews']):
        if i in discard:continue
        output.extend(b'\0'*((-len(output))%4));offset=len(output)
        output.extend(binary[bv.get('byteOffset',0):bv.get('byteOffset',0)+bv['byteLength']])
        mapping[i]=len(views);views.append({**bv,'byteOffset':offset})
    for a in d['accessors']:
        if 'bufferView' in a:a['bufferView']=mapping[a['bufferView']]
    output.extend(b'\0'*((-len(output))%4));offset=len(output);output.extend(jpeg.getvalue())
    d['images']=[{'name':f'Boucle_Albedo_LOD{level}','mimeType':'image/jpeg','bufferView':len(views)}]
    views.append({'buffer':0,'byteOffset':offset,'byteLength':len(jpeg.getvalue())})
    d['bufferViews']=views;d['textures']=[{**texture,'source':0}]
    material.clear();material.update({'name':f'BoucleUpholstery_LOD{level}','pbrMetallicRoughness':{'baseColorFactor':[1,1,1,1],'baseColorTexture':{'index':0},'metallicFactor':0,'roughnessFactor':.88},'doubleSided':False})
    d['buffers']=[{'byteLength':len(output)}]
    output.extend(b'\0'*((-len(output))%4))
    encoded=json.dumps(d,separators=(',',':')).encode();encoded+=b' '*((-len(encoded))%4)
    result=struct.pack('<III',0x46546C67,2,28+len(encoded)+len(output))+struct.pack('<II',len(encoded),0x4E4F534A)+encoded+struct.pack('<II',len(output),0x004E4942)+output
    dest=root/f'office_boucle_chair_LOD{level}.glb';assert not dest.exists(),'Never overwrite frozen outputs';dest.write_bytes(result)
    reports.append({'file':dest.name,'triangles':d['accessors'][primitive['indices']]['count']//3,'height':acc['max'][1]-acc['min'][1],'bounds':[acc['min'],acc['max']],'bytes':len(result),'atlas_size':list(image.size),'geometry_changed':'uniform scale and translation only','own_atlas':True,'metallic':0,'roughness':.88,'sha256':hashlib.sha256(result).hexdigest(),'source_sha256':hashlib.sha256(raw).hexdigest()})
(root/'package_report.json').write_text(json.dumps(reports,indent=2));print(json.dumps(reports,indent=2))
