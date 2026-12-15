using System.Collections.Generic;
using HowToVibeCoder.Core;
using HowToVibeCoder.Floor2;
using UnityEngine;

namespace HowToVibeCoder.Entities
{
    // Wind-up tin toy. Keep the authored shell, face and materials together,
    // but give the separate parts of the casting real pivots. Nothing here
    // writes to the pickup, its collider, destination, clock or random stream.
    internal sealed partial class FrogClockwork : MonoBehaviour
    {
        enum Joint
        {
            Shell, Head, Key, Chin, LeftEye, RightEye,
            LeftHand, RightHand, LeftArm, RightArm,
            LeftFoot, RightFoot, LeftLeg, RightLeg, LeftLink, RightLink,
            Rubber, Count
        }
        const int Count = (int)Joint.Count;
        readonly Transform[] joints = new Transform[Count];
        readonly Vector3[] from = new Vector3[Count];
        readonly Quaternion[] previous = new Quaternion[Count];
        Mesh skin;
        Transform casing;
        float turnFrom, lostHeight, answer, elapsed;
        Vector3 recoil;
        // Working coordinates are the toy maker's millimetres, before the
        // display, floor and miniature scales. The hinge pins stay round.
        static readonly Vector3 Centre = new(0,62,-4);
        static readonly Vector3 Neck = new(0,64,37);
        static readonly Vector3 KeyBoss = new(0,153,-36);
        static readonly Vector3 KeyBase = new(0,115.309f,-21.049f);
        static readonly Vector3 Spindle = (KeyBoss-KeyBase).normalized;
        static readonly Vector3 Mouth = new(0,54,54);

        internal static FrogClockwork Fit(GameObject model, BugFrogTier tier)
        {
            if (!model.TryGetComponent<MeshRenderer>(out var source) ||
                !model.TryGetComponent<MeshFilter>(out var filter)) return null;
            var mesh = filter.sharedMesh;
            if (!mesh || !mesh.isReadable || mesh.vertexCount != 5142 || mesh.subMeshCount != 8) return null;
            var materials = source.sharedMaterials;
            if (materials.Length != 8 || !materials[0] || !materials[0].name.Contains("frog_shell") ||
                !materials[4] || !materials[4].name.Contains("brass_key")) return null;

            var weights = Rig(mesh);
            if (weights == null) return null;
            var clock = model.AddComponent<FrogClockwork>();
            clock.casing = model.transform.parent;
            clock.lidPhase = 1;
            clock.nextBlink = .52f+Mathf.Abs(model.transform.position.x*.36f % 1.8f);
            var binds = new Matrix4x4[Count];
            for (int i=0;i<Count;i++)
            {
                var joint = clock.joints[i] = new GameObject(((Joint)i).ToString()).transform;
                joint.SetParent(model.transform,false);
                binds[i] = Matrix4x4.identity;
            }
            clock.skin = Instantiate(mesh);
            clock.skin.name = "Wind-up frog";
            SeatKey(clock.skin);
            clock.Expression(model, materials, weights, tier);
            FingerPads(clock.skin,ref weights);
            clock.FindStops(clock.skin.vertices,weights);
            clock.skin.bindposes = binds;
            clock.skin.boneWeights = weights;
            var obj = new GameObject("Enamel") { layer = model.layer };
            obj.transform.SetParent(model.transform,false);
            var draw = obj.AddComponent<SkinnedMeshRenderer>();
            draw.rootBone = model.transform;
            draw.bones = clock.joints;
            draw.sharedMesh = clock.skin;
            draw.sharedMaterials = materials;
            draw.renderingLayerMask = source.renderingLayerMask;
            draw.shadowCastingMode = source.shadowCastingMode;
            draw.receiveShadows = source.receiveShadows;
            draw.quality = SkinQuality.Bone1;
            draw.localBounds = new Bounds(Vector3.up*.08f,new Vector3(.35f,.34f,.39f));
            clock.ContactMaterial();
            source.enabled = false;
            return clock;
        }

