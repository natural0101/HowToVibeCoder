#if UNITY_EDITOR
using System;
using UnityEngine;
using UnityEditor;

namespace HowToVibeCoder.Editor
{
    /// <summary>Overrides only structural wall material slots on instantiated department architecture.</summary>
    public static class DepartmentWallMaterialBuilder
    {
        public static void Apply(GameObject wall,string id)
        {
            bool security=id=="f4_wall";
            if(!security && id!="f3_wall")throw new ArgumentException("Unsupported wall asset",nameof(id));
            string expected=security?"Gunmetal anodized":"Graphite basalt";
            string materialName=security?"SecurityPartitionBacking":"FintechBasaltWall";
            string path="Assets/Materials/UpperFloors/"+materialName+".asset";
            Material replacement=null;
            int replaced=0;
            foreach(var renderer in wall.GetComponentsInChildren<Renderer>(true))
            {
                var materials=renderer.sharedMaterials;
                for(int i=0;i<materials.Length;i++)
                {
                    var original=materials[i];
                    if(!original || original.name!=expected)continue;
                    if(!replacement)
                    {
                        replacement=AssetDatabase.LoadAssetAtPath<Material>(path);
                        if(!replacement){replacement=new Material(original){name=materialName};AssetDatabase.CreateAsset(replacement,path);}
                        string color=replacement.HasProperty("baseColorFactor")?"baseColorFactor":replacement.HasProperty("_BaseColor")?"_BaseColor":null;
                        if(color==null)throw new InvalidOperationException("Wall material has no supported base color");
                        // Imported glTF material colors use Color storage and are converted by the shader to linear.
                        replacement.SetColor(color,(security?new Color(.14f,.16f,.18f,1):new Color(.10f,.13f,.15f,1)).gamma);
                        SetPbr(replacement,security?.20f:.12f,.62f);
                        EditorUtility.SetDirty(replacement);
                    }
                    materials[i]=replacement;replaced++;
                }
                renderer.sharedMaterials=materials;
            }
            if(replaced==0)throw new InvalidOperationException("Expected structural wall material absent: "+id+" / "+expected);
        }
        static void SetPbr(Material material,float metallic,float roughness)
        {
            if(material.HasProperty("metallicFactor") && material.HasProperty("roughnessFactor"))
            { material.SetFloat("metallicFactor",metallic);material.SetFloat("roughnessFactor",roughness);return; }
            if(material.HasProperty("_Metallic") && material.HasProperty("_Smoothness"))
            { material.SetFloat("_Metallic",metallic);material.SetFloat("_Smoothness",1-roughness);return; }
            throw new InvalidOperationException("Unsupported wall PBR shader: "+material.shader.name);
        }
    }
}
#endif
