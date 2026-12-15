using UnityEngine;
using HowToVibeCoder.Core;

namespace HowToVibeCoder.Entities
{
    internal sealed partial class FrogClockwork
    {
        // The two castings share a sculpt. Small differences in when they
        // notice the player should not advance the director's random stream.
        Vector2 look, aim;
        float notice, lidPhase, nextBlink, glanceAge;
        float lastBlink = -1;
        int blinkCount;
        Mesh lids;
        // Mini frogs can arrive together. Share one atlas until the last
        // skin of the same colour (including a pocket flight) goes away.
        static readonly Texture2D[] Palettes = new Texture2D[4];
        static readonly int[] Users = new int[4];
        int ink = -1;
        void ReleaseInk()
        {
            if (ink<0 || --Users[ink]!=0) return;
            if (Palettes[ink]) Destroy(Palettes[ink]);
            Palettes[ink]=null;
        }
        internal Vector3 Mark(Transform actor, bool air, bool counter)
        {
            // Read the hop after Update, even if the pointer's LateUpdate
            // ran before the model's. Echo is separate from the collider.
            float high = .196f * transform.lossyScale.y;
            var game = GameStateManager.Instance;
            if (!air && !counter && game) high += FloorAt(game.CurrentFloor,actor.position)-.01f;
            return actor.position + recoil + Vector3.up*high;
        }
        Material glaze, iris;
        Vector3[] lidsAt, lidsNormal;
        const int Segments = 20, Bands = 8;
        const float Radius = 22f;
        static Vector3 Socket(float side) => new Vector3(side * 35,103,71);