        // The GLB spindle leaned in the opposite direction from the two
        // sockets. Seat its ends inside the existing boss and the loop hub;
        // the source mesh and all the surrounding enamel stay untouched.
        static void SeatKey(Mesh mesh)
        {
            var p=mesh.vertices;
            var n=mesh.normals;
            var t=mesh.tangents;
            var axis=new Vector3(0,.951057f,.309017f);
            var centre=new Vector3(0,132,-28);
            var rotation=Quaternion.FromToRotation(axis,Spindle);
            var visited=new HashSet<int>();
            foreach (int i in mesh.GetIndices(4))
            {
                if (!visited.Add(i)) continue;
                Vector3 v=p[i]*1000f;
                Vector3 d=v-centre;
                float z=Vector3.Dot(d,axis);
                Vector3 radial=d-z*axis;
                if (Mathf.Abs(Mathf.Abs(z)-14f)>.01f || radial.sqrMagnitude>34f) continue;
                Vector3 end=z>0 ? KeyBoss-Spindle*.5f : KeyBase;
                p[i]=(end+rotation*radial)*.001f;
                if (n.Length==p.Length) n[i]=rotation*n[i];
                if (t.Length==p.Length)
                {
                    Vector3 a=rotation*(Vector3)t[i];
                    t[i]=new Vector4(a.x,a.y,a.z,t[i].w);
                }
            }
            mesh.vertices=p;
            if (n.Length==p.Length) mesh.normals=n;
            if (t.Length==p.Length) mesh.tangents=t;
        }

        void OnDestroy()
        {
            if (skin) Destroy(skin);
            if (lids) Destroy(lids);
            if (glaze) Destroy(glaze);
            if (iris) Destroy(iris);
            ReleaseInk();
        }

        // Import optimises vertex order, so no index ranges. Discover the
        // 43 islands by their triangles, then centre each hinge on the pair.
        static BoneWeight[] Rig(Mesh mesh)
        {
            Vector3[] points = mesh.vertices;
            int[] links = new int[points.Length];
            for (int i=0;i<links.Length;i++) links[i]=i;
            int Find(int i)
            {
                while (links[i]!=i)
                {
                    links[i]=links[links[i]];
                    i=links[i];
                }
                return i;
            }
            void Join(int a,int b)
            {
                a=Find(a); b=Find(b);
                if (a!=b) links[b]=a;
            }
            var weights = new BoneWeight[points.Length];
            var boxes = new Dictionary<int,Bounds>();
            var targets = new Dictionary<int,Joint>();
            var counts = new [] {18,2,4,2,6,8,1,2};
            for (int m=0;m<counts.Length;m++)
            {
                int[] tri = mesh.GetIndices(m);
                for (int i=0;i<tri.Length;i+=3)
                {
                    Join(tri[i],tri[i+1]);
                    Join(tri[i],tri[i+2]);
                }
                boxes.Clear();
                targets.Clear();
                foreach (int i in tri)
                {
                    int root = Find(i);
                    if (boxes.TryGetValue(root,out var bounds)) bounds.Encapsulate(points[i]);
                    else bounds = new Bounds(points[i],Vector3.zero);
                    boxes[root]=bounds;
                }
                if (boxes.Count!=counts[m]) return null;
                foreach (var pair in boxes) targets[pair.Key]=Part(m,pair.Value.center*1000f);
                foreach (int i in tri)
                    weights[i] = new BoneWeight { boneIndex0=(int)targets[Find(i)], weight0=1f };
            }
            return weights;
        }

        static Joint Part(int material,Vector3 c)
        {
            bool left=c.x<0;
            switch (material)
            {
                case 0: // enamel
                    if (c.y>85 || (c.z>38 && c.y>48)) return Joint.Head;
                    if (c.y<14) return c.z>45 ? (left?Joint.LeftHand:Joint.RightHand)
                                             : (left?Joint.LeftFoot:Joint.RightFoot);
                    if (c.y<34) return left?Joint.LeftArm:Joint.RightArm;
                    if (c.z< -20) return left?Joint.LeftLeg:Joint.RightLeg;
                    return Joint.Rubber;
                case 1: return c.z>40 ? Joint.Chin : Joint.Rubber;
                case 2: if (c.z<72) return Joint.Head; goto case 3;
                case 3: return left?Joint.LeftEye:Joint.RightEye;
                case 4: if (c.y>145) return Joint.Key; break;
                case 5:
                    if (c.z>70) return Joint.Chin;
                    if (c.y<32) return left?Joint.LeftLink:Joint.RightLink;
                    break;
            }
            return Joint.Shell;
        }
        Material shade;
        Mesh patch;
        MaterialPropertyBlock opacity;
        static readonly int ContactTint = Shader.PropertyToID("_BaseColor");

