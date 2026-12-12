"""Keep the historical locale generator aligned with today's tracker and HR shop."""

# The offline generator starts from pre-rebalance backups, including old literal
# price labels in all_pairs. Retire only those keys, not live format strings.
OBSOLETE = {
    "Джаба-жаба ($1)", "Кэш-квакушка ($2)", "Краш-лягух 500 ($4 — Сачок!)", "Золотой Хотфикс ($8 — Сачок!)",
    "Урон 12. До 3 Джаба-жаб ($1–$8) и стажёры",
    "Касса пуста — $0. Вайбкодеры попрятались, но из серверной по полу скачут Джаба-жабы. Схвати 3 штуки руками [E] или ЛКМ — они по $1–$2.",
    "Легендарная отладочная жаба с позолоченной платой из старого сейфа «ЭНТРОПИК». Терминал платит $8 без вопросов.",
    "Выскальзывает из голых рук — нужен Сачок за $3 в Арсенале [U].",
    "Выскальзывает из голых рук — нужен Сачок за $15 в Арсенале [U].",
    "Редкий гость у серверных стоек — сдай за $8. Нужен Сачок ($3).",
    "Кэш-жабыч ($25)", "Краш-жабыч 500 ($40 — Сачок!)",
    "Золотой Хотфикс-жабыч ($65 — Сачок!)", "Жабыч-баг ($15)",
    "Урон 12. До 3 Джаба-жаб ($15–$65) и стажёры",
    "Сдай 3 Джаба-жабы разом: баг-трекер добавит $12 на первый сачок",
    "Есть первая! Ещё пару штук — и хватит на Сачок.",
    "Вероника: Лови Джаба-жаб и сдавай в Баг-трекер — накопишь на Сачок и пойдём выбивать кассу!",
    "Хватает на Сачок ($15) у Вероники или в Арсенале [U]",
    "Герой: Неплохой навар с жабычей! Хватаю Сачок за $15 — или сразу иду трясти вайб-кодеров в опенспейсе.",
    "ИИ: вместо одного бага — четыре мини-жабыча. Награда за поимку удвоена.",
    "Редкий гость у серверных стоек — сдай за $8. Нужен Сачок ($15).",
}

TEXT = {
    ("frog_hopper", "hint"): (
        "Ловится голыми руками [E]. Сдай в Баг-трекер за $1.",
        "Catch by hand [E]. Turn in at the Bug Tracker for $1.",
        "徒手捕捉 [E]，交到漏洞追踪器可获得 $1。"),
    ("frog_crash", "hint"): (
        "Выскальзывает из голых рук — купи Сачок за $15 у Вероники!",
        "Too slippery for bare hands — buy the Capture Net ($15) from Veronika!",
        "太滑了徒手抓不住——花 $15 找维罗妮卡买捕虫网！"),
    ("frog_hotfix", "hint"): (
        "Редкий гость у серверных стоек — сдай за $1. Нужен Сачок ($15).",
        "Rarely seen near the server racks. Worth $1. Requires the $15 net.",
        "服务器机柜旁的稀客，价值 $1。需要捕网（$15）。"),
    ("frog_hotfix", "bio"): (
        "Легендарная отладочная жаба с позолоченной платой из старого сейфа «ЭНТРОПИК». Терминал платит $1 без вопросов.",
        "A legendary debugging frog with a gold board from ENTROPIC's old safe. The terminal pays $1, no questions asked.",
        "从熵能旧保险柜里溜出来的传奇调试蛙，配有镀金电路板。终端二话不说就付 $1。"),
    ("CaptureNet", "detail"): (
        "Урон 12. Ловит редких жабычей и стажёров",
        "12 damage. Catches rare bug-frogs and interns.",
        "伤害12。捕捉稀有漏洞蛙和实习生。"),
}

RUNTIME = [
    ("Кэш-жабыч (${0})", "Cache-Frog (${0})", "缓存蛙（${0}）"),
    ("Краш-жабыч 500 (${0} — Сачок!)", "Crash-Frog 500 (${0} — Net!)", "崩溃蛙 500（${0}，需要捕网！）"),
    ("Золотой Хотфикс-жабыч (${0} — Сачок!)", "Golden Hotfix-Frog (${0} — Net!)", "金色热修复蛙（${0}，需要捕网！）"),
    ("Жабыч-баг (${0})", "Bug-Frog (${0})", "故障蛙（${0}）"),
    ("[E] Жабычи: {0}. Сдать за ${1}", "[E] Bug-frogs: {0}. Turn in for ${1}", "[E] 提交 {0} 只漏洞蛙，领取 ${1}"),
    ("Поймай жабыча у ресепшена [E]. Сачок пока не нужен.",
     "Catch a bug-frog near reception [E]. No net needed yet.", "在前台附近抓一只漏洞蛙 [E]，暂时不需要网。"),
    ("Сдай жабычей в Баг-трекер у ресепшена [E].",
     "Deposit bug-frogs at the Bug Tracker by reception [E].", "把漏洞蛙交给前台旁的漏洞追踪器 [E]。"),
    ("Открой магазин у Вероники [E]. Гранта HR хватит на сачок.",
     "Open Veronika’s shop [E]. The HR grant covers a net.", "打开维罗妮卡的商店 [E]。人事补贴足够买捕网。"),
    ("Купи сачок у Вероники за $15 [E]. Откроется западное крыло.",
     "Buy the $15 net from Veronika [E] to open the west wing.", "找维罗妮卡花 $15 买捕网 [E]，打开西翼。"),
    ("Герой: За баги теперь платят? А у нас за них премии лишали!",
     "Hero: They pay you for bugs now? We used to lose our bonuses over those!",
     "主角：现在有漏洞还能拿钱？我们那会儿可要扣奖金！"),
    ("ИИ: вместо одного бага — четыре мини-жабыча. За каждого — $1.",
     "AI: one bug became four mini-frogs. $1 each.", "AI：一个错误变成了四只迷你故障蛙。每只 1 美元。"),
    ("Сдача жабычей", "Bug-frogs turned in", "提交漏洞蛙"),
]


def reconcile_frogs(game, en, zh):
    changes = []
    for key in OBSOLETE:
        en.pop(key, None)
        zh.pop(key, None)
    for ru, eng, chi in RUNTIME:
        en[ru], zh[ru] = eng, chi
    for group in ("vibeCoderSpecies", "weapons"):
        for i, row in enumerate(game[group]):
            fields = {}
            if row.get("isFrog"):
                fields.update(bonusPayout=1, salePrice=1)
            for (item, stem), (ru, eng, chi) in TEXT.items():
                if row["id"] != item:
                    continue
                old = row[stem + "Ru"]
                if old != ru:
                    en.pop(old, None)
                    zh.pop(old, None)
                fields[stem + "Ru"], fields[stem + "En"] = ru, eng
                en[ru], zh[ru] = eng, chi
            for key, value in fields.items():
                if row[key] != value:
                    changes.append({"path": f"/{group}/{i}/{key}", "before": row[key], "after": value})
                    row[key] = value
    return changes