        void Expression(GameObject model, Material[] materials, BoneWeight[] weights, BugFrogTier tier)
        {
            glaze = RuntimeModelLoader.CreateUrpLitMaterial(Color.white, .025f, .34f);
            iris = RuntimeModelLoader.CreateUrpLitMaterial(Color.white, .04f, .71f);
            if (!glaze || !iris) return;
            ink = Mathf.Clamp((int)tier,0,Palettes.Length-1);
            if (!Palettes[ink]) Palettes[ink] = Paint(tier);
            Users[ink]++;
            glaze.name = "Tree frog / reed";
            iris.name = "Tree frog / honey";
            glaze.mainTexture = iris.mainTexture = Palettes[ink];
            materials[0] = glaze;
            materials[3] = iris;
            var p = skin.vertices;
            var n = skin.normals;
            var uv = skin.uv;
            if (uv.Length != p.Length) uv = new Vector2[p.Length];
            foreach (var i in Unique(skin,0))
            {
                Vector3 v = p[i]*1000;
                Joint joint = (Joint)weights[i].boneIndex0;
                float side = v.x < 0 ? -1 : 1;
                float value = Mathf.Clamp01(v.y/124f);
                if (joint == Joint.Head && v.y > 78f && Mathf.Abs(v.x) > 12f && v.z < 74f &&
                    Mathf.Abs(Unit(v-new Vector3(side*37,106,50),24.5f,24.5f,23f).sqrMagnitude-1f) < .001f)
                {
                    Vector3 u = Unit(v-new Vector3(side*37,106,50),24.5f,24.5f,23f);
                    p[i] = (new Vector3(side*35,103,57) + Vector3.Scale(u,new Vector3(26,26,25)))*.001f;
                    n[i] = u;
                    value = .6f + .4f * u.y;
                }
                else if (joint == Joint.Head)
                {
                    // Broad cheekbones, a short bridge and an upturned grin.
                    Vector3 u = Unit(v-new Vector3(0,66,58),64,36.1f,47.7f).normalized;
                    v = new Vector3(70*u.x*(1f-.095f*u.y),71+31*u.y,60+38*u.z);
                    p[i] = v*.001f;
                    n[i] = Unit(new Vector3(u.x,u.y+.043f*u.x*u.x,u.z),70,31,38).normalized;
                    if (u.z > -.9f)
                    {
                        uv[i] = new Vector2(.5f+v.x/156f,.754f+(v.y-71)/144f);
                        continue;
                    }
                    value = .6f + .23f*u.y;
                }
                else if (joint == Joint.LeftLeg || joint == Joint.RightLeg)
                    value = .10f+.73f*v.y/74;
                else if (joint == Joint.LeftArm || joint == Joint.RightArm)
                    value = .26f + .42f*v.y/51;
                else if (joint == Joint.LeftHand || joint == Joint.RightHand)
                {
                    Vector3 palm=new Vector3(side*50,8,68);
                    p[i]=(palm+Vector3.Scale(v-palm,new Vector3(.94f,1,.75f)))*.001f;
                    value=.31f+.3f*v.y/16f;
                }
                else if (joint != Joint.Rubber)
                    value = .46f + .42f*v.y/18;
                uv[i] = new Vector2(.30f,.04f+.40f*value);
            }

            // The inflatable throat nestles inside the jaw, rather than
            // stacking two spheres below the snout.
            foreach (int i in Unique(skin,1))
            {
                if ((Joint)weights[i].boneIndex0 != Joint.Chin) continue;
                Vector3 u=Unit(p[i]*1000-new Vector3(0,45,66),46.3f,22f,34).normalized;
                p[i]=(new Vector3(0,43,59)+Vector3.Scale(u,new Vector3(48,26,32)))*.001f;
                n[i]=Unit(u,48,26,32).normalized;
            }

            // Whites sit in the sockets. Irises and the small corneal
            // reflections travel together, over a sphere, not a flat disk.
            foreach (var i in Unique(skin,2))
            {
                Vector3 v = p[i]*1000;
                float s = v.x < 0 ? -1 : 1;
                if (Mathf.Abs(v.z-83.2f)<2.1f && v.y>106 && Mathf.Abs(v.x)>40)
                {
                    Vector3 u = Unit(v-new Vector3(s*43.5f,109.5f,83.2f),3.2f,3.4f,1.8f).normalized;
                    p[i] = (Socket(s)+new Vector3(4.5f,6.6f,19.24f)+u*2.65f)*.001f;
                    n[i] = u;
                }
                else
                {
                    var u = Unit(v-new Vector3(s*38,104,64),21,21,19).normalized;
                    p[i] = (Socket(s)+u*Radius)*.001f;
                    n[i] = u;
                }
            }
            foreach (var i in Unique(skin,3))
            {
                Vector3 v = p[i]*1000;
                float side = v.x < 0 ? -1 : 1;
                var u = Unit(v-new Vector3(side*40,105.5f,78.5f),11.5f,11.5f,6.5f).normalized;
                var q = new Vector3(17.6f*u.x,17.4f*u.y,11f+12f*u.z);
                p[i] = (Socket(side)+q)*.001f;
                n[i] = Unit(q-Vector3.forward*11,17.6f*17.6f,17.4f*17.4f,144).normalized;
                uv[i] = new Vector2(.75f+.225f*u.x,.25f+.225f*u.y);
            }
            foreach (int i in Unique(skin,5))
            {
                if ((Joint)weights[i].boneIndex0 != Joint.Chin) continue;
                var u = Unit(p[i]*1000-new Vector3(0,52,87),43.3f,3.8f,14).normalized;
                float y = 61f+9.4f*u.x*u.x+1.85f*u.y;
                float h = (y-71)/31;
                float z = 60f + 38f * Mathf.Sqrt(1f-.26f*u.x*u.x-h*h);
                p[i] = new Vector3(36*u.x, y, z-.12f+1.4f*u.z)*.001f;
                n[i] = new Vector3(u.x*.26f,u.y,u.z*.8f).normalized;
                weights[i].boneIndex0 = (int)Joint.Head;
            }
            skin.vertices = p;
            skin.normals = n;
            skin.uv = uv;
            MakeEyelids(model);
        }

