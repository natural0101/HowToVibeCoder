// Pure policy shared by live guard and executable negative tests. No Unity dependency.
using System;
using System.Linq;
using Newtonsoft.Json.Linq;
public static class V11deMaterialPolicy {
 static void Need(bool b,string m){if(!b)throw new InvalidOperationException(m);}
 public static void Validate(JArray contract,JArray actual,JArray dirty,bool cleanRequired){
  Need(contract.Count==15 && actual.Count==15,"Exactly fifteen materials required");
  Need(contract.Select(x=>(string)x["id"]).Distinct().Count()==15,"Contract contains duplicate IDs");
  Need(actual.Select(x=>(string)x["id"]).Distinct().Count()==15,"Actual material IDs duplicated");
  foreach(var row in actual){
   var expected=contract.SingleOrDefault(x=>(string)x["id"]==(string)row["id"]);
   Need(expected!=null,"Foreign material ID");
   Need((string)row["name"]==(string)expected["name"] && (string)row["path"]==(string)expected["path"],"Material identity drift");
   bool clean=JToken.DeepEquals(row["serialized"],expected["predictedClean"]);
   bool normalized=JToken.DeepEquals(row["serialized"],expected["normalized"]);
   Need(clean || (!cleanRequired && normalized),"Unexpected full material snapshot");
  }
  Need(!cleanRequired || dirty.Count==0,"Clean import left dirty assets");
  foreach(var row in dirty){
   Need((string)row["type"]=="UnityEngine.Material","Non-material dirty asset rejected");
   var expected=contract.SingleOrDefault(x=>(string)x["id"]==(string)row["id"]);
   Need(expected!=null && (string)row["path"]==(string)expected["path"] && (string)row["name"]==(string)expected["name"],"Unrelated dirty asset rejected");
   var material=actual.Single(x=>(string)x["id"]==(string)row["id"]);
   Need(JToken.DeepEquals(material["serialized"],expected["normalized"]),"Dirty material does not match exact recorded normalized snapshot");
  }
 }
}
