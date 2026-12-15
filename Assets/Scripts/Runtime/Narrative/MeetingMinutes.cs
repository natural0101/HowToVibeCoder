using System;
using HowToVibeCoder.Core;

namespace HowToVibeCoder.Narrative
{
    // One of the three witnesses keeps the minutes. No extra inventory item:
    // the frogs are already in the intake tray when Max ends the retro.
    internal static class MeetingMinutes
    {
        // StoryBeatsMask: 0–11 introduction and Long, 12 factory copy.
        // 0 = no surviving minutes (including older saves on floors 3–4).
        private const int Shift = 13;
        private const int Mask = 3 << Shift;
        internal static readonly bool ReplayEnabled =
            Array.IndexOf(Environment.GetCommandLineArgs(), "-storyClassicQuotes") < 0;

        internal static void Remember(GameStateManager game, int choice)
        {
            if (!game || game.CurrentFloor != 2 || GameSaveSystem.HostOwnsCheckpoint) return;
            int value = choice is 1 or 2 ? choice : 0;
            game.StoryBeatsMask = (game.StoryBeatsMask & ~Mask) | (value << Shift);
        }

        // Both packet formats can replace the wallet in a running local game.
        // Neither carries the F2 minutes or the F3 notebook. Never let a later
        // change of host resurrect those private choices in the received world.
        internal static void ReceivedWorld(GameStateManager game)
        {
            game.Offers.Clear();
            game.StoryBeatsMask &= ~Mask;
            if (game.CurrentFloor == 2 && Floor2.Floor2Director.Instance)
            {
                var office = Floor2.Floor2Director.Instance;
                office.SharedReport = true;
                office.Verdict = 0;
                office.Finished = false;
            }
            if (game.CurrentFloor == 3 && Floor3.Floor3Director.Instance)
                Floor3.Floor3Director.Instance.DiscardLocalQuote();
        }

        internal static int Decision(int story) => (story & Mask) >> Shift;
        internal static bool HasClerk(GameStateManager game) =>
            ReplayEnabled && game && Decision(game.StoryBeatsMask) == 2 && !GameSaveSystem.HostOwnsCheckpoint;

        internal static string HostHint => GameSaveSystem.DetachedGuest
            ? GameSaveSystem.DisconnectedHint
            : LocalizationDB.T("Акт подписывает ведущий. Встречайтесь у северного лифта.",
                "The host signs the report. Meet at the north lift.", "由房主签署报告。请到北侧电梯集合。");

        internal static string Objective => ReplayEnabled
            ? LocalizationDB.T("Выбери акт у лифта [E].\nСозвоны можно отменить.\nС записью жабыч запомнит курс.",
                "Choose by the lift [E].\nCancel the calls or record\nto let a frog save a rate on Floor 3.",
                "在电梯旁选择报告 [E]。\n可取消会议，保留录音\n则有漏洞蛙帮你记行情。")
            : LocalizationDB.T("У лифта выбери акт [E]: отменить созвоны или передать запись совету.",
                "At the lift [E], cancel calls or send the recording to the board.",
                "到电梯旁选择报告 [E]：取消会议或将录音交给董事会。");

        internal static string SharedOffer(bool cancel)
        {
            string action = cancel
                ? LocalizationDB.T("[E] Отменить созвоны", "[E] Cancel the calls", "[E] 取消会议")
                : ReplayEnabled
                    ? LocalizationDB.T("[E] Передать запись и взять жабыча-секретаря",
                        "[E] Send the recording and take the frog clerk", "[E] 提交录音，带上漏洞蛙秘书")
                    : LocalizationDB.T("[E] Передать запись совету", "[E] Send the recording to the board", "[E] 把录音交给董事会");
            return action + LocalizationDB.T("\nОбщая касса. Подпись без доплаты.",
                "\nShared wallet. No extra pay for signing.", "\n共享钱包，签字不另付报酬。");
        }

        internal static string Offer(bool cancel, int immediate, int recording)
        {
            string first = string.Format(LocalizationDB.T("Отмена созвонов (+${0})",
                "Cancel calls (+${0})", "取消会议（+${0}）"), immediate);
            string second = string.Format(ReplayEnabled
                ? LocalizationDB.T("Запись совету (+${0} и жабыч-секретарь)",
                    "Keep recording (+${0} and a bug-frog clerk)",
                    "保留录音（+${0}，漏洞蛙当秘书）")
                : LocalizationDB.T("Запись совету (+${0})", "Keep recording (+${0})", "录音交董事会（+${0}）"), recording);
            string other = LocalizationDB.T("\nДругая стойка: ", "\nOther desk: ", "\n另一个柜台：");
            return "[E] " + (cancel ? first : second) + other + (cancel ? second : first).ToLowerInvariant();
        }

        internal static void Signed(GameStateManager game, bool cancelled, bool capped)
        {
            void Reply(string line, float duration)
            {
                if (capped) game.QueueBanner(line, duration);
                else game.RequestBanner(line, duration);
            }

            if (cancelled)
                Reply(LocalizationDB.T(
                    "Алиса: Петрович, вы им пятницу вернули!\nПетрович: А что, её тоже продали?",
                    "Alice: Petrovich, you gave them Friday back!\nPetrovich: What, they sold that too?",
                    "爱丽丝：彼得罗维奇，你把周五还给大家了！\n彼得罗维奇：怎么，连周五也卖了？"), 5.2f);
            else if (HasClerk(game))
            {
                Reply(LocalizationDB.T(
                    "Алиса: Запись отправила совету. Секретаря забирайте.\nПетрович: А зачем жабычу две ручки?",
                    "Alice: The board got the recording. Take your secretary.\nPetrovich: Why does a frog need two pens?",
                    "爱丽丝：录音发给董事会了。带上你的秘书吧。\n彼得罗维奇：漏洞蛙要两支笔干吗？"), 5.2f);
                game.QueueBanner(LocalizationDB.T(
                    "Алиса: Он обеими лапами пишет. На третьем этаже попросите его записать курс.",
                    "Alice: He writes with both feet. Ask him to jot down a rate on Floor 3.",
                    "爱丽丝：它两只爪子都能写。到了三楼，叫它帮你记下汇率。"), 4.5f);
            }
            else Reply(ReadBack(false), 5f);
        }

        internal static string ReadBack(bool cancelled) => cancelled
            ? LocalizationDB.T("Макс: Давайте коротко созвонимся насчёт отмены.\nАлиса: Письмом, Макс.",
                "Max: Quick call about cancelling the calls?\nAlice: Email, Max.",
                "麦克斯：开个短会，聊聊取消开会的事？\n爱丽丝：发邮件，麦克斯。")
            : LocalizationDB.T("Запись для совета. Макс: 40 минут. Остальные без звука.\nПетрович: А кто квакал-то?",
                "Board recording. Max spoke for 40 minutes. Everyone else was muted.\nPetrovich: Who croaked, then?",
                "董事会录音。麦克斯发言四十分钟。其他人全程静音。\n彼得罗维奇：那是谁在呱呱叫？");
    }
}
