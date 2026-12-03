using UnityEngine;

namespace HowToVibeCoder.Floor3
{
    // Two floor leaves lower clear of the slab before retracting into the underfloor pockets.
    // The visible frame and its native BoxCollider remain on the same transform throughout.
    public sealed class DepartmentShaftHatch : MonoBehaviour
    {
        public Transform Left, Right;
        public Vector3 LeftClosed, RightClosed;
        public float DropDepth=.35f, SlideDistance=4.15f;
        public float Openness { get; private set; }
        public Vector3 LocalPose(bool right,float openness)
        {
            float t=Mathf.Clamp01(openness);
            float lowered=Mathf.SmoothStep(0,1,Mathf.Clamp01(t/.24f));
            float slid=Mathf.SmoothStep(0,1,Mathf.Clamp01((t-.24f)/.76f));
            return (right?RightClosed:LeftClosed)+Vector3.down*(DropDepth*lowered)+Vector3.right*((right?1:-1)*SlideDistance*slid);
        }
        public void SetOpen(float openness)
        {
            Openness=Mathf.Clamp01(openness);
            if(Left)Left.localPosition=LocalPose(false,Openness);
            if(Right)Right.localPosition=LocalPose(true,Openness);
            Physics.SyncTransforms();
        }
    }
}
