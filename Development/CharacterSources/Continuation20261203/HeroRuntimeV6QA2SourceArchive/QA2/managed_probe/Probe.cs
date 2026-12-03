using System;using System.IO;using System.Linq;using System.Collections.Generic;using System.Text.Json;using UnityEngine;
class Probe{
static void Require(bool ok,string message){if(!ok)throw new Exception(message);}
    static Vector3 NormalizeAreaSum(Vector3 sum,out double magnitude){
        double x=sum.x,y=sum.y,z=sum.z;magnitude=Math.Sqrt(x*x+y*y+z*z);
        Require(!double.IsNaN(magnitude)&&!double.IsInfinity(magnitude)&&magnitude>1e-20,"Invalid/zero geometric area normal");
        var unit=new Vector3((float)(x/magnitude),(float)(y/magnitude),(float)(z/magnitude));
        Require(Math.Abs((double)unit.x*unit.x+(double)unit.y*unit.y+(double)unit.z*unit.z-1)<1e-6,"Geometric normal is not unit length");
        return unit;
    }

static int Main(string[] args){
var tiny=new Vector3(0,0,2.8052336e-6f);Require(tiny.normalized.sqrMagnitude==0,"Original failure not reproduced");
Require(NormalizeAreaSum(tiny,out var tinyMagnitude).sqrMagnitude==1,"Tiny vector not normalized");
int rejected=0;foreach(var bad in new[]{Vector3.zero,new Vector3(float.NaN,0,0),new Vector3(float.PositiveInfinity,0,0),new Vector3(1e-25f,0,0)}){try{NormalizeAreaSum(bad,out _);}catch{rejected++;}}
Require(rejected==4,"Invalid inputs accepted");
using var doc=JsonDocument.Parse(File.ReadAllText(args[0]));var d=doc.RootElement;
var vertices=d.GetProperty("positions").EnumerateArray().Select(p=>new Vector3(p[0].GetSingle(),p[1].GetSingle(),p[2].GetSingle())).ToArray();
var normals=new Vector3[vertices.Length];
foreach(var sub in d.GetProperty("submeshes").EnumerateArray()){
var triangles=sub.GetProperty("triangles").EnumerateArray().Select(x=>x.GetInt32()).ToArray();
for(int i=0;i<triangles.Length;i+=3){int a=triangles[i],b=triangles[i+1],c=triangles[i+2];var n=Vector3.Cross(vertices[b]-vertices[a],vertices[c]-vertices[a]);normals[a]+=n;normals[b]+=n;normals[c]+=n;}}
var sums=new Dictionary<(int,int,int),Vector3>();var keys=new (int,int,int)[vertices.Length];
for(int i=0;i<vertices.Length;i++){var p=vertices[i];keys[i]=(Mathf.RoundToInt(p.x*1000000),Mathf.RoundToInt(p.y*1000000),Mathf.RoundToInt(p.z*1000000));sums.TryGetValue(keys[i],out var n);sums[keys[i]]=n+normals[i];}
double minimum=double.PositiveInfinity,maxError=0;int oldZeros=0,newZeros=0;
for(int i=0;i<vertices.Length;i++){var n=sums[keys[i]];if(n.normalized.sqrMagnitude==0)oldZeros++;normals[i]=NormalizeAreaSum(n,out var magnitude);minimum=Math.Min(minimum,magnitude);maxError=Math.Max(maxError,Math.Abs(normals[i].sqrMagnitude-1));if(normals[i].sqrMagnitude==0)newZeros++;}
Require(oldZeros>0&&newZeros==0,"Red/green regression failed");
Console.WriteLine(JsonSerializer.Serialize(new{pass=true,vertices=vertices.Length,oldZeroNormals=oldZeros,newZeroNormals=newZeros,minimumAccumulatedMagnitude=minimum,maxUnitSquaredError=maxError,rejectedInvalidInputs=rejected,tinyMagnitude}));return 0;
}}
