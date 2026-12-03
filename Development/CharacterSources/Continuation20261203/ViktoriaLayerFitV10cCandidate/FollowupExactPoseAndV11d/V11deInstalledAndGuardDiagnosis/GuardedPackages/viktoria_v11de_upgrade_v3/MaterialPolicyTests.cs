using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
public static class MaterialPolicyTests {
 public static int Main(string[] args){
  var expected=(JArray)JObject.Parse(File.ReadAllText(args[0]))["materials"];
  var normalized=new JArray(expected.Select(x=>new JObject{{"id",x["id"].DeepClone()},{"name",x["name"].DeepClone()},{"path",x["path"].DeepClone()},{"serialized",x["normalized"].DeepClone()}}));
  var clean=new JArray(expected.Select(x=>new JObject{{"id",x["id"].DeepClone()},{"name",x["name"].DeepClone()},{"path",x["path"].DeepClone()},{"serialized",x["predictedClean"].DeepClone()}}));
  var dirty=new JArray(normalized.Select(x=>new JObject{{"id",x["id"].DeepClone()},{"name",x["name"].DeepClone()},{"path",x["path"].DeepClone()},{"type","UnityEngine.Material"}}));
  var rows=new List<object>();
  Action<string,JArray,JArray,bool,bool> test=(name,actual,dirtyRows,requireClean,shouldPass)=>{
   bool passed=true;string error=null;try{V11deMaterialPolicy.Validate(expected,actual,dirtyRows,requireClean);}catch(InvalidOperationException e){passed=false;error=e.Message;}
   if(passed!=shouldPass)throw new Exception("Unexpected policy decision: "+name);
   rows.Add(new{name,status="PASS",accepted=passed,error});
  };
  test("recorded fifteen normalized materials accepted before reimport",normalized,dirty,false,true);
  test("predicted clean materials and zero dirty accepted",clean,new JArray(),true,true);
  test("normalized materials cannot satisfy clean gate",normalized,new JArray(),true,false);
  var altered=(JArray)normalized.DeepClone();altered[0]["serialized"]["Material"]["m_CustomRenderQueue"]=2001;
  test("one unapproved property rejected",altered,dirty,false,false);
  var foreign=(JArray)normalized.DeepClone();foreign[0]["id"]="foreign-material";
  test("foreign material ID rejected",foreign,dirty,false,false);
  var meshDirty=(JArray)dirty.DeepClone();meshDirty.Add(new JObject{{"id","foreign-mesh"},{"name","mesh"},{"path","Assets/other.glb"},{"type","UnityEngine.Mesh"}});
  test("unrelated dirty mesh rejected",normalized,meshDirty,false,false);
  var foreignDirty=(JArray)dirty.DeepClone();foreignDirty.Add(new JObject{{"id","foreign-material"},{"name","other"},{"path","Assets/other.mat"},{"type","UnityEngine.Material"}});
  test("unrelated dirty material rejected",normalized,foreignDirty,false,false);
  test("dirty material with unrecorded clean state rejected",clean,dirty,false,false);
  test("clean gate rejects any dirty asset",clean,new JArray(dirty[0].DeepClone()),true,false);
  File.WriteAllText(args[1],JsonConvert.SerializeObject(new{status="ACTUAL_CSHARP_MATERIAL_POLICY_TESTS_PASS",cases=rows,unityLaunched=false,realProjectWrites=false},Formatting.Indented));
  Console.WriteLine("Actual C# material policy: "+rows.Count+" cases PASS");return 0;
 }
}
