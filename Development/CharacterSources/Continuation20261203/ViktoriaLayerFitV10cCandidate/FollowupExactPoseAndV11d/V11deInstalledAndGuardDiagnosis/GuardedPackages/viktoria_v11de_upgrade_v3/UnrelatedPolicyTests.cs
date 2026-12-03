using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
public static class UnrelatedPolicyTests {
 public static int Main(string[] args){
  var c=JObject.Parse(File.ReadAllText(args[0]));var a=JObject.Parse(File.ReadAllText((string)c["sourceBefore"]));var z=JObject.Parse(File.ReadAllText((string)c["sourceAfter"]));var fonts=(JArray)c["fontTextures"];var rows=new List<object>();
  Action<string,JObject,bool,int> test=(name,after,shouldPass,imports)=>{
   bool passed=true;string error=null;try{V11deUnrelatedPolicy.Validate(a,after,fonts,imports);}catch(InvalidOperationException e){passed=false;error=e.Message;}
   if(passed!=shouldPass)throw new Exception("Unexpected actual C# policy result: "+name);
   rows.Add(new{name,status="PASS",accepted=passed,error});
  };
  test("actual recorded before-after pair accepted",z,true,1);
  test("unchanged state accepted",a,true,1);
  Func<JObject> copy=()=> (JObject)z.DeepClone();
  Func<JObject,JObject> firstFont=x=>((JArray)x["dirtyObjects"]).OfType<JObject>().Single(r=>(string)r["id"]==(string)fonts[0]["id"]);
  var q=copy();((JObject)q["sourceFiles"]).Properties().First().Value="changed";test("source hash change rejected",q,false,1);
  q=copy();((JArray)q["dirtyObjects"]).OfType<JObject>().First(r=>r["fullMaterialDigest"]!=null)["fullMaterialDigest"]="changed";test("material property digest change rejected",q,false,1);
  q=copy();((JArray)q["dirtyObjects"]).Add(new JObject{{"id","foreign-dirty"}});test("new dirty object rejected",q,false,1);
  q=copy();((JArray)q["dirtyObjects"]).OfType<JObject>().First(r=>r["updateCount"]!=null&&!fonts.Any(f=>(string)f["id"]==(string)r["id"]))["updateCount"]=99;test("unrecorded texture counter rejected",q,false,1);
  q=copy();firstFont(q)["imageContentsHash"]="changed";test("known font content change rejected",q,false,1);
  q=copy();firstFont(q)["name"]="other";test("known font identity change rejected",q,false,1);
  q=copy();firstFont(q)["updateCount"]=0;test("counter decrease rejected",q,false,1);
  q=copy();firstFont(q)["updateCount"]=3;test("counter exceeds one-import check budget rejected",q,false,1);
  q=copy();firstFont(q)["updateCount"]=5;test("four-import counter budget accepts simulated delta4",q,true,4);
  q=copy();firstFont(q)["updateCount"]=6;test("counter exceeds four-import install budget rejected",q,false,4);
  File.WriteAllText(args[1],JsonConvert.SerializeObject(new{status="ACTUAL_CSHARP_DIFFERENTIAL_POLICY_TESTS_PASS",cases=rows,liveRecordedPairUsed=true,installFourImportDeltaIsPolicyTestOnly=true,unityLaunched=false},Formatting.Indented));Console.WriteLine("Actual C# differential policy: "+rows.Count+" cases PASS");return 0;
 }
}
