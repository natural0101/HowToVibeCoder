using System.Collections.Generic;
using HowToVibeCoder.Core;
using HowToVibeCoder.Entities;
using UnityEngine;

namespace HowToVibeCoder.Soul
{
    // Local radio chatter never adds a network category or a checkpoint bit.
    public sealed partial class SatirePointerAndRitual
    {
        private readonly struct Line
        {
            private readonly string _ru, _en, _zh;
            public Line(string ru, string en, string zh) { _ru = ru; _en = en; _zh = zh; }
            public string Text => LocalizationDB.T(_ru, _en, _zh);
        }

        private string _lastRadioLine;
        private BugFrogNPC _toastPartner;

        private bool RadioFree()
        {
            var ui = HowToVibeCoder.UI.GameUIManager.Instance;
            return !ui || ui.CanUseRadio(_lastRadioLine);
        }

        private void Say(GameStateManager game, string line, float seconds)
        {
            _lastRadioLine = line;
            game.RequestBanner(line, seconds);
        }

        private string Inspect(Collider target, PingTargetCategory category, GameStateManager game)
        {
            if (!target) return NextPhraseFor(category);
            var t = target.transform;
            var frog = t.GetComponentInParent<BugFrogNPC>();
            if (frog && frog.isActiveAndEnabled && frog.CanInteract())
            {
                var manager = BugFrogManager.Instance;
                if (manager && manager.DeskFrog == frog)
                {
                    if (_syncCooldownTimer <= 0f && game.CurrentFloor == 1 && !game.InOutage)
                    {
                        _toastPartner = frog;
                        return LocalizationDB.T("Петрович: Чай? Кофе?\nЖабыч: Ква… [J] Поднять кружку",
                            "Petrovich: What’ll you have?\nFrog: Hop… [J] Raise your mug",
                            "彼得罗维奇：茶？咖啡？\n漏洞蛙：呱…… [J] 举杯");
                    }
                    return LocalizationDB.T("Петрович: Ты за главного?\nВероника: До обеда.",
                        "Petrovich: Are you in charge?\nVeronika: Till lunch.",
                        "彼得罗维奇：你是负责人？\n维罗妮卡：午饭前是。");
                }
                return frog.InFlight
                    ? LocalizationDB.T("Петрович: А вот и летающий баг.", "Petrovich: A flying bug!", "彼得罗维奇：这漏洞还会飞。")
                    : LocalizationDB.T("Петрович: Далеко собрался?\nЖабыч: Ква.",
                        "Petrovich: Going far?\nFrog: Ribbit.", "彼得罗维奇：这是要去哪儿？\n漏洞蛙：呱。");
            }

            var coder = t.GetComponentInParent<VibeCoderNPC>();
            if (coder && coder.State == CoderAIState.SeatedAtDesk)
                return coder.IsSlacking
                    ? LocalizationDB.T("Петрович: Чего не печатаешь?\nКодер: Курсор думает. Не перебиваю.",
                        "Petrovich: Why aren’t you typing?\nCoder: The cursor’s thinking. I’d hate to interrupt.",
                        "彼得罗维奇：怎么不打字？\n程序员：光标在思考，不好打断。")
                    : LocalizationDB.T("Петрович: Ты график зачем мышкой тянешь?\nКодер: Просили рост к пятнице.",
                        "Petrovich: Why are you dragging the graph up?\nCoder: They want growth by Friday.",
                        "彼得罗维奇：你干吗往上拖曲线？\n程序员：他们要我周五前做出增长。");
            if (coder && coder.IsShiny && game.CurrentFloor == 1)
                return LocalizationDB.T("Петрович: Вот он светится!\nВероника: За такого крутим бесплатно.",
                    "Petrovich: This one glows!\nVeronika: Bring them in for a free spin.",
                    "彼得罗维奇：这个在发光！\n维罗妮卡：带过来就免费转一次。");

            if (game.CurrentFloor != 1) return NextPhraseFor(category);
            var gate = t.GetComponentInParent<QuarantineGateController>();
            if (gate && gate.Zone == QuarantineZone.West && !game.WestUnlocked) return WestHint(game);
            var station = t.GetComponentInParent<InteractableStation>();
            if (station)
            {
                switch (station.Kind)
                {
                    case StationKind.GalleyWorkstation:
                        if (station.IsOccupied)
                            return LocalizationDB.T("Петрович: Тут занято.\nДаже если человек мыслями на даче.",
                                "Petrovich: Taken. Even if their mind’s on holiday.",
                                "彼得罗维奇：有人坐了。就算他的心已经去度假了。");
                        if (!game.WestUnlocked) return WestHint(game);
                        return LocalizationDB.T("Петрович: Место свободно. Сюда кодера.\nСчёт растёт, техдолг тоже.",
                            "Petrovich: Vacant desk. Bring a coder here.\nCash goes up. So does tech debt.",
                            "彼得罗维奇：空工位。带个程序员来。\n收入和技术债都会涨。");
                    case StationKind.MacBookBaitDesk:
                        if (!game.WestUnlocked) return WestHint(game);
                        return game.FreeWifiBaitActive && game.ActiveBaitOrigin == WifiBaitOrigin.Desk
                            ? LocalizationDB.T("Петрович: Сеть работает. Отойдём от маячка.",
                                "Petrovich: Wi-Fi is up. Step away from the beacon.", "彼得罗维奇：网开好了。离信标远一点。")
                            : LocalizationDB.T("Петрович: Здесь включаем бесплатный Wi-Fi.",
                                "Petrovich: Free Wi-Fi switch, right here.", "彼得罗维奇：在这里打开免费 Wi-Fi。");
                    case StationKind.BugTerminal:
                        if (game.PocketFrogCount > 0)
                            return LocalizationDB.T("Петрович: Сдаём жабычей здесь.\nИз кармана: Ква?!",
                                "Petrovich: Here’s where we cash in frogs.\nFrom the pocket: Ribbit?!",
                                "彼得罗维奇：在这儿交漏洞蛙换钱。\n口袋里：呱？！");
                        var frogs = BugFrogManager.Instance;
                        return frogs && frogs.HasDeskFrog
                            ? LocalizationDB.T("Петрович: Жабыч на стойке у Вероники.\nА деньги за него здесь.",
                                "Petrovich: Frog on Veronika’s counter.\nPayday right here.",
                                "彼得罗维奇：维罗妮卡的柜台上有只漏洞蛙。\n带到这儿换钱。")
                            : LocalizationDB.T("Петрович: Баг-трекер. Жабычей принимают живьём.",
                                "Petrovich: Bug tracker. Live frogs accepted.", "彼得罗维奇：漏洞追踪器。收活蛙。");
                    case StationKind.CoffeeMachine:
                        if (game.CoffeeCharges < game.MaxCoffeeCharges)
                            return LocalizationDB.T("Петрович: Пополним кофе. И сами оживём.",
                                "Petrovich: Refills for the flask and for me.", "彼得罗维奇：咖啡补满，人也精神了。");
                        break;
                }
            }

            return NextPhraseFor(category);
        }

