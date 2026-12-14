using UnityEngine;

namespace HowToVibeCoder.Entities
{
    // One fixed end at the desktop gland. An existing prop may be
    // dislodged during play; never leave its suspended flex in mid air.
    internal sealed class DeskFlex : MonoBehaviour
    {
        internal GameObject Lead;
        private void OnTransformParentChanged()
        {
            if (Lead) Lead.SetActive(false);
        }
    }
}