        static Vector3 Unit(Vector3 d, float x,float y,float z) => new Vector3(d.x/x,d.y/y,d.z/z);
        static System.Collections.Generic.HashSet<int> Unique(Mesh m,int sub) => new(m.GetIndices(sub));
        // Four splayed fingers on each front foot. The palm is part of the
        // imported rig. Extend the SAME skin so the toes also participate
        // in clearance tests at edges; no separate renderers or colliders.
        static void FingerPads(Mesh mesh, ref BoneWeight[] weights)
        {
            const int around = 8, along = 8;
            var tri = new System.Collections.Generic.List<int>(mesh.GetIndices(0));
            int first = mesh.vertexCount;
            int total = first + 8*around*along;
            var v = mesh.vertices;
            var uv = mesh.uv;
            var n = mesh.normals;
            System.Array.Resize(ref v,total);
            System.Array.Resize(ref n,total);
            System.Array.Resize(ref uv,total);
            System.Array.Resize(ref weights,total);
            for (int hand=0; hand<2; ++hand)
            for (int finger=0; finger<4; ++finger)
            {
                float side = hand==0?-1:1;
                float ray = (finger-1.5f)/1.5f;
                Vector3 root = new Vector3(side*(50+ray*10f),6,72);
                Vector3 tip = new Vector3(side*(50+ray*19f),3.12f,99f-8*ray*ray+ray*2);
                var dir = (tip-root).normalized;
                var edge = Vector3.Cross(Vector3.up,dir).normalized;
                for (int row=0;row<along;row++)
                {
                    (float t, float width, float height, float up, float pitch) = row switch
                    {
                        0 => (0f,5.3f,4.7f,0f,-.15f),
                        1 => (.30f,4.6f,3.8f,1.52f,.13f),
                        2 => (.57f,3.3f,2.9f,.77f,.24f),
                        3 => (.79f,3.1f,2.6f,.06f,0f),
                        4 => (.91f,4.4f,2.92f,0f,-.28f),
                        5 => (1f,4.7f,3.12f,0f,0f),
                        6 => (1.11f,3.55f,2.43f,.15f,.64f),
                        _ => (1.177f,.08f,.08f,.37f,9f)
                    };
                    var mid = Vector3.LerpUnclamped(root,tip,t)+Vector3.up*up;
                    for (int col=0;col<around;col++)
                    {
                        float a=col*(Mathf.PI*2/around), h=Mathf.Sin(a), x=Mathf.Cos(a);
                        int idx=first+row*around+col;
                        v[idx]=(mid+edge*(width*x)+Vector3.up*(height*h))*.001f;
                        n[idx]=(edge*x+Vector3.up*(1.3f*h)+dir*pitch).normalized;
                        uv[idx]=new Vector2(.29f,.22f+.067f*h-.087f*t);
                        weights[idx]=new BoneWeight {
                            boneIndex0=(int)(hand==0?Joint.LeftHand:Joint.RightHand), weight0=1f };
                        if (row==along-1) continue;
                        int k=first+row*around+(col+1)%around;
                        tri.Add(idx);tri.Add(k);tri.Add(idx+around);
                        tri.Add(idx+around);tri.Add(k);tri.Add(k+around);
                        if (row==along-2 && col>0 && col<around-1)
                        {
                            tri.Add(first+(along-1)*around);tri.Add(idx+around);tri.Add(k+around);
                        }
                    }
                }
                first+=along*around;
            }
            mesh.vertices=v;
            mesh.normals=n;
            mesh.uv=uv;
            mesh.SetTriangles(tri,0);
        }

        // UVs in the upper half are projected onto the muzzle. Below:
        // ventral-to-dorsal gradient on the left, iris on the right.
        static Texture2D Paint(BugFrogTier tier)
        {
            Color32 pale, middle, leaf;
            switch (tier)
            {
                case BugFrogTier.Syntax2Dollar:
                    pale = new Color32(149,250,224,255);
                    middle = new Color32(49,199,217,255);
                    leaf = new Color32(9,115,148,255);
                    break;
                case BugFrogTier.Crash4Dollar:
                    pale = new Color32(255,195,119,255);
                    middle = new Color32(247,102,81,255);
                    leaf = new Color32(158,36,51,255);
                    break;
                case BugFrogTier.Hotfix8Dollar:
                    pale = new Color32(255,235,137,255);
                    middle = new Color32(255,188,42,255);
                    leaf = new Color32(201,93,21,255);
                    break;
                default:
                    pale = new Color32(199,238,93,255);
                    middle = new Color32(106,202,73,255);
                    leaf = new Color32(14,120,75,255);
                    break;
            }
            Color Body(float v) => Color.Lerp(Color.Lerp(pale,middle,Ramp(0,.52f,v)),leaf,Ramp(.52f,1,v));
            Color dark = new Color32(22,28,30,255);
            Color honey = new Color32(249,183,63,255);
            Color cream = new Color32(255,232,159,255);
            Color blush = new Color32(255,154,89,255);
            const int size=256;
            var map = new Texture2D(size,size,TextureFormat.RGBA32,true);
            map.name = "Reed / iris, cheeks, flank";
            map.wrapMode = TextureWrapMode.Clamp;
            var pixels = new Color32[size*size];
            for (int j=0;j<size;j++)
            for (int i=0;i<size;i++)
            {
                float u=(i+.5f)/size, v=(j+.5f)/size;
                Color paint;
                if (v>=.5f)
                {
                    float x=Mathf.Abs(u-.5f)*156, y=71+(v-.754f)*144;
                    float line=61+.0072f*Mathf.Min(x*x,1400);
                    paint = Body(.52f+(y-78f)*.017f);
                    float warm = (x-42f)*(x-42f)*.0042f + (y-70)*(y-70)*.019f;
                    paint = Color.Lerp(paint,blush,.83f*(1-Ramp(.05f,1.3f,warm)));
                    paint = Color.Lerp(paint,cream,.97f*Ramp(1,-2.5f,y-line));
                    float nostril = (x-10)*(x-10)*.22f+(y-78-.46f*(x-10))*(y-78-.46f*(x-10))*.68f;
                    paint = Color.Lerp(paint,dark,.72f*Ramp(1.7f,.28f,nostril));
                }
                else if (u<.5f) paint=Body((v-.04f)/.40f);
                else
                {
                    float x=(u-.75f)/.225f, y=(v-.25f)/.225f;
                    float r=Mathf.Sqrt(x*x+y*y);
                    float glow=Ramp(.96f,.71f,r) * (.66f-.29f*y);
                    paint=Color.Lerp(dark,honey,glow);
                    float pupil=x*x*.96f+y*y*1.35f;
                    paint=Color.Lerp(new Color32(15,21,31,255),paint,Ramp(.42f,.51f,pupil));
                }
                pixels[j*size+i] = paint;
            }
            map.SetPixels32(pixels);
            map.Apply(true,true);
            return map;
        }

