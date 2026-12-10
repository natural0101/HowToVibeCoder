using HowToVibeCoder.Core;
using HowToVibeCoder.Floor2;

namespace HowToVibeCoder.Narrative
{
    // Presentation cues; never writes quest, economy, boss, route or completion state.
    // Existing StoryBeatsMask persists across floors/saves and resets for New Game. Bits0–7 are in use.
    public static class LunNarrative
    {
        public const int Introduced = 1 << 8;
        public const int CoolingHelp = 1 << 9;
        public const int CorporateDenial = 1 << 10;
        public const int ExitOpened = 1 << 11;
        internal const float CheckInDuration = 5f;
        public static string TerminalPrompt => LocalizationDB.T("Поговорить с Луном", "Talk to Long", "与龙交谈");
        public static bool HasMet => GameStateManager.Instance && (GameStateManager.Instance.StoryBeatsMask & Introduced) != 0;
        public static void Introduce()
        {
            var g = GameStateManager.Instance;
            if (!g) return;
            if (!g.TryTriggerStoryBeat(Introduced, LocalizationDB.T("Лун: Привет. Я Лун. На этом терминале меня оставили в резерве.", "Long: Hello. I’m Long. They left me on standby at this terminal.", "龙：你好，我叫龙。他们把我留在这台终端上待命。"), 4.2f))
            {
                g.QueueBanner(RevisitLine(Floor2Director.Instance), CheckInDuration);
                return;
            }
            g.QueueBanner(LocalizationDB.T("Герой: А ты тоже отправишь меня оформлять заявку?", "Hero: Are you going to make me file a support ticket too?", "主角：你也要让我先提交工单吗？"),3.3f);
            g.QueueBanner(LocalizationDB.T("Лун: Сначала разберёмся, что сломалось. Я останусь на связи.", "Long: Let’s find out what broke first. I’ll stay with you.", "龙：先看看哪里出了问题。我会一直在线。"),4f);
        }
        private static string RevisitLine(Floor2Director floor)
        {
            if (floor && floor.Verdict != 0)
                return LocalizationDB.T("Лун: Вижу твою подпись. Садись в лифт. Мы с тобой пока не прощаемся.",
                    "Long: I see your signature. Go catch the lift. This isn’t goodbye.",
                    "龙：我看到你的签名了。去坐电梯吧，还没到说再见的时候。");
            if (floor && floor.Boss && floor.Boss.Defeated)
                return LocalizationDB.T("Лун: Как тихо без Макса. Остался акт у северного лифта. Подпись нужна твоя, не моя.",
                    "Long: It’s quiet without Max. The report’s by the north lift. It needs your signature, not mine.",
                    "龙：麦克斯不在，真安静。报告在北侧电梯旁，要你签字，我签可不算。");
            if (floor && floor.ReadyForDirector)
                return LocalizationDB.T("Лун: Все три узла ответили. Ретро на питч-арене. Если Макс спросит, ты меня не видел.",
                    "Long: All three systems answered. The retro’s in the pitch arena. If Max asks, you never saw me.",
                    "龙：三个系统都有回应了。复盘会在路演场开。要是麦克斯问起，就说你没见过我。");
            if (floor && (floor.CompletedNodes & 2) != 0)
                return LocalizationDB.T("Лун: Я помню этих троих. Приятно снова видеть их имена в архиве.",
                    "Long: I remember those three. It’s good to see their names back in the archive.",
                    "龙：我记得那三个人。在档案里又看到他们的名字，真好。");
            return LocalizationDB.T("Лун: Я здесь. Рассказывай.", "Long: I’m here. Talk to me.", "龙：我在。说吧。");
        }
        // Call after native successful RepairPower; this adds only a spoken hint, never a valve action.
        public static void AfterPowerRestored()
        {
            var g=GameStateManager.Instance;if(!g || !HasMet)return;
            g.TryTriggerStoryBeat(CoolingHelp,LocalizationDB.T("Лун: Вижу схему охлаждения: обратка, насос, серверы. Это II, III, I. Клапаны у тебя под рукой.", "Long: I can read the cooling diagram: return line, pump, servers. That’s II, III, I. The valves are yours.", "龙：我看到了冷却图：回流、泵、服务器。顺序是 II、III、I。阀门由你来操作。"),6.5f);
        }
        // Call from an authored finale presentation after boss+verdict prerequisites, before door motion.
        public static void BeginExitPresentation()
        {
            var g=GameStateManager.Instance;if(!g)return;
            if(!g.TryTriggerStoryBeat(CorporateDenial,LocalizationDB.T("Корпоративный помощник: Аварийный выход недоступен. Поддержка прекращена.", "Corporate assistant: Emergency exit unavailable. Support terminated.", "企业助手：紧急出口不可用。支持已终止。"),4f,queue:false))return;
            g.QueueBanner(HasMet?LocalizationDB.T("Лун: Я на связи. Блокировку Хранителя снял ты. Теперь я подам питание на дверь.", "Long: I’m still here. You cleared the Warden’s lock. I can power the door now.", "龙：我还在。你解除了守卫的封锁，现在我来给门供电。"):LocalizationDB.T("Лун: Я резервный помощник. Зови меня Лун. Ты снял блокировку — я подам питание на дверь.", "Long: I’m the reserve assistant. Call me Long. You cleared the lock; I’ll power the door.", "龙：我是备用助手，叫我龙就好。你解除了封锁，我来给门供电。"),5.5f);
        }
        // Never call from the verdict itself: caller must have observed the real authored door opening.
        public static void OnDoorActuallyOpened()
        {
            var g=GameStateManager.Instance;if(!g)return;
            if(g.TryTriggerStoryBeat(ExitOpened,LocalizationDB.T("Лун: Открыто. Иди. Я подержу.", "Long: It’s open. Go. I’ll hold it.", "龙：门开了。走吧，我撑着。"),3f,queue:false))
                g.QueueBanner(LocalizationDB.T("Герой: Спасибо, Лун. Без тебя бы застрял.", "Hero: Thanks, Long. I’d have been stuck without you.", "主角：谢谢你，龙。没有你我就困在这里了。"),3.2f);
        }
        public static string FinaleReceipt => LocalizationDB.T("Аварийный выход открыт. Лун остался на связи.", "Emergency exit opened. Long stayed on the line.", "备用出口已打开。龙始终在线。");
    }
}