        void ContactMaterial()
        {
            if (!GameStateManager.Instance) return;
            int floor=GameStateManager.Instance.CurrentFloor;
            string label=floor==1?"ContactShadowAO":"Floor"+floor+"FixtureContacts";
            var found=GameObject.Find(label);
            if (!found || !found.TryGetComponent<MeshRenderer>(out var draw)) return;
            shade=draw.sharedMaterial;
            patch=Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            opacity=new MaterialPropertyBlock();
        }
        internal void DrawContact(int floor)
        {
            if (!shade || !patch || !casing.gameObject.activeInHierarchy) return;
            var at=casing.position;
            float top=FloorAt(floor,at);
            float lift=Mathf.Max(0,at.y-top);
            float alpha=.88f*(1f-Ramp(0,.61f,lift));
            if (alpha<.004f) return;
            at.y=top+.0023f;
            float width=transform.lossyScale.x*(1f+lift*.48f);
            opacity.SetColor(ContactTint,new Color(1f,1f,1f,alpha));
            var pose=Matrix4x4.TRS(at,casing.rotation*Quaternion.Euler(90f,0f,0f),
                new Vector3(.303f*width,.237f*width,1));
            Graphics.RenderMesh(new RenderParams(shade) { matProps=opacity },patch,0,pose);
        }

        float echoPhase, echoLanding;
        internal void Nudge(Vector3 world,float phase)
        {
            if (world.y<=0f && recoil.y>0f) echoLanding=.15f;
            recoil=world;
            echoPhase=phase;
        }
        internal void Reply() => answer=.66f;
        readonly Vector3[] priorScale = new Vector3[Count];

        internal void Takeoff(float height)
        {
            // The game can request another hop while this one is still in
            // the air. Record the visible pose before the gameplay turn.
            turnFrom = casing.eulerAngles.y;
            lostHeight = Mathf.Max(0f,height);
            for (int i=0;i<Count;i++)
            {
                from[i]=joints[i].localPosition;
                priorScale[i]=joints[i].localScale;
                previous[i]=joints[i].localRotation;
            }
        }

        static float Ramp(float a,float b,float t)
        {
            float x=Mathf.InverseLerp(a,b,t);
            return x*x*(3f-2f*x);
        }
        static float Beat(float a,float b,float c,float t)=>Ramp(a,b,t)*(1f-Ramp(b,c,t));
        static Quaternion Tilt(float degrees)=>Quaternion.AngleAxis(degrees,Vector3.right);

        void Pose(Joint joint,Quaternion rotation,Vector3 offset)
        {
            joints[(int)joint].SetLocalPositionAndRotation(offset*.001f,rotation);
        }
        void Hinge(Joint joint,Vector3 pin,Vector3 target,Quaternion rotation)
        {
            Pose(joint,rotation,target-rotation*pin);
        }

