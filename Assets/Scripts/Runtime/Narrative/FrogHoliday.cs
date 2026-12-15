using System;
using HowToVibeCoder.Core;
using HowToVibeCoder.Soul;

namespace HowToVibeCoder.Narrative
{
    // Five props on the left are imaginary. Only the existing right-hand
    // catalogue can spend money or install the real items.
    internal sealed class FrogHoliday
    {
        internal static readonly bool Enabled =
            Array.IndexOf(Environment.GetCommandLineArgs(), "-storyClassicDecor") < 0;
        private const int Shift = 17; // 0..16: lobby, lift, witnesses, vacancy and interview
        private const int Mask = 7 << Shift;
        private static readonly HubDecorId[] Route =
        {
            HubDecorId.GoldenBugAquarium, HubDecorId.WallCarpet, HubDecorId.EntropicNeonSign,
            HubDecorId.MonitorCactus, HubDecorId.CoffeeBar
        };

        // A replay can never take the earned postcard out of the save.
        private int _replay = -1;
        private HubDecorId? _aside;
        internal bool Replaying => _replay >= 0;
        internal int Revision { get; private set; }
        internal int Knocks { get; private set; }

        internal bool Knock(GameStateManager game, int revision)
        {
            if (!Live(game, revision) || Page(game) != Route.Length || Knocks >= 2) return false;
            ++Knocks;
            ++Revision;
            return true;
        }

        internal int Picture(GameStateManager game) => Knocks > 0 ? 7 : Page(game) + 1;

        internal int Page(GameStateManager game)
        {
            if (Replaying) return _replay;
            int p = (game.StoryBeatsMask & Mask) >> Shift;
            return p <= Route.Length ? p : 0;
        }

        internal static bool Used(int page, HubDecorId id)
        {
            int at = Array.IndexOf(Route, id);
            return at < 0 || at < page;
        }

        private bool Live(GameStateManager game, int revision) =>
            Enabled && game != null && game.HasStartedShift && game.CurrentScreen == GameScreen.Shop &&
            !GameSaveSystem.IsLoadPending && revision == Revision;

        internal bool Choose(GameStateManager game, int revision, HubDecorId choice)
        {
            if (!Live(game, revision)) return false;
            int page = Page(game);
            if (page >= Route.Length || Used(page, choice)) return false;
            ++Revision;
            if (Route[page] != choice)
            {
                _aside = choice;
                return true;
            }
            _aside = null;
            if (Replaying)
                _replay = page + 1 == Route.Length ? -1 : page + 1;
            else
                game.StoryBeatsMask = (game.StoryBeatsMask & ~Mask) | ((page + 1) << Shift);
            return true;
        }

        internal bool ToggleReplay(GameStateManager game, int revision)
        {
            if (!Live(game, revision) || (!Replaying && Page(game) != Route.Length)) return false;
            _aside = null;
            if (Knocks > 0) Knocks = 0;
            else _replay = Replaying ? -1 : 0;
            ++Revision;
            return true;
        }

        internal string Title => Knocks > 0
            ? LocalizationDB.T("СЛУЖБА ПОДДЕРЖКИ", "HELP DESK", "技术支持")
            : LocalizationDB.T("ОТПУСК ЖАБЫЧА", "FROG ON LEAVE", "小蛙休假记");

        internal string Notice => Knocks switch
        {
            1 => LocalizationDB.T("ПОСТУЧАТЬ ЕЩЁ РАЗ", "KNOCK AGAIN", "再敲一次"),
            2 => LocalizationDB.T("Вероника: Так и запишем. Плавающий баг.",
                "Veronika: Right. An intermittent bug. Comes and goes with the tide.",
                "维罗妮卡：记下了，时隐时现的浮动漏洞。"),
            _ => LocalizationDB.T("До обеда дежурит золотой баг. Постучать по стеклу",
                "Gold bug on duty till lunch. Tap on the glass", "午饭前由金色程序虫值班。敲敲玻璃")
        };

