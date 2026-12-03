from pathlib import Path
import shutil

project = Path(r'C:/Users/se-20/.gemini/antigravity/scratch/HowToVibeCoder_Unity')
stage = Path(r'D:/Codex/2026-11-30/x20/work/staging/department_depth')
stage.mkdir(exist_ok=True)
runtime = project / 'Assets/Scripts/Runtime'

def load(name):
    return (runtime / name).read_text(encoding='utf-8-sig')

def write(name, text):
    (stage / name).write_text(text, encoding='utf-8')

def between(text, start, end, value):
    a = text.index(start); b = text.index(end, a)
    return text[:a] + value + text[b:]

s = load('Floor3/Floor3Director.cs')
s = s.replace('using System.Collections.Generic;\n', '').replace('using HowToVibeCoder.Entities;\n', '')
s = between(s, '        private float _spawnTimer;', '        public int FloorIndex', '''        // Existing field names remain readable by pre-depth campaign saves.
        private static readonly int[] CoolingOrder = { 1, 2, 0 };
        public int NextCoolingValve => CoolingOrder[Mathf.Clamp(Count(CoolingMask), 0, 2)];
''')
s = s.replace(': LocalizationDB.FormatT("Биржевая линия: {0}/3 жабыча   Предохранители: {1}/3   Охлаждение: {2}/3", "Exchange feed: {0}/3 bug-frogs   Fuses: {1}/3   Cooling: {2}/3", FrogsDelivered, Count(FuseMask), Count(CoolingMask));', ''' : !PowerOnline ? string.Format(LocalizationDB.T("Собери предохранители {0}/3 и включи питание у сервисной панели.", "Collect fuses {0}/3 and restore power at the service panel.", "收集保险丝 {0}/3，然后在检修面板接通电源。"), Count(FuseMask))
            : CoolingMask != 7 ? string.Format(LocalizationDB.T("Охлаждение {0}/3. Порядок II → III → I. Следующий клапан: {1}.", "Cooling {0}/3. Order II → III → I. Next valve: {1}.", "冷却回路 {0}/3。顺序 II → III → I。下一个阀门：{1}。"), Count(CoolingMask), NextCoolingValve + 1)
            : LocalizationDB.T("Контуры синхронизированы. Подтверди биржевую линию у Кристины.", "Circuits synchronized. Confirm the exchange feed at Kristina's terminal.", "回路已同步。前往克里斯蒂娜的终端确认行情数据。" );''')