        // Two moving spherical caps per eye. Keep the globe round when
        // blinking; the lower lid meets the upper one above the cheek.
        void MakeEyelids(GameObject model)
        {
            const int count=(Segments+1)*(Bands+1)*4;
            lidsAt=new Vector3[count];
            lidsNormal=new Vector3[count];
            var tex = new Vector2[count];
            var indices = new int[Bands*Segments*6*4];
            int i=0, t=0;
            for (int lid=0;lid<4;lid++)
            for (int y=0;y<=Bands;y++)
            for (int x=0;x<=Segments;x++,i++)
            {
                bool upper = (lid&1)==0;
                var shade = upper ? .74f-.17f*y/Bands : .41f+.16f*y/Bands;
                tex[i] = new Vector2(.27f,.04f+.40f*(y==Bands?.98f:shade));
                if (y==Bands || x==Segments) continue;
                int right=i+1, down=i+Segments+1;
                indices[t++] = i; indices[t++] = upper?down:right; indices[t++] = upper?right:down;
                indices[t++] = right; indices[t++] = upper?down:down+1; indices[t++] = upper?down+1:down;
            }
            lids = new Mesh { name = "Nictitating lids" };
            lids.MarkDynamic();
            CloseEyes(0);
            lids.uv=tex;
            lids.triangles=indices;
            var skinObject=new GameObject("Lids") { layer=model.layer };
            skinObject.transform.SetParent(joints[(int)Joint.Head],false);
            skinObject.AddComponent<MeshFilter>().sharedMesh=lids;
            skinObject.AddComponent<MeshRenderer>().sharedMaterial=glaze;
        }

        void CloseEyes(float shut)
        {
            if (!lids || Mathf.Abs(lastBlink-shut) < .001f) return;
            lastBlink=shut;
            int k=0;
            for (int lid=0;lid<4;lid++)
            {
                var socket=Socket(lid<2?-1:1);
                bool up=(lid&1)==0;
                float brim=up? Mathf.Lerp(32,99.5f,shut):Mathf.Lerp(141,97,shut);
                for (int y=0;y<=Bands;y++)
                {
                    float latitude=Mathf.Lerp(up?-38f:218f,brim,(float)y/Bands)*Mathf.Deg2Rad;
                    for (int x=0;x<=Segments;x++,k++)
                    {
                        float a=((float)x/Segments-.5f)*Mathf.PI;
                        float c=Mathf.Cos(a);
                        float ridge = .16f*c*c*shut*y/Bands;
                        var dir=new Vector3(Mathf.Sin(a),Mathf.Cos(latitude-ridge)*c,Mathf.Sin(latitude-ridge)*c);
                        lidsAt[k]=(socket+dir*(y==Bands?24.23f:23.99f))*.001f;
                        lidsNormal[k]=dir;
                    }
                }
            }
            lids.vertices=lidsAt;
            lids.normals=lidsNormal;
            lids.bounds=new Bounds(new Vector3(0,.103f,.071f),new Vector3(.126f,.055f,.054f));
        }

