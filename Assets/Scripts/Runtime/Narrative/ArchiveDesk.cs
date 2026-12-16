using HowToVibeCoder.Core;

namespace HowToVibeCoder.Narrative
{
    // The device can answer back. Its follow-up belongs to the conversation,
    // not to the clearance, checkpoint or the other player's interaction.
    internal static class ArchiveDesk
    {
        internal enum Question { None, Louder, Whisper, YourTurn }

        private static Question Subject(GameStateManager game) =>
            FactoryShare.HasCopy(game) ? Question.Louder :
            game && game.HasUsedTracker ? Question.Whisper : Question.YourTurn;

        internal static string MissingKey(int keys) => (keys & 3) switch
        {
            1 => LocalizationDB.T("Полиграф: Нужен второй ключ. Он у журнала №3, возле белых шкафов.",
                "Polygraph: Find key 2 by log 3, near the white cabinets.", "测谎仪：还缺 2 号密钥。去白色档案柜旁的 3 号日志台找。"),
            2 => LocalizationDB.T("Полиграф: Нужен первый ключ. Он за стойками аудита у Виктории.",
                "Polygraph: Find key 1 behind the audit stands by Viktoria.", "测谎仪：还缺 1 号密钥。去维多利亚旁的审计台后方找。"),
            _ => LocalizationDB.T("Полиграф: Нужны два ключа. Первый за стойками аудита у Виктории, второй у журнала №3.",
                "Polygraph: Two keys required. One behind the audit stands by Viktoria, one by log 3.",
                "测谎仪：需要两枚密钥。一枚在维多利亚旁的审计台后方，另一枚在 3 号日志台旁。")
        };

        internal static string Prompt(GameStateManager game, Question next) =>
            (Subject(game) == next ? next : Question.None) switch
            {
                Question.Louder => LocalizationDB.T("[E] А погромче можно?", "[E] A bit louder?", "[E] 能大声点吗？"),
                Question.Whisper => LocalizationDB.T("[E] Только шёпотом", "[E] Whisper it", "[E] 小点声"),
                Question.YourTurn => LocalizationDB.T("[E] Спросить полиграф в ответ", "[E] Ask the polygraph back", "[E] 反问测谎仪"),
                _ => LocalizationDB.T("[E] Проверить результат полиграфа", "[E] Check the polygraph result", "[E] 查看测谎结果")
            };

        internal static string Verify(GameStateManager game, ref Question next)
        {
            Question subject = Subject(game);
            bool reply = next == subject;
            next = reply ? Question.None : subject;
            if (reply)
                return subject switch
                {
                    Question.Louder => LocalizationDB.T(
                        "Полиграф: ПЕТРОВИЧ — СОВЛАДЕЛЕЦ ЗАВОДА!\nПетрович: Спасибо. В лифте тоже слышно.",
                        "Polygraph: PETROVICH CO-OWNS THE FACTORY!\nPetrovich: Thanks. Even the lift heard that.",
                        "测谎仪：彼得罗维奇是工厂的股东！\n彼得罗维奇：谢谢，电梯里都听见了。"),
                    Question.Whisper => LocalizationDB.T(
                        "Полиграф: Тихо. Он под столом.\nЖабыч: Ква.",
                        "Polygraph: Shh. He's under the desk.\nBug-frog: Croak.",
                        "测谎仪：嘘。他在桌子底下。\n漏洞蛙：呱。"),
                    _ => LocalizationDB.T(
                        "Петрович: А сам-то не нервничаешь?\nПолиграф: Нет.\nПолиграф: Ложь.",
                        "Petrovich: Are YOU nervous?\nPolygraph: No.\nPolygraph: Lie.",
                        "彼得罗维奇：那你紧张吗？\n测谎仪：不紧张。\n测谎仪：假话。")
                };

            return subject switch
            {
                Question.Louder => LocalizationDB.T(
                    "Петрович: Я совладелец завода.\nПолиграф: Правда. Личность подтверждена.",
                    "Petrovich: I co-own the factory.\nPolygraph: True. Identity confirmed.",
                    "彼得罗维奇：我是工厂的股东。\n测谎仪：真话。身份已确认。"),
                Question.Whisper => LocalizationDB.T(
                    "Полиграф: Петрович. Вас опознал жабыч.\nПетрович: Опять он меня сдал.",
                    "Polygraph: Petrovich. The bug-frog identified you.\nPetrovich: Ratted me out again.",
                    "测谎仪：彼得罗维奇。漏洞蛙认出了你。\n彼得罗维奇：它又把我给卖了。"),
                _ => LocalizationDB.T(
                    "Полиграф: Личность подтверждена. Нервничаете?\nПетрович: Нет.\nПолиграф: Ложь.",
                    "Polygraph: Identity confirmed. Nervous?\nPetrovich: No.\nPolygraph: Lie.",
                    "测谎仪：身份已确认。紧张吗？\n彼得罗维奇：不紧张。\n测谎仪：假话。")
            };
        }

