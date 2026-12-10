namespace HowToVibeCoder.Core
{
    /// <summary>Text-only arrival beat, called by a completed lift after the scene is visible again.</summary>
    public static class FloorArrivalNarrative
    {
        public static bool QueueAfterLift(int floor)
        {
            var gsm = GameStateManager.Instance;
            if (!gsm || !gsm.HasStartedShift || gsm.CurrentFloor != floor
                || gsm.CurrentScreen != GameScreen.Playing || CampaignLiftTransition.IsActive)
                return false;

            string line;
            switch (floor)
            {
                case 2:
                    line = LocalizationDB.T(
                        "Герой: Так, к Алисе у входа в отдел. Первый этаж зачтут как опыт работы?",
                        "Hero: Right, Alice by the department entrance. Does the first floor count as work experience?",
                        "主角：好，去部门入口找阿丽莎。一楼那一趟能算工作经验吗？");
                    break;
                case 3:
                    line = LocalizationDB.T(
                        "Герой: Кристина у биржевого терминала. Майнинг вижу. Зарплату пока не вижу.",
                        "Hero: Kristina's by the exchange terminal. I see the mining. Still looking for the wages.",
                        "主角：克里斯蒂娜在交易终端旁。挖矿倒是看见了，工资还没影儿。");
                    break;
                case 4:
                    line = LocalizationDB.T(
                        "Герой: К Виктории у биометрического шлюза. Надеюсь, моё лицо ещё не коммерческая тайна.",
                        "Hero: Viktoria at the biometric checkpoint. Hope my face isn't a trade secret yet.",
                        "主角：去生物识别关卡找维多利亚。希望我的脸还没成商业机密。");
                    break;
                default:
                    return false;
            }

            var rank = ShiftResultRank.Calculate(gsm.TotalEarned, gsm.TotalCodersSoldToHr, gsm.ShinyCodersCaught);
            string rankLine = rank.NextRank == null
                ? string.Format(LocalizationDB.T("Высший ранг смены: {0}", "Highest shift rank: {0}", "班次最高评级：{0}"), rank.Rank)
                : string.Format(LocalizationDB.T("Ранг смены: {0}. Очков до {1}: {2}",
                    "Shift rank: {0}. Points to {1}: {2}", "班次评级：{0}，距{1}级还差{2}分"), rank.Rank, rank.NextRank, rank.PointsToNextRank);

            // Let any destination notice finish; an immediate dialogue would clear its queue.
            gsm.QueueBanner(line, 5.5f);
            gsm.QueueBanner(rankLine, 2.8f);
            return true;
        }
    }
}
