using HowToVibeCoder.Coop;
using HowToVibeCoder.Core;
using HowToVibeCoder.Player;
using UnityEngine;
using static HowToVibeCoder.Core.LocalizationDB;

namespace HowToVibeCoder.Floor2
{
    internal static class RetroNotes
    {
        internal static readonly bool Enabled = !System.Array.Exists(System.Environment.GetCommandLineArgs(),
            value => string.Equals(value, "-storyClassicAgenda", System.StringComparison.OrdinalIgnoreCase));

        private static readonly bool MinutesEnabled = !System.Array.Exists(System.Environment.GetCommandLineArgs(),
            value => string.Equals(value, "-storyStandardRetro", System.StringComparison.OrdinalIgnoreCase));

        private static bool Personal(Floor2Director d) =>
            Enabled && d && !d.SharedReport && !GameSaveSystem.PersonalSlotProtected;

        // Preserve the host's paid ticket on arrival, before autosave. The
        // board stays solo-only even when the host is alone in the room.
        internal static bool CanReadMinutes(Floor2Director d) => MinutesEnabled && Personal(d);
        internal static bool Local(Floor2Director d) => Personal(d) && d.HasAgendaBoard &&
            (!LanCoopSession.Instance || !LanCoopSession.Instance.IsCoopActive);

        internal static bool Available(Floor2Director d) =>
            Local(d) && !d.Finished && !d.BossActive && d.Boss && !d.Boss.Defeated &&
            !(d.Arena && d.Arena.IsClosing) && d.Verdict == 0 && !GameSaveSystem.IsLoadPending &&
            !CampaignLiftTransition.IsActive && !VibeCodePromptSystem.IsModalOpen;

        internal static bool Offered(Floor2Director d) =>
            Available(d) && (d.CompletedNodes & 7) != 0;

        internal static string TimeLeft(int seconds) => string.Format(T(
            "За подписью осталось {0} с. Отпусти N и подойди к сотруднику [E].",
            "Signature window: {0}s. Release N and walk up to the employee [E].",
            "签名还剩 {0} 秒。松开 N，走近员工按 [E]。"), seconds);

        internal static bool Reading(GameStateManager game)
        {
            if (!game || game.CurrentFloor != 2 || game.CurrentScreen != GameScreen.Playing ||
                !Enabled || !GameInput.GetKey(KeyCode.N) || !Offered(Floor2Director.Instance)) return false;
            var player = PlayerFPSController.Instance;
            return player && !player.IsDowned && !player.CarriedPartner;
        }

        internal static string Heading(int mask) => (mask & 7) switch
        {
            1 or 2 or 4 => T("ЭТАЖ 2    МАГНИТЫ 1/3    [N]", "FLOOR 2    MAGNETS 1/3    [N]", "第 2 层    磁贴 1/3    [N]"),
            7 => T("ЭТАЖ 2    ПОВЕСТКА    [N]", "FLOOR 2    AGENDA    [N]", "第 2 层    议程    [N]"),
            _ => T("ЭТАЖ 2    МАГНИТЫ 2/3    [N]", "FLOOR 2    MAGNETS 2/3    [N]", "第 2 层    磁贴 2/3    [N]")
        };

        internal static string Objective(RetroPlan plan) => plan.Filed
            ? T("Повестка собрана. На мониторе\nсправа начни ретро [E].",
                "Agenda filed. Start the retro\non the monitor to the right [E].", "议程已排好。按 [E] 在右边的\n显示器上开始复盘会。")
            : plan.Count == 3
                ? T("Порядок не подходит. Сними магнит\nиз верхнего ряда [E]. Зажми N.",
                    "Wrong order. Remove a magnet\nfrom the top row [E]. Hold N.", "顺序不对。按 [E] 取下上排磁贴。\n按住 N 看便条。")
                : plan.Count == 0
                    ? T("Питч-арена. Доска слева от экрана.\nВыбери магнит снизу [E]. Записки [N].",
                        "Pitch arena. Board left of screen.\nPick a bottom magnet [E]. Notes [N].", "路演区，屏幕左边的板子。\n按 [E] 选下排磁贴。按住 N 看便条。")
                    : string.Format(T("На {0} выбери магнит снизу [E].\nСверху [E] снять. Записки [N].",
                        "Pick a bottom magnet for {0} [E].\nTop row [E] to undo. Notes [N].",
                        "按 [E] 选下排磁贴，排在 {0}。\n上排按 [E] 取下。按住 N 看便条。"), Clock(plan.Start(plan.Count)));

        internal static string Collected(int topic, bool ready, bool transcript = false) =>
            T("Получен магнит: ", "Magnet collected: ", "已获得磁贴：") + Title(topic) + (transcript && ready
                ? T("\nАлиса: Бот из заявки 17 опять соврал. Сверь записи [N].",
                    "\nAlice: The ticket 17 bot lied again. Check the notes [N].",
                    "\n爱丽丝：17 号工单那个机器人又撒谎了。按住 [N] 核对记录。")
                : ready
                ? T("\nВсе три на месте. Зажми N и прочти записки.", "\nGot all three. Hold N to read the notes.", "\n已集齐三块。按住 N 阅读便条。")
                : T("\nК нему приколота записка. Зажми N.", "\nThere’s a note attached. Hold N.", "\n附有一张便条，按住 N 查看。"));

