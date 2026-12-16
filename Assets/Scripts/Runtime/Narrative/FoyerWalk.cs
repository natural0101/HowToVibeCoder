using HowToVibeCoder.Core;
using HowToVibeCoder.Entities;
using HowToVibeCoder.Player;
using UnityEngine;
using static HowToVibeCoder.Core.LocalizationDB;

namespace HowToVibeCoder.Narrative
{
    // The foyer and the stairs overlap the office in XZ. Use their existing
    // ramp and landing centres; never flatten a route across the stairwell.
    internal static class FoyerWalk
    {
        internal static bool OnFlights(Vector3 p) =>
            p.x > -6.76f && p.x < -3.24f && p.z > .48f && p.z < 4.76f;

        internal static bool Inside(Vector3 p) => p.y < -.34f || OnFlights(p) ||
            p.x >= -3.24f && p.x < -2.57f && p.z > 1.18f && p.z < 1.85f;

        internal static bool Sight(GameStateManager game, PlayerFPSController player, bool moved,
            out Vector3 point, out string label)
        {
            point = default;
            label = "";
            if (player.IsDowned || player.CarriedPartner || GameSaveSystem.DetachedGuest ||
                GameSaveSystem.IsLoadPending || CampaignLiftTransition.IsActive) return false;

            var feet = player.transform.position;
            // The hire takes priority in ResolveObjective even before the first lift call.
            bool call = !game.CarriedCoder && game.ArrivalStage == GameStateManager.Arrival.Lobby;
            if (call && (game.TriedLobbyLift || player.CurrentInteractable is LobbyLiftCall)) return false;
            (point, label) = Next(feet, call);
            if (call && !moved)
            {
                // Keep the opening shot clear when already facing the lift.
                var view = player.PlayerCamera.WorldToViewportPoint(point);
                if (view.z > 0 && view.x > .25f && view.x < .75f) return false;
            }
            return true;
        }

        internal static (Vector3 point, string label) Next(Vector3 p, bool call)
        {
            if (p.y < -.34f && !OnFlights(p))
            {
                // The two side bays run behind solid stairwell walls. Return
                // to the open hall before crossing the face of the stair.
                if (p.z > -.40f && (p.x < -6.76f || p.x > -3.24f))
                    return (new(p.x, -2.44f, -1.02f), T("В ПРОХОД", "AISLE", "过道"));
                if (call) return (new(1.82f, -2.53f, -3.78f), T("ВЫЗОВ", "CALL", "呼叫"));
                if (p.x < -6.18f || p.x > -5.68f || p.z < -1.37f)
                    return (new(-5.90f, -2.45f, -.55f), T("К ЛЕСТНИЦЕ", "STAIRS", "楼梯"));
            }
            if (p.x < -5.05f && p.z < 4.035f)
                return (new(-5.90f, -.28f, 4.27f), T("НАВЕРХ", "UPSTAIRS", "上楼"));
            if (p.x < -4.34f && p.z > 3.62f)
                return (new(-4.10f, -.21f, 4.24f), T("ПЛОЩАДКА", "LANDING", "楼梯平台"));
            if (p.x < -3.64f && (p.z < 1.31f || p.z > 1.69f))
                return (new(-4.10f, 1.23f, 1.50f), T("К ДВЕРИ", "DOOR", "楼梯门"));
            return (new(-2.27f, 1.26f, 1.51f), T("В ХОЛЛ", "LOBBY", "大厅"));
        }
    }
}
