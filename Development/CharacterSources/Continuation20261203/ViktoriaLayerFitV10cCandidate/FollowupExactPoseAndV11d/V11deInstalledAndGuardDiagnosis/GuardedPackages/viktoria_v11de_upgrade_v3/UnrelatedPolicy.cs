// Pure differential guard. Only observed runtime font upload counters are volatile.
using System;
using System.Linq;
using Newtonsoft.Json.Linq;
public static class V11deUnrelatedPolicy {
 static void Need(bool b,string m){if(!b)throw new InvalidOperationException(m);}
 public static JArray Validate(JObject before,JObject after,JArray fontContract,int importCount){
  Need(importCount==1||importCount==4,"Exact synchronous import count required");
  Need(fontContract.Count==23&&fontContract.Select(r=>(string)r["id"]).Distinct().Count()==23,"Expected twenty-three evidenced font identities");
  Need(JToken.DeepEquals(before["sourceFiles"],after["sourceFiles"]),"Unrelated source file hashes changed");
  var a=(JObject)before.DeepClone();var z=(JObject)after.DeepClone();var aa=(JArray)a["dirtyObjects"];var zz=(JArray)z["dirtyObjects"];var deltas=new JArray();
  Need(aa.Count==zz.Count&&aa.Select(r=>(string)r["id"]).Distinct().Count()==aa.Count&&zz.Select(r=>(string)r["id"]).Distinct().Count()==zz.Count,"Unrelated dirty inventory count or identity ambiguity");
  foreach(JObject row in aa){
   var other=zz.OfType<JObject>().SingleOrDefault(r=>(string)r["id"]==(string)row["id"]);Need(other!=null,"Unrelated dirty identity disappeared");
   if(JToken.DeepEquals(row,other))continue;
   var expected=fontContract.SingleOrDefault(r=>(string)r["id"]==(string)row["id"]);
   if(expected==null)continue; // Final full equality rejects every unrecorded difference.
   Need(row["updateCount"]!=null&&other["updateCount"]!=null,"Runtime font counter missing");
   long oldValue=(long)row["updateCount"],newValue=(long)other["updateCount"];
   Need(newValue>=oldValue&&newValue-oldValue<=importCount,"Runtime font counter delta exceeds exact import budget");
   row.Remove("updateCount");other.Remove("updateCount");
   Need(JToken.DeepEquals(row,expected)&&JToken.DeepEquals(other,expected),"Runtime font identity/content changed beyond its counter");
   deltas.Add(new JObject{{"id",row["id"].DeepClone()},{"path",row["path"].DeepClone()},{"beforeUpdateCount",oldValue},{"afterUpdateCount",newValue},{"permittedMaximumDelta",importCount}});
  }
  Need(JToken.DeepEquals(a,z),"Unrelated loaded state changed beyond exact evidenced runtime font counters");return deltas;
 }
}
