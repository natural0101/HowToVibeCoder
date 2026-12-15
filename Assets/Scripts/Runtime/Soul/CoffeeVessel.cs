using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace HowToVibeCoder.Soul
{
    // One hollow cup, built once per view. The lip is rolled over the inside
    // wall; tilting a textured cylinder would expose its cap above the liquid.
    internal sealed class CoffeeVessel
    {
        const int Segments = 64;
        readonly List<Mesh> owned = new List<Mesh>();
        readonly Transform root;
        readonly Mesh surface;
        readonly Vector3[] points = new Vector3[Segments+1];
        readonly Vector3[] unit = new Vector3[Segments];
        readonly LineRenderer steam, ripple;

        public CoffeeVessel(Transform parent, Material[] materials)
        {
            root = parent;
            for (int i=0; i<Segments; ++i)
            {
                float a = 2f*Mathf.PI*i/Segments;
                unit[i] = new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
            }

            // Radius and height in millimetres. Continue past the rim down
            // the inner wall and back to the middle of the inside floor.
            var profile = new Vector2[]{
                new(0,-68),new(45,-68),new(48,-67.6f),new(50.7f,-66.2f),
                new(52,-64),new(52.5f,-60),new(52.5f,63),new(52.8f,65),
                new(54.5f,66),new(55,68.4f),new(54.6f,71),new(53.6f,72.8f),
                new(51.5f,73.6f),new(49.5f,73),new(48.5f,71.5f),new(48.1f,69),
                new(48.1f,65),new(48.1f,-59),new(47,-61),new(44,-62),new(0,-62)
            };
            Shell("MugBody",profile,0,7,materials[0]);
            Shell("MugRim",profile,7,16,materials[1]);
            Shell("EnamelInside",profile,16,profile.Length-1,materials[0]);

            // The outer radius and fillet are matched to the opening of
            // the left hand. Keep each corner round in all three axes.
            Rail("HandleTop",new Vector3(-75.2f,42,0),new Vector3(51.4f,14,32.6f),materials[0]);
            Rail("HandleBottom",new Vector3(-75.2f,-42,0),new Vector3(51.4f,14,32.6f),materials[0]);
            Rail("HandleOuter",new Vector3(-90,0,0),new Vector3(21.8f,84,32.6f),materials[0]);

            surface = Part("CoffeeSurface",materials[2]);
            surface.MarkDynamic();
            var fan = new int[Segments*3];
            for (int i=0;i<Segments;++i)
            {
                fan[3*i] = Segments;
                fan[3*i+1] = (i+1)%Segments;
                fan[3*i+2] = i;
            }
            surface.vertices = points;
            surface.triangles = fan;
            surface.bounds = new Bounds(Vector3.zero,new Vector3(.105f,.15f,.105f));
            steam = Stroke("SteamCurl",materials[3],22);
            steam.widthCurve = new AnimationCurve(new Keyframe(0f,0f),new Keyframe(.24f,1f),new Keyframe(1f,0f));
            ripple = Stroke("CremaRipple",materials[4],Segments);
            ripple.loop = true;
        }

        Mesh Part(string label, Material material)
        {
            var piece = new GameObject(label);
            piece.transform.SetParent(root,false);
            var mesh = new Mesh { name = label };
            owned.Add(mesh);
            piece.AddComponent<MeshFilter>().sharedMesh = mesh;
            var draw = piece.AddComponent<MeshRenderer>();
            draw.sharedMaterial = material;
            draw.shadowCastingMode = ShadowCastingMode.Off;
            draw.receiveShadows = false;
            return mesh;
        }

        LineRenderer Stroke(string label, Material material, int count)
        {
            var line = new GameObject(label).AddComponent<LineRenderer>();
            line.transform.SetParent(root,false);
            line.useWorldSpace = false;
            line.positionCount = count;
            line.sharedMaterial = material;
            line.generateLightingData = true;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;
            return line;
        }

        void Shell(string label, Vector2[] section, int start, int end, Material material)
        {
            var mesh = Part(label,material);
            var verts = new Vector3[Segments*(end-start+1)];
            var tris = new List<int>();
            for (int row=start;row<=end;++row)
            {
                int offset = (row-start)*Segments;
                for (int i=0;i<Segments;++i)
                {
                    int a = offset+i, b = offset+(i+1)%Segments;
                    verts[a] = (unit[i]*section[row].x + Vector3.up*section[row].y)*.001f;
                    if (row==end) continue;
                    if (section[row].x != 0) { tris.Add(a); tris.Add(a+Segments); tris.Add(b); }
                    if (section[row+1].x != 0) { tris.Add(b); tris.Add(a+Segments); tris.Add(b+Segments); }
                }
            }
            mesh.vertices = verts;
            mesh.SetTriangles(tris,0);
            mesh.RecalculateNormals();
        }

        void Rail(string label, Vector3 center, Vector3 size, Material material)
        {
            var mesh = Part(label,material);
            const float radius = 4.5f;
            Vector3 box = .5f*size - Vector3.one*radius;
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var tris = new List<int>();
            float[] edge = {-1,-.66f,-.33f,0,0,.33f,.66f,1};
            float Coordinate(int index, int axis) => (index<4 ? -box[axis] : box[axis]) + edge[index]*radius;
            int n = edge.Length;
            for (int axis=0;axis<3;++axis)
            for (int side=-1;side<=1;side+=2)
            for (int row=0;row<n;++row)
            for (int col=0;col<n;++col)
            {
                int a = vertices.Count;
                var pos = Vector3.zero;
                int u = (axis+1)%3, v = (axis+2)%3;
                pos[axis] = side*.5f*size[axis];
                pos[u] = Coordinate(col,u);
                pos[v] = Coordinate(row,v);
                var core = Vector3.Max(-box,Vector3.Min(box,pos));
                var normal = (pos-core).normalized;
                vertices.Add((center + core + radius*normal)*.001f);
                normals.Add(normal);
                if (row==n-1 || col==n-1) continue;
                int b = a+(side>0 ? 1 : n), c = a+(side>0 ? n : 1);
                tris.Add(a); tris.Add(b); tris.Add(c);
                tris.Add(c); tris.Add(b); tris.Add(a+n+1);
            }
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetTriangles(tris,0);
        }

        public void Settle(float time, float clink, float drinking, float swallowed, Vector3 horizon, Vector3 velocity)
        {
            // Free surface intersects the round wall in an ellipse. Work
            // relative to the camera so looking straight up cannot invert it.
            Quaternion inv = Quaternion.Inverse(root.localRotation);
            Vector3 up = inv*horizon;
            float flutter = .062f*Mathf.Exp(-5.3f*time)*Mathf.Sin(time*24f);
            Vector3 slope = new Vector3(-up.x/up.y + flutter,0,-up.z/up.y + .053f*clink);
            slope = Vector3.ClampMagnitude(slope + new Vector3(velocity.x,0f,velocity.z)*.22f,1.255f);
            float level = Mathf.Min(.041f - .024f*swallowed,.0708f - .0486f*slope.magnitude);
            points[Segments] = Vector3.up*level;
            for (int i=0;i<Segments;++i)
            {
                float lip = Mathf.InverseLerp(.069f,.0715f,level + .0481f*Vector3.Dot(slope,unit[i]));
                Vector3 p = (.04817f+.0004f*lip)*unit[i];
                p.y = level + Vector3.Dot(slope,p);
                points[i] = p;
                var cream = unit[i] * (.0405f + .0021f*Mathf.Sin(3.0f*i*Mathf.PI*2/Segments + time*5f));
                cream.y = level + Vector3.Dot(slope,cream) + .0007f;
                ripple.SetPosition(i,cream);
            }
            surface.SetVertices(points);
            surface.RecalculateNormals();
            ripple.widthMultiplier = .0018f + .0013f*clink;
            steam.widthMultiplier = .0029f*(1f-drinking);
            steam.enabled = drinking < .94f;
            for (int i=0;i<steam.positionCount;++i)
            {
                float p = (float)i/(steam.positionCount-1);
                float drift = Mathf.Sin(7.5f*p - 7f*time)*.013f;
                steam.SetPosition(i,Vector3.up*level + inv * (new Vector3((drift-clink*.018f)*p,
                    0f,-clink*p*.016f) + horizon*(p*.119f)));
            }
        }

        public void Release()
        {
            foreach (Mesh mesh in owned) if (mesh) Object.Destroy(mesh);
            owned.Clear();
        }
    }
}
