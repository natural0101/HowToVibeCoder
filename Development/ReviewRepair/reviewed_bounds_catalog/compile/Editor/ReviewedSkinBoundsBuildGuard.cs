#if UNITY_EDITOR
using HowToVibeCoder.Core;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
namespace HowToVibeCoder.Editor
{
    public sealed class ReviewedSkinBoundsBuildGuard : IPreprocessBuildWithReport
    {
        public int callbackOrder=>-50;
        public void OnPreprocessBuild(BuildReport report)=>ReviewedSkinBoundsCatalog.VerifyCatalog();
    }
}
#endif