s = between(s, '            Elapsed += Time.deltaTime;', '        public bool CollectFuse', '''            Elapsed += Time.deltaTime;
        }
        public void Briefing()
        {
            Briefed = true;
            Banner("Кристина: Верни три GPU-предохранителя и подай питание. Затем открой охлаждение в порядке II, III, I: сначала обратка, потом насос, затем серверы. Подтверди синхронизацию у биржевого терминала. Курс живой — момент расчёта выбираешь сам.",
                "Kristina: Recover three GPU fuses and restore power. Open cooling in order II, III, I: return line, pump, then servers. Confirm synchronization at the exchange terminal. The token rate is live — you choose when to settle.",
                "克里斯蒂娜：找回三枚 GPU 保险丝并接通电源。按 II、III、I 的顺序开启冷却：回流、泵、服务器。然后在行情终端确认同步。汇率实时变化，结算时机由你决定。");
        }
        // Compatibility entry point for older scene bindings. No frog consumption.
        public void SubmitFrogs() => ConfirmMarketFeed();
        public void ConfirmMarketFeed()
        {
            if (FeedOnline) { Banner("Биржевая линия уже синхронизирована.", "The exchange feed is already synchronized.", "行情数据已同步。"); return; }
            if (!PowerOnline || CoolingMask != 7)
            { Banner("Сначала подай питание и открой охлаждение II → III → I. Иначе котировки теряются при перегреве.", "Restore power and open cooling II → III → I first. Overheating would otherwise drop the quotes.", "先接通电源，再按 II → III → I 开启冷却，否则过热会导致行情丢失。"); return; }
            FeedOnline = true; Reward();
            Banner("Котировки синхронизированы. Ферма готова к запуску.", "Quotes synchronized. The farm is ready to start.", "行情同步完成。矿场可以启动。");
        }
''')
s = s.replace('            if (PowerOnline) return;', '            if (PowerOnline) { CoolingInstructions(); return; }')
s = s.replace('            PowerOnline = true; Reward();', '            PowerOnline = true; Reward(); CoolingInstructions();')
s = between(s, '        public void RegisterCooling', '        public void BeginBoss', '''        private void CoolingInstructions() => Banner("Питание есть. Открой клапаны II → III → I: обратка, насос, серверы. Ошибка сбросит только последовательность.",
            "Power restored. Open valves II → III → I: return, pump, servers. A wrong valve resets only the sequence.", "电源已接通。按 II → III → I 开阀：回流、泵、服务器。开错只会重置顺序。");
        public bool RegisterCooling(int index)
        {
            if (index < 0 || index > 2) return false;
            if (!PowerOnline) { Banner("Сначала восстанови питание сервисной панели.", "Restore power at the service panel first.", "先在检修面板接通电源。"); return false; }
            if (CoolingMask == 7) return true;
            if (index != NextCoolingValve)
            {
                CoolingMask = 0;
                Banner("Давление сброшено. Начни заново: II → III → I.", "Pressure released. Start again: II → III → I.", "压力已释放。请重新按 II → III → I 操作。"); return false;
            }
            CoolingMask |= 1 << index;
            if (CoolingMask == 7)
            {
                Reward(); Banner("Охлаждение синхронизировано. Подтверди котировки у биржевого терминала.", "Cooling synchronized. Confirm the quotes at the exchange terminal.", "冷却已同步。请在行情终端确认数据。");
            }
            else GameStateManager.Instance?.RequestBanner(string.Format(LocalizationDB.T("Контур принят. Следующий клапан: {0}.", "Circuit accepted. Next valve: {0}.", "回路已确认。下一个阀门：{0}。"), NextCoolingValve + 1), 4f);
            return true;
        }
''')
s = s.replace('private static void Banner(string ru, string en) => GameStateManager.Instance?.RequestBanner(LocalizationDB.T(ru, en), 5f);', 'private static void Banner(string ru, string en, string zh = null) => GameStateManager.Instance?.RequestBanner(zh == null ? LocalizationDB.T(ru, en) : LocalizationDB.T(ru, en, zh), 5f);')
s = s.replace('private sealed class Save { public bool', 'private sealed class Save { public int FlowVersion; public bool')
s = s.replace('new Save { Briefed = Briefed', 'new Save { FlowVersion = 2, Briefed = Briefed')
s = s.replace('            if (Boss) Boss.RestoreState(data.Boss);', '''            if (data.FlowVersion < 2 && CoolingMask != 7)
            {
                // Preserve the number of legacy completed loops; align them with the new order.
                int completed = Count(CoolingMask); CoolingMask = 0;
                for (int i = 0; i < completed; i++) CoolingMask |= 1 << CoolingOrder[i];
            }
            if (Boss) Boss.RestoreState(data.Boss);''')
write('Floor3Director.cs', s)

s = load('Floor4/Floor4Director.cs')
s = s.replace('using System.Collections.Generic;\n', '').replace('using HowToVibeCoder.Entities;\n', '')
s = between(s, '        private readonly List<BugFrogNPC>', '        public int FloorIndex', '''        public int AuditMask, EvidenceChoice;
        public int AuditCount => (AuditMask & 1) + ((AuditMask >> 1) & 1) + ((AuditMask >> 2) & 1);
''')
s = s.replace(': LocalizationDB.FormatT("Утечки: {0}/3   Биоключи: {1}/2   Лазерные узлы: {2}/3", "Leaks: {0}/3   Biometric keys: {1}/2   Laser nodes: {2}/3", FrogsDelivered, (KeyMask & 1) + ((KeyMask >> 1) & 1), (LaserMask & 1) + ((LaserMask >> 1) & 1) + ((LaserMask >> 2) & 1));', ''' : !LeaksSealed ? string.Format(LocalizationDB.T("Журналы аудита {0}/3. Сравни улики и выбери причину утечки у Виктории.", "Audit logs {0}/3. Compare the evidence and identify the leak at Viktoria's desk.", "审计日志 {0}/3。比较证据，在维多利亚的桌旁判断泄漏原因。"), AuditCount)
            : LocalizationDB.FormatT("Биоключи: {0}/2   Лазерные узлы: {1}/3", "Biometric keys: {0}/2   Laser nodes: {1}/3", (KeyMask & 1) + ((KeyMask >> 1) & 1), (LaserMask & 1) + ((LaserMask >> 1) & 1) + ((LaserMask >> 2) & 1));''')