        internal static string Title(int topic) => topic switch
        {
            0 => T("ЖАБЫЧИ", "FROGS", "漏洞蛙"),
            1 => T("АРХИВ", "FILES", "档案"),
            _ => T("СОБЕС", "INTERVIEW", "面试")
        };

        internal static string Hint(int topic) => topic switch
        {
            0 => T("Сдай трёх жабычей в лоток у Алисы.", "Take three bug-frogs to Alice’s tray.", "把三只漏洞蛙交到爱丽丝的托盘里。"),
            1 => T("Оформи трёх сотрудников и сдай дела в архив.", "Process three employees and file their records.", "给三名员工办理手续，把文件交到档案室。"),
            _ => T("Оформи удалёнщика и подтверди собес на терминале.", "Register the remote worker and confirm the interview at the kiosk.",
                "给远程员工办理手续，在终端确认面试。")
        };

        internal static string Note(RetroPlan plan, int topic)
        {
            if (plan.Transcript) return Minutes(plan.Edition, topic);
            if (topic == plan.Away) return topic switch
            {
                0 => T("С 18:03 до 18:12 жабыч в кулере. Под водой микрофон булькает.",
                    "The frog is in the water cooler from 18:03 to 18:12. The mic bubbles underwater.",
                    "18:03 到 18:12 蛙在饮水机里。\n麦克风在水下只会冒泡。"),
                1 => T("С 18:05 до 18:10 я держу дверь грузчикам. У нас переезжает одна папка.",
                    "From 18:05 to 18:10 I’m holding the door for the movers. We’re relocating one folder.",
                    "18:05 到 18:10 我要给搬运工扶门。\n我们要搬一个文件夹。"),
                _ => T("С 18:07 до 18:08 буду без связи. В резюме это называется «работаю из лифта».",
                    "I’ll be offline from 18:07 to 18:08. My CV calls it “working from the lift”.",
                    "18:07 到 18:08 没信号。\n简历上写的是“在电梯办公”。")
            };
            if (topic == plan.Leaving) return topic switch
            {
                0 => T("Закончите с жабычами к 18:12. Последний уезжает на роботе-пылесосе.",
                    "Finish the frog slot by 18:12. The last one is catching the robot vacuum home.",
                    "蛙的环节最晚 18:12 结束。\n最后一只要搭扫地机器人回家。"),
                1 => T("К 18:12 закончу и запру шкаф. После этого ни я, ни шкаф не отвечаем.",
                    "I have to finish and lock up by 18:12. Neither I nor the cabinet takes calls after that.",
                    "我最晚 18:12 讲完锁柜。\n之后我和柜子都不接电话。"),
                _ => T("Давайте закончим мой собес к 18:12. В 18:13 у меня другой. Тоже у вас.",
                    "Please finish my interview by 18:12. I have another at 18:13. Also with you.",
                    "面试最晚 18:12 结束。\n18:13 我还有一场，也是你们公司。")
            };
            return topic switch
            {
                0 => T("Жабычи выйдут только после архива. Там пока выясняют, как склонять «Ква».",
                    "Frogs speak after Files. The archivist is still working out the plural of “ribbit”.",
                    "档案组讲完蛙才能发言。\n他们还在研究“呱”字怎么归档。"),
                1 => T("Архив выступит позже собеса. Не хочу снова заводить дело на «Гостя 2».",
                    "Files must speak later than the interview. I’m not opening another file on “Guest 2”.",
                    "档案组要在面试之后发言。\n我不想再给“访客 2”建档了。"),
                _ => T("Собес только после жабычей. Мне обещали, что они вернут камеру.",
                    "Interview after the frogs, please. They promised to give me the camera back.",
                    "面试要排在蛙之后。\n它们答应会把摄像头还给我。")
            };
        }

        internal static string Rules(bool transcript) => transcript
            ? T("Восстанови вчерашнее ретро без пауз. Бот из заявки 17 соврал ровно в одной из трёх записок.",
                "Rebuild yesterday’s retro. No gaps. The bot from ticket 17 lied in exactly one of the three notes.",
                "还原昨天的复盘顺序，中间没有休息。17 号工单的机器人写了三张便条，恰好有一张是假的。")
            : T("Три выступления подряд, без пауз. «После» не значит «сразу». Закончить ровно в 18:12 можно.",
                "Three talks, no gaps. “After” doesn’t mean “right after”. Finishing at exactly 18:12 counts.",
                "三组连续发言，不留空档。“之后”不一定是紧接着。刚好 18:12 结束也算准时。");

