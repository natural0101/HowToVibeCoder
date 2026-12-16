using HowToVibeCoder.Core;
using HowToVibeCoder.Player;
using UnityEngine;
using static HowToVibeCoder.Core.LocalizationDB;
using Stop = HowToVibeCoder.Floor4.SecurityDirectory.Stop;

namespace HowToVibeCoder.Floor4
{
    // One route for the HUD, signs and pocket file. A recommendation, never
    // an interaction lock: old saves and partners can arrive in any order.
    internal static class AuditFile
    {
        internal static readonly bool Enabled = !System.Array.Exists(System.Environment.GetCommandLineArgs(),
            value => string.Equals(value, "-storyClassicCase", System.StringComparison.OrdinalIgnoreCase));
        private static readonly bool Glass = Enabled && !System.Array.Exists(System.Environment.GetCommandLineArgs(),
            value => string.Equals(value, "-storyPlainFile", System.StringComparison.OrdinalIgnoreCase));

        internal static bool CanCompare(Floor4Director d) => Glass && d && (d.AuditMask & 6) == 6;

        internal static bool HandlingPaper(GameStateManager game) =>
            CanCompare(Floor4Director.Instance) && Reading(game);

        internal static Stop Next(Floor4Director d)
        {
            bool first = !d.IdentityVerified && (d.KeyMask & 1) == 0;
            bool second = !d.IdentityVerified && (d.KeyMask & 2) == 0;
            if (!d.Briefed && !d.LeaksSealed && !d.IdentityVerified && d.AuditMask == 0 && d.KeyMask == 0)
                return Stop.Reception;
            // Keep the trip to the cabinets and the trip to reception together.
            if (second && (d.AuditMask & 4) != 0) return Stop.Key2;
            if (first && d.AuditMask == 0 && d.KeyMask == 0) return Stop.Key1;
            if (!d.LeaksSealed && d.AuditMask != 7) return SecurityDirectory.NextLog(d.AuditMask);
            if (second) return Stop.Key2;
            if (first) return Stop.Key1;
            if (!d.LeaksSealed) return Stop.Compare;
            return !d.IdentityVerified ? Stop.Polygraph : SecurityDirectory.NextNode(d.LaserMask);
        }

        // On the regular eastbound trip, sign off the two corridor stops on
        // the way there. Don't send a partner already in that wing back out.
        internal static Stop Guided(Floor4Director d)
        {
            var player = PlayerFPSController.Instance;
            return ViaHall(d, player ? player.transform.position.x : 0f);
        }

        internal static Stop ViaHall(Floor4Director d, float x)
        {
            var next = Next(d);
            if (x >= 7f || next is not (Stop.Key2 or Stop.Log2 or Stop.Log3)) return next;
            if ((d.LaserMask & 1) == 0) return Stop.Node1;
            return (d.LaserMask & 2) == 0 ? Stop.Node2 : next;
        }

        internal static bool Offered(Floor4Director d) =>
            Enabled && d && !d.Finished && !d.HasHostReport && !d.BossActive && !(d.Boss && d.Boss.Defeated) &&
            (d.Briefed || d.AuditMask != 0 || d.KeyMask != 0 || d.IdentityVerified || d.LeaksSealed);

        // Check the same local input in Update and LateUpdate. A remote
        // teammate can still submit a finding while we read our own folder.
        internal static bool Reading(GameStateManager game)
        {
            if (!game || game.CurrentFloor != 4 || game.CurrentScreen != GameScreen.Playing ||
                !Offered(Floor4Director.Instance) || GameSaveSystem.IsLoadPending || CampaignLiftTransition.IsActive ||
                GameSaveSystem.DetachedGuest || !GameInput.GetKey(KeyCode.N)) return false;
            var player = PlayerFPSController.Instance;
            return player && !player.IsDowned && !player.CarriedPartner;
        }

        internal static string Heading => T("ЭТАЖ 4     УЛИКИ: ЗАЖМИ N", "FLOOR 4     HOLD N: FILE", "第 4 层     按住 N 查看证据");

