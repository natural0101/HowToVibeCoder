using HowToVibeCoder.Core;
using HowToVibeCoder.Floor2;

namespace HowToVibeCoder.Narrative
{
    // One optional errand on the existing printer. The plant is gone, but
    // three little witnesses still remember the man who made them.
    internal static class FactoryShare
    {
        // Existing save field. 0–7 belong to the first shift, 8–11 to Long.
        internal const int Printed = 1 << 12;

        internal static bool HasCopy(GameStateManager game) =>
            game && (game.StoryBeatsMask & Printed) != 0;

        // Only the host's copy affects the team's ending. Never replace local
        // dialogue or Long's flags when applying a host snapshot.
        internal static void ReceivedCopy(GameStateManager guest, bool printed)
        {
            if (printed) guest.StoryBeatsMask |= Printed;
            else guest.StoryBeatsMask &= ~Printed;
        }

        internal static bool CanPrint(Floor2Director office, GameStateManager game) =>
            office && game && game.CurrentFloor == 2 && !CampaignLiftTransition.IsActive && !GameSaveSystem.IsLoadPending &&
            (office.CompletedNodes & 1) != 0 && office.FrogsDelivered == 3 &&
            !HasCopy(game) && !GameSaveSystem.HostOwnsCheckpoint;

        internal static string PrinterPrompt => LocalizationDB.T(
            "[E] Забрать выписку о доле из-под жабыча",
            "[E] Slip the factory deed out from under the bug-frog",
            "[E] 从漏洞蛙身下抽出股权证明");

        // The printer still serves candidate records. Preview the optional
        // witness count on aim, not as a second, possibly stale objective.
        internal static string RegisterPrompt(Floor2Director office, GameStateManager game)
        {
            if (office && game && game.CurrentFloor == 2 && !HasCopy(game) &&
                !GameSaveSystem.IsLoadPending && !CampaignLiftTransition.IsActive)
            {
                if (GameSaveSystem.HostOwnsCheckpoint && !GameSaveSystem.DetachedGuest)
                    return LocalizationDB.T("[E] Реестр. Выписку о доле печатает ведущий",
                        "[E] Register. Only the host can print the deed", "[E] 查看名册。股权证明由房主打印");
                if (!GameSaveSystem.HostOwnsCheckpoint && (office.CompletedNodes & 1) == 0)
                    switch (office.FrogsDelivered)
                    {
                        case 0: return LocalizationDB.T("[E] Реестр. Для выписки: жабычи у Алисы 0/3",
                            "[E] Register. For the deed: bug-frogs in Alice’s tray 0/3", "[E] 查看名册。股权证明：爱丽丝托盘里的蛙 0/3");
                        case 1: return LocalizationDB.T("[E] Реестр. Для выписки: жабычи у Алисы 1/3",
                            "[E] Register. For the deed: bug-frogs in Alice’s tray 1/3", "[E] 查看名册。股权证明：爱丽丝托盘里的蛙 1/3");
                        case 2: return LocalizationDB.T("[E] Реестр. Для выписки: жабычи у Алисы 2/3",
                            "[E] Register. For the deed: bug-frogs in Alice’s tray 2/3", "[E] 查看名册。股权证明：爱丽丝托盘里的蛙 2/3");
                    }
            }
            return LocalizationDB.T("[E] Распечатать реестр кандидатов", "[E] Print the candidate register", "[E] 打印候选人名册");
        }

        internal static string LeavingWithoutCopy => LocalizationDB.T(
            "[E] На 3-й без выписки. Она в архиве на принтере",
            "[E] Leave without the deed. It’s on the archive printer",
            "[E] 不取证明，直接上三楼。证明在档案室的打印机上");

