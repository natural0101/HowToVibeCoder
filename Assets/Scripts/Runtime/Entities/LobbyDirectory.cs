using HowToVibeCoder.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HowToVibeCoder.Entities
{
    // One sign on the cabinet, another on the wall visible when leaving HR.
    public sealed class LobbyDirectory : OfficeDirectory<LobbyDirectory.Stop>
    {
        public enum Stop { None, Deposit, Wireless }

        internal static void Install(Scene scene)
        {
            foreach (var root in scene.GetRootGameObjects())
            {
                if (root.name != "Floor1_Props_And_Stations") continue;
                if (root.TryGetComponent<LobbyDirectory>(out _)) return;
                var directory = root.AddComponent<LobbyDirectory>();
                directory.Build();
                directory.Refresh();
                return;
            }
        }

        protected override Stop Destination()
        {
            var game = GameStateManager.Instance;
            if (!game || game.CurrentFloor != 1) return Stop.None;
            if (game.PocketFrogCount > 0 || game.InOutage) return Stop.Deposit;
            return game.WestUnlocked && !game.FreeWifiBaitActive && game.Onboarding <= OnboardingStep.ActivateBait
                ? Stop.Wireless : Stop.None;
        }

        private void Build()
        {
            _latin = Typeface(RuntimeModelLoader.LoadFontOrBuiltin("01_Unbounded.ttf"));
            var bay = transform.Find("f1_exchange_bay");
            if (bay)
            {
                // The GLB is installed facing the carpet. Its front in Unity is +Z.
                var label = Node(bay, "Exchange label", new Vector3(0, 1.89f, -.207f), 180);
                Letter(label, 0, .962f, .163f, Stop.Deposit, "БАГ-ТРЕКЕР", "BUG TRACKER", "漏洞追踪器");
                var price = Node(bay, "Price inlay", new Vector3(0, 1.67f, -.207f), 180);
                Letter(price, .099f, .677f, .122f, Stop.Deposit, "ЖАБЫЧ  $1", "BUG-FROG  $1", "漏洞蛙  $1");
            }
            var alcove = transform.Find("f1_coffee_alcove");
            if (!alcove) return;
            _shell = Finish(new Color32(41, 28, 21, 255), true);
            _trim = Finish(new Color32(201, 152, 81, 255), true);
            _ink = Finish(new Color32(32, 27, 21, 255), false);
            var board = Node(transform, "West aisle", alcove.localPosition + new Vector3(-2.31f, 2.32f, .041f), 180);
            Plate(board, Vector3.zero, 2.18f, .418f, .081f, _shell);
            Plate(board, Vector3.back * .042f, 2.144f, .383f, .009f, _trim);
            Plate(board, Vector3.back * .048f, 2.12f, .36f, .006f, _ink);
            var side = Face(board, 0, .052f);
            Letter(side, -.222f, 1.49f, .238f, Stop.Wireless, "ЯБЛОБУК", "WI-FI", "无线网络");
            Arrow(side, 1, Finish(Ivory, false), .761f);
        }
    }
}
