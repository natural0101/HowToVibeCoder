using System;
using HowToVibeCoder.Core;
using HowToVibeCoder.Floor2;

namespace HowToVibeCoder.Narrative
{
    internal static class FrogInterview
    {
        private const int Transcript = 1 << 16;
        private static readonly bool Enabled =
            Array.IndexOf(Environment.GetCommandLineArgs(), "-storyClassicInterview") < 0;

        private static bool Personal(GameStateManager game) => Enabled && game && game.CurrentFloor == 2 &&
            !GameSaveSystem.PersonalSlotProtected && !GameSaveSystem.IsLoadPending && !CampaignLiftTransition.IsActive;

        internal static bool Open => Personal(GameStateManager.Instance) && Floor2Director.Instance &&
            !Floor2Director.Instance.BossActive && !Floor2Director.Instance.InterviewVerified &&
            (Floor2Director.Instance.CompletedNodes & 4) == 0;

        internal static bool Recorded(GameStateManager game) =>
            Personal(game) && (game.StoryBeatsMask & Transcript) != 0;

        internal static string LampPrompt => GameStateManager.Instance.PocketFrogCount > 0
            ? LocalizationDB.T("[E] Вспышка с жабычем: 9 с на подпись удалёнщика",
                "[E] Flash with bug-frog: 9s to get a signature", "[E] 带漏洞蛙开闪光灯：有 9 秒请远程员工签字")
            : LocalizationDB.T("[E] Вспышка. Жабыч даст ещё 3 с на подпись",
                "[E] Flash: bring a bug-frog for 3 extra seconds", "[E] 开闪光灯：带上漏洞蛙可多争取 3 秒签字时间");

        // The extra time is the rest of the lamp's existing reveal, not a
        // second timer. A missed flash never calls this or opens a signature.
        internal static string Question(bool frog) => frog
            ? LocalizationDB.T("Удалёнщик: Стойте! А можно поближе жабыча?\nПодойди за подписью [E]. 9 с вместо 6.",
                "Remote worker: Wait! Can I see the bug-frog?\nGet close for a signature [E]. 9s instead of 6.",
                "远程员工：等等！能让我看看漏洞蛙吗？\n靠近后按 [E] 签字，时间从 6 秒延长至 9 秒。")
            : LocalizationDB.T("Удалёнщик: Я вообще-то на удалёнке!\nПодойди за подписью [E]. У тебя 6 с.",
                "Remote worker: I work remotely!\nGet close for a signature [E]. You have 6s.",
                "远程员工：我可是远程办公的！\n靠近后按 [E] 签字。你有 6 秒。");

        // Check the pocket again at E. The player can catch a frog, hand it
        // in or reload between the flash and the interview. Never consume it.
        internal static string Answer(GameStateManager game, int delivered)
        {
            if (game.PocketFrogCount > 0)
            {
                game.StoryBeatsMask |= Transcript;
                return LocalizationDB.T("Петрович: Собеседование ведёт жабыч.\nЯ тут камеру держу.",
                    "Petrovich: The bug-frog’s interviewing you.\nI’m just holding the camera.",
                    "彼得罗维奇：面试官是漏洞蛙。\n我只是帮它举着摄像头。");
            }
            if (delivered > 0)
                return LocalizationDB.T("Петрович: Ну как тебе наш жабыч в комиссии?\nУдалёнщик: А я-то думал, микрофон квакает.",
                    "Petrovich: How did you like the bug-frog on the panel?\nRemote worker: I thought that was my mic croaking.",
                    "彼得罗维奇：觉得我们那位漏洞蛙面试官怎么样？\n远程员工：我还以为是麦克风在呱呱叫。");
            return LocalizationDB.T("Петрович: Из офиса на удалёнке?\nУдалёнщик: Дома Wi-Fi платный.",
                "Petrovich: Working remotely from the office?\nRemote worker: Wi-Fi costs money at home.",
                "彼得罗维奇：在办公室远程上班？\n远程员工：家里的 Wi-Fi 要钱。");
        }

        internal static string Minutes => LocalizationDB.T(
            "Алиса: «Ква». И это весь созвон?\nПетрович: Жабыч воду убрал.",
            "Alice: “Ribbit.” That’s the whole call?\nPetrovich: The bug-frog cut the small talk.",
            "爱丽丝：“呱。”整场会议就这一个字？\n彼得罗维奇：漏洞蛙把水分都挤掉了。");

        internal static void Pay(GameStateManager game, int amount, string reason, string reply)
        {
            // Keep the existing earnings tag. The reply rides the same receipt;
            // it never sits behind an instruction to start the next scene.
            if (game.PayStyled(amount, reason)) game.QueueBanner(reply, 4.8f);
            else game.RequestBanner(reply + "  +$" + amount, 4.8f);
        }
    }
}