        internal static string Witnesses => LocalizationDB.T(
            "Алиса: Все трое подтвердили вашу долю в заводе. Один расписался двумя лапами и спит на выписке. В архиве справа, на принтере.",
            "Alice: All three confirmed your share. One signed twice and fell asleep on the deed. Archive printer, on the right.",
            "爱丽丝：三只都为您的股份作证了。有一只签了两次，在股权证明上睡着了。去档案室右手边的打印机找他。");

        // This line waits behind the payout and the magnet. Tab may already
        // mean "cancel" by the time it appears. Keep the toggle in the notebook.
        internal static string WitnessReport(Floor2Director office) => office.DeedOffered
            ? LocalizationDB.T("Алиса: Жабыч подписал выписку о доле и уснул на ней.\nПринтер в архиве. Маршрут в блокноте [N].",
                "Alice: A frog signed your deed and fell asleep on it.\nArchive printer. Check your notes [N] for the route.",
                "爱丽丝：一只蛙签完字，趴在您的股权证明上睡着了。\n就在档案室的打印机上。按 [N] 查看路线。")
            : Witnesses;

        internal static string WitnessHint(Floor2Director office) => office.DeedOffered && !office.DeedRequested
            ? LocalizationDB.T("Алиса: Жабыч подписал выписку о доле и лёг на неё.\nЗажмите N и нажмите Tab. Покажу, где он спит.",
                "Alice: One frog signed your deed and fell asleep on it.\nHold N and press Tab. I’ll show you where he’s napping.",
                "爱丽丝：一只蛙签完字，趴在您的股权证明上睡着了。\n按住 N 再按 Tab，我带您去找它。")
            : Witnesses;

        internal static void AskAlice(Floor2Director office, GameStateManager game)
        {
            string reply;
            if (HasCopy(game))
                reply = LocalizationDB.T(
                    "Алиса: Приберегите выписку для Виктории из СБ. И не складывайте по лапкам.",
                    "Alice: Keep that copy for Viktoria in Security. Don’t fold it across the paw prints.",
                    "爱丽丝：把证明留给安保部的维多利亚。折的时候避开爪印。");
            else if (CanPrint(office, game))
                reply = WitnessHint(office);
            else if (GameSaveSystem.DetachedGuest)
                reply = GameSaveSystem.DisconnectedHint;
            else if (GameSaveSystem.HostOwnsCheckpoint)
                reply = LocalizationDB.T(
                    "Алиса: О доле в заводе помню. Ведущий может забрать выписку в архиве, когда сдаст трёх жабычей.",
                    "Alice: About your factory share. The host can print proof in the archive after turning in three bug-frogs.",
                    "爱丽丝：工厂股份的事我记着呢。房主交齐三只漏洞蛙后，可以去档案室打印证明。");
            else if (office.FrogsDelivered == 1)
                reply = LocalizationDB.T(
                    "Алиса: Долю в заводе один жабыч подтвердил. Ещё двоих в лоток, и я выдам выписку.",
                    "Alice: One bug-frog vouched for your share. Two more in the tray and I can issue proof.",
                    "爱丽丝：已经有一只蛙为您的股份作证了。再交两只就能开证明。");
            else if (office.FrogsDelivered == 2)
                reply = LocalizationDB.T(
                    "Алиса: Двое жабычей вашу долю подтвердили. Ещё одного в лоток. И я за выпиской.",
                    "Alice: Two bug-frogs vouched for your share. One more in the tray and I can issue proof.",
                    "爱丽丝：已经有两只蛙为您的股份作证了。再交一只就能开证明。");
            else
                reply = LocalizationDB.T(
                    "Алиса: Ваша доля в заводе? Нужны три свидетеля. Из той смены остались жабычи. Сдайте их в лоток.",
                    "Alice: Your factory share? I need three witnesses. Only the bug-frogs are still here. Try the tray.",
                    "爱丽丝：要查您在工厂的股份？得有三个证人。那班人只剩漏洞蛙了。放进托盘就行。");
            game.RequestBanner(reply, 5.6f);

            // The HUD already tracks time-sensitive signatures. Never queue
            // an objective that could expire while the first line is playing.
            if (office.ReadyForDirector || GameSaveSystem.DetachedGuest) return;
            game.QueueBanner(LocalizationDB.T(
                "Алиса: Для лифта нужно ретро. План: три жабыча, три дела в архив, одно собеседование. Порядок любой. Подсказки в переговорной.",
                "Alice: Retro first, then the lift. Three bug-frogs, three files, one interview. Any order. Hints in the meeting room.",
                "爱丽丝：复盘后电梯才开。交三只漏洞蛙，归档三份档案，完成一次面试。顺序不限。会议室有提示。"), 6.4f);
        }

