using UnityEngine;
using System.Linq;
return Object.FindObjectsByType<LODGroup>(FindObjectsSortMode.None).Where(g=>g.name=="DistinctOfficePlant").Take(2).Select(g=>new {
name=g.transform.parent.name,
materials=g.GetLODs()[0].renderers.SelectMany(r=>r.sharedMaterials).Select(m=>new {
m.name,shader=m.shader.name,metal=m.HasProperty("metallicFactor")?m.GetFloat("metallicFactor"):-1,
rough=m.HasProperty("roughnessFactor")?m.GetFloat("roughnessFactor"):-1,
texture=m.HasProperty("metallicRoughnessTexture")?m.GetTexture("metallicRoughnessTexture")?.name:null
}).ToArray()}).ToArray();