        // The small return links slide inside the hip cases under load.
        // Set their compression stops from the actual stamped metal ends,
        // not an assumed shin length. Keep all four pads on their mark.
        readonly List<Vector3>[] stops = new List<Vector3>[Count];
        void FindStops(Vector3[] vertices,BoneWeight[] weights)
        {
            for (int i=0;i<vertices.Length;i++)
            {
                if (vertices[i].y>.043f) continue;
                int id=weights[i].boneIndex0;
                Joint part=(Joint)id;
                if (part<Joint.LeftHand || part>Joint.RightLink) continue;
                (stops[id] ??= new List<Vector3>()).Add(vertices[i]*1000f);
            }
        }
        void Slide(Joint joint,Vector3 pin,Vector3 target,Quaternion rotation,float support,Vector3 stretch)
        {
            var pos=target-rotation*Vector3.Scale(pin,stretch);
            if (support>0)
            {
                float limit=pos.y;
                foreach (var p in stops[(int)joint])
                {
                    Vector3 v=rotation*Vector3.Scale(p,stretch);
                    float floor=surface==0?0:(FloorAt(surface,toWorld.MultiplyPoint3x4(v+pos))-datum)/unit;
                    limit=Mathf.Max(limit,floor+.45f-v.y);
                }
                pos.y=Mathf.Lerp(pos.y,limit,support);
            }
            joints[(int)joint].localScale=stretch;
            Pose(joint,rotation,pos);
        }

        static float FloorAt(int floor,Vector3 point)
        {
            if (floor==2) return OfficeFinish.At(point);
            if (floor!=1) return 0f;
            float x=Mathf.Abs(point.x), z=point.z;
            if (x<=2.3f && z>=5.378f && z<=15.30f)
            {
                if (z>=5.38f && z<=15.29f && ((x>=2.134f && x<=2.156f) || (x>=2.2265f && x<=2.2815f)))
                    return .0243f;
                return .023f;
            }
            if (x<=1.85f && z>=5.04f && z<=5.36f) return .02f;
            return x*x+(z-2.84f)*(z-2.84f)<=1.625625f ? .000805f : 0f;
        }
        Matrix4x4 toWorld;
        int surface;
        float unit,datum;
        // A single toe can straddle the brass trim or the edge of a rug.
        // Seat the actual stamped perimeter, not the centre of its pivot.
        float Sole(Joint paw)
        {
            float y=0;
            foreach (var p in stops[(int)paw])
                y=Mathf.Max(y,FloorAt(surface,toWorld.MultiplyPoint3x4(p))-unit*p.y);
            return y;
        }

        // Previous, current and prospective support in world space. Read
        // the finished surface, not the continuous slab below carpet/tile.
        readonly float[] levels = new float[4];
        float Footing(Transform root,int floor,float size,bool counter)
        {
            surface=counter || floor==4?0:floor;
            if (surface==0)
            {
                for (int i=0;i<4;i++) levels[i]=0;
                return counter?-.0024f:-.01f;
            }
            unit=size;
            toWorld=Matrix4x4.TRS(root.position,casing.rotation,Vector3.one*size);
            levels[0]=Sole(Joint.LeftHand);
            levels[1]=Sole(Joint.RightHand);
            levels[2]=Sole(Joint.LeftFoot);
            levels[3]=Sole(Joint.RightFoot);
            // The hips extend behind the four contact patches.
            float top=FloorAt(floor,root.position);
            for (int i=-2;i<=2;i++)
                for (int j=-2;j<=1;j++)
                    top=Mathf.Max(top,FloorAt(floor,toWorld.MultiplyPoint3x4(new Vector3(48*i,0,42*j))));
            for (int i=0;i<4;i++) top=Mathf.Max(top,levels[i]);
            datum=top;
            for (int i=0;i<4;i++) levels[i]=(levels[i]-top)/size;
            return top-.01f;
        }