        internal static bool TryPrint(Floor2Director office, GameStateManager game)
        {
            if (!CanPrint(office, game)) return false;
            office.DeedCollected();
            return game.TryTriggerStoryBeat(Printed, LocalizationDB.T(
                "Завод электроники, 1998. Совладелец: Петрович.\nПодписи свидетелей: четыре отпечатка лап. Один зачёркнут.",
                "Electronics factory, 1998. Co-owner: Petrovich.\nWitness signatures: four paw prints. One crossed out.",
                "电子厂，1998 年。共同所有人：彼得罗维奇。\n证人签名：四个爪印，其中一个被划掉了。"), 5.6f, queue: false);
        }

        internal static string QuoteReply => LocalizationDB.T(
            "Петрович: С моей доли хоть что-то капает?\nКристина: С выписки капает. Вы жабычей вытирали?",
            "Petrovich: Any cash trickling in from my share?\nKristina: Your copy’s dripping. Did you dry the frogs?",
            "彼得罗维奇：我的股份有点油水了没？\n克里斯蒂娜：证明倒是在滴水。您给蛙擦过脚吗？");

        internal static void QuoteConfirmed(GameStateManager game)
        {
            if (HasCopy(game)) game.QueueBanner(QuoteReply, 5.4f);
        }

        internal static string SignPrompt(bool seal) => seal
            ? LocalizationDB.T("[E] Опечатать архив. Выписку оставить себе",
                "[E] Seal archive. Keep your copy", "[E] 封存档案，自己保留证明")
            : LocalizationDB.T("[E] Передать архив и выписку на аудит",
                "[E] Send archive and copy to audit", "[E] 将档案和证明交给内审");

        internal static string Signed(bool sealedArchive) => sealedArchive
            ? LocalizationDB.T(
                "Виктория: Архив опечатан. Ключи у меня. Выписку берегите, Петрович. Второй такой нет.",
                "Viktoria: Archive sealed. I have the keys. Keep that copy safe, Petrovich. It’s the only one.",
                "维多利亚：档案已封存。钥匙在我这儿。彼得罗维奇，收好证明。只有这一份。")
            : LocalizationDB.T(
                "Виктория: Аудит принял архив и вашу выписку. Если вызовут свидетелей, кто будет их ловить?",
                "Viktoria: Audit took the archive and your copy. If they call the witnesses, who’s catching them?",
                "维多利亚：内审收下了档案和证明。要是传唤证人，谁去抓？");

        internal static string Receipt(bool sealedArchive) => sealedArchive
            ? LocalizationDB.T("АРХИВ ОПЕЧАТАН.\nВЫПИСКА О ДОЛЕ У ВАС.",
                "ARCHIVE SEALED.\nYOU KEPT YOUR PROOF OF OWNERSHIP.",
                "档案已封存。\n您保留了股权证明。")
            : LocalizationDB.T("АРХИВ ОТКРЫТ ДЛЯ АУДИТА.\nВЫПИСКА О ДОЛЕ ПРИНЯТА.",
                "ARCHIVE OPENED FOR AUDIT.\nAUDIT RECEIVED YOUR COPY.",
                "档案已开放内部审计。\n内审已收到股权证明。");
    }
}
