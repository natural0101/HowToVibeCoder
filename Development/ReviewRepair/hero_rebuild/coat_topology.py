"""Continuous quad garment with explicit armholes and sleeve loops."""
import bpy,math,numpy as np
from mathutils import Vector
def build_coat(joints,interp,cy):
 N=64;half=7
 zs=sorted(set([round(float(z),6) for z in np.linspace(.795,1.421,52)]+[1.24,1.39]))
 low=zs.index(1.24);high=zs.index(1.39)
 verts=[];faces=[];blend=[]
 def add(p,w=0):verts.append(tuple(p));blend.append(w);return len(verts)-1
 grid=[]
 for z in zs:
  rx=interp(z,1);rf=interp(z,2);rb=interp(z,3);row=[]
  for k in range(N):
   a=math.tau*k/N;zz=z;weight=0
   for center in [0,math.pi]:
    da=(a-center+math.pi)%math.tau-math.pi;u=da/(math.tau*half/N);v=(z-1.315)/.075;r=max(abs(u),abs(v))
    if r<1.6:
     alpha=max(0,min(1,(1.6-r)/.6));alpha=alpha*alpha*(3-2*alpha)
     un=u/max(1,r);vn=v/max(1,r)
     du=u*math.sqrt(max(.1,1-vn*vn/2));dv=v*math.sqrt(max(.1,1-un*un/2))
     a+=(du-u)*alpha*(math.tau*half/N);zz+=(dv-v)*alpha*.075
     weight=.15*max(0,min(1,(1.8-r)/.8))
   rx=interp(zz,1);rf=interp(zz,2);rb=interp(zz,3)
   row.append(add((rx*math.cos(a),cy+(rf if math.sin(a)<0 else rb)*math.sin(a),zz),weight))
  grid.append(row)
 def in_patch(k):return (k<half or k>=N-half or N//2-half<=k<N//2+half)
 for j in range(len(zs)-1):
  for k in range(N):
   if low<=j<high and in_patch(k):continue
   faces.append((grid[j][k],grid[j][(k+1)%N],grid[j+1][(k+1)%N],grid[j+1][k]))
 for side,center,sg in [('L',0,1),('R',N//2,-1)]:
  def gi(j,k):return grid[j][(center+k)%N]
  loop=[gi(high,k) for k in range(-half,half+1)]
  loop += [gi(j,half) for j in range(high-1,low-1,-1)]
  loop += [gi(low,k) for k in range(half-1,-half-1,-1)]
  loop += [gi(j,-half) for j in range(low+1,high)]
  sh=joints['upperarm01.'+side][0];el=joints['lowerarm01.'+side][0];wr=joints['wrist.'+side][0]
  angles=[math.atan2(verts[i][2]-1.315,(verts[i][1]-cy)*sg) for i in loop]
  def ring(p,tangent,r):
   axis=tangent.normalized();u=Vector((0,sg,0));u=(u-axis*u.dot(axis)).normalized();v=axis.cross(u).normalized()
   if v.z<0:v=-v
   return [p+u*(math.cos(a)*r)+v*(math.sin(a)*r) for a in angles]
  p0=sh.lerp(el,.22);end=ring(p0,el-sh,.057)
  last=loop
  for t in [.20,.40,.65,1.0]:
   current=[]
   for n,i in enumerate(loop):
    p=Vector(verts[i]).lerp(end[n],t)
    current.append(add(p,.15+.85*t*t*(3-2*t)))
   for k in range(len(loop)):faces.append((last[k],last[(k+1)%len(loop)],current[(k+1)%len(loop)],current[k]))
   last=current
  path=[(sh.lerp(el,.4),.055),(sh.lerp(el,.7),.051),(el,.047),(el.lerp(wr,.3),.045),(el.lerp(wr,.6),.041),(el.lerp(wr,.85),.037),(wr-(wr-el).normalized()*.025,.036)]
  for j,(p,r) in enumerate(path):
   before=p0 if j==0 else path[j-1][0];after=wr if j==len(path)-1 else path[j+1][0]
   current=[add(v,1) for v in ring(p,after-before,r)]
   for k in range(len(loop)):faces.append((last[k],last[(k+1)%len(loop)],current[(k+1)%len(loop)],current[k]))
   last=current
 mesh=bpy.data.meshes.new('TailoredQuadShell');mesh.from_pydata(verts,[],faces);mesh.update()
 ob=bpy.data.objects.new('TailoredQuadShell',mesh);bpy.context.collection.objects.link(ob)
 attr=mesh.attributes.new('coat_arm_blend','FLOAT','POINT');attr.data.foreach_set('value',blend)
 bpy.ops.object.select_all(action='DESELECT');ob.select_set(True);bpy.context.view_layer.objects.active=ob
 mod=ob.modifiers.new('Tailored armhole subdivision','SUBSURF');mod.levels=1;bpy.ops.object.modifier_apply(modifier=mod.name)
 return ob