        private static string Minutes(int edition, int topic) => (edition, topic) switch
        {
            (3, 0) => T("Жабычи выступали раньше архива.\n«Кто за?» Четыре лапы. Все у одного.",
                "Frogs spoke before Files.\n“All in favour?” Four paws went up. Same frog.",
                "蛙比档案组先发言。\n“谁赞成？”举起四只爪子，全是同一只蛙的。"),
            (3, 1) => T("В 18:07:30 слово было у архива.\n«Шуршание. Ещё шуршание».",
                "At 18:07:30 Files had the floor.\n“Rustling. More rustling.”",
                "18:07:30 是档案组在发言。\n“沙沙声。更多的沙沙声。”"),
            (3, 2) => T("Собес был позже жабычей.\nКандидат: «А они тоже на эту вакансию?»",
                "The interview was after Frogs.\n“Are they applying for this job too?”",
                "面试在蛙发言之后。\n应聘者：“它们也来应聘这个岗位？”"),
            (4, 0) => T("Жабычи выступали сразу после собеса.\nВ графе «Зарплатные ожидания» — «Мухи».",
                "Frogs spoke immediately after the interview.\n“Salary expectations: flies.”",
                "面试一结束就轮到蛙发言。\n“期望薪资：苍蝇。”"),
            (4, 1) => T("Архив выступал раньше жабычей.\n«Мы нашли папку “Срочно”. За прошлый год».",
                "Files spoke before Frogs.\n“We found the folder marked Urgent. Last year’s.”",
                "档案组比蛙先发言。\n“找到‘加急’文件夹了。是去年的。”"),
            (4, 2) => T("В 18:11:30 шёл собес.\n«У вас гибкий график?»\n«Вчерашнее ретро повторяем сегодня».",
                "18:11:30 — interview.\n“Flexible hours?”\n“Yesterday’s retro is today.”",
                "18:11:30 正在面试。\n“能弹性办公吗？”\n“昨天的复盘今天再开一次。”"),
            (5, 0) => T("Жабычи выступали позже собеса.\nВ кадре одни глаза. Стол высокий.",
                "Frogs spoke after the interview.\nOnly eyes on camera. Tall desk.",
                "蛙发言比面试晚。\n镜头里只有眼睛。桌子太高了。"),
            (5, 1) => T("В 18:10:30 говорил архив.\n«Коллеги, у кого оригинал копии?»",
                "18:10:30 — Files.\n“Who has the original copy?”",
                "18:10:30 是档案组在发言。\n“哪位同事拿着复印件的原件？”"),
            _ => T("Между собесом и архивом было ещё одно выступление.\nВ чате: «У вас лапа на микрофоне».",
                "One talk separated the interview and Files.\nChat: “Your paw’s on the mic.”",
                "面试和档案组之间隔了一场发言。\n聊天框：“你的爪子捂住麦克风了。”")
        };

        internal static string Correction(RetroPlan plan) => !plan.Matches(0)
            ? T("Алиса: Жабычи были ДО собеса.\nПетрович: Успели переодеться и сели в комиссию.",
                "Alice: The frogs went BEFORE the interview.\nPetrovich: Just enough time to change and join the panel.",
                "爱丽丝：蛙在面试之前发言。\n彼得罗维奇：正好来得及换衣服去当面试官。")
            : !plan.Matches(1)
                ? T("Алиса: В 18:07:30 шёл собес.\nПетрович: А шуршало резюме. Сорок страниц.",
                    "Alice: At 18:07:30 it was the interview.\nPetrovich: That rustling was the CV. Forty pages.",
                    "爱丽丝：18:07:30 正在面试。\n彼得罗维奇：沙沙响的是简历。足足四十页。")
                : T("Алиса: Архив шёл сразу за собесом.\nПетрович: Быстро они моё резюме списали.",
                    "Alice: Files was right after the interview.\nPetrovich: They filed my CV pretty fast.",
                    "爱丽丝：面试后紧接着就是档案组。\n彼得罗维奇：我的简历这么快就归档了。");

        internal static string Clock(int minute) => minute >= 10 ? "18:" + minute : "18:0" + minute;

        internal static string Diagnosis(RetroPlan plan) => plan.Conflict switch
        {
            RetroPlan.Issue.Minutes => string.Format(T("Совпадений: {0}/3. Верны ровно две записки.",
                "Matches: {0}/3. Exactly two notes must be true.", "符合的便条：{0}/3。应该恰好有两张是真的。"), plan.Agreements),
            RetroPlan.Issue.Away => T("Это время занято. Проверь перерыв: ", "That slot overlaps a break: ", "时间冲突，请检查离开时间：") + Title(plan.Away),
            RetroPlan.Issue.Deadline => T("Не успевают закончить к 18:12: ", "Won’t finish by 18:12: ", "无法在 18:12 前结束：") + Title(plan.Leaving),
            RetroPlan.Issue.Sequence => T("Раньше: ", "Earlier: ", "先：") + Title(plan.Away) +
                T(". Позже: ", ". Later: ", "。后：") + Title(plan.Waiting),
            _ => ""
        };

        internal static string Reward => T("Ретро за 15 минут", "Fifteen-minute retro", "十五分钟复盘会");
        internal static string Signed => T("Макс: И напоследок — «Разное».\nАлиса: Жабыч съел этот магнит.",
            "Max: One last item. Any other business?\nAlice: The frog ate that magnet.",
            "麦克斯：最后一项，其他事项。\n爱丽丝：那块磁贴被蛙吃了。");
    }
}
