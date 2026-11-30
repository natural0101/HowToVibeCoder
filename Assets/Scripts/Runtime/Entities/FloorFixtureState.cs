using HowToVibeCoder.Core;
using UnityEngine;

namespace HowToVibeCoder.Entities
{
    public class FloorFixtureState : MonoBehaviour
    {
        public GameObject Before, After;
        public bool Gate;
        void Update()
        {
            var state = GameStateManager.Instance;
            if (!state) return;
            bool changed = Gate ? state.WestUnlocked : state.ElevatorRepaired;
            if (Before && Before.activeSelf == changed) Before.SetActive(!changed);
            if (After && After.activeSelf != changed) After.SetActive(changed);
        }
    }
}