using HowToVibeCoder.Coop;
using HowToVibeCoder.Core;
using HowToVibeCoder.Player;
using UnityEngine;
using static HowToVibeCoder.Core.LocalizationDB;

namespace HowToVibeCoder.Floor3
{
    internal static class BatchNotes
    {
        internal static readonly bool Enabled = !System.Array.Exists(System.Environment.GetCommandLineArgs(),
            value => string.Equals(value, "-storyClassicPower", System.StringComparison.OrdinalIgnoreCase));

        // Old solo saves keep a one-press panel. They still need a guide
        // to that panel, then to cooling, the exchange and the start desk.
        internal static bool Guided(Floor3Director d) =>
            Enabled && d && d.HasMeter && !d.HasTeamTasks &&
            !GameSaveSystem.PersonalSlotProtected && (!LanCoopSession.Instance || !LanCoopSession.Instance.IsCoopActive);

        internal static bool Local(Floor3Director d) => Guided(d) && !d.LegacyPanel;

        internal static bool Available(Floor3Director d) =>
            Local(d) && !d.Finished && !d.BossActive && !(d.Boss && d.Boss.Defeated) && d.Verdict == 0 &&
            !GameSaveSystem.IsLoadPending && !CampaignLiftTransition.IsActive && !d.PowerOnline;

        internal static bool Offered(Floor3Director d) => Available(d) && (d.FuseMask & 7) != 0;

        internal static bool Reading(GameStateManager game)
        {
            if (!game || game.CurrentFloor != 3 || game.CurrentScreen != GameScreen.Playing ||
                !Enabled || !GameInput.GetKey(KeyCode.N) || !Offered(Floor3Director.Instance)) return false;
            var player = PlayerFPSController.Instance;
            return player && !player.IsDowned && !player.CarriedPartner;
        }

        internal static string Heading => T("ЭТАЖ 3    ЧЕКИ    [N]", "FLOOR 3    SLIPS    [N]", "第 3 层    小票    [N]");

        internal static string Cabinet(int circuit) =>
            T("[E] Вынуть предохранитель ", "[E] Take fuse ", "[E] 取出保险丝 ") +
            NightBatch.Letter(NightBatch.Circuit(circuit)) + T(" и чек", " and slip", " 和小票");

        internal static string Found(int circuit) =>
            T("Предохранитель ", "Fuse ", "保险丝 ") + NightBatch.Letter(NightBatch.Circuit(circuit)) +
            T(" и чек [N]", " and slip [N]", " 和小票 [N]");

        internal static string Destination(NightBatch batch) => !batch.Ready
            ? string.Format(T("3/3. Щит «ПИТАНИЕ» у серверной.\nВставь {0} в жёлтое гнездо [E].",
                "3/3. POWER outside the server room.\nFit {0} in the yellow slot [E].",
                "3/3。机房门口的配电箱。\n按 [E] 把 {0} 插入黄色槽口。"), NightBatch.Letter(batch.Seated))
            : T("ПИН по чекам: зажми N.\nКрути [E]. «ПРОВЕРКА» внизу [E].",
                "POWER PIN: hold N for slips.\nTurn [E]. Press CHECK below [E].",
                "配电箱密码：按住 N 查看小票。\n按 [E] 转动，再按下方确认键 [E]。");

        internal static string Prompt(NightBatch batch, int slot)
        {
            if (!batch.Ready)
            {
                if (slot != batch.Seated)
                    return T("[E] Где гнездо ", "[E] Where is slot ", "[E] 哪个是槽口 ") +
                        NightBatch.Letter(batch.Seated) + T("?", "?", "？");
                return T("[E] Вставить предохранитель ", "[E] Insert fuse ", "[E] 装入保险丝 ") + NightBatch.Letter(slot);
            }
            if (slot == 3) return T("[E] Проверить ПИН и включить питание", "[E] Check PIN and restore power", "[E] 确认密码并恢复供电");
            int value = batch.Dial(slot);
            return T("[E] Повернуть ", "[E] Turn ", "[E] 转动 ") + NightBatch.Letter(slot) + "     " +
                value + " → " + ((value + 1) % 6) + T("     Чеки [N]", "     Slips [N]", "     小票 [N]");
        }

        internal static string Next(NightBatch batch) => batch.Ready
            ? T("Кристина: Теперь ПИН. По цифре на стойку. Чеки у тебя [N].",
                "Kristina: Now the PIN. One digit per rack. Check your slips [N].",
                "克里斯蒂娜：现在输入密码，每个机架一位。按住 [N] 查看小票。")
            : T("Следующее гнездо: ", "Next socket: ", "下一个槽口：") + NightBatch.Letter(batch.Seated) +
                (batch.Seated == 0 ? T(" слева.", " on the left.", "，在左边。") :
                batch.Seated == 1 ? T(" посередине.", " in the middle.", "，在中间。") :
                T(" справа.", " on the right.", "，在右边。"));

        internal static string Error(NightBatch batch)
        {
            int pair = batch.Mismatch;
            if (pair < 0) return "";
            return string.Format(T("По чеку {0} = {1}, у тебя в сумме {2}.\n{3}",
                "Slip: {0} = {1}. Your dials add up to {2}.\n{3}", "小票 {0} = {1}，当前合计为 {2}。\n{3}"),
                NightBatch.Pair(pair), batch.Total(pair), batch.Entered(pair),
                batch.Tries > 1 ? T("Зажми N: Кристина оставила подсказку.", "Hold N for Kristina’s tip.", "按住 N 查看克里斯蒂娜的提示。") :
                T("Цифры на месте. Поправь и проверь ещё раз [E].", "Digits kept. Adjust and try CHECK again [E].", "数字已保留。调整后再对准确认键按 [E]。"));
        }

        internal static string Story(int slip) => slip switch
        {
            0 => T("Попросили ИИ сэкономить на бумаге. Теперь на две стойки один чек.",
                "We asked the AI to save paper. Now we get one slip for two racks.",
                "让 AI 省点纸，结果两个机架共用一张小票。"),
            1 => T("Чек продублировали на почту. Письмо пришло в виде фотографии принтера.",
                "They emailed a copy. It was a photo of the printer.",
                "让它发一份电子版，收到了一张打印机的照片。"),
            _ => T("Жабыч уснул на кнопке «Собрать ещё раз». Утром пришёл за ночными.",
                "A bug-frog fell asleep on “Build again”. This morning it asked for night pay.",
                "漏洞蛙趴在“重新构建”键上睡着了。早上醒来就来领夜班费。")
        };

        internal static string Missing(int slip) => slip switch
        {
            0 => T("Ищи шкаф A между столами трейдеров.", "Cabinet A is between trading desks.", "A 柜在交易员的桌子之间。"),
            1 => T("Шкаф B за последним рядом, у кофейного автомата.", "Cabinet B is past the last row, near the coffee machine.", "B 柜在最后一排后面，靠近咖啡机。"),
            _ => T("Шкаф C в серверной. Вход напротив щита питания.", "Cabinet C is in the server room. Enter across from the power panel.", "C 柜在机房里，入口正对配电箱。")
        };

        internal static string Tip(NightBatch batch, int mask)
        {
            if ((mask & 7) != 7)
                return T("Собери три предохранителя вместе с чеками. Каждый чек показывает сумму за ДВЕ стойки.",
                    "Collect the three fuses with their slips. Each slip shows the total for TWO racks.",
                    "收集三枚保险丝和小票。每张小票都记录了两个机架的总数。");
            if (!batch.Ready) return Next(batch) + T(" Отпусти N, наведи на гнездо и нажми [E].", " Release N, aim at the socket and press [E].", " 松开 N，对准槽口按 [E]。");
            if (batch.Tries < 2)
                return T("Каждая стойка попала в два чека. Отпусти N, наведи на цифру и крути [E]. После 5 снова 0.\nКогда все суммы сойдутся, наведи на «ПРОВЕРКА» под гнёздами и нажми [E].",
                    "Each rack appears twice. Release N, aim at a dial and turn it with [E]. After 5 it rolls back to 0.\nWhen all three sums match, aim at CHECK below the sockets and press [E].",
                    "每个机架出现在两张小票上。松开 N，瞄准数字按 [E] 更改，5 之后回到 0。\n三个和都相符后，对准槽口下方的确认键按 [E]。");
            return T("Кристина: Сложи числа на трёх чеках и раздели на два. Получишь число всех сборок.\nТеперь вычти из него B + C. Останется A. Остальные цифры найди так же.",
                "Kristina: Add the three slip totals and halve the sum. That’s the number of builds overall.\nSubtract B + C from that to get A. Find the other digits the same way.",
                "克里斯蒂娜：把三张小票的数加起来除以二，就是全部构建次数。\n再减去 B + C，剩下的就是 A。其余数字也一样算。");
        }
    }
}
