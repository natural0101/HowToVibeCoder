using HowToVibeCoder.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HowToVibeCoder.Narrative
{
    public sealed class FloorOneShiftNote : MonoBehaviour, IInteractable
    {
        private bool _isPrintout;
        private bool _isChat;
        private bool _isLocker;
        private static FloorOneShiftNote _counter, _locker;
        internal static bool HasPair => _counter && _locker && _counter.isActiveAndEnabled && _locker.isActiveAndEnabled;

        internal static void Bind(Scene scene)
        {
            if (scene.name != "Floor1_Entropic") return;
            foreach (var root in scene.GetRootGameObjects())
            {
                if (root.name != "Floor1_Props_And_Stations") continue;

                // Attach to the repair placard itself: restoring the lift hides the note too.
                var notice = root.transform.Find("Floor1_GroundHallAndTechStairs/ServiceNotice");
                if (notice && notice.GetComponent<IInteractable>() == null)
                {
                    var face = notice.gameObject.AddComponent<BoxCollider>();
                    face.isTrigger = true;
                    face.center = new Vector3(0f, 0f, -0.02f);
                    // Give the narrow sign a little aim tolerance without covering the call panel below.
                    face.size = new Vector3(0.42f, 0.19f, 0.04f);
                    notice.gameObject.AddComponent<FloorOneShiftNote>();
                }

                var board = root.transform.Find("Floor1_GroundHallAndTechStairs/StairHallFinish/ShiftCorkboard");
                if (board && board.GetComponent<IInteractable>() == null)
                {
                    var face = board.gameObject.AddComponent<BoxCollider>();
                    face.isTrigger = true;
                    face.center = new Vector3(0, 0, .05f);
                    face.size = new Vector3(.99f, .66f, .06f);
                    board.gameObject.AddComponent<FloorOneShiftNote>()._isChat = true;
                }

                // The west copier already has a solid hitbox; don't change its collision.
                var copier = root.transform.Find("OfficeProps_347/Prop_182_XeroxPhotocopier");
                if (copier && copier.GetComponent<IInteractable>() == null)
                {
                    _counter = copier.gameObject.AddComponent<FloorOneShiftNote>();
                    _counter._isPrintout = true;
                }
                var cabinet = root.transform.Find("OfficeProps_347/Prop_81_FilingCabinet");
                if (TicketSeventeen.Enabled && cabinet && cabinet.GetComponent<IInteractable>() == null)
                {
                    var panel = new GameObject("Locker17");
                    panel.transform.SetParent(cabinet, false);
                    panel.transform.localPosition = new Vector3(.56f, 1.22f, 0);
                    var front = panel.AddComponent<BoxCollider>();
                    front.isTrigger = true;
                    front.size = new Vector3(.16f, .74f, 1.04f);
                    _locker = panel.AddComponent<FloorOneShiftNote>();
                    _locker._isLocker = true;
                }
                break;
            }
        }

        internal bool AtStation(bool cabinet) => cabinet ? _isLocker : _isPrintout;
        internal static FloorOneShiftNote Station(bool cabinet) => cabinet ? _locker : _counter;

        public bool CanInteract()
        {
            var state = GameStateManager.Instance;
            return state && state.CurrentScreen == GameScreen.Playing &&
                (!_isLocker || (TicketSeventeen.InOffice(state) && Player.PlayerFPSController.Instance &&
                 Player.PlayerFPSController.Instance.transform.position.z < transform.position.z));
        }

        public string GetPromptText() => (_isLocker || _isPrintout) && TicketSeventeen.InOffice(GameStateManager.Instance)
            ? TicketSeventeen.Prompt(GameStateManager.Instance, _isLocker)
            : _isChat
            ? LocalizationDB.T("[E] Прочитать переписку с Вероникой", "[E] Read messages from Veronika", "[E] 查看与维罗妮卡的聊天记录")
            : _isPrintout
            ? LocalizationDB.T("[E] Прочитать пометку на копии", "[E] Read the handwritten note", "[E] 阅读复印件上的批注")
            : TicketSeventeen.Enabled && GameStateManager.Instance && !GameStateManager.Instance.TriedLobbyLift
            ? LocalizationDB.T("[E] Прочитать приписку Вероники", "[E] Read Veronika’s note", "[E] 阅读维罗妮卡的留言")
            : TicketSeventeen.Enabled && GameStateManager.Instance && GameStateManager.Instance.LobbyCall &&
                GameStateManager.Instance.LobbyCall.AwaitingFirstResponse ? string.Empty
            : LocalizationDB.T("[E] Прочитать заявку № 17", "[E] Read ticket #17", "[E] 阅读 17 号维修工单");

        public void Interact(GameObject interactor)
        {
            if (!CanInteract()) return;
            if (_isChat)
            {
                GameStateManager.Instance.SetScreen(GameScreen.IntroComic);
                return;
            }
            if ((_isPrintout || _isLocker) && TicketSeventeen.InOffice(GameStateManager.Instance))
            {
                TicketSeventeen.Use(GameStateManager.Instance, _isLocker);
                return;
            }
            if (!_isPrintout && !_isLocker && TicketSeventeen.Enabled)
            {
                var game = GameStateManager.Instance;
                if (TicketSeventeen.CanReadCarbon(game))
                {
                    TicketSeventeen.Diary(game);
                    return;
                }
                if (!game.TriedLobbyLift || (game.LobbyCall && game.LobbyCall.AwaitingFirstResponse))
                {
                    if (!game.TriedLobbyLift)
                        game.RequestBanner(LocalizationDB.T(
                            "Вероника: Петрович, бот говорит, что всё исправил.\nПроверь кнопку под запиской [E].",
                            "Veronika: Petrovich, the bot says it’s fixed.\nTry the button below the note [E].",
                            "维罗妮卡：彼得罗维奇，机器人说修好了。\n按便条下方的按钮试试 [E]。"), 5f);
                    return;
                }
            }
            string text = _isPrintout
                ? LocalizationDB.T(
                    "Шесть копий заявки № 17. На верхней от руки:\n«В 97-м механика вызывали по пейджеру. В 2026-м его тоже печатать? Вероника»",
                    "Six copies of ticket #17. Scrawled on top:\n“In ’97 you paged a mechanic. In 2026 do I have to print one? Veronika”",
                    "出纸盘里有六份17号工单。最上面那张手写着：\n“97年叫维修工靠呼机。2026年还得把维修工也打印出来？维罗妮卡”")
                : LocalizationDB.T(
                    "Заявка № 17\n08:42 — лифт встал. 08:43 — бот: «Исправлено».\n«В облаке, может, и ездит. Здесь — по лестнице. В.»",
                    "Ticket #17\n08:42: Lift stopped. 08:43: Bot says “Fixed.”\n“Maybe it runs in the cloud. Down here, take the stairs. V.”",
                    "17号工单\n08:42：电梯停运。08:43：机器人回复“已修复”。\n“云端那台也许能坐。这儿请走楼梯。维。”");
            GameStateManager.Instance.RequestBanner(text, 7f);
        }
    }
}
