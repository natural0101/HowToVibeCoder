using UnityEngine;

namespace HowToVibeCoder.Floor3
{
    internal sealed class SettlementMark : MonoBehaviour
    {
        private Floor3Director floor;
        private GameObject mark;
        private int choice;

        internal void Bind(Floor3Director source, int index, GameObject impression)
        {
            floor = source;
            choice = index;
            mark = impression;
            LateUpdate();
        }

        private void LateUpdate()
        {
            if (floor && mark && mark.activeSelf != (floor.Verdict == choice))
                mark.SetActive(floor.Verdict == choice);
        }
    }
}
