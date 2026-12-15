using HowToVibeCoder.Coop;
using HowToVibeCoder.Core;
using HowToVibeCoder.Entities;
using HowToVibeCoder.Soul;
using UnityEngine;

namespace HowToVibeCoder.Narrative
{
    // A guest can mark the destination and pass a teammate the candidate.
    // The marker is only a request. One real hire, by the host, pays the team.
    internal static class HireRelay
    {
        internal static bool Guest(GameStateManager game) =>
            game && game.CurrentFloor == 1 && GameSaveSystem.HostOwnsCheckpoint;

        private static bool CanPass(GameStateManager game)
        {
            var sync = CoopWorldSync.Instance;
            return !GameSaveSystem.DetachedGuest && sync && game.CarriedCoder is VibeCoderNPC hire &&
                sync.FindCoderByNetId(hire.NetId) == hire;
        }

        internal static string Goal(GameStateManager game)
        {
            if (GameSaveSystem.DetachedGuest)
                return LocalizationDB.T("Ведущий отключился.\nВернись в комнату или к своей смене.",
                    "Host disconnected.\nRejoin or load your own shift.", "房主已离线。\n请重连或载入个人班次。");
            if (!CanPass(game))
                return LocalizationDB.T("Ведущий пока не видит кодера.\nМожно отпустить его [F].",
                    "The host can’t see this coder yet.\nYou can let go [F].", "房主还看不到这名程序员。\n可以按 [F] 放下。");
            return game.WestUnlocked && InteractableStation.HasVacantDesk
                ? LocalizationDB.T("[E] Отметь стойку или свободный стол.\n[F] Пас ведущему. Он оформляет.",
                    "[E] Mark HR or a vacant desk.\n[F] Pass to the host to finish the hire.",
                    "按 [E] 标记人事前台或空工位。\n按 [F] 传给房主办理入职。")
                : LocalizationDB.T("[E] Отметь стойку Вероники.\n[F] Пас ведущему. Он оформляет.",
                    "[E] Mark Veronika’s counter.\n[F] Pass to the host to finish the hire.",
                    "按 [E] 标记维罗妮卡的柜台。\n按 [F] 传给房主办理入职。");
        }

        internal static string Prompt(GameStateManager game, bool hr)
        {
            if (!CanPass(game)) return LocalizationDB.T("[E] Кто оформляет?", "[E] Who handles hiring?", "[E] 谁来办理入职？");
            return hr
                ? LocalizationDB.T("[E] Отметить Веронику для команды", "[E] Mark Veronika for the team", "[E] 给队友标记维罗妮卡")
                : LocalizationDB.T("[E] Отметить свободный стол для команды", "[E] Mark this desk for the team", "[E] 给队友标记这个空工位");
        }

        internal static void Mark(GameStateManager game, Vector3 point, bool hr)
        {
            if (!CanPass(game))
            {
                game.RequestBanner(GameSaveSystem.DetachedGuest ? GameSaveSystem.DisconnectedHint : Goal(game), 3.8f);
                return;
            }
            var pager = SatirePointerAndRitual.Instance;
            if (!pager || !pager.isActiveAndEnabled)
            {
                game.RequestBanner(LocalizationDB.T(
                    "Пейджер молчит. Передай кодера ведущему [F].",
                    "Pager offline. Pass the coder to the host [F].",
                    "寻呼机离线。按 [F] 将程序员传给房主。"), 3f);
                return;
            }
            if (!pager.TryMarkHire(point, hr)) return;
            game.RequestBanner(!hr
                ? LocalizationDB.T("Кодер: А испытательный срок?\nПетрович: Пока летишь. [F] Пас ведущему",
                    "Coder: How long is probation?\nPetrovich: Until you land. [F] Pass to the host",
                    "程序员：试用期多长？\n彼得罗维奇：落地就结束。按 [F] 传给房主。")
                : game.PocketFrogCount > 0
                    ? LocalizationDB.T("Вероника: Кто за него поручится?\nПетрович: Жабыч. [F] Пас ведущему",
                        "Veronika: Any references?\nPetrovich: A bug-frog. [F] Pass to the host",
                        "维罗妮卡：谁给他做担保？\n彼得罗维奇：漏洞蛙。按 [F] 传给房主。")
                    : LocalizationDB.T("Вероника: Резюме с собой?\nПетрович: Я его целиком принёс. [F] Пас ведущему",
                        "Veronika: Did you bring his CV?\nPetrovich: I brought him. [F] Pass to the host",
                        "维罗妮卡：带简历了吗？\n彼得罗维奇：我把本人带来了。按 [F] 传给房主。"), 4.2f);
        }
    }
}