        // Two separate ends per strut. Move the enamel shins with the arm,
        // and let the rigid metal linkage telescope inside the back casing.
        void Pair(int i,Quaternion body,Vector3 origin,float tuck,float reach,float kick,
            float spread,float gather,float load,float support)
        {
            bool left=i==0;
            float side=left?-1f:1f;
            var hand = new Vector3(side*50,8,68);
            var ball = new Vector3(side*78,9,-4);
            var shoulder = new Vector3(side*59,44,48);
            var hip = new Vector3(side*85,44,-38);
            var push = new Vector3(side*3f*spread, 10f*tuck-6f*reach, -6f*tuck+17f*reach);
            var fore = hand + push + Vector3.up*(support*levels[i]);
            var back = ball + new Vector3(side*4*spread, -9*kick+7*gather, -28*kick-13*gather);
            back.y+=support*levels[2+i];

            var frontPivot = body*shoulder+origin;
            // Let the sleeve travel down its pin on the low side of a step.
            float extend=1f+Mathf.Max(0,-levels[i]-7f)*support/36f;
            var reachScale=new Vector3(1/extend,extend,1/extend);
            var arm=Vector3.Scale(hand-shoulder,reachScale);
            var steer = Quaternion.FromToRotation(arm,fore-frontPivot);
            Vector3 sleeve = Vector3.Lerp(frontPivot,fore-steer*arm,.45f);
            Slide(left?Joint.LeftArm:Joint.RightArm,shoulder,sleeve,steer,support,reachScale);
            Hinge(left?Joint.LeftHand:Joint.RightHand,hand,fore,Tilt(19*tuck-14*reach));
            Hinge(left?Joint.LeftFoot:Joint.RightFoot,ball,back,Tilt(36*kick-11*gather));
            var rearPivot=body*hip+origin;
            Quaternion hinge=body*Tilt(13*load-21*kick+14*gather);
            Hinge(left?Joint.LeftLeg:Joint.RightLeg,hip,rearPivot,hinge);

            // The casting's narrow end originally pointed down at the
            // floor behind the heel. Rotate the actual end rings to seat
            // the wide one in the pad and the narrow one in the haunch.
            var ring = new Vector3(side*69.921f,24.99f,-4.88f);
            var tip = new Vector3(side*78.079f,15.01f,-51.12f);
            var knee = new Vector3(side*69,36,-44);
            Vector3 joint = rearPivot+hinge*(knee-hip);
            Vector3 end = back+Tilt(36*kick-11*gather)*new Vector3(-side*2,2,-1);
            float length=1f+Mathf.Max(0,-levels[2+i]-23f)*support/46.24f;
            var strutScale=new Vector3(1,1,length);
            var strut = Quaternion.FromToRotation(Vector3.Scale(tip-ring,strutScale),joint-end);
            Slide(left?Joint.LeftLink:Joint.RightLink,ring,end,strut,support,strutScale);
        }

        internal void Animate(Transform root,bool counter,bool air,float t,float coil,float rest,int floor,float dt)
        {
            float turn=air ? Ramp(.012f,.63f,t) : 1f;
            float yaw=Mathf.LerpAngle(turnFrom,root.eulerAngles.y,turn);
            casing.rotation=Quaternion.Euler(0,yaw,0);
            casing.localScale=Vector3.one;
            float measure=root.lossyScale.y*transform.localScale.y*.001f;
            float ground=Footing(root,floor,measure,counter);
            float contact=air ? 1f-Ramp(0,.27f,t)+Ramp(.68f,1f,t) : 1f;
            float carry=air ? lostHeight*(1f-Mathf.Sin(Mathf.PI*Mathf.Min(.5f,t))) : 0f;
            casing.position=root.position+recoil+Vector3.up*(ground*contact+carry);

            Follow(counter,air,dt);
            Cycle(air,t,coil,rest,contact,elapsed+root.position.x*.091f,dt,false);
        }

        // After E the old owner, collider and gameplay clock disappear
        // immediately. Only the enamel parts finish the catch animation.
        internal void Pocket(float age,float t,float dt)
        {
            Cycle(true,t,age,0f,1f-Ramp(0,.22f,t),elapsed,dt,true);
        }

