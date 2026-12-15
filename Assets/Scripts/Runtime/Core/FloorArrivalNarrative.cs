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
                        "Герой: Алиса справа, за стеклом. В 98-м у меня был завод. Стажёром возьмут?",
                        "Hero: Alice is on the right, behind the glass. I ran a factory in ’98. Think I qualify for an internship?",
                        "主角：爱丽丝在右边的玻璃隔间里。我九八年开过厂，够格当实习生吧？");
                    break;
                case 3:
                    line = LocalizationDB.T(
                        "Герой: Кристина у биржевого терминала. Раньше зарплата шуршала. Теперь ей кулер нужен.",
                        "Hero: Kristina’s by the exchange terminal. My pay used to rustle. Now it needs a cooling fan.",
                        "主角：克里斯蒂娜在交易终端旁。以前发工资，钞票沙沙响。现在工资还得靠风扇散热。");
                    break;
                case 4:
                    var security = Floor4.Floor4Director.Instance;
                    if (security && (security.HasHostReport || security.Finished)) return false;
                    line = LocalizationDB.T(
                        "Герой: Бюро допуска справа. Наш вахтёр меня в лицо знал. Даже без интернета.",
                        "Hero: Reception’s on the right. Our old guard knew my face. Worked offline, too.",
                        "主角：接待处在右边。以前看门的大爷认得我这张脸。断网也认得。");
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
