using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEngine;

namespace HowToVibeCoder.Core
{
    /// <summary>Reviewed root-bone-local culling envelopes, tied to exact source/animation evidence.</summary>
    public sealed class ReviewedSkinBoundsCatalog : ScriptableObject
    {
        public const string ResourceName="ReviewedSkinBoundsCatalog";
        [Serializable] public sealed class Receipt { public string path,sourceHash,metaHash; }
        [Serializable] public sealed class Skin
        {
            public string rendererPath,rootBonePath;
            public Mesh mesh;
            public int bones;
            public Bounds localBounds;
        }
        [Serializable] public sealed class Entry
        {
            public string assetPath,validationStatus;
            public GameObject prefab;
            public int sampledPoses,contractClips;
            public List<Receipt> evidence=new();
            public List<Skin> skins=new();
        }
        public string reviewedUtc;
        public List<Entry> entries=new();
        static ReviewedSkinBoundsCatalog cached;
        public static ReviewedSkinBoundsCatalog Current => cached ? cached : (cached=Resources.Load<ReviewedSkinBoundsCatalog>(ResourceName));
        static Transform Resolve(Transform root,string path) => string.IsNullOrEmpty(path)?root:root.Find(path);
        public static bool Apply(GameObject instance,GameObject prefab)
        {
            var catalog=Current;if(!instance || !prefab || !catalog)return false;
            var entry=catalog.entries.FirstOrDefault(e=>e.prefab==prefab);
            if(entry==null)return false;
            if(entry.validationStatus!="PASS_SAMPLED_CONTRACT" || entry.contractClips<1)
                throw new InvalidOperationException("Unverified culling envelope: "+entry.assetPath);
#if UNITY_EDITOR
            VerifyEntry(entry);
#endif
            var targets=new List<SkinnedMeshRenderer>();
            foreach(var item in entry.skins)
            {
                var node=Resolve(instance.transform,item.rendererPath);
                var skin=node?node.GetComponent<SkinnedMeshRenderer>():null;
                if(!skin || skin.sharedMesh!=item.mesh || skin.bones.Length!=item.bones ||
                    skin.rootBone!=Resolve(instance.transform,item.rootBonePath))
                    throw new InvalidOperationException("Reviewed bounds hierarchy/mesh mismatch: "+entry.assetPath+" / "+item.rendererPath);
                targets.Add(skin);
            }
            for(int i=0;i<targets.Count;i++)
            {
                targets[i].localBounds=entry.skins[i].localBounds;
                targets[i].updateWhenOffscreen=false;
            }
            return true;
        }
#if UNITY_EDITOR
        public static string FileHash(string path)
        {
            path=Path.Combine(Application.dataPath,"..",path);
            if(!File.Exists(path))return null;
            using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(path))).Replace("-","").ToLowerInvariant();
        }
        public static void VerifyEntry(Entry entry)
        {
            foreach(var receipt in entry.evidence)
                if(FileHash(receipt.path)!=receipt.sourceHash || FileHash(receipt.path+".meta")!=receipt.metaHash)
                    throw new InvalidOperationException("Reviewed bounds evidence changed; regenerate Preview/catalog before scene/build: "+receipt.path);
        }
        public static void VerifyCatalog()
        {
            var catalog=Current;
            if(!catalog)throw new InvalidOperationException("ReviewedSkinBoundsCatalog missing; export verified envelopes first");
            foreach(var entry in catalog.entries)VerifyEntry(entry);
        }
#endif
    }
}
