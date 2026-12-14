"""Rebuild F1's shared, untextured CAD models. Python 3 + numpy; run from project root.
Axes below are desk-local Unity metres, +Y up, +Z toward the displays.
"""
from pathlib import Path
from math import sin, cos, pi, sqrt
from collections import defaultdict
import json
import struct
import numpy as np

def unit(v):
    return v / np.linalg.norm(v)

def frame(axis):
    y = unit(axis)
    ref = np.array([1.,0,0]) if abs(y[0])<.9 else np.array([0.,0,1.])
    z = unit(np.cross(ref,y))
    return np.column_stack((np.cross(y,z),y,z))

def roundrect(w,d,r,n):
    # Quarter circles, including each straight's two tangent endpoints.
    out=[]
    for j in range(4):
        x,z = ((1,1),(-1,1),(-1,-1),(1,-1))[j]
        for angle in np.linspace(j*pi/2,(j+1)*pi/2,n+1):
            out.append((x*(w/2-r)+r*cos(angle),z*(d/2-r)+r*sin(angle)))
    return np.array(out)

def linear(rgb):
    return [round((c/255.)**2.2,5) for c in bytes.fromhex(rgb)]

class Shape:
    def __init__(self):
        self.vertices=defaultdict(list)
        self.indices=defaultdict(list)
        self.palette={}

    def finish(self,name,color,metallic=.04,rough=.44,glow=None):
        mat={'name':name,'pbrMetallicRoughness':dict(baseColorFactor=linear(color)+[1.],
                 metallicFactor=metallic,roughnessFactor=rough)}
        if glow:mat['emissiveFactor']=linear(glow)
        self.palette[name]=mat
        return name

    def surface(self,m,rows,cap=True):
        nr,ns,_=np.shape(rows)
        v=self.vertices[m]
        tris=self.indices[m]
        start=len(v)
        for row in rows:v.extend(row)
        for i in range(nr-1):
            for j in range(ns):
                a=start+i*ns+j
                b=start+i*ns+(j+1)%ns
                tris.extend([(a,a+ns,b),(a+ns,b+ns,b)])
        if cap:
            for i,reverse in [(0,False),(-1,True)]:
                c=len(v)
                v.append(np.mean(rows[i],axis=0))
                v.extend(rows[i])
                for j in range(ns):
                    a,b=c+j+1,c+(j+1)%ns+1
                    tris.append((c,b,a) if reverse else (c,a,b))

    def loft(self,m,rings,n=16,basis=np.eye(3),origin=(0,0,0),power=1):
        a=np.arange(n)*2*pi/n
        def p(t):return np.sign(t)*abs(t)**power
        rows=[]
        for y,rx,rz,x,z in rings:
            ring=np.stack([x+rx*p(np.cos(a)),np.full(n,y),z+rz*p(np.sin(a))],axis=1)
            rows.append(ring@basis.T+origin)
        self.surface(m,rows)

    def bar(self,m,a,b,r,n=12):
        start=np.array(a)
        delta=np.array(b)-start
        length=np.linalg.norm(delta)
        if isinstance(r,(float,int)):
            r=[(0,r*.86),(.08,r),(.92,r),(1,r*.86)]
        self.loft(m,[(t*length,rx,rz[0] if rz else rx,0,0) for t,rx,*rz in r],n,frame(delta),start)

    def lens(self,m,center,size,n=14,basis=np.eye(3)):
        self.loft(m,[(size[1]*sin(a),size[0]*cos(a),size[2]*cos(a),0,0)
            for a in np.linspace(-1.47,1.47,max(n//2+1,6))],n,basis,center)

    def case(self,m,center,size,r,bevel=.001,n=5,basis=np.eye(3)):
        w,h,d=size
        assert min(w,d)>2*r and r>bevel and h>=bevel*2
        rows=[]
        for side,angles in [(-1,[pi/2,pi/4,0]),(1,[0,pi/4,pi/2])]:
            for a in angles:
                b=bevel*(1-cos(a))
                y=side*(h*.5-bevel+bevel*sin(a))
                xz=roundrect(w-b*2,d-b*2,r-b,n)
                rows.append(np.column_stack((xz[:,0],np.full(len(xz),y),xz[:,1]))@basis.T+center)
        self.surface(m,rows)

    def write(self,path,name,meshname,station=False):
        data=bytearray()
        gltf={'asset':{'version':'2.0','generator':'Entropic Studio / Office meshes'},
              'scene':0,'scenes':[{'nodes':[0],'name':'Scene'}],
              'nodes':[{'mesh':0,'name':name}],'meshes':[{'name':meshname,'primitives':[]}],
              'materials':[],'accessors':[],'bufferViews':[]}
        def put(a,idx=False):
            data.extend(bytes(-len(data)%4))
            gltf['bufferViews'].append(dict(buffer=0,byteOffset=len(data),byteLength=a.nbytes,
                                            target=34963 if idx else 34962))
            data.extend(a.tobytes())
            ac=dict(bufferView=len(gltf['bufferViews'])-1,componentType=5123 if idx else 5126,
                    count=len(a),type='SCALAR' if idx else 'VEC3')
            if not idx:ac.update(min=a.min(axis=0).tolist(),max=a.max(axis=0).tolist())
            gltf['accessors'].append(ac)
            return len(gltf['accessors'])-1
        total=0
        for mat,points in self.vertices.items():
            v=np.asarray(points,dtype=np.float64)
            t=np.asarray(self.indices[mat],dtype=np.int32)
            if station:v=np.column_stack((v[:,2],v[:,1],-v[:,0]))
            v[:,0]*=-1  # glTFast's handedness conversion
            t=t[:,[0,2,1]]
            p=v[t]
            f=np.cross(p[:,1]-p[:,0],p[:,2]-p[:,0])
            lengths=np.linalg.norm(f,axis=1)
            assert lengths.min()>1e-12,(mat,lengths.min())
            f/=lengths[:,None]
            normals=np.zeros_like(v)
            for j in range(3):
                a=p[:,(j+1)%3]-p[:,j]
                b=p[:,(j+2)%3]-p[:,j]
                angle=np.arctan2(np.linalg.norm(np.cross(a,b),axis=1),(a*b).sum(axis=1))
                np.add.at(normals,t[:,j],f*angle[:,None])
            normals/=np.linalg.norm(normals,axis=1)[:,None]
            assert np.isfinite(normals).all() and len(v)<65535
            primitive=dict(attributes=dict(POSITION=put(v.astype('<f4')),NORMAL=put(normals.astype('<f4'))),
                           indices=put(t.flatten().astype('<u2'),True),material=len(gltf['materials']))
            gltf['materials'].append(self.palette[mat])
            gltf['meshes'][0]['primitives'].append(primitive)
            total+=len(t)
        data.extend(bytes(-len(data)%4))
        gltf['buffers']=[{'byteLength':len(data)}]
        js=json.dumps(gltf,separators=(',',':')).encode()
        js+=b' '*(-len(js)%4)
        header=struct.pack('<4sIIII',b'glTF',2,28+len(js)+len(data),len(js),0x4e4f534a)
        path.write_bytes(header+js+struct.pack('<II',len(data),0x004e4942)+data)
        print(path.name,total,'triangles,',len(gltf['materials']),'materials')

def beacon(root,station):
    s=Shape()
    shell=s.finish('Enamel','e6d9ba',.16,.29)
    dark=s.finish('Bakelite','203039',.18,.36)
    gold=s.finish('Satin brass','dca960',.7,.32)
    screen=s.finish('Smoke glass','091f29',.21,.2)
    light=s.finish('Signal','7bfff3',.05,.26,'50ffe5')
    key=s.finish('Amber switch','f17930',.13,.3)
    y=.938 if station else 0
    if station:
        # A charging perch, not a writing desk. Stepped foot, fluted column,
        # turned ferrules and a shallow rounded cradle in the same brass as the lobby.
        s.loft(dark,[(a,r,r,0,0) for a,r in [(0,.154),(.008,.165),(.024,.165),(.03,.16),
              (.035,.142),(.044,.12),(.055,.107),(.06,.08),(.092,.066),(.119,.056),
              (.843,.056),(.85,.063),(.884,.082),(.89,.092)]],48)
        for h,r,height in [(.026,.165,.005),(.05,.115,.008),(.1,.067,.018),(.123,.06,.01),
                           (.815,.06,.01),(.833,.063,.023),(.879,.088,.012)]:
            s.bar(gold,(0,h,0),(0,h+height,0),r,48)
        for i in range(16):
            a=i*pi/8
            x,z=.055*cos(a),.055*sin(a)
            s.bar(gold,(x,.127,z),(x,.82,z),.004,8)
        s.case(gold,(0,.897,0),(.30,.021,.232),.046,.005,7)
        s.case(dark,(0,.915,0),(.293,.024,.225),.044,.006,7)
        s.case(gold,(0,.929,0),(.262,.006,.196),.029,.002)
        s.case(screen,(0,.935,0),(.247,.006,.183),.028,.002)
    # Pocket hotspot with a sloping instrument face. The same radio fits its cradle or lies on the floor.
    def at(x,h,z):return np.array([x,h+y,z])
    s.case(dark,at(0,.009,0),(.196,.018,.126),.028,.005)
    s.case(shell,at(0,.031,0),(.21,.037,.14),.031,.008,7)
    s.case(gold,at(0,.048,0),(.21,.004,.14),.031,.001)
    s.case(dark,at(0,.052,0),(.205,.006,.137),.029,.002)
    s.case(shell,at(0,.064,0),(.208,.021,.139),.03,.007)
    for i in range(9):
        x=.008*(i-4)
        s.case(screen,at(x,.031,.0699),(.004,.016,.0018),.0008,.00035,2)
    for i in (-1,1):
        s.bar(gold,at(i*.079,.061,-.044),at(i*.079,.091,-.044),.012,16)
        tip=at(i*.103,.187,-.065)
        s.bar(dark,at(i*.079,.081,-.044),tip,[(0,.009),(.12,.009),(.92,.0065),(1,.0055)])
        s.bar(gold,tip,tip+np.array((i*.001,.004,-.001)),.006,12)
    # Dial window pitched toward a standing player. The wireless mark is recessed geometry.
    a=.69
    basis=np.array([[1,0,0],[0,cos(a),-sin(a)],[0,sin(a),cos(a)]])
    def face(x,h,z):return at(-.019,.089,.003)+basis@np.array([x,h,z])
    s.case(dark,face(0,0,0),(.129,.023,.1),.019,.005,6,basis)
    s.case(gold,face(0,.012,0),(.123,.005,.094),.016,.002,6,basis)
    s.case(screen,face(0,.015,0),(.115,.004,.086),.013,.001,6,basis)
    for radius in (.018,.031,.044):
        rows=[]
        for angle in np.linspace(-.97,.97,22):
            p=face(radius*sin(angle),.018,.024-radius*cos(angle))
            radial=basis@np.array([sin(angle),0,-cos(angle)])
            rows.append([p+.0034*(cos(b)*basis[:,1]+sin(b)*radial) for b in np.arange(8)*pi/4])
        s.surface(light,rows)
    s.lens(light,face(0,.017,.024),(.005,.002,.005),12,basis)
    s.bar(gold,at(.066,.069,.023),at(.066,.078,.023),.021,22)
    s.bar(key,at(.066,.078,.023),at(.066,.087,.023),.017,22)
    s.case(screen,at(.066,.075,-.014),(.033,.003,.012),.005,.001)
    s.case(light,at(.066,.077,-.014),(.025,.002,.005),.002,.0006)
    if station:
        # Keep imported root and mesh IDs. The serialized station owns the interaction and save key.
        s.write(root/'Assets/Models/Environment/prop_macbook_trap_desk.glb','Walnut_Top_FrontRail','Cube',True)
    else:
        s.write(root/'Assets/Resources/F1PocketWifi.glb','PocketWifi','PocketWifi')


def mannequin(root,mouse=False,far=False):
    """Fixed artist's dummy: no gameplay actor, animator or per-seat update."""
    s=Shape()
    bone=s.finish('Bisque','d2cbb9',.04,.54)
    seam=s.finish('Brush joint','776857',.23,.56) if not far else bone
    n=8 if far else 16
    m=6 if far else 10
    # The origin is the centre of the chair, not the edge of the desk.
    def torso(rows,material=bone):
        s.loft(material,[(y,w,d,0,z) for y,w,d,z in rows],n,power=.91)
    torso([(.506,.112,.082,.01),(.52,.149,.106,.014),(.563,.164,.118,.023),
           (.61,.157,.111,.025),(.66,.121,.094,.035),(.666,.114,.09,.036)])
    torso([(.647,.11,.08,.034),(.673,.117,.091,.036),(.73,.122,.091,.041)],seam)
    torso([(.673,.115,.088,.038),(.70,.123,.093,.038),(.755,.129,.094,.045),
           (.82,.152,.108,.059),(.886,.166,.112,.068),(.946,.17,.107,.079),
           (.99,.163,.092,.084),(1.016,.134,.076,.087),(1.047,.063,.056,.091)])
    s.bar(bone,(0,1.024,.09),(0,1.122,.141),[(0,.068),(.54,.054),(1,.05)],m)
    # Featureless face with a narrower jaw, tilted forward to the keyboard.
    a=.13 if mouse else .23
    tilt=np.array([[1,0,0],[0,cos(a),-sin(a)],[0,sin(a),cos(a)]])
    b=-.18 if mouse else .06
    turn=np.array([[cos(b),0,sin(b)],[0,1,0],[-sin(b),0,cos(b)]])
    s.loft(bone,[(y,w,d,0,z) for y,w,d,z in [
        (-.112,.022,.035,.052),(-.102,.045,.055,.036),(-.076,.064,.08,.017),
        (-.041,.079,.095,.006),(.008,.085,.103,.001),(.047,.085,.102,-.003),
        (.078,.075,.09,-.006),(.101,.059,.069,-.008),(.115,.035,.044,-.009),
        (.12,.013,.018,-.01)]],n,turn@tilt,(0,1.18,.143),.92)
    for side in (-1,1):
        right=side>0 and mouse
        def pos(x,y,z):return np.array((x*side,y,z))
        shoulder=pos(.164,.951,.088)
        elbow=pos(.235 if right else .196,.79 if right else .805,.27)
        wrist=pos(.295 if right else .088,.812,.482)
        s.lens(seam,shoulder,(.056,.059,.057),m)
        s.bar(bone,shoulder,elbow,[(.025,.045),(.10,.059),(.25,.06),(.56,.054),
                (.82,.046),(.955,.04)],m)
        s.lens(seam,elbow,(.041,.041,.041),m)
        s.bar(bone,elbow,wrist,[(.052,.035),(.18,.046),(.38,.045),(.76,.032),
                (.945,.027,.023)],m)
        s.lens(seam,wrist,(.024,.022,.022),m)
        palm=pos(.312 if right else (.089 if side>0 else .058),.819,.53)
        s.bar(bone,wrist,palm+np.array((0,0,.033)),[(0,.025,.018),(.54,.04,.021),(.95,.039,.017),(1,.033,.014)],m)
        if not far:
            for digit in range(4):
                tip=palm+pos((digit-1.5)*.018,-.021,.088-.003*abs(digit-1))
                base=palm+pos((digit-1.5)*.017,0,.026)
                mid=(base+tip)*.5+np.array([0,.009,0])
                s.bar(bone,base,mid,.009,6)
                s.bar(bone,mid,tip,.008,6)
            s.bar(bone,palm+pos(-.025,.0,-.013),palm+pos(-.055,-.017,.041),.012,7)
        hip=pos(.085,.582,.042)
        knee=pos(.12,.552,.435)
        ankle=pos(.139,.102,.456 if side<0 else .52)
        s.bar(bone,hip,knee,[(0,.077,.068),(.14,.082,.072),(.42,.075,.068),(.78,.059,.064),(.95,.055,.054)],m)
        s.lens(seam,knee,(.054,.058,.056),m)
        s.bar(bone,knee,ankle,[(.047,.051),(.17,.057),(.34,.058,.065),(.63,.042,.049),(.94,.032,.035)],m)
        s.lens(seam,ankle,(.033,.035,.033),m)
        s.loft(bone,[(y,x,d,ankle[0],ankle[2]+z) for y,x,d,z in [
            (.025,.045,.112,.068),(.037,.052,.124,.073),(.06,.049,.12,.069),
            (.08,.045,.078,.035),(.106,.032,.045,.006)]],m,power=.76)
    name='F1DeskForm'+('MouseFar' if mouse and far else 'Far' if far else 'Mouse' if mouse else 'Type')
    s.write(root/f'Assets/Resources/{name}.glb',name,name)


if __name__=='__main__':
    root=Path.cwd()
    assert (root/'Assets/Scenes/Floor1_Entropic.unity').is_file()
    beacon(root,True)
    beacon(root,False)
    mannequin(root)
    mannequin(root,mouse=True)
    mannequin(root,far=True)
    mannequin(root,mouse=True,far=True)