        private static string WestHint(GameStateManager game)
        {
            if (!game.MetVeronika)
                return LocalizationDB.T("Петрович: Запад закрыт. Сперва к Веронике на стойку.",
                    "Petrovich: West wing’s locked. Veronika’s counter first.",
                    "彼得罗维奇：西翼锁着。先去前台找维罗妮卡。");
            if (game.Onboarding < OnboardingStep.BuyNet && !game.HasUsedTracker)
            {
                if (game.PocketFrogCount > 0)
                    return LocalizationDB.T("Петрович: Запад закрыт. Жабычей сначала в баг-трекер.",
                        "Petrovich: West wing’s locked. Frogs to the bug tracker first.",
                        "彼得罗维奇：西翼锁着。先把漏洞蛙送去漏洞追踪器。");
                var frogs = BugFrogManager.Instance;
                if (frogs && frogs.HasDeskFrog)
                    return LocalizationDB.T("Петрович: Запад закрыт. На стойке у Вероники есть жабыч.",
                        "Petrovich: West wing’s locked. There’s a frog on Veronika’s counter.",
                        "彼得罗维奇：西翼锁着。维罗妮卡的柜台上有只漏洞蛙。");
            }
            return LocalizationDB.T("Петрович: Прежде чем идти на запад, загляну в Арсенал.",
                "Petrovich: I’ll check the shop before heading west.", "彼得罗维奇：去西翼之前，先逛一下商店。");
        }