        internal static string Item(HubDecorId id) => id switch
        {
            HubDecorId.WallCarpet => LocalizationDB.T("Ковёр", "Rug", "挂毯"),
            HubDecorId.CoffeeBar => LocalizationDB.T("Кофе-бар", "Coffee bar", "咖啡吧"),
            HubDecorId.GoldenBugAquarium => LocalizationDB.T("Аквариум", "Fish tank", "水族箱"),
            HubDecorId.EntropicNeonSign => LocalizationDB.T("Неон", "Neon", "霓虹灯"),
            HubDecorId.MonitorCactus => LocalizationDB.T("Кактус", "Cactus", "仙人掌"),
            _ => string.Empty
        };

        internal string Question(int page) => Knocks > 0
            ? LocalizationDB.T("Поддержка на глубине", "Deep technical support", "深水技术支持")
            : BeachQuestion(page);

        private static string BeachQuestion(int page) => page switch
        {
            0 => LocalizationDB.T("Где в офисе раздобыть море?", "Where do we find a sea in this office?", "办公室里哪里有海？"),
            1 => LocalizationDB.T("Что постелить вместо пляжного полотенца?", "What would make a good beach towel?", "拿什么当沙滩巾？"),
            2 => LocalizationDB.T("Чем заменить солнце?", "What could stand in for the sun?", "拿什么当太阳？"),
            3 => LocalizationDB.T("Где взять тень от пальмы?", "What could pass for a shady palm tree?", "哪里有棕榈树荫？"),
            4 => LocalizationDB.T("Куда бежать за айс-латте?", "Where can we get an iced latte?", "去哪儿买冰拿铁？"),
            _ => LocalizationDB.T("Привет с ресепшена!", "Greetings from Reception!", "来自前台的问候！")
        };

        internal readonly struct Exchange
        {
            internal readonly string First, Second;
            internal readonly bool PetrovichFirst;
            private readonly bool _bug;
            internal Exchange(bool petrovich, string first, string second, bool bug = false)
            {
                PetrovichFirst = petrovich;
                _bug = bug;
                First = first;
                Second = second;
            }

            internal string Speaker(bool first) => !first && _bug
                ? LocalizationDB.T("ЗОЛОТОЙ БАГ", "GOLD BUG", "金色程序虫")
                : first == PetrovichFirst
                ? LocalizationDB.T("ПЕТРОВИЧ", "PETROVICH", "彼得罗维奇")
                : LocalizationDB.T("ВЕРОНИКА", "VERONIKA", "维罗妮卡");
        }

        internal Exchange Lines(int page) => Knocks switch
        {
            1 => new Exchange(true,
                LocalizationDB.T("Стучу, а в ответ тишина.", "I knock. Nothing happens.", "敲了半天，没声音。"),
                LocalizationDB.T("У меня не воспроизводится.", "Can't reproduce it here.", "我这边无法复现。"), true),
            2 => new Exchange(true,
                LocalizationDB.T("А сейчас?", "How about now?", "现在呢？"),
                LocalizationDB.T("Через раз. Когда всплываю.", "Only when I come up for air.", "时有时无。\n浮上来才听得到。"), true),
            _ => AtReception(page)
        };