        void Cycle(bool air,float t,float coil,float rest,float contact,float time,float dt,bool pocket)
        {
            // The first half of a hop extends the rear feet. Then gather
            // them under the hips while reaching forward to take the load.
            float wind=air ? 0f : Ramp(.14f,.89f,coil);
            float lift=air ? 0f : Beat(.01f,.26f,.57f,coil);
            float squash=air ? 0f : Beat(0f,.31f,1f,rest);
            float release=air ? Ramp(0,.26f,t):1;
            float tuck=air?Beat(0f,.32f,.67f,t):0f;
            float kick=air?Beat(.012f,.29f,.66f,t):0f;
            float gather=air?Beat(.34f,.67f,.98f,t):0f;
            float reach=air?Beat(.52f,.82f,1f,t):0f;
            if (pocket)
            {
                // Yield first. Keep the four pads in place until the first
                // upward impulse, then tuck them in instead of landing.
                release=Ramp(0,.082f,coil);
                wind=.7f*(1f-Ramp(0,.17f,t));
                reach=0f;
                gather=Ramp(.25f,.64f,t);
                tuck=Mathf.Max(tuck,.82f*Ramp(.37f,.8f,t));
            }
            // A small startle and the first hop out of a vent are
            // visual only. Keep the two arcs distinct from a full leap.
            float startle=air?0f:Ramp(0f,.105f,recoil.y);
            float dart=1f-Ramp(.27f,.84f,echoPhase);
            if (startle>0f)
            {
                kick=.69f*startle*dart;
                tuck=.76f*startle*dart;
                reach=.63f*startle*(1f-dart);
                gather=.7f*startle*(1f-dart);
                contact*=1f-startle;
                wind*=1f-startle;
            }
            if (!air && echoLanding>0f)
                squash=Mathf.Max(squash,.67f*Beat(0,.3f,1f,1f-echoLanding/.15f));
            echoLanding=Mathf.Max(0,echoLanding-dt);
            float spread=tuck+reach;
            float load=Mathf.Max(wind,.87f*squash);
            float shellSpring=Mathf.Max(.114f*wind,.093f*squash);
            float hop=air ? -10f*Beat(0,.24f,.62f,t)+6f*Beat(.51f,.79f,1f,t):0f;
            hop+=startle*(5f-12f*dart);
            float beat=1f-Mathf.Clamp01(answer/.66f);
            float chirp=Beat(0,.17f,.36f,beat)+.76f*Beat(.33f,.49f,.69f,beat);
            float idle=air?0f:(1f-wind)*(1f-lift)*Ramp(0,1,rest);
            float bob=Beat(0,.8f,1.93f,Mathf.Repeat(time,2.4f))*idle;

            var body=Quaternion.Euler(hop-4f*lift+4f*load-1.6f*bob,
                0,1.9f*wind-1.5f*squash+2f*tuck);
            var shift=new Vector3(1.3f*wind,5f*lift-2.75f*load+1.5f*bob+2f*kick-55f*shellSpring,
                -4*wind+2*squash+2f*kick);
            var origin=Centre+shift-body*Centre;
            Pose(Joint.Shell,body,origin);
            var stretch=new Vector3(1f+.24f*shellSpring,1f-shellSpring,1f+.16f*shellSpring);
            var rubber=joints[(int)Joint.Rubber];
            rubber.localScale=stretch;
            Pose(Joint.Rubber,body,Centre+shift-body*Vector3.Scale(Centre,stretch));
            ReadFace(body,origin,time,wind,idle,lift,tuck,squash,reach,chirp,startle,dt);
            for (int i=0;i<2;i++)
                Pair(i,body,origin,tuck,reach,kick,spread,gather,load,contact);

            // The base and rivets are bolted to the shell. Only the two
            // winding loops turn. One click back, a loose return on impact.
            float key=air?(-52f+78f*Ramp(0,.68f,t)-26f*Ramp(.62f,1f,t)):
                        (-52f*wind+12f*lift-17f*squash+4f*Beat(.5f,.77f,1f,rest)+2.4f*bob);
            key+=startle*(28f*dart-17f);
            Hinge(Joint.Key,KeyBoss,body*KeyBoss+origin,body*Quaternion.AngleAxis(key,Spindle));

            if (air && release<1f)
            {
                for (int i=0;i<Count;i++)
                {
                    var bone=joints[i];
                    bone.localScale=Vector3.Lerp(priorScale[i],bone.localScale,release);
                    bone.SetLocalPositionAndRotation(Vector3.Lerp(from[i],bone.localPosition,release),
                        Quaternion.Slerp(previous[i],bone.localRotation,release));
                }
            }
            elapsed+=dt;
            answer=Mathf.Max(0,answer-dt);
        }
    }
}
