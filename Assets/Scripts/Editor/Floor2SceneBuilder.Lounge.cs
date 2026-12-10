#if UNITY_EDITOR
using UnityEngine;

namespace HowToVibeCoder.Editor
{
    public static partial class Floor2SceneBuilder
    {
        static void BuildLoungeMeetingZone()
        {
            // The sofa backs leave a walkable strip along the south wall and stay south of the west door.
            var tableCenter = new Vector3(7.1f, .028f, 5.14f);
            // 0.35 m tabletop half-depth + 0.95 m clear passage + 0.41 m sofa front.
            var sofaOffset = Vector3.forward * 1.71f;
            Place("f2_lounge_sofa", tableCenter - sofaOffset, 0, collision: true);
            Place("f2_lounge_sofa", tableCenter + sofaOffset, 180, collision: true);
            Place("f2_low_table", tableCenter, collision: true);
            Place("f2_matcha_set", tableCenter + Vector3.up * .43f, scale: Vector3.one * .65f);
        }
    }
}
#endif