s = between(s, '        private void Update()', '        public bool CollectKey', '''        public void Briefing()
        {
            Briefed = true;
            Banner("Виктория: Сверь журналы трёх удалённых терминалов и выбери причину утечки на стойке аудита. Два биоключа откроют полиграф; три лазерных узла — путь к архиву. В бою сначала разбей камеры Хранителя.",
                "Viktoria: Compare logs from three remote terminals and identify the leak at the audit desk. Two biometric keys unlock the polygraph; three laser nodes clear the archive route. In combat, destroy the Warden's cameras first.",
                "维多利亚：核对三个远程终端的日志，在审计台判断泄漏原因。两枚生物密钥用于测谎仪，关闭三个激光节点可通往档案室。战斗时先摧毁守卫的摄像头。");
        }
        public void ReadAuditTerminal(int index)
        {
            if (index < 0 || index > 2) return;
            AuditMask |= 1 << index;
            switch (index)
            {
                case 0: Banner("Журнал 1/3: личные биоключи сотрудников не покидали сейф. Входы подписаны исправно.", "Log 1/3: employee biometric keys never left the safe. Personal sign-ins have valid signatures.", "日志 1/3：员工生物密钥从未离开保险柜。个人登录签名有效。"); break;
                case 1: Banner("Журнал 2/3: один сервисный токен запросил архив с двух узлов в одну секунду.", "Log 2/3: the same service token requested the archive from two nodes in the same second.", "日志 2/3：同一服务令牌在同一秒从两个节点请求访问档案。"); break;
                case 2: Banner("Журнал 3/3: повторный запрос принят без нового одноразового кода. Сервисный токен можно воспроизвести.", "Log 3/3: a repeated request was accepted without a new one-time code. The service token can be replayed.", "日志 3/3：重复请求未使用新的一次性验证码也被接受。服务令牌可被重放。"); break;
            }
        }
        // Preserve the legacy scene entry point while replacing the repeated frog objective.
        public void SubmitFrogs() => ChooseEvidence(1);
        public void ChooseEvidence(int choice)
        {
            if (LeaksSealed) { Banner("Причина установлена. Сервисный токен отозван, утечка закрыта.", "Cause confirmed. Service token revoked; leak sealed.", "原因已确认。服务令牌已撤销，泄漏已封堵。"); return; }
            if (AuditMask != 7) { Banner("Сначала прочитай все три журнала удалённых терминалов.", "Read all three remote-terminal logs first.", "请先阅读三个远程终端的日志。"); return; }
            if (choice != 2)
            { Banner("Личные ключи не покидали сейф. Сравни время запросов и проверку одноразового кода.", "Personal keys never left the safe. Compare request times and the one-time-code check.", "个人密钥从未离开保险柜。请比较请求时间和一次性验证码检查。"); return; }
            EvidenceChoice = choice; LeaksSealed = true; Reward();
            Banner("Верно: повтор сервисного токена. Токен отозван, для каждого запроса включён одноразовый код.", "Correct: service-token replay. The token is revoked and each request now requires a one-time code.", "正确：服务令牌重放。令牌已撤销，每次请求现在都需要一次性验证码。");
        }
''')
s = s.replace('private static void Banner(string ru, string en) => GameStateManager.Instance?.RequestBanner(LocalizationDB.T(ru, en), 5f);', 'private static void Banner(string ru, string en, string zh = null) => GameStateManager.Instance?.RequestBanner(zh == null ? LocalizationDB.T(ru, en) : LocalizationDB.T(ru, en, zh), 5f);')
s = s.replace('private sealed class Save { public bool', 'private sealed class Save { public int FlowVersion, AuditMask, EvidenceChoice; public bool')
s = s.replace('new Save { Briefed = Briefed', 'new Save { FlowVersion = 2, AuditMask = AuditMask, EvidenceChoice = EvidenceChoice, Briefed = Briefed')
s = s.replace('            if (Boss) Boss.RestoreState(data.Boss);', '''            AuditMask = data.FlowVersion >= 2 ? data.AuditMask & 7 : LeaksSealed ? 7 : (1 << FrogsDelivered) - 1;
            EvidenceChoice = data.FlowVersion >= 2 ? data.EvidenceChoice : LeaksSealed ? 2 : 0;
            if (Boss) Boss.RestoreState(data.Boss);''')