        private string Toast(GameStateManager game)
        {
            string speech;
            var frogs = BugFrogManager.Instance;
            if (_pingMarkerTimer > 0f && _toastPartner && _toastPartner.isActiveAndEnabled &&
                frogs && frogs.DeskFrog == _toastPartner && _toastPartner.CanInteract() &&
                game.CurrentFloor == 1 && !game.InOutage)
            {
                // The pin marks an invitation. Once accepted, leave the
                // space above the counter clear for the actual frog's leap.
                _pingMarkerTimer = 0f;
                if (_pingMarkerRoot != null) _pingMarkerRoot.SetActive(false);
                _toastPartner.WindUp();
                speech = LocalizationDB.T("Петрович: Квас! Сразу бы так.",
                    "Petrovich: Hop chocolate. Coming right up!",
                    "彼得罗维奇：西瓜汁啊！早说嘛。");
            }
            else
            {
                speech = SyncToastLines[_toastCursor].Text;
                _toastCursor = (_toastCursor + 1) % SyncToastLines.Length;
            }
            return speech + LocalizationDB.T("\n+5% скорости на 6 с", "\n+5% speed for 6s", "\n速度提高 5%，持续 6 秒");
        }

        private static readonly Dictionary<PingTargetCategory, Line[]> PingPhrases = new()
        {
            [PingTargetCategory.WaterPuddle] = new[]
            {
                new Line("Петрович: Жабыч, не пей. Это с верхних этажей.",
                    "Petrovich: Don’t drink that, frog. It’s from upstairs.",
                    "彼得罗维奇：小蛙别喝，这是楼上流下来的。"),
                new Line("Петрович: Кто заказал переговорку с видом на озеро?",
                    "Petrovich: Who booked the meeting room with a lake view?",
                    "彼得罗维奇：谁订的湖景会议室？"),
                new Line("Петрович: Жабыч уже выложил объявление. «Сдам пруд».",
                    "Petrovich: The frog’s put up a listing. “Pond for rent.”",
                    "彼得罗维奇：小蛙已经发广告了。“池塘出租。”"),
                new Line("Петрович: Сюда бы мостик. И второй офис на том берегу.",
                    "Petrovich: We need a bridge. And a branch on the far bank.",
                    "彼得罗维奇：这儿得架座桥，对岸再开个分部。"),
                new Line("Петрович: Вот где у них утечка.",
                    "Petrovich: So that’s the leak.",
                    "彼得罗维奇：原来是这儿泄露了。")
            },
            [PingTargetCategory.VibeCoder] = new[]
            {
                new Line("Кодер: Я на минутку за Wi-Fi.\nПетрович: Все так устраиваются.",
                    "Coder: Just here for the Wi-Fi.\nPetrovich: That’s how we all got hired.",
                    "程序员：我就来蹭一下网。\n彼得罗维奇：大家都是这么入职的。"),
                new Line("Петрович: Можно тебя на два слова?\nКодер: Опять «сделай красиво»?",
                    "Petrovich: Got a second?\nCoder: Is this another “make it pop”?",
                    "彼得罗维奇：跟你说两句？\n程序员：又是“做得好看点”？"),
                new Line("Кодер: У меня локально работает.\nПетрович: Отлично. Где ты живёшь?",
                    "Coder: It works on my machine.\nPetrovich: Great. What’s your address?",
                    "程序员：在我家电脑上能跑。\n彼得罗维奇：好，你家在哪儿？"),
                new Line("Петрович: Откуда пять лет опыта?\nКодер: Я ночные вдвойне считал.",
                    "Petrovich: How did you get five years of experience?\nCoder: I counted night shifts twice.",
                    "彼得罗维奇：哪来的五年经验？\n程序员：夜班我算了双倍。"),
                new Line("Петрович: Ты почему без бейджа?\nКодер: Я удалёнщик. Бейдж дома.",
                    "Petrovich: Where’s your badge?\nCoder: I work remotely. So does my badge.",
                    "彼得罗维奇：工牌呢？\n程序员：我远程办公。工牌也在家。"),
                new Line("Кодер: Я на созвоне!\nПетрович: Я тоже. Со мной вот ты созвонился.",
                    "Coder: I’m on a call!\nPetrovich: So am I. You picked up.",
                    "程序员：我在开电话会！\n彼得罗维奇：巧了，刚好你接通了。")
            },
            [PingTargetCategory.Veronika] = new[]
            {
                new Line("Вероника: Петрович, я вас и так вижу.",
                    "Veronika: Petrovich, I can see you just fine.",
                    "维罗妮卡：彼得罗维奇，我看得见你。"),
                new Line("Петрович: А за кого крутим бесплатно?\nВероника: За сияющего. Не за загорелого.",
                    "Petrovich: Who gets us a free spin?\nVeronika: A shiny coder. A tan won’t do.",
                    "彼得罗维奇：带谁来能免费转？\n维罗妮卡：闪光程序员。晒得发亮的不算。"),
                new Line("Вероника: Сейчас посмотрю календарь.\nПетрович: Вы карты веером держите.",
                    "Veronika: Let me check my calendar.\nPetrovich: You’re holding a deck of cards.",
                    "维罗妮卡：我看看日程。\n彼得罗维奇：您手里拿的是牌吧。"),
                new Line("Петрович: Мне бы человека в штат.\nВероника: Из колоды или из коридора?",
                    "Petrovich: I need a new hire.\nVeronika: From the deck or the hallway?",
                    "彼得罗维奇：我得招个人。\n维罗妮卡：从牌里抽，还是去走廊挑？"),
                new Line("Вероника: У вас в резюме пробел.\nПетрович: Это я отступил, чтоб красиво.",
                    "Veronika: There’s a gap in your CV.\nPetrovich: That’s for readability.",
                    "维罗妮卡：你简历上有段空白。\n彼得罗维奇：我特意留白，排版好看。")
            },
            [PingTargetCategory.SlotMachine777] = new[]
            {
                new Line("Вероника: За сияющего кадра одна попытка. С меня.",
                    "Veronika: Bring a shiny coder. One spin’s on me.",
                    "维罗妮卡：带个闪光程序员来，我请你转一次。"),
                new Line("Петрович: Жабыч, мы тут на работе.\nЖабыч: Ква.",
                    "Petrovich: Frog, we’re on the clock.\nFrog: Ribbit.",
                    "彼得罗维奇：小蛙，现在是上班时间。\n漏洞蛙：呱。"),
                new Line("Вероника: Купон одноразовый. Даже если сложить пополам.",
                    "Veronika: One spin per coupon. Folding it won’t make two.",
                    "维罗妮卡：一张券只能用一次。对折也不能当两张。"),
                new Line("Петрович: Дубль за купон?\nВероника: Кофе. Нет места? Приманка Wi-Fi.",
                    "Petrovich: A repeat on a coupon?\nVeronika: Coffee. If full, Wi-Fi bait.",
                    "彼得罗维奇：用券抽重复了呢？\n维罗妮卡：送咖啡。咖啡满了就送 Wi-Fi 诱饵。"),
                new Line("Вероника: Новое сразу в коллекции. Можете не ждать.",
                    "Veronika: New finds go straight to your collection. No need to wait.",
                    "维罗妮卡：新皮肤会直接入库，不必等。")
            },
            [PingTargetCategory.ServerOrP1] = new[]
            {
                new Line("Петрович: Слышишь, гудит?\nЭто он на меня вентилятором вздохнул.",
                    "Petrovich: Hear that hum?\nIt just sighed at me through a fan.",
                    "彼得罗维奇：听见嗡嗡声了吗？\n它刚用风扇冲我叹了口气。"),
                new Line("Петрович: Просили посмотреть логи. Смотрю.\nКто из нас первым моргнёт?",
                    "Petrovich: They told me to watch the logs.\nLet’s see who blinks first.",
                    "彼得罗维奇：让我盯着日志。\n看谁先眨眼。"),
                new Line("Петрович: Я ему «доброе утро». Он мне дату и время.",
                    "Petrovich: I said good morning. It sent me a timestamp.",
                    "彼得罗维奇：我说早上好。它回了个时间戳。"),
                new Line("Петрович: Тут вчера был один красный огонёк.\nПривёл друзей.",
                    "Petrovich: Just one red light yesterday.\nIt brought friends.",
                    "彼得罗维奇：昨天才一盏红灯。\n今天它带朋友来了。"),
                new Line("Петрович: Заявка «слишком шумно» закрыта.\nУши-то мои кто закроет?",
                    "Petrovich: They closed the noise ticket.\nWho’s going to cover my ears?",
                    "彼得罗维奇：噪音工单是关了。\n谁来捂住我的耳朵？")
            },
            [PingTargetCategory.Boss] = new[]
            {
                new Line("Петрович: Начальство. Сделайте вид, что мы знакомы по работе.",
                    "Petrovich: Management. Pretend we know each other from work.",
                    "彼得罗维奇：领导来了。装作咱们是工作上认识的。"),
                new Line("Петрович: А можно вас на минутку?\nХотя нет. Вопрос снят.",
                    "Petrovich: Have you got a minute?\nOn second thought, never mind.",
                    "彼得罗维奇：能占用您一分钟吗？\n算了，当我没问。"),
                new Line("Петрович: Голос знакомый. Вы мне отпуск не подписали.",
                    "Petrovich: I know that voice. You turned down my leave.",
                    "彼得罗维奇：这声音我记得。就是您没批我的假。"),
                new Line("Петрович: Разговор личный. Отойдите все.\nЯ тоже отойду.",
                    "Petrovich: This is private. Everybody step back.\nMe too.",
                    "彼得罗维奇：私事，请大家回避。\n我也回避一下。"),
                new Line("Петрович: Я правильно понял, испытательный срок у нас обоих?",
                    "Petrovich: Just to be clear, are we both on probation?",
                    "彼得罗维奇：确认一下，咱俩都在试用期吗？"),
                new Line("Петрович: Мне бы к тому, кто это согласовал.",
                    "Petrovich: I’d like a word with whoever approved this.",
                    "彼得罗维奇：我想找批准这事的人聊聊。")
            },
            [PingTargetCategory.Elevator] = new[]
            {
                new Line("Петрович: Мне наверх. Можно без собеседования?",
                    "Petrovich: Going up. Can we skip the interview?",
                    "彼得罗维奇：我想上楼，能省了面试吗？"),
                new Line("Петрович: Я один раз нажал. Остальные восемь за компанию.",
                    "Petrovich: I pressed it once. The other eight were for luck.",
                    "彼得罗维奇：我就按了一下。多按八下图个吉利。"),
                new Line("Петрович: Лестница тоже по пропускам?",
                    "Petrovich: Do the stairs need a pass too?",
                    "彼得罗维奇：走楼梯也要通行证吗？"),
                new Line("Петрович: Музыку бы сюда. Я подпою, если что.",
                    "Petrovich: Could do with some music. I know the chorus.",
                    "彼得罗维奇：放点音乐吧，副歌我会唱。"),
                new Line("Петрович: Так. А кто придержит дверь последнему?",
                    "Petrovich: Right. Who holds the door for the last one in?",
                    "彼得罗维奇：那谁给最后一个人留门？")
            },
            [PingTargetCategory.CoffeeMachine] = new[]
            {
                new Line("Петрович: Один двойной. Второй двойной тоже мне.",
                    "Petrovich: One double. The other double’s mine too.",
                    "彼得罗维奇：一杯双份。另一杯双份也是我的。"),
                new Line("Петрович: А можно с собой?\nЯ в смысле всю машину.",
                    "Petrovich: Can I take it to go?\nI mean the whole machine.",
                    "彼得罗维奇：能打包带走吗？\n我说的是整台机器。"),
                new Line("Петрович: В мою наливай. У неё ручка проверенная.",
                    "Petrovich: Here, use my mug. I trust the handle.",
                    "彼得罗维奇：倒我杯子里，这把手我信得过。"),
                new Line("Петрович: В меню есть «крепкий» и «согласовать всё».",
                    "Petrovich: The buttons say “Strong” and “Approve all.”",
                    "彼得罗维奇：菜单上写着“特浓”和“全部批准”。"),
                new Line("Петрович: О, коллега. Тоже сначала шумит, потом работает.",
                    "Petrovich: A kindred spirit. Makes a fuss, then gets to work.",
                    "彼得罗维奇：知音啊。也是先嚷嚷一阵再干活。")
            },
            [PingTargetCategory.EmptyOrGeneric] = new[]
            {
                new Line("Петрович: Сбор здесь. Кто первый, тот и за старшего.",
                    "Petrovich: Meet here. First one in gets to be in charge.",
                    "彼得罗维奇：在这儿集合。先到的当组长。"),
                new Line("Петрович: Место встречи отметил. Теперь бы вспомнить с кем.",
                    "Petrovich: Marked the meeting spot. Who am I meeting again?",
                    "彼得罗维奇：碰头地点标好了。我要见谁来着？"),
                new Line("Петрович: Тут хорошо. Никто не просит включить камеру.",
                    "Petrovich: Nice spot. Nobody’s asking me to turn my camera on.",
                    "彼得罗维奇：这儿不错。没人催我开摄像头。"),
                new Line("Петрович: Я сюда зачем шёл?\nА, вспомнил. Метку поставить.",
                    "Petrovich: Why did I come here?\nRight. To leave a marker.",
                    "彼得罗维奇：我来这儿干嘛？\n想起来了，做个标记。"),
                new Line("Петрович: Здесь тихо. Закажем сюда тишины ещё на час.",
                    "Petrovich: It’s quiet here. Let’s book another hour of quiet.",
                    "彼得罗维奇：这里真安静。再续一小时的安静吧。"),
                new Line("Петрович: Точка на месте. Я пошёл.",
                    "Petrovich: The pin’s here. I’m off.",
                    "彼得罗维奇：标记留下了。我走了。")
            }
        };

