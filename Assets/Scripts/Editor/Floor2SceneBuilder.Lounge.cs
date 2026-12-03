#if UNITY_EDITOR
using UnityEngine;

namespace HowToVibeCoder.Editor
{
    public static partial class Floor2SceneBuilder
    {
        static void BuildLoungeMeetingZone()
        {
            // Dedicated conversation zone against the west/south walls.
            // Door at (4,9), foosball at (13,6), and blanket station at (20,3) remain clear.
            Place("f2_lounge_sofa",new Vector3(7,.028f,3.00f),0,collision:true);
            Place("f2_lounge_sofa",new Vector3(7,.028f,6.50f),180,collision:true);
            Place("f2_low_table",new Vector3(7,.028f,4.75f),collision:true);
            Place("f2_matcha_set",new Vector3(7,.458f,4.75f),0,new Vector3(.65f,.65f,.65f));
        }
    }
}
#endif