        internal static string Objective(Stop next) => next switch
        {
            Stop.Reception => T("От лифта направо, в бюро допуска.\nПоговори с Викторией [E].",
                "Right from the lift to reception.\nTalk to Viktoria [E].", "出电梯后向右走到接待处。\n和维多利亚交谈 [E]。"),
            Stop.Key1 => T("За двумя стойками у Виктории\nзабери биоключ 1 [E].",
                "Take key 1 behind the two stands\nby Viktoria [E].", "在维多利亚旁的两个审计台后方\n取走 1 号密钥 [E]。"),
            Stop.Log1 => T("Журнал 1 за стеклянной комнатой\nс полиграфом. Забери лист [E].",
                "Log 1 is past the glass polygraph\nroom. Take the sheet [E].", "日志 1 在玻璃测谎室后面。\n取走记录单 [E]。"),
            Stop.Node1 => T("В коридоре у входа в бюро\nотключи узел 1 [E].",
                "Disable node 1 [E] in the hall\nby the reception entrance.", "到接待处入口旁的走廊，\n关闭 1 号节点 [E]。"),
            Stop.Node2 => T("В коридоре напротив бюро\nотключи узел 2 [E].",
                "Disable node 2 in the hall\nopposite reception [E].", "在接待处正对面的走廊上\n关闭 2 号节点 [E]。"),
            Stop.Log2 => T("В восточном крыле между столами\nзабери лист 2 [E].",
                "Log 2 is between the desks\nin the east wing. Take sheet 2 [E].", "到东翼的办公桌之间\n取走 2 号记录单 [E]。"),
            Stop.Log3 => T("Журнал 3 у белых шкафов, рядом\nс лестницей. Возьми лист [E].",
                "Log 3 is by the white cabinets\nnear the stairs. Take the sheet [E].", "日志 3 在楼梯旁的白色档案柜边。\n取走记录单 [E]。"),
            Stop.Key2 => T("У журнала 3, рядом с лестницей,\nзабери биоключ 2 [E].",
                "Take key 2 beside log 3,\nnear the stairs [E].", "在楼梯旁的 3 号日志台边\n取走 2 号密钥 [E]。"),
            Stop.Compare => T("Сверь время в записях [N].\nУ Виктории выбери версию [E].",
                "Compare times in the file [N].\nPick a finding by Viktoria [E].", "对照记录里的时间 [N]。\n在维多利亚旁选择结论 [E]。"),
            Stop.Polygraph => T("В стеклянной комнате вставь оба\nключа в полиграф у двери [E].",
                "In the glass room, fit both keys\nin the polygraph by the door [E].", "到玻璃房，把两枚密钥插入\n门边的测谎仪 [E]。"),
            _ => ""
        };

        internal static string Brief => T(
            "Виктория: В обед кто-то вынес копию ведомости. По журналу — жабыч.\nПетрович: А в чём он её унёс?",
            "Viktoria: Someone took a copy of the payroll at lunch. The log says it was the frog.\nPetrovich: What did he carry it in?",
            "维多利亚：午饭时有人拿走了工资表副本。记录显示是蛙。\n彼得罗维奇：它拿什么装的？");

        internal static string Caption(int n) => n switch
        {
            0 => T("01   СЕЙФ", "01   SAFE", "01   保险柜"),
            1 => T("02   БУФЕТ", "02   CANTEEN", "02   食堂"),
            _ => T("03   АРХИВ", "03   ARCHIVE", "03   档案室")
        };

        internal static string Stamp(int n) => n == 0 ? "11:55 — 12:05" : "12:00:04";

        internal static string Note(int n) => n switch
        {
            0 => T("Пломба цела. Все 18 личных ключей в сейфе. За эти десять минут сейф не открывали.",
                "Seal intact. All 18 personal keys inside. The safe stayed shut for the full ten minutes.",
                "封条完好。\n18把个人密钥全在柜内。\n这十分钟内无人开柜。"),
            1 => T("Сервисный токен КВА-06. Выдан разовый код. Получен один обед. Вместо подписи — мокрая лапа.",
                "Service token KVA-06. One-time code issued. One lunch collected. Signed with a wet paw.",
                "服务令牌：KVA-06\n已发一次性码。领取午餐一份。\n签名处留下湿爪印。"),
            _ when Glass => T("Токен КВА-06. Новый код не выдавали. Получена копия ведомости. Вместо подписи — след лапы.",
                "Token KVA-06. No new code issued. Payroll copy collected. A paw print instead of a signature.",
                "令牌：KVA-06\n未发新码。领取工资表副本。\n签名处留下爪印。"),
            _ => T("Токен КВА-06. Новый код не выдавали. Получена копия ведомости. Вместо подписи — тот же след.",
                "Token KVA-06. No new code issued. Payroll copy collected. The very same paw print.",
                "令牌：KVA-06\n未发新码。领取工资表副本。\n签名处是完全相同的爪印。")
        };

