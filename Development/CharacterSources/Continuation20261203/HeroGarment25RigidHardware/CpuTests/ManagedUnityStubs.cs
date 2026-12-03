// Managed CPU adapter for the actual staged attachment and pose source.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using N=System.Numerics;
namespace UnityEngine {
[AttributeUsage(AttributeTargets.Class)] public sealed class DefaultExecutionOrder:Attribute { public DefaultExecutionOrder(int n){} }
public struct Vector3 {
 public float x,y,z; public Vector3(float a,float b,float c){x=a;y=b;z=c;}
 public static Vector3 zero=>new(); public static Vector3 one=>new(1,1,1);public static Vector3 right=>new(1,0,0);
 public float sqrMagnitude=>x*x+y*y+z*z;public float magnitude=>MathF.Sqrt(sqrMagnitude);
 public N.Vector3 Native=>new(x,y,z);public static Vector3 From(N.Vector3 a)=>new(a.X,a.Y,a.Z);
 public static Vector3 operator +(Vector3 a,Vector3 b)=>From(a.Native+b.Native);public static Vector3 operator -(Vector3 a,Vector3 b)=>From(a.Native-b.Native);
 public static Vector3 operator *(Vector3 a,float b)=>From(a.Native*b);public static Vector3 operator /(Vector3 a,float b)=>From(a.Native/b);
 public static Vector3 Cross(Vector3 a,Vector3 b)=>From(N.Vector3.Cross(a.Native,b.Native));public void Normalize(){var n=N.Vector3.Normalize(Native);x=n.X;y=n.Y;z=n.Z;}
}
public struct Vector4 {public float x,y,z,w; public Vector4(float a,float b,float c,float d){x=a;y=b;z=c;w=d;} public static implicit operator Vector3(Vector4 v)=>new(v.x,v.y,v.z);}
public struct Quaternion {
 public float x,y,z,w;public Quaternion(float a,float b,float c,float d){x=a;y=b;z=c;w=d;}
 public N.Quaternion Native=>new(x,y,z,w);public static Quaternion From(N.Quaternion q)=>new(q.X,q.Y,q.Z,q.W);public static Quaternion identity=>new(0,0,0,1);
 public static Quaternion operator *(Quaternion a,Quaternion b)=>From(a.Native*b.Native);public static Vector3 operator *(Quaternion a,Vector3 b)=>Vector3.From(N.Vector3.Transform(b.Native,a.Native));
 public static Quaternion Inverse(Quaternion q)=>From(N.Quaternion.Inverse(q.Native));public static Quaternion Slerp(Quaternion a,Quaternion b,float t)=>From(N.Quaternion.Slerp(a.Native,b.Native,t));
 public static Quaternion AngleAxis(float angle,Vector3 axis)=>From(N.Quaternion.CreateFromAxisAngle(N.Vector3.Normalize(axis.Native),angle*MathF.PI/180));
 public static float Angle(Quaternion a,Quaternion b)=>2*MathF.Acos(Math.Min(1,MathF.Abs(N.Quaternion.Dot(N.Quaternion.Normalize(a.Native),N.Quaternion.Normalize(b.Native)))))*180/MathF.PI;
}
public struct Matrix4x4 {
 public N.Matrix4x4 Native; public static Matrix4x4 identity=>new(){Native=N.Matrix4x4.Identity};
 public Matrix4x4 inverse {get{N.Matrix4x4.Invert(Native,out var n);return new(){Native=n};}}
 public static Matrix4x4 operator *(Matrix4x4 a,Matrix4x4 b)=>new(){Native=b.Native*a.Native};
 public static Matrix4x4 TRS(Vector3 p,Quaternion q,Vector3 s)=>new(){Native=N.Matrix4x4.CreateScale(s.Native)*N.Matrix4x4.CreateFromQuaternion(q.Native)*N.Matrix4x4.CreateTranslation(p.Native)};
 public Quaternion rotation {get{N.Matrix4x4.Decompose(Native,out var s,out var q,out var p);return Quaternion.From(q);}}
 public Vector3 lossyScale {get{N.Matrix4x4.Decompose(Native,out var s,out var q,out var p);return Vector3.From(s);}}
 public Vector3 MultiplyPoint3x4(Vector3 p)=>Vector3.From(N.Vector3.Transform(p.Native,Native));
 public Vector4 GetColumn(int c)=>c switch{0=>new(Native.M11,Native.M12,Native.M13,Native.M14),1=>new(Native.M21,Native.M22,Native.M23,Native.M24),2=>new(Native.M31,Native.M32,Native.M33,Native.M34),_=>new(Native.M41,Native.M42,Native.M43,Native.M44)};
 public void SetColumn(int c,Vector4 v){switch(c){case 0:Native.M11=v.x;Native.M12=v.y;Native.M13=v.z;Native.M14=v.w;break;case 1:Native.M21=v.x;Native.M22=v.y;Native.M23=v.z;Native.M24=v.w;break;case 2:Native.M31=v.x;Native.M32=v.y;Native.M33=v.z;Native.M34=v.w;break;default:Native.M41=v.x;Native.M42=v.y;Native.M43=v.z;Native.M44=v.w;break;}}
}
public static class Mathf {public static float Abs(float x)=>MathF.Abs(x);public static float Clamp(float x,float lo,float hi)=>Math.Min(hi,Math.Max(lo,x));public static float Clamp01(float x)=>Clamp(x,0,1);}
public class Component {
 public GameObject gameObject;public string name=>gameObject.name;public Transform transform=>gameObject.transform;
 public T GetComponent<T>() where T:Component=>gameObject.GetComponent<T>();
 public T[] GetComponentsInChildren<T>(bool includeInactive)=>gameObject.GetComponentsInChildren<T>(includeInactive);
}
public class MonoBehaviour:Component {protected static void Destroy(Component c){c.gameObject.components.Remove(c);}}
public class Transform:Component {
 public Transform parent;public readonly List<Transform> children=new();public Vector3 localPosition=Vector3.zero,localScale=Vector3.one;public Quaternion localRotation=Quaternion.identity;
 public Matrix4x4 localToWorldMatrix=>(parent==null?Matrix4x4.identity:parent.localToWorldMatrix)*Matrix4x4.TRS(localPosition,localRotation,localScale);
 public Matrix4x4 worldToLocalMatrix=>localToWorldMatrix.inverse;public Quaternion rotation=>localToWorldMatrix.rotation;public Vector3 position=>localToWorldMatrix.GetColumn(3);
 public void SetParent(Transform p,bool worldPositionStays){parent?.children.Remove(this);parent=p;p?.children.Add(this);}
 public bool IsChildOf(Transform p){for(var t=this;t!=null;t=t.parent)if(t==p)return true;return false;}
 public Vector3 TransformPoint(Vector3 p)=>localToWorldMatrix.MultiplyPoint3x4(p);public Vector3 InverseTransformPoint(Vector3 p)=>worldToLocalMatrix.MultiplyPoint3x4(p);
 public Vector3 TransformDirection(Vector3 p)=>rotation*p;public Vector3 InverseTransformDirection(Vector3 p)=>Quaternion.Inverse(rotation)*p;
 public IEnumerable<Transform> All(){yield return this;foreach(var c in children)foreach(var t in c.All())yield return t;}
}
public class GameObject {
 public string name;public Transform transform;public readonly List<Component> components=new();
 public GameObject(string n){name=n;transform=new(){gameObject=this};components.Add(transform);}
 public T Add<T>() where T:Component,new(){var v=new T{gameObject=this};components.Add(v);return v;}public T AddComponent<T>() where T:Component,new()=>Add<T>();
 public T GetComponent<T>() where T:Component=>components.OfType<T>().FirstOrDefault();
 public T[] GetComponentsInParent<T>(bool includeInactive){var a=new List<T>();for(var t=transform;t!=null;t=t.parent)a.AddRange(t.gameObject.components.OfType<T>());return a.ToArray();}
 public T[] GetComponentsInChildren<T>(bool includeInactive)=>transform.All().SelectMany(t=>t.gameObject.components).OfType<T>().ToArray();
}
public class Animator:Component{public bool enabled=true;public object runtimeAnimatorController;}
public class Animation:Component{public bool enabled=true;public int clips;public int GetClipCount()=>clips;}
public class Mesh{public Matrix4x4[] bindposes;public Vector3[] vertices;}
public class Material{}
public struct LOD{public Renderer[] renderers;}
public class LODGroup:Component{public LOD[] lods=Array.Empty<LOD>();public LOD[] GetLODs()=>(LOD[])lods.Clone();public void SetLODs(LOD[] rows){lods=(LOD[])rows.Clone();}}
public class Renderer:Component{public bool enabled=true,receiveShadows;public Material[] sharedMaterials = Array.Empty<Material>(); public void GetSharedMaterials(List<Material> list){list.Clear();list.AddRange(sharedMaterials);}public void SetSharedMaterials(List<Material> list){sharedMaterials=list.ToArray();}public int shadowCastingMode,lightProbeUsage,reflectionProbeUsage;}
public class SkinnedMeshRenderer:Renderer{public Mesh sharedMesh;public Transform[] bones;}
public class MeshRenderer:Renderer{}
public class MeshFilter:Component{public Mesh sharedMesh;}
public static class JsonUtility {public static T FromJson<T>(string text)=>JsonSerializer.Deserialize<T>(text,new JsonSerializerOptions{IncludeFields=true});}
}
namespace HowToVibeCoder.Core {public class GameAssetRegistry {public static GameAssetRegistry Instance;public string GetConfigText(string key)=>null;}}
