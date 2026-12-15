using HowToVibeCoder.Core;
using HowToVibeCoder.Entities;

namespace HowToVibeCoder.Narrative
{
    internal static class HiringNotice
    {
        // Bit 15 follows the F2 minutes. A Continue between the first signal
        // and the first chair keeps the setup, but does not publish it again.
        private const int Posted = 1 << 15;

        internal static bool TryPost(GameStateManager game)
        {
            if (game.CurrentFloor != 1 || GameSaveSystem.PersonalSlotProtected ||
                game.CarriedCoder || game.SeatedCodersCount != 0 || game.TotalCodersSoldToHr != 0 ||
                (game.StoryBeatsMask & Posted) != 0) return false;
            var office = VibeCoderManager.Instance;
            if (!office || office.ActiveCoders.Count != 0) return false;
            return game.TryTriggerStoryBeat(Posted, LocalizationDB.T(
                "Петрович: Вакансия. «Бесплатный Wi-Fi».\nНа отклик даю 35 секунд.",
                "Petrovich: Job opening. “Free Wi-Fi.”\nYou have 35 seconds to apply.",
                "彼得罗维奇：招聘广告：“免费 Wi-Fi”。\n给你们 35 秒投简历。"), 4.2f, queue: true);
        }

        // Only a hand-delivered applicant. An unrelated NPC or a drone
        // filling the first desk must not answer an ad they never saw.
        internal static void AtDesk(GameStateManager game, VibeCoderNPC hire)
        {
            if (game.CurrentFloor != 1 || GameSaveSystem.PersonalSlotProtected ||
                (game.StoryBeatsMask & Posted) == 0 || game.SeatedCodersCount != 1 ||
                game.TotalCodersSoldToHr != 0) return;
            var office = VibeCoderManager.Instance;
            if (!office) return;
            // Update retires the seated hire on the next population tick.
            var applicants = office.ActiveCoders;
            for (int i = 0; i < applicants.Count; ++i)
            {
                if (applicants[i] != hire) continue;
                game.QueueBanner(LocalizationDB.T(
                    "Кодер: А где написано, что тут работать?\nПетрович: В имя сети не влезло.",
                    "Coder: Where did it say I had to work?\nPetrovich: Wouldn’t fit in the network name.",
                    "程序员：哪儿写了还得上班？\n彼得罗维奇：Wi-Fi 名字太短，写不下。"), 4.6f);
                return;
            }
        }
    }
}
