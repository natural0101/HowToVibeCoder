"""Prepare display-only cooperative status replacements. No owning writes or network calls."""
from pathlib import Path
import json,hashlib,difflib,re

BASE=Path(__file__).parent
ROOT=Path(r'C:/Users/se-20/.gemini/antigravity/scratch/HowToVibeCoder_Unity')
SOURCE=ROOT/'Assets/Scripts/Runtime/Coop'
receipt={'scope':'status text storage/formatting only; network branches and logs unchanged','sources':{},'replacements':[]}
def sha(b):return hashlib.sha256(b).hexdigest()
def literal(s):return json.dumps(s,ensure_ascii=False)
def msg(ru,en,zh,args=''):
    return 'new CoopStatusMessage('+', '.join(map(literal,(ru,en,zh)))+(', '+args if args else '')+')'
def replace(old,new):
    global text
    assert text.count(old)==1,(name,old,text.count(old))
    text=text.replace(old,new,1);receipt['replacements'].append({'file':name,'old':old,'new':new})
def status(old,ru,en,zh,args=''):
    replace('LastStatus = '+old+';','_lastStatus = '+msg(ru,en,zh,args)+';')

name='SteamCoopTransport.cs';original=(SOURCE/name).read_text(encoding='utf-8-sig');text=original
replace('public string LastStatus { get; private set; } = "Initializing Steam...";',
        'private CoopStatusMessage _lastStatus = '+msg('Подключаем Steam…','Connecting to Steam…','正在连接 Steam…')+';\n        public string LastStatus => _lastStatus.Text;')
status('"LAN / Offline (Batchmode)"','Steam отключён в этом режиме. Доступна локальная сеть.','Steam is disabled in this mode. LAN is available.','此模式已禁用 Steam，可使用局域网。')
status('"Steamworks Packsize mismatch — LAN fallback"','Модуль Steam несовместим. Доступна локальная сеть.','Steam module is incompatible. LAN is available.','Steam 模块不兼容，可使用局域网。')
status('"steam_api64.dll check failed — LAN fallback"','Модуль Steam не загрузился. Доступна локальная сеть.','Steam module could not load. LAN is available.','无法加载 Steam 模块，可使用局域网。')
status('"Steam client offline — LAN fallback"','Steam не подключён. Можно играть по локальной сети.','Steam is offline. You can play over LAN.','Steam 未连接，可通过局域网联机。')
status('$"Steam Online ({LocalSteamName})"','Steam подключён: {0}','Steam connected: {0}','Steam 已连接：{0}','LocalSteamName')
status('$"Steam unavailable ({ex.GetType().Name}) — LAN fallback"','Steam недоступен. Доступна локальная сеть. Причина: {0}','Steam unavailable. LAN is available. Reason: {0}','Steam 不可用，可使用局域网。原因：{0}','ex.GetType().Name')
status('"Steam offline — use LAN Co-op"','Steam не подключён. Создай комнату в локальной сети.','Steam is offline. Create a LAN room.','Steam 未连接，请创建局域网房间。')
status('"Creating Steam Friends Lobby..."','Создаём комнату Steam для друзей…','Creating a Steam room for friends…','正在创建 Steam 好友房间…')
status('$"CreateLobby error: {ex.Message}"','Не удалось создать комнату Steam: {0}','Could not create the Steam room: {0}','无法创建 Steam 房间：{0}','ex.Message')
status('"Steam offline — cannot join Steam lobby"','Для входа в комнату Steam запусти клиент Steam.','Start Steam to join a Steam room.','请启动 Steam 客户端以加入 Steam 房间。')
status('"Invalid Steam lobby ID"','Не удалось найти комнату: неверный номер Steam.','Could not find the room: invalid Steam room ID.','无法找到房间：Steam 房间编号无效。')
status('"Joining Steam Lobby..."','Подключаемся к комнате Steam…','Joining the Steam room…','正在加入 Steam 房间…')
status('$"JoinLobby error: {ex.Message}"','Не удалось войти в комнату Steam: {0}','Could not join the Steam room: {0}','无法加入 Steam 房间：{0}','ex.Message')
replace('LastStatus = IsSteamAvailable ? $"Steam Online ({LocalSteamName})" : "Steam offline";',
    '_lastStatus = IsSteamAvailable\n                    ? '+msg('Steam подключён: {0}','Steam connected: {0}','Steam 已连接：{0}','LocalSteamName')+'\n                    : '+msg('Steam не подключён. Доступна локальная сеть.','Steam is offline. LAN is available.','Steam 未连接，可使用局域网。')+';')