        private static readonly Line[] SyncToastLines =
        {
            new Line("За тех, кто на минутку и уже третий год с нами!",
                "To everyone who stopped by for a minute three years ago!",
                "敬三年前说只来一分钟的各位！"),
            new Line("За того, кто нашёл, где выключить микрофон!",
                "To whoever found the mute button!",
                "敬终于找到静音键的人！"),
            new Line("Кружки вверх! А то стол горячий.",
                "Mugs up! The desk is hot.",
                "举杯！桌子烫。"),
            new Line("За чайник! Он первый поднял вопрос о перерыве.",
                "To the kettle! It called the break first.",
                "敬水壶！它第一个提议休息。"),
            new Line("За того, кто написал инструкцию на одной странице!",
                "To the one who fit the instructions on one page!",
                "敬把说明书写成一页的人！"),
            new Line("За свободный стул рядом с розеткой!",
                "To an empty chair by a power outlet!",
                "敬插座旁的空椅子！"),
            new Line("За отпуск, в котором я забыл пароль!",
                "To a holiday long enough to forget my password!",
                "敬长到足以忘掉密码的假期！"),
            new Line("За встречу, которую заменили сообщением!",
                "To the meeting that became a message!",
                "敬那场改成一条消息的会议！"),
            new Line("За тех, кто придержал нам лифт!",
                "To whoever held the lift for us!",
                "敬帮我们按住电梯的人！"),
            new Line("За жабыча! Единственный, кто не перебивает.",
                "To the frog! The only one who lets me finish.",
                "敬小蛙！只有它不打断我。"),
            new Line("За коллег, которые сначала спрашивают, чей это йогурт!",
                "To colleagues who ask whose yogurt it is first!",
                "敬吃酸奶之前先问是谁的同事！"),
            new Line("За то, чтоб завтра было что вспомнить!",
                "Here’s to having a story to tell tomorrow!",
                "愿明天有故事可讲！")
        };
    }
}