        internal static string Glimpse(int n) => n switch
        {
            0 => T("11:55 — 12:05. Все личные ключи в сейфе. Пломба цела.",
                "11:55 — 12:05. All personal keys in the safe. Seal intact.", "11:55 — 12:05。个人密钥都在保险柜里，封条完好。"),
            1 => T("12:00:04. Буфет. КВА-06. Разовый код выдан.\nБуфетчица: Печать у него мокрая.",
                "12:00:04. Canteen. KVA-06. Code issued.\nLunch lady: He left a wet paw print.", "12:00:04。食堂。KVA-06。已发一次性码。\n食堂阿姨：它的爪印是湿的。"),
            _ => T("12:00:04. Архив. КВА-06. Копия ведомости выдана.\nНового кода нет. Зато есть отпечаток лапы.",
                "12:00:04. Archive. KVA-06. Payroll copy issued.\nNo new code. Just a paw print.", "12:00:04。档案室。KVA-06。已领取工资表副本。\n没有新码，只有爪印。")
        };

        internal static string Finding(bool correct) => correct
            ? T("Виктория: Две выдачи в одну секунду. Токен отозвала. Жабыч чист.\nПетрович: А обед оставьте.",
                "Viktoria: Two pickups in one second. Token revoked. The frog is cleared.\nPetrovich: Let him keep the lunch.",
                "维多利亚：同一秒内领了两次。令牌已注销。蛙是清白的。\n彼得罗维奇：午饭给它留着吧。")
            : T("Виктория: Сейф опечатан. Какая кража?\nСверь время и номер токена в буфете и архиве [N].",
                "Viktoria: How could anyone steal a key from a sealed safe?\nCompare times and token IDs at the canteen and archive [N].",
                "维多利亚：封条都没动，怎么偷密钥？\n对照食堂和档案室的时间与令牌编号 [N]。");

        internal static string Missing => T("Собери три листа. Зажми N, чтобы сверить записи.",
            "Collect all three sheets. Hold N to compare them.", "收集三份记录单。按住 N 对照记录。");

        internal static string Instruction(Floor4Director d) => d.LeaksSealed
            ? T("Токен отозван. Жабыч оправдан.", "Token revoked. Frog cleared.", "令牌已注销。蛙是清白的。")
            : d.AuditMask == 7 && !d.IdentityVerified && (d.KeyMask & 2) == 0
                ? T("Сверь время и номера. Забери биоключ 2 у журнала 3, рядом с лестницей.",
                    "Compare times and numbers. Take key 2 beside log 3, near the stairs.",
                    "对照时间和编号。在楼梯旁的 3 号日志台边取走 2 号密钥。")
            : d.AuditMask == 7 && !d.IdentityVerified && (d.KeyMask & 1) == 0
                ? T("Сверь время и номера. За стойками у Виктории остался биоключ 1.",
                    "Compare the times and numbers. Key 1 is behind the stands by Viktoria.",
                    "对照时间和编号。1 号密钥还在维多利亚旁的审计台后方。")
            : d.AuditMask == 7
                ? T("Личные ключи или сервисный токен? Сверь время и номера. Ответ оставь у Виктории.",
                    "Personal keys or service token? Match the times and numbers. File your answer by Viktoria.",
                    "个人密钥还是服务令牌？对照时间和编号，在维多利亚旁提交答案。")
                : T("Как вынесли копию ведомости, пока жабыч обедал? Собери три листа.",
                    "How did a payroll copy get out while the frog had lunch? Collect all three sheets.",
                    "蛙吃午饭时，工资表副本是怎么被拿走的？收集三份记录单。");
    }
}