status('"Steam offline — LAN fallback active"','Steam не подключён. Пригласи друзей по IP.','Steam is offline. Invite friends by IP address.','Steam 未连接，请通过 IP 地址邀请好友。')
status('"Steam Invite Overlay opened"','Открыто окно приглашения друзей в Steam.','Steam friend invitations are open.','Steam 好友邀请窗口已打开。')
status('$"Overlay error: {ex.Message}"','Не удалось открыть приглашения Steam: {0}','Could not open Steam invitations: {0}','无法打开 Steam 邀请窗口：{0}','ex.Message')
status('"Steam lobby creation IO failure"','Steam не ответил при создании комнаты. Попробуй ещё раз.','Steam did not respond while creating the room. Try again.','创建房间时 Steam 未响应，请重试。')
status('$"Steam lobby failed ({cb.m_eResult})"','Не удалось создать комнату Steam: {0}','Could not create the Steam room: {0}','无法创建 Steam 房间：{0}','cb.m_eResult')
status('"Steam lobby join IO failure"','Steam не ответил при входе в комнату. Попробуй ещё раз.','Steam did not respond while joining the room. Try again.','加入房间时 Steam 未响应，请重试。')
status('$"Failed to join Steam lobby ({(EChatRoomEnterResponse)cb.m_EChatRoomEnterResponse})"','Не удалось войти в комнату Steam: {0}','Could not join the Steam room: {0}','无法加入 Steam 房间：{0}','(EChatRoomEnterResponse)cb.m_EChatRoomEnterResponse')
status('"Steam Lobby ready — Invite Overlay opened"','Комната Steam готова. Пригласи друзей в открытом окне.','Steam room ready. Invite friends in the open window.','Steam 房间已就绪，请在打开的窗口中邀请好友。')
replace('string roleLabel = IsLobbyOwner ? "Host" : "Guest";\n                LastStatus = $"Steam Lobby ({roleLabel}, {LobbyMemberCount}/3)";',
    '_lastStatus = IsLobbyOwner\n                    ? '+msg('Комната Steam: ты ведущий, игроков {0}/3','Steam room: you are the host, {0}/3 players','Steam 房间：你是房主，{0}/3 名玩家','LobbyMemberCount')+'\n                    : '+msg('Комната Steam: ты гость, игроков {0}/3','Steam room: you are a guest, {0}/3 players','Steam 房间：你是访客，{0}/3 名玩家','LobbyMemberCount')+';')
assert not re.search(r'\bLastStatus\s*=(?!>)',text)
def save():
    (BASE/name).write_text(text,encoding='utf-8')
    (BASE/(name+'.diff')).write_text(''.join(difflib.unified_diff(original.splitlines(True),text.splitlines(True),fromfile='a/Assets/Scripts/Runtime/Coop/'+name,tofile='b/Assets/Scripts/Runtime/Coop/'+name)),encoding='utf-8')
    receipt['sources'][name]={'owning_sha256':sha((SOURCE/name).read_bytes()),'staged_sha256':sha((BASE/name).read_bytes())}
save()

name='LanCoopSession.cs';original=(SOURCE/name).read_text(encoding='utf-8-sig');text=original
replace('public string StatusText { get; private set; } = string.Empty;',
    'private CoopStatusMessage _statusText;\n        public string StatusText => _statusText.Text;')
replace('StatusText = LocalizationDB.FormatT(\n                    "Steam P2P лобби ({0}/{1})",\n                    "Steam P2P lobby ({0}/{1})",\n                    Mathf.Clamp(count, 1, MaxPlayers),\n                    MaxPlayers);',
    '_statusText = '+msg('Комната Steam: игроков {0}/{1}','Steam room: {0}/{1} players','Steam 房间：{0}/{1} 名玩家','Mathf.Clamp(count, 1, MaxPlayers), MaxPlayers')+';')
replace('StatusText = LocalizationDB.T("Соло-смена", "Solo shift");','_statusText = '+msg('Одиночная смена','Solo shift','单人班次')+';')
replace('StatusText = LocalizationDB.FormatT("Ошибка хоста: {0}", "Host error: {0}", lanError);',
    '_statusText = '+msg('Не удалось создать комнату: {0}','Could not create the room: {0}','无法创建房间：{0}','lanError')+';')
replace('StatusText = steamHosted\n                ? LocalizationDB.T("Комната Steam P2P + LAN открыта (до 3 игроков)", "Steam P2P + LAN room open (up to 3 players)")\n                : LocalizationDB.FormatT("Хост LAN запущен (порт {0})", "Hosting LAN session (port {0})", GameplayPort);',
    '_statusText = steamHosted\n                ? '+msg('Комната Steam / LAN: до 3 игроков','Steam / LAN room: up to 3 players','Steam / 局域网房间：最多 3 名玩家')+'\n                : '+msg('Комната в локальной сети открыта. Порт {0}.','LAN room is open. Port {0}.','局域网房间已开启，端口 {0}。','GameplayPort')+';')
replace('StatusText = LocalizationDB.T(\n                "Steam не запущен — пригласи друзей по LAN / IP",\n                "Steam not running — invite friends via LAN / IP");',
    '_statusText = '+msg('Steam не подключён. Пригласи друзей по IP.','Steam is offline. Invite friends by IP address.','Steam 未连接，请通过 IP 地址邀请好友。')+';')
replace('StatusText = LocalizationDB.T("Неверный IP-адрес", "Invalid IP address");',
    '_statusText = '+msg('Неверный IP-адрес. Проверь адрес ведущего.','Invalid IP address. Check the host address.','IP 地址无效，请检查房主的地址。')+';')
replace('StatusText = LocalizationDB.FormatT("Подключено к {0}", "Connected to {0}", ip);',
    '_statusText = '+msg('Подключено к {0}','Connected to {0}','已连接到 {0}','ip')+';')
replace('StatusText = LocalizationDB.FormatT("Ошибка подключения: {0}", "Join error: {0}", ex.Message);',
    '_statusText = '+msg('Не удалось подключиться: {0}','Could not connect: {0}','无法连接：{0}','ex.Message')+';')
assert not re.search(r'\bStatusText\s*=(?!>)',text)
save()
(BASE/'patch_manifest.json').write_text(json.dumps(receipt,ensure_ascii=False,indent=2),encoding='utf-8')
print(json.dumps({'files':list(receipt['sources']),'replacement_count':len(receipt['replacements']),'owning_files_unchanged':all(sha((SOURCE/n).read_bytes())==v['owning_sha256'] for n,v in receipt['sources'].items())}))