write('Floor4Director.cs', s)

for floor, file in [(2, 'Floor2InteractableStation'), (3, 'Floor3Station'), (4, 'Floor4Station')]:
    s = load(f'Floor{floor}/{file}.cs')
    extra = ', AuditTerminal, EvidenceReplay' if floor == 4 else ''
    s = s.replace(', Exit }', ', Exit, UpgradeTerminal' + extra + ' }')
    needle = f'            Floor{floor}StationKind.Briefing =>'
    s = s.replace(needle, f'''            Floor{floor}StationKind.UpgradeTerminal => LocalizationDB.T("[E] Арсенал: купить снаряжение и улучшения", "[E] Arsenal: buy equipment and upgrades", "[E] 军械库：购买装备和升级"),
''' + needle)
    needle = f'                case Floor{floor}StationKind.Briefing:'
    director = 'director' if floor == 2 else 'd'
    s = s.replace(needle, f'''                case Floor{floor}StationKind.UpgradeTerminal:
                    if ({director}.BossActive) {{ GameStateManager.Instance.RequestBanner(LocalizationDB.T("Арсенал закрыт на время боя.", "The arsenal is locked during combat.", "战斗期间军械库关闭。"), 3f); break; }}
                    GameStateManager.Instance.SetScreen(GameScreen.Shop); break;
''' + needle)
    if floor == 3:
        s = s.replace('LocalizationDB.T("[E] Сдать жабычей в биржевую линию", "[E] Submit bug-frogs to the exchange feed")', 'LocalizationDB.T("[E] Подтвердить синхронизацию котировок", "[E] Confirm quote synchronization", "[E] 确认行情同步")')
        s = s.replace('LocalizationDB.T("[E] Открыть криоклапан", "[E] Open cryo valve")', 'string.Format(LocalizationDB.T("[E] Открыть криоклапан {0}", "[E] Open cryo valve {0}", "[E] 打开冷却阀 {0}"), Index + 1)')
        s = s.replace('case Floor3StationKind.ExchangeFeed: d.SubmitFrogs();', 'case Floor3StationKind.ExchangeFeed: d.ConfirmMarketFeed();')
        s = s.replace('            Floor3Director.Instance.RegisterCooling(Index);', '            if (!Floor3Director.Instance.BossActive && !Floor3Director.Instance.RegisterCooling(Index)) return;')
    if floor == 4:
        s = s.replace('LocalizationDB.T("[E] Закрыть утечки: сдать трёх жабычей", "[E] Seal leaks: submit three bug-frogs")', 'LocalizationDB.T("[E] Вывод: украдены личные ключи", "[E] Conclusion: personal keys were stolen", "[E] 结论：个人密钥被盗")')
        # Match the current authored prompt exactly even if wording differs.
        lines = s.splitlines()
        for i, line in enumerate(lines):
            if 'Floor4StationKind.LeakIntake =>' in line:
                lines[i] = '            Floor4StationKind.LeakIntake => LocalizationDB.T("[E] Вывод: украдены личные ключи", "[E] Conclusion: personal keys were stolen", "[E] 结论：个人密钥被盗"),'
        s = '\n'.join(lines) + '\n'
        s = s.replace('            Floor4StationKind.Briefing =>', '''            Floor4StationKind.AuditTerminal => string.Format(LocalizationDB.T("[E] Прочитать журнал аудита {0}", "[E] Read audit log {0}", "[E] 阅读审计日志 {0}"), Index + 1),
            Floor4StationKind.EvidenceReplay => LocalizationDB.T("[E] Вывод: повтор сервисного токена", "[E] Conclusion: service-token replay", "[E] 结论：服务令牌重放"),
            Floor4StationKind.Briefing =>''')
        s = s.replace('                case Floor4StationKind.Briefing:', '''                case Floor4StationKind.AuditTerminal: d.ReadAuditTerminal(Index); break;
                case Floor4StationKind.EvidenceReplay: d.ChooseEvidence(2); break;
                case Floor4StationKind.Briefing:''')
    write(file + '.cs', s)

shutil.copyfile(Path(__file__).parent.parent / 'staging/floor_review/compile_staged.py', stage / 'compile_staged.py')
print('Staged department depth sources only; live project unchanged.')