        // The eyes acquire a passer-by before the neck turns. When the
        // player steps away, hold the last look, then return to foraging.
        bool near;
        float attention;
        void Follow(bool counter, bool air, float dt)
        {
            var player = Player.PlayerFPSController.Instance;
            var target = player ? player.PlayerCamera : null;
            Vector2 demand = Vector2.zero;
            float interest = 0f;
            if (target && !air)
            {
                Vector3 v = Quaternion.Inverse(casing.rotation)*(target.transform.position-
                              transform.TransformPoint(new Vector3(0,.103f,.071f)));
                float bearing = Mathf.Atan2(v.x,v.z)*Mathf.Rad2Deg;
                float elevation = Mathf.Atan2(v.y,new Vector2(v.x,v.z).magnitude)*Mathf.Rad2Deg;
                interest = Ramp(counter?5.4f:3.6f,1.9f,v.magnitude) * Ramp(88,54,Mathf.Abs(bearing));
                if (interest>.52f && !near) { glanceAge=.6f; notice=0; }
                near = interest>.52f;
                demand = new Vector2(Mathf.Clamp(bearing,-33,33), Mathf.Clamp(elevation,-10,38)) * interest;
            }
            else near=false;
            if (glanceAge>0)
            {
                glanceAge=Mathf.Max(0,glanceAge-dt);
                notice=Beat(0,.24f,1f,1f-glanceAge/.6f);
            }
            attention=Mathf.Lerp(attention,interest,1f-Mathf.Exp(-dt*9f));
            float lookRate = 1-Mathf.Exp(-dt*22);
            float headRate = 1-Mathf.Exp(-dt*8);
            look=Vector2.Lerp(look,demand,lookRate);
            aim=Vector2.Lerp(aim,look,headRate);
        }

        void ReadFace(Quaternion body,Vector3 origin,float time,float wind,float idle,float lift,
            float tuck,float squash,float reach,float chirp,float startle,float dt)
        {
            float hunt=Mathf.Repeat(time,5.63f);
            float glance=Beat(.11f,.41f,1.66f,hunt)-.88f*Beat(2.42f,2.88f,4.32f,hunt);
            float scan=idle*glance*(1f-.73f*attention);
            float tilt=1.5f*chirp+3.3f*notice-4.1f*scan-.098f*aim.x;
            float pitch = 5f*chirp+3.7f*tuck-2.1f*squash + aim.y*.54f + 3.8f*notice - 3.6f*wind;
            var head=body*Quaternion.Euler(-pitch,6.6f*scan+.57f*aim.x,tilt);
            var neck=body*Neck+origin;
            Hinge(Joint.Head,Neck,neck,head);

            float breath = Beat(.08f,.52f,1.05f,hunt)+.61f*Beat(1.04f,1.26f,1.61f,hunt)+
                           .91f*Beat(2.56f,3.33f,4.27f,hunt)+.44f*Beat(4.69f,4.96f,5.59f,hunt);
            float throat = Mathf.Max(idle*breath*.6f,Mathf.Max(chirp,.82f*startle));
            var chin = joints[(int)Joint.Chin];
            chin.localScale = new Vector3(1+.075f*throat,1+.24f*throat,1+.24f*throat);
            Quaternion jaw = head*Tilt(3.2f*chirp+1.9f*lift);
            Pose(Joint.Chin,jaw,neck+head*(Mouth-Neck)-jaw*Vector3.Scale(Mouth,chin.localScale));

            if (nextBlink<=0)
            {
                lidPhase=0;
                nextBlink = blinkCount++ % 5 == 2 ? .31f : 2.26f+.83f*Mathf.Abs(Mathf.Sin(time*1.41f));
            }
            lidPhase+=dt;
            nextBlink-=dt;
            float blink = Ramp(.012f,.078f,lidPhase)*Ramp(.20f,.119f,lidPhase);
            CloseEyes(Mathf.Max(blink,Mathf.Max(.92f*squash,.33f*wind-.18f*lift)));
            for (int i=0;i<2;i++)
            {
                float side=i==0?-1:1;
                Vector3 socket=Socket(side);
                float horizontal = Mathf.Clamp(look.x-aim.x*.57f,-17f,17f);
                float vertical = Mathf.Clamp(look.y-aim.y*.54f,-9,16);
                var pupil = head*Quaternion.Euler(-vertical-3*chirp+6*reach,
                            horizontal+9f*scan-side*4f,0);
                Hinge(i==0?Joint.LeftEye:Joint.RightEye,socket,neck+head*(socket-Neck),pupil);
            }
        }
    }
}