        // HasCopy means the witnesses signed in HR, not that the player kept
        // the document. The recorded verdict determines who holds it now.
        internal static string Destination(GameStateManager game, int verdict, bool guest)
        {
            if (guest)
                return verdict == 1
                    ? LocalizationDB.T("Архив опечатан. Жди ведущего у северного выхода.",
                        "Archive sealed. Wait for the host at the north exit.", "档案已封存。在北出口等房主。")
                    : LocalizationDB.T("Архив у аудиторов. Жди ведущего у северного выхода.",
                        "Audit has the files. Wait for the host at the north exit.", "档案已交内审。在北出口等房主。");
            var floor = Floor4.Floor4Director.Instance;
            if (floor && floor.ExitPresentation && floor.ExitPresentation.isActiveAndEnabled &&
                floor.ExitPresentation.ExitObjective is string action) return action;
            if (FactoryShare.HasCopy(game))
                return verdict == 1
                    ? LocalizationDB.T("Выписка у тебя. Открой аварийный выход у северного лифта.",
                        "You kept your copy. Open the emergency exit by the north lift.", "证明由你保管。打开北侧电梯旁的紧急出口。")
                    : LocalizationDB.T("Выписка у аудиторов. Открой аварийный выход у северного лифта.",
                        "Audit has your copy. Open the emergency exit by the north lift.", "证明已交内审。打开北侧电梯旁的紧急出口。");
            return verdict == 1
                ? LocalizationDB.T("Ключи у Виктории. Открой аварийный выход у северного лифта.",
                    "Viktoria has the keys. Open the emergency exit by the north lift.", "钥匙已交给维多利亚。打开北侧电梯旁的紧急出口。")
                : LocalizationDB.T("Архив у аудиторов. Открой аварийный выход у северного лифта.",
                    "Audit has the files. Open the emergency exit by the north lift.", "档案已交内审。打开北侧电梯旁的紧急出口。");
        }

        internal static string Phone(GameStateManager game, int verdict)
        {
            // A clerk is appointed by the recording, not bought or counted
            // as a pocket frog. An empty pocket can also mean all three
            // witnesses stayed with Alice and only their prints came along.
            if (verdict == 1 && FactoryShare.HasCopy(game))
            {
                if (MeetingMinutes.HasClerk(game))
                    return LocalizationDB.T(
                        "Дежурный: Подпись секретаря есть?\nПетрович: Две. Зря вы ему две ручки дали.",
                        "Duty officer: Did your secretary sign?\nPetrovich: Twice. You gave him two pens.",
                        "值班员：秘书签字了吗？\n彼得罗维奇：签了两次。谁让你们给了他两支笔。");
                if (game.PocketFrogCount == 0)
                    return LocalizationDB.T(
                        "Дежурный: Жабыча тоже забрали?\nПетрович: Нет. Только отпечатки.",
                        "Duty officer: Did you take the frog too?\nPetrovich: No. Just the prints.",
                        "值班员：漏洞蛙也带走了吗？\n彼得罗维奇：没有。只带走了爪印。");
            }
            if (FactoryShare.HasCopy(game))
                return verdict == 1
                    ? LocalizationDB.T(
                        "Дежурный: Выписку в один карман. Жабыча в другой.\nПетрович: Поздно.",
                        "Duty officer: Your copy in one pocket. Frog in the other.\nPetrovich: Too late.",
                        "值班员：证明和蛙，分两个口袋装。\n彼得罗维奇：说晚了。")
                    : LocalizationDB.T(
                        "Дежурный: Аудит вызывает свидетелей.\nПетрович: По одному или всю банку?",
                        "Duty officer: Audit wants the witnesses.\nPetrovich: One at a time or the whole jar?",
                        "值班员：内审要传唤证人。\n彼得罗维奇：一个一个来，还是整罐端过去？");
            return verdict == 1
                ? LocalizationDB.T(
                    "Дежурный: Виктория ключи забрала. А вы печать не видели?\nПетрович: Только что мимо проскакала.",
                    "Duty officer: Viktoria took the keys. Seen the seal?\nPetrovich: Just hopped past.",
                    "值班员：维多利亚拿了钥匙。看见印章了吗？\n彼得罗维奇：刚蹦过去了。")
                : LocalizationDB.T(
                    "Дежурный: Вы тут жабыча забыли.\nПетрович: Он не со мной. Он даёт показания.",
                    "Duty officer: You left a bug-frog here.\nPetrovich: He's not with me. He's testifying.",
                    "值班员：你落下一只漏洞蛙。\n彼得罗维奇：他不是跟我来的。他在作证。");
        }

        internal static string Signature(GameStateManager game, bool seal, int? cappedCredit)
        {
            string note = FactoryShare.HasCopy(game) ? FactoryShare.Signed(seal)
                : seal ? LocalizationDB.T("Виктория: Архив опечатан. Ключи у меня.",
                    "Viktoria: Archive sealed. I have the keys.", "维多利亚：档案已封存。钥匙由我保管。")
                : LocalizationDB.T("Виктория: Архив у внутреннего аудита. Вот расписка.",
                    "Viktoria: Internal audit has the files. Here's your receipt.", "维多利亚：档案已交内审。这是回执。");
            return cappedCredit is int paid
                ? string.Format(LocalizationDB.T("Касса полна. Зачислено: ${0}.", "Wallet full. Credited: ${0}.", "钱包已满。已到账：${0}。"), paid) + "\n" + note
                : note;
        }
    }
}