        private Exchange AtReception(int page) => (page, _aside) switch
        {
            (0, HubDecorId.WallCarpet) => new Exchange(true,
                LocalizationDB.T("Море волнуется раз…", "Look at those waves!", "海上起浪啦！"),
                LocalizationDB.T("Это ворс. Погладь в другую сторону.", "That's the pile. Brush it the other way.", "那是绒毛。\n反过来捋捋。")),
            (0, HubDecorId.CoffeeBar) => new Exchange(false,
                LocalizationDB.T("Он уже нырял в двойной эспрессо.", "He dove into a double espresso once.", "他上次跳进\n双份浓缩咖啡里了。"),
                LocalizationDB.T("Помню. До среды ловили.", "I remember. Took till Wednesday to catch him.", "记得。\n追到周三才抓住他。")),
            (0, HubDecorId.EntropicNeonSign) => new Exchange(true,
                LocalizationDB.T("А волны есть?", "Any waves?", "有浪吗？"),
                LocalizationDB.T("Электромагнитные.", "Electromagnetic ones.", "有，电磁波。")),
            (0, HubDecorId.MonitorCactus) => new Exchange(true,
                LocalizationDB.T("Морской ёж!", "A sea urchin!", "海胆！"),
                LocalizationDB.T("С ёжиком разобрались. Теперь ищи море.", "We've got the urchin. Now find the sea.", "胆找到了，海呢？")),
            (1, HubDecorId.CoffeeBar) => new Exchange(true,
                LocalizationDB.T("Лежак с подогревом.", "A heated sunbed.", "加热躺椅。"),
                LocalizationDB.T("И с пенкой до ушей.", "With foam up to his ears.", "奶泡都漫到耳朵了。")),
            (1, HubDecorId.EntropicNeonSign) => new Exchange(true,
                LocalizationDB.T("На вывеске не спится?", "Can't sleep on the sign?", "睡在招牌上不行吗？"),
                LocalizationDB.T("Он глаза закрыл. Она нет.", "He shut his eyes. It didn't.", "他闭眼了，\n灯可没闭。")),
            (1, HubDecorId.MonitorCactus) => new Exchange(false,
                LocalizationDB.T("Он просил иголку.", "He asked for a needle.", "他是要一根针。"),
                LocalizationDB.T("Чтоб пришить пуговицу. Одну!", "To sew a button back on. Just one!", "缝扣子用的。\n一根就够啦！")),
            (2, HubDecorId.CoffeeBar) => new Exchange(true,
                LocalizationDB.T("Греет же!", "It's hot!", "这不挺热吗！"),
                LocalizationDB.T("Нам бы светило, а не кипятило.", "We need a tan, not a steam clean.", "要日晒，\n不是要清蒸。")),
            (2, HubDecorId.MonitorCactus) => new Exchange(false,
                LocalizationDB.T("Видишь, как к окну тянется?", "See it leaning toward the window?", "看它使劲往窗边伸？"),
                LocalizationDB.T("Тоже солнце ищет.", "Looking for the sun too.", "它也在找太阳。")),
            (3, HubDecorId.CoffeeBar) => new Exchange(true,
                LocalizationDB.T("Вон у бара тень.", "There's shade by the bar.", "咖啡吧边上有阴凉。"),
                LocalizationDB.T("Это очередь. Она движется.", "That's the queue. It moves.", "那是排队的人影。\n会动的。")),
            (0, _) => new Exchange(false,
                LocalizationDB.T("Я ему дала отгул до обеда.", "I gave him the morning off.", "我批了他半天假。"),
                LocalizationDB.T("А он уже на море собрался.", "And he's packed for the seaside.", "他都收拾好行李\n要去海边了。")),
            (1, _) => new Exchange(true,
                LocalizationDB.T("У вас в море баг.", "There's a bug in your sea.", "你们海里\n有个程序虫。"),
                LocalizationDB.T("Это спасатель.", "That's the lifeguard.", "那是救生员。")),
            (2, _) => new Exchange(false,
                LocalizationDB.T("Я просила расстелить.", "I said lay it out flat.", "我让你把挂毯铺平。"),
                LocalizationDB.T("Он попросил волну.", "He asked for a wave.", "他说想冲浪。")),
            (3, _) => new Exchange(true,
                LocalizationDB.T("Ты ему сколько поставила?", "What did you set it to?", "你给他调了多少？"),
                LocalizationDB.T("Семьсот семьдесят семь. Меньше нет.", "Seven seventy-seven. Lowest setting.", "七百七十七。\n已经是最低档了。")),
            (4, _) => new Exchange(true,
                LocalizationDB.T("И тень есть. И цветочек.", "Shade and a flower. Nice.", "有树荫，还有花。"),
                LocalizationDB.T("Ты бы ему ещё кофе в постель принёс.", "What next? Coffee in bed?", "你干脆把咖啡\n也端到床边吧。")),
            _ => new Exchange(false,
                LocalizationDB.T("А тебе отпуск кто подписал?", "Who signed off on YOUR holiday?", "那你的假是谁批的？"),
                LocalizationDB.T("Мой зам. Вон, на ковре загорает.", "My deputy. The one sunbathing on the rug.", "我副手。\n挂毯上晒太阳那位。"))
        };
    }
}
