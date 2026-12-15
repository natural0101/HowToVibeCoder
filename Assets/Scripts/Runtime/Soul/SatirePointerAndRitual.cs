using System;
using System.Collections.Generic;
using HowToVibeCoder.Audio;
using HowToVibeCoder.Coop;
using HowToVibeCoder.Core;
using HowToVibeCoder.Entities;
using HowToVibeCoder.Player;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HowToVibeCoder.Soul
{
    public enum PingTargetCategory
    {
        WaterPuddle,
        VibeCoder,
        Veronika,
        SlotMachine777,
        ServerOrP1,
        Boss,
        Elevator,
        CoffeeMachine,
        EmptyOrGeneric
    }

    /// <summary>
    /// Two soulful interaction keys for How to Vibe Coder:
    /// 1) [T] Satire Pager Pointer: raycasts center screen, identifies target (cooler puddle, vibe coder,
    ///    Veronika, 777 slot machine, server/P1, boss, elevator, coffee machine, or empty space),
    ///    spawns a 3D world ping marker, plays pager chirp, broadcasts co-op gesture, and delivers
    ///    one of 48 satirical 90s/IT RU/EN quips.
    /// 2) [J] "Синхронизация!" Ritual (Rock & Stone style): raises a procedural 90s enamel mug in
    ///    first-person view, shouts a toast, triggers drone spin, and grants +5% speed buff for 6s (15s CD).
    /// </summary>
    public sealed class SatirePointerAndRitual : MonoBehaviour
    {
        public static SatirePointerAndRitual Instance { get; private set; }

        public const float PingCooldown = 1.15f;
        public const float PingMaxDistance = 32f;
        public const float PingMarkerLifetime = 4.5f;

        public const float SyncBuffDuration = 6.0f;
        public const float SyncCooldown = 15.0f;
        public const float SyncSpeedMultiplier = 1.05f;
        public const float MugSaluteDuration = 1.35f;

        public bool IsSyncBuffActive => _syncBuffTimer > 0f;
        public float SyncBuffRemaining => Mathf.Max(0f, _syncBuffTimer);
        public float SyncCooldownRemaining => Mathf.Max(0f, _syncCooldownTimer);
        public event Action<PingTargetCategory, Vector3> OnPagerPinged;
        public event Action OnSyncRitualTriggered;

        private struct BilingualLine
        {
            public readonly string Ru;
            public readonly string En;
            public BilingualLine(string ru, string en) { Ru = ru; En = en; }
            public string Text => LocalizationDB.T(Ru, En);
        }

        // 48 satirical 90s/IT phrases across 9 categories (5-6 per category)
        private static readonly Dictionary<PingTargetCategory, BilingualLine[]> PingPhrases =
            new Dictionary<PingTargetCategory, BilingualLine[]>
            {
                [PingTargetCategory.WaterPuddle] = new[]
                {
                    new BilingualLine("Пейджер [T]: Лужа от кулера — идеальный полигон для паяльника на 220В!", "Pager [T]: Cooler puddle — prime testing ground for a 220V soldering iron!"),
                    new BilingualLine("Пейджер [T]: Осторожно, скользко! Сейчас тут будет мокрый промпт и короткое замыкание.", "Pager [T]: Slippery floor! Smells like a wet prompt and a short circuit."),
                    new BilingualLine("Пейджер [T]: Уборщица в отпуске с 1998-го. Зато ток по этой луже бежит бодро!", "Pager [T]: Janitor's been on vacation since '98. Great conductivity though!"),
                    new BilingualLine("Пейджер [T]: Водяное охлаждение уровня «офис класса Б». Ткни паяльником!", "Pager [T]: Budget liquid cooling. Poke it with the soldering iron!"),
                    new BilingualLine("Пейджер [T]: Бесплатная ловушка для кодеров: вода + розетка = мгновенный стендап.", "Pager [T]: Free coder trap: water + outlet = instant standup.")
                },
                [PingTargetCategory.VibeCoder] = new[]
                {
                    new BilingualLine("Пейджер [T]: Вон он, гений на промптах! Щас ремнём проверим знание алгоритмов.", "Pager [T]: There's our prompt wizard! Let's belt-test his algorithms."),
                    new BilingualLine("Пейджер [T]: Опять коммитит прямо в main без тестов... Забирай тёпленьким!", "Pager [T]: Pushing straight to main without tests again... Bag him!"),
                    new BilingualLine("Пейджер [T]: Вайб-кодер в дикой природе! Примани его бесплатным Wi-Fi или сачком.", "Pager [T]: Wild Vibe Coder spotted! Lure him with free Wi-Fi or the net."),
                    new BilingualLine("Пейджер [T]: Глаза стеклянные, в руках латте, в голове только Tab-Tab-Enter.", "Pager [T]: Glassy eyes, oat latte, pure Tab-Tab-Enter energy."),
                    new BilingualLine("Пейджер [T]: Этот кадр просится либо за стол в Опенспейс, либо к Веронике на Вайб-Чек!", "Pager [T]: This one's begging for an Open-Space desk or Veronika's Vibe Check!"),
                    new BilingualLine("Пейджер [T]: «У меня локально работает!» — ага, сейчас посмотрим, как ты от ремня убежишь.", "Pager [T]: 'Works on my machine!' — sure, let's see how you outrun this belt.")
                },
                [PingTargetCategory.Veronika] = new[]
                {
                    new BilingualLine("Пейджер [T]: Вероника! Единственный человек на этаже, у которого сходится дебет и Таро.", "Pager [T]: Veronika! The only soul on this floor whose books and Tarot both balance."),
                    new BilingualLine("Пейджер [T]: Ресепшен и Арсенал. Тащи сюда пойманных кадров — и крути 777!", "Pager [T]: Reception & Arsenal. Haul subdued coders here and spin 777!"),
                    new BilingualLine("Пейджер [T]: У Вероники сегодня расклад на ретроградный деплой и скидку на Паяльник.", "Pager [T]: Veronika's reading says retrograde deploy and hot deals on gear."),
                    new BilingualLine("Пейджер [T]: Не зли HR-отдел — у неё под стойкой обрез 12-го калибра.", "Pager [T]: Don't anger HR — she keeps a sawed-off 12-gauge under the counter."),
                    new BilingualLine("Пейджер [T]: Барышня с характером 90-х и KPI 2026-го. Уважаемо!", "Pager [T]: 90s grit meets 2026 KPIs. Respect.")
                },
                [PingTargetCategory.SlotMachine777] = new[]
                {
                    new BilingualLine("Пейджер [T]: Автомат 777! Официальный фонд «корпоративных бонусов».", "Pager [T]: 777 Slot Machine! Official 'corporate bonus' fund."),
                    new BilingualLine("Пейджер [T]: Крути барабан, может выпадет «Золотой Олигарх 90-х»... или звук ошибки Windows.", "Pager [T]: Spin the reel — maybe Gold Oligarch skin... or a Windows error chime."),
                    new BilingualLine("Пейджер [T]: Это не лудомания, это венчурные инвестиции в скины!", "Pager [T]: It's not gambling, it's venture capital for weapon skins!"),
                    new BilingualLine("Пейджер [T]: Однорукий тимлид: три семёрки — джекпот, промах — купон на кофе.", "Pager [T]: One-armed team lead: triple 7s for jackpot, miss for a coffee coupon."),
                    new BilingualLine("Пейджер [T]: Прод падает, зато барабан крутится стабильно в 60 FPS!", "Pager [T]: Prod is crashing, yet this slot reel spins at a locked 60 FPS!")
                },
                [PingTargetCategory.ServerOrP1] = new[]
                {
                    new BilingualLine("Пейджер [T]: Серверная дымит! Если это P1 — срочно паяем хотфикс!", "Pager [T]: Server rack is smoking! If that's a P1, deploy the hotfix now!"),
                    new BilingualLine("Пейджер [T]: База данных держится на синей изоленте и молитве сисадмина.", "Pager [T]: Database held together by blue tape and sysadmin prayers."),
                    new BilingualLine("Пейджер [T]: Мигают красные лампочки? Значит, кто-то дропнул прод-таблицу в пятницу.", "Pager [T]: Blinking red LEDs? Someone dropped a prod table on Friday."),
                    new BilingualLine("Пейджер [T]: Стойка гудит как Pentium II под разгоном. Надо проверить!", "Pager [T]: Rack's whining like an overclocked Pentium II. Check it out!"),
                    new BilingualLine("Пейджер [T]: Здесь живёт Техдолг. Не кормите его после 18:00!", "Pager [T]: Tech Debt lives here. Do not feed after 6 PM!"),
                    new BilingualLine("Пейджер [T]: Баг-трекер на месте — скидывай сюда жабычей или гаси аварию P1!", "Pager [T]: Bug-tracker spotted — dump bug-frogs here or squash P1!")
                },
                [PingTargetCategory.Boss] = new[]
                {
                    new BilingualLine("Пейджер [T]: БОСС! Все пушки к бою — сейчас будет агрессивное код-ревью!", "Pager [T]: BOSS! Weapons hot — incoming aggressive code review!"),
                    new BilingualLine("Пейджер [T]: Ого, вот и главный виновник падения лифта! Сноси щит паяльником!", "Pager [T]: There's the culprit behind the lift outage! Melt its shield!"),
                    new BilingualLine("Пейджер [T]: Выглядит дорого, злится громко — точно топ-менеджмент!", "Pager [T]: Looks expensive, yells loud — definitely upper management!"),
                    new BilingualLine("Пейджер [T]: Фокус на цель! Уворачивайся от токенов и бей в окно перегрева!", "Pager [T]: Focus fire! Dodge the tokens and punish the overheat window!"),
                    new BilingualLine("Пейджер [T]: Этого «Агента» на собеседовании явно не проверяли на вменяемость.", "Pager [T]: Nobody checked this 'Agent' for sanity during the interview.")
                },
                [PingTargetCategory.Elevator] = new[]
                {
                    new BilingualLine("Пейджер [T]: Северный лифт! Паяльник + Пропуск СБ = билет на следующий этаж.", "Pager [T]: North Elevator! Soldering Iron + Security Pass = ticket upstairs."),
                    new BilingualLine("Пейджер [T]: Щиток лифта искрит как новогодняя ёлка в 1996-м.", "Pager [T]: Lift panel's sparking like a 1996 New Year's tree."),
                    new BilingualLine("Пейджер [T]: Лифт не едет, пока не закроем смену. Корпоративный тимбилдинг, блин!", "Pager [T]: Lift won't budge till the shift's done. Peak corporate team-building!"),
                    new BilingualLine("Пейджер [T]: Кто сломал кнопку вызова? Опять ИИ-Агент балуется с прошивкой.", "Pager [T]: Who broke the call button? AI Agent messing with firmware again."),
                    new BilingualLine("Пейджер [T]: Наша точка эвакуации. Жми сюда, когда заберёшь всё ценное!", "Pager [T]: Extraction point right here. Move in once the loot is secured!")
                },
                [PingTargetCategory.CoffeeMachine] = new[]
                {
                    new BilingualLine("Пейджер [T]: Кофемашина! Святой грааль любого дедлайна — лечит душу и ХП.", "Pager [T]: Espresso machine! Holy grail of every deadline — heals soul and HP."),
                    new BilingualLine("Пейджер [T]: Двойной эспрессо без сахара — и снова можно тащить этот этаж!", "Pager [T]: Double espresso, no sugar — ready to carry this floor again!"),
                    new BilingualLine("Пейджер [T]: Запах пережжённой робусты и надежды. Заправляемся!", "Pager [T]: Smells like burnt robusta and hope. Refill time!"),
                    new BilingualLine("Пейджер [T]: Если прострелить эту красотку — выйдет горячая лужа для СБ. Но жалко же!", "Pager [T]: Shoot it for a hot puddle trap... though wasting coffee hurts the soul!"),
                    new BilingualLine("Пейджер [T]: 90% кода в этой башне написано на топливе из этого аппарата.", "Pager [T]: 90% of this tower's codebase runs on fuel from this exact machine.")
                },
                [PingTargetCategory.EmptyOrGeneric] = new[]
                {
                    new BilingualLine("Пейджер [T]: Эй, смотри сюда! Тут что-то подозрительно тихо.", "Pager [T]: Hey, look here! Suspiciously quiet over in this corner."),
                    new BilingualLine("Пейджер [T]: Офисный ремонт уровня «евро-97». Где наш бюджет на мебель?", "Pager [T]: Peak '97 office remodel. Where did our furniture budget go?"),
                    new BilingualLine("Пейджер [T]: Ставлю метку — собираемся в этой точке!", "Pager [T]: Dropping a marker — regroup on this spot!"),
                    new BilingualLine("Пейджер [T]: Пейджер пискнул: «Срочно на синк!». Ага, щас, разбежались.", "Pager [T]: Pager beeped: 'Urgent sync!' Yeah, right after I finish this shift."),
                    new BilingualLine("Пейджер [T]: Чистый сектор... пока из-за угла не выскочил СБшник с дубинкой.", "Pager [T]: Sector clear... until a Security enforcer rounds that corner."),
                    new BilingualLine("Пейджер [T]: Типичный вторник в «Энтропике»: бардак, искры и дедлайн вчера.", "Pager [T]: Typical Tuesday at Entropic: chaos, sparks, and a deadline due yesterday.")
                }
            };

        private static readonly BilingualLine[] SyncToastLines =
        {
            new BilingualLine("СИНХРОНИЗАЦИЯ! За прод без деплоя в пятницу! (+5% скорости)", "SYNCHRONIZE! To prod with no Friday deploys! (+5% speed)"),
            new BilingualLine("КРУЖКИ ВВЕРХ! Наш код хотя бы компилится! (+5% скорости)", "MUGS UP! At least our code compiles! (+5% speed)"),
            new BilingualLine("СИНХРОНИЗАЦИЯ! За синюю изоленту и паяльник! (+5% скорости)", "SYNCHRONIZE! To blue tape and soldering irons! (+5% speed)"),
            new BilingualLine("ЗА ЭНТРОПИК 90-Х! Ни шагу назад перед СБ! (+5% скорости)", "FOR 90s ENTROPIC! Never back down from Security! (+5% speed)"),
            new BilingualLine("БЫСТРЫЙ СИНК БЕЗ МИТИНГОВ! За эмалированную кружку! (+5% скорости)", "QUICK SYNC, ZERO MEETINGS! Raise the enamel mug! (+5% speed)"),
            new BilingualLine("СИНХРОНИЗАЦИЯ! Погнали закрывать спринт! (+5% скорости)", "SYNCHRONIZE! Let's crush this sprint! (+5% speed)"),
            new BilingualLine("ЗА ЧИСТЫЙ ГИТ И ПОЛНУЮ КАССУ! (+5% скорости)", "TO CLEAN GIT AND A FULL REGISTER! (+5% speed)"),
            new BilingualLine("КРУЖКА ТИМЛИДА ВВЕРХ! Вайб-кодеры не пройдут! (+5% скорости)", "TEAM LEAD MUG HIGH! Vibe coders shall not pass! (+5% speed)"),
            new BilingualLine("СИНХРОНИЗАЦИЯ! За ноль багов и три семёрки! (+5% скорости)", "SYNCHRONIZE! To zero bugs and triple sevens! (+5% speed)"),
            new BilingualLine("ЗА СТАРУЮ ШКОЛУ! Никаких галлюцинаций в проде! (+5% скорости)", "FOR OLD SCHOOL! No hallucinations in prod! (+5% speed)"),
            new BilingualLine("КОФЕ ОСТЫВАЕТ, ДЕДЛАЙН ГОРИТ — СИНХРОНИЗАЦИЯ! (+5% скорости)", "COFFEE'S COOLING, DEADLINE'S BURNING — SYNCHRONIZE! (+5% speed)"),
            new BilingualLine("ЭМАЛИРОВАННАЯ МОЩЬ! Тащим этаж на морали! (+5% скорости)", "ENAMEL MUG POWER! Carrying this floor on pure morale! (+5% speed)")
        };

        private readonly Dictionary<PingTargetCategory, int> _categoryCursors = new Dictionary<PingTargetCategory, int>();
        private int _toastCursor;

        private float _pingCooldownTimer;
        private float _syncCooldownTimer;
        private float _syncBuffTimer;
        private float _mugAnimTimer;

        private PlayerFPSController _buffedPlayer;
        private float _savedBaseWalkSpeed;
        private float _savedBaseSprintSpeed;
        private bool _speedBuffApplied;

        // 3D Ping Marker
        private GameObject _pingMarkerRoot;
        private readonly RaycastHit[] _pingHits = new RaycastHit[32];
        private Transform _pingRing;
        private Transform _pingChevron;
        private Light _pingLight;
        private Material _pingMat;
        private float _pingMarkerTimer;

        // 3D First-person Enamel Mug prop
        private GameObject _mugRoot;
        private LineRenderer _steamCurl;
        private LineRenderer _coffeeRipple;
        private readonly Vector3[] _rippleCircle = new Vector3[24];
        private Material[] _mugMaterials = Array.Empty<Material>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (Instance != null) return;
            var host = new GameObject("SatirePointerAndRitual_Soul");
            DontDestroyOnLoad(host);
            host.AddComponent<SatirePointerAndRitual>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            BuildPingMarker();
        }

        private void OnEnable()
        {
            if (Instance == this) SceneManager.sceneLoaded += HandleSceneLoaded;
        }

        private void OnDisable()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            CancelActiveEffects();
        }

        private void OnDestroy()
        {
            if (_pingMarkerRoot != null) Destroy(_pingMarkerRoot);
            if (_pingMat != null) Destroy(_pingMat);
            if (Instance == this) Instance = null;
        }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode != LoadSceneMode.Additive) CancelActiveEffects();
        }

        private void CancelActiveEffects()
        {
            RemoveSpeedBuff();
            _pingMarkerTimer = 0f;
            if (_pingMarkerRoot != null) _pingMarkerRoot.SetActive(false);
            ClearMug();
        }

        private void ClearMug()
        {
            _mugAnimTimer = 0f;
            if (_mugRoot != null)
            {
                _mugRoot.SetActive(false);
                Destroy(_mugRoot);
            }
            _mugRoot = null;
            _steamCurl = null;
            _coffeeRipple = null;
            foreach (var material in _mugMaterials)
                if (material != null) Destroy(material);
            _mugMaterials = Array.Empty<Material>();
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (_pingCooldownTimer > 0f) _pingCooldownTimer = Mathf.Max(0f, _pingCooldownTimer - dt);
            if (_syncCooldownTimer > 0f) _syncCooldownTimer = Mathf.Max(0f, _syncCooldownTimer - dt);

            UpdateSpeedBuff(dt);
            UpdatePingMarker(dt);
            UpdateMugSaluteAnimation(dt);

            var gsm = GameStateManager.Instance;
            var player = PlayerFPSController.Instance;
            if (gsm == null || player == null || gsm.CurrentScreen != GameScreen.Playing) return;

            if (GameInput.GetKeyDown(KeyCode.T) && _pingCooldownTimer <= 0f)
            {
                ExecutePagerPing(player, gsm);
            }

            if (GameInput.GetKeyDown(KeyCode.J))
            {
                TryExecuteSyncRitual(player, gsm);
            }
        }

        private void ExecutePagerPing(PlayerFPSController player, GameStateManager gsm)
        {
            _pingCooldownTimer = PingCooldown;

            Camera cam = player.PlayerCamera != null ? player.PlayerCamera : Camera.main;
            if (cam == null) return;

            Ray ray = cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
            RaycastHit[] hits = _pingHits;
            int hitCount = Physics.RaycastNonAlloc(ray, hits, PingMaxDistance, ~0, QueryTriggerInteraction.Collide);
            if (hitCount == hits.Length)
            {
                // A full non-alloc buffer need not contain the nearest hit.
                hits = Physics.RaycastAll(ray, PingMaxDistance, ~0, QueryTriggerInteraction.Collide);
                hitCount = hits.Length;
            }

            RaycastHit? validHit = null;
            for (int i = 0; i < hitCount; i++)
            {
                if (validHit.HasValue && hits[i].distance >= validHit.Value.distance) continue;
                var col = hits[i].collider;
                if (col == null) continue;
                if (col.transform.IsChildOf(player.transform)) continue;
                if (_pingMarkerRoot != null && col.transform.IsChildOf(_pingMarkerRoot.transform)) continue;
                if (InternDroneCompanion.Instance != null && col.transform.IsChildOf(InternDroneCompanion.Instance.transform)) continue;
                validHit = hits[i];
            }

            PingTargetCategory category = PingTargetCategory.EmptyOrGeneric;
            Vector3 markerPos = ray.origin + ray.direction * 8f;

            if (validHit.HasValue)
            {
                markerPos = validHit.Value.point;
                category = ClassifyHit(validHit.Value.collider, gsm);
            }

            string phrase = NextPhraseFor(category);
            gsm.RequestBanner(phrase, 3.6f);
            PlacePing(markerPos, category);
        }

        // Share T's visible marker, gesture, cooldown and existing ping
        // categories. No money or gameplay command travels with this pin.
        internal bool TryMarkHire(Vector3 point, bool hr)
        {
            if (!isActiveAndEnabled || !_pingMarkerRoot || _pingCooldownTimer > 0f) return false;
            _pingCooldownTimer = PingCooldown;
            PlacePing(point, hr ? PingTargetCategory.Veronika : PingTargetCategory.EmptyOrGeneric);
            return true;
        }

        private void PlacePing(Vector3 markerPos, PingTargetCategory category)
        {
            if (AudioListener.volume > 0f && !AudioListener.pause)
            {
                float pitch = category == PingTargetCategory.Boss || category == PingTargetCategory.ServerOrP1 ? 0.92f : 1.18f;
                StudioAudioSystem.Instance?.PlaySfx("radio_chirp", 0.72f, pitch);
            }

            ShowPingMarker(markerPos, category);

            // Non-verbal co-op ping gesture
            var coop = LanCoopSession.Instance;
            if (coop != null && coop.IsCoopActive)
            {
                coop.BroadcastEmote(CoopEmoteKind.Point);
            }

            OnPagerPinged?.Invoke(category, markerPos);
        }

        private static PingTargetCategory ClassifyHit(Collider col, GameStateManager gsm)
        {
            if (col == null) return PingTargetCategory.EmptyOrGeneric;
            Transform t = col.transform;

            if (t.GetComponentInParent<WaterPuddleHazard>() != null)
                return PingTargetCategory.WaterPuddle;

            if (t.GetComponentInParent<VibeCoderNPC>() != null)
                return PingTargetCategory.VibeCoder;

            if (t.GetComponentInParent<VeronikaBoothController>() != null)
                return PingTargetCategory.Veronika;

            if (t.GetComponentInParent<ElevatorBossController>() != null)
                return PingTargetCategory.Boss;

            var station = t.GetComponentInParent<InteractableStation>();
            if (station != null)
            {
                return station.Kind switch
                {
                    StationKind.WaterCooler => PingTargetCategory.WaterPuddle,
                    StationKind.ArsenalCounter => PingTargetCategory.Veronika,
                    StationKind.ServerRack => PingTargetCategory.ServerOrP1,
                    StationKind.BugTerminal => PingTargetCategory.ServerOrP1,
                    StationKind.NorthElevatorPanel => PingTargetCategory.Elevator,
                    StationKind.NorthElevatorCabinEscape => PingTargetCategory.Elevator,
                    StationKind.CoffeeMachine => PingTargetCategory.CoffeeMachine,
                    _ => PingTargetCategory.EmptyOrGeneric
                };
            }

            // Fallback name hierarchy inspection for Floor 2/3/4 bosses, 777 slot props, lifts, coffee bars
            string fullName = BuildHierarchyName(t).ToLowerInvariant();
            if (fullName.Contains("slot") || fullName.Contains("777") || fullName.Contains("roulette") || fullName.Contains("casino"))
                return PingTargetCategory.SlotMachine777;
            if (fullName.Contains("boss") || fullName.Contains("warden") || fullName.Contains("leviathan") || fullName.Contains("hrdirector") || fullName.Contains("agent"))
                return PingTargetCategory.Boss;
            if (fullName.Contains("puddle") || fullName.Contains("cooler") || fullName.Contains("water"))
                return PingTargetCategory.WaterPuddle;
            if (fullName.Contains("server") || fullName.Contains("rack") || fullName.Contains("terminal"))
                return PingTargetCategory.ServerOrP1;
            if (fullName.Contains("elevator") || fullName.Contains("lift"))
                return PingTargetCategory.Elevator;
            if (fullName.Contains("coffee") || fullName.Contains("espresso"))
                return PingTargetCategory.CoffeeMachine;
            if (fullName.Contains("veronika"))
                return PingTargetCategory.Veronika;

            return PingTargetCategory.EmptyOrGeneric;
        }

        private static string BuildHierarchyName(Transform t)
        {
            string s = string.Empty;
            int depth = 0;
            while (t != null && depth < 4)
            {
                s += " " + t.name;
                t = t.parent;
                depth++;
            }
            return s;
        }

        private string NextPhraseFor(PingTargetCategory category)
        {
            if (!PingPhrases.TryGetValue(category, out var list) || list == null || list.Length == 0)
            {
                list = PingPhrases[PingTargetCategory.EmptyOrGeneric];
            }
            _categoryCursors.TryGetValue(category, out int idx);
            BilingualLine line = list[idx % list.Length];
            _categoryCursors[category] = (idx + 1) % list.Length;
            return line.Text;
        }

        private void TryExecuteSyncRitual(PlayerFPSController player, GameStateManager gsm)
        {
            if (_syncCooldownTimer > 0f)
            {
                // A second tap during the salute must not replace the successful toast.
                if (_syncCooldownTimer > SyncCooldown - MugSaluteDuration) return;
                gsm.RequestBanner(LocalizationDB.FormatT(
                    "Синхронизация [J] перезаряжается ({0:0} с)",
                    "Synchronize [J] cooling down ({0:0}s)", Mathf.Ceil(_syncCooldownTimer)), 1.6f);
                return;
            }

            _syncCooldownTimer = SyncCooldown;
            ApplySpeedBuff(player);
            _syncBuffTimer = SyncBuffDuration;

            // Toast banner
            BilingualLine toast = SyncToastLines[_toastCursor % SyncToastLines.Length];
            _toastCursor = (_toastCursor + 1) % SyncToastLines.Length;
            gsm.RequestBanner(toast.Text, 3.2f);

            // Audio + Drone reaction + Co-op gesture
            if (AudioListener.volume > 0f && !AudioListener.pause)
            {
                StudioAudioSystem.Instance?.PlaySfx("coffee_sip", 0.85f, 1.12f);
                StudioAudioSystem.Instance?.PlaySfx("slot_win_fanfare", 0.45f, 1.25f);
            }
            InternDroneCompanion.Instance?.TriggerHappySpin();

            var coop = LanCoopSession.Instance;
            if (coop != null && coop.IsCoopActive)
            {
                coop.BroadcastEmote(CoopEmoteKind.ComeHere);
            }

            StartMugSalute(player);
            OnSyncRitualTriggered?.Invoke();
        }

        private void ApplySpeedBuff(PlayerFPSController player)
        {
            if (player == null) return;
            if (!_speedBuffApplied || _buffedPlayer != player)
            {
                RemoveSpeedBuff();
                _buffedPlayer = player;
                _savedBaseWalkSpeed = player.WalkSpeed;
                _savedBaseSprintSpeed = player.SprintSpeed;
                player.WalkSpeed = _savedBaseWalkSpeed * SyncSpeedMultiplier;
                player.SprintSpeed = _savedBaseSprintSpeed * SyncSpeedMultiplier;
                _speedBuffApplied = true;
            }
        }

        private void UpdateSpeedBuff(float dt)
        {
            if (!_speedBuffApplied) return;
            _syncBuffTimer -= dt;
            if (_syncBuffTimer <= 0f || _buffedPlayer == null)
            {
                RemoveSpeedBuff();
            }
        }

        private void RemoveSpeedBuff()
        {
            if (_speedBuffApplied && _buffedPlayer != null)
            {
                _buffedPlayer.WalkSpeed = _savedBaseWalkSpeed;
                _buffedPlayer.SprintSpeed = _savedBaseSprintSpeed;
            }
            _speedBuffApplied = false;
            _buffedPlayer = null;
            _syncBuffTimer = 0f;
        }

        private void StartMugSalute(PlayerFPSController player)
        {
            Camera cam = player != null && player.PlayerCamera != null ? player.PlayerCamera : Camera.main;
            if (cam == null) return;

            // Use the weapon overlay when available so a toast beside a wall isn't cut in half.
            var overlay = player != null ? player.GetComponent<FirstPersonViewmodelCamera>()?.OverlayCamera : null;
            bool useOverlay = overlay != null && overlay.isActiveAndEnabled;
            Transform mugParent = useOverlay ? overlay.transform : cam.transform;
            if (_mugRoot == null || _mugRoot.transform.parent != mugParent)
            {
                ClearMug();
                _mugRoot = BuildEnamelMugProp(mugParent);
                if (useOverlay)
                {
                    int layer = LayerMask.NameToLayer(FirstPersonViewmodelCamera.LayerName);
                    foreach (var part in _mugRoot.GetComponentsInChildren<Transform>(true))
                        part.gameObject.layer = layer;
                }
            }

            _mugRoot.SetActive(true);
            _mugAnimTimer = MugSaluteDuration;
            UpdateMugSaluteAnimation(0f);
        }

        private void UpdateMugSaluteAnimation(float dt)
        {
            if (_mugRoot == null || !_mugRoot.activeSelf) return;

            _mugAnimTimer -= dt;
            if (_mugAnimTimer <= 0f)
            {
                _mugRoot.SetActive(false);
                return;
            }

            float t = 1f - _mugAnimTimer / MugSaluteDuration;
            float raise = Mathf.SmoothStep(0f, 1f, t / 0.18f)
                        - Mathf.SmoothStep(0f, 1f, (t - 0.68f) / 0.32f);
            // A short wrist follow-through at the top, then a held toast and a slower withdrawal.
            float clink = Mathf.SmoothStep(0f, 1f, (t - 0.10f) / 0.10f)
                        - Mathf.SmoothStep(0f, 1f, (t - 0.20f) / 0.14f);
            Vector3 lowPos = new Vector3(-0.27f, -0.44f, 0.47f);
            Vector3 highPos = new Vector3(-0.17f, -0.11f, 0.46f);
            _mugRoot.transform.localPosition = Vector3.Lerp(lowPos, highPos, raise)
                + new Vector3(0.015f, 0.035f, 0.045f) * clink;
            _mugRoot.transform.localRotation = Quaternion.Euler(
                Mathf.Lerp(20f, -19f, raise) - 9f * clink,
                Mathf.Lerp(32f, 14f, raise),
                Mathf.Lerp(14f, -6f, raise) - 8f * clink);

            // The crest sends one wave across the coffee, thinning out at the lip.
            float wave = Mathf.InverseLerp(0.18f, 0.49f, t);
            _coffeeRipple.enabled = wave > 0f && wave < 1f;
            if (_coffeeRipple.enabled)
            {
                float radius = Mathf.Lerp(0.006f, 0.044f, wave);
                _coffeeRipple.widthMultiplier = 0.003f * (1f - wave);
                for (int i = 0; i < _rippleCircle.Length; i++)
                    _coffeeRipple.SetPosition(i, _rippleCircle[i] * radius);
            }
            for (int i = 0; i < _steamCurl.positionCount; i++)
            {
                float height = (float)i / (_steamCurl.positionCount - 1);
                float drift = Mathf.Sin(height * 6f - t * 9f) * 0.013f;
                _steamCurl.SetPosition(i, new Vector3((drift - clink * 0.017f) * height,
                    0.08f + height * 0.081f, -clink * height * 0.018f));
            }
        }

        private GameObject BuildEnamelMugProp(Transform camParent)
        {
            var root = new GameObject("EnamelMugSalute_Soul");
            root.transform.SetParent(camParent, false);

            Material whiteEnamel = CreateUrpLitMaterial(new Color(0.93f, 0.94f, 0.90f), 0.15f, 0.82f);
            Material blueRim = CreateUrpLitMaterial(new Color(0.11f, 0.29f, 0.62f), 0.2f, 0.75f);
            Material coffeeMat = CreateUrpLitMaterial(new Color(0.16f, 0.08f, 0.04f), 0.05f, 0.9f);
            Material steamMat = CreateUrpLitMaterial(new Color(0.95f, 0.97f, 1f), 0f, 0.2f, new Color(0.7f, 0.78f, 0.85f) * 0.5f);
            Material crema = CreateUrpLitMaterial(new Color(0.94f, 0.65f, 0.35f), 0f, 0.65f,
                new Color(0.45f, 0.23f, 0.08f));
            _mugMaterials = new[] { whiteEnamel, blueRim, coffeeMat, steamMat, crema };

            // Mug cylinder body
            CreatePart("MugBody", PrimitiveType.Cylinder, root.transform,
                Vector3.zero, new Vector3(0.105f, 0.068f, 0.105f), Quaternion.identity, whiteEnamel);
            // Classic 90s dark-blue enamel rim
            CreatePart("MugRim", PrimitiveType.Cylinder, root.transform,
                new Vector3(0f, 0.066f, 0f), new Vector3(0.110f, 0.008f, 0.110f), Quaternion.identity, blueRim);
            // Coffee surface
            CreatePart("CoffeeSurface", PrimitiveType.Cylinder, root.transform,
                new Vector3(0f, 0.074f, 0f), new Vector3(0.098f, 0.001f, 0.098f), Quaternion.identity, coffeeMat);
            // Mug handle
            CreatePart("HandleTop", PrimitiveType.Cube, root.transform,
                new Vector3(-0.068f, 0.032f, 0f), new Vector3(0.045f, 0.014f, 0.018f), Quaternion.identity, whiteEnamel);
            CreatePart("HandleBottom", PrimitiveType.Cube, root.transform,
                new Vector3(-0.068f, -0.032f, 0f), new Vector3(0.045f, 0.014f, 0.018f), Quaternion.identity, whiteEnamel);
            CreatePart("HandleOuter", PrimitiveType.Cube, root.transform,
                new Vector3(-0.088f, 0f, 0f), new Vector3(0.014f, 0.078f, 0.018f), Quaternion.identity, whiteEnamel);
            _steamCurl = CreateMugStroke(root.transform, "SteamCurl", steamMat, 10);
            _steamCurl.widthCurve = new AnimationCurve(new Keyframe(0f, 0f),
                new Keyframe(0.30f, 1f), new Keyframe(1f, 0f));
            _steamCurl.widthMultiplier = 0.0045f;

            _coffeeRipple = CreateMugStroke(root.transform, "CremaRipple", crema, _rippleCircle.Length);
            _coffeeRipple.transform.localPosition = Vector3.up * 0.077f;
            _coffeeRipple.loop = true;
            for (int i = 0; i < _coffeeRipple.positionCount; i++)
            {
                float angle = 2f * Mathf.PI * i / _coffeeRipple.positionCount;
                _rippleCircle[i] = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
            }

            root.SetActive(false);
            return root;
        }

        private static LineRenderer CreateMugStroke(Transform parent, string name, Material material, int points)
        {
            var stroke = new GameObject(name).AddComponent<LineRenderer>();
            stroke.transform.SetParent(parent, false);
            stroke.useWorldSpace = false;
            stroke.positionCount = points;
            stroke.sharedMaterial = material;
            stroke.generateLightingData = true;
            stroke.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            stroke.receiveShadows = false;
            return stroke;
        }

        private void BuildPingMarker()
        {
            _pingMarkerRoot = new GameObject("SatirePagerPingMarker_Soul");
            DontDestroyOnLoad(_pingMarkerRoot);

            _pingMat = CreateUrpLitMaterial(new Color(1f, 0.82f, 0.18f), 0.1f, 0.9f, new Color(1f, 0.78f, 0.15f) * 2.2f);
            _pingRing = CreatePart("PingRing", PrimitiveType.Cylinder, _pingMarkerRoot.transform,
                new Vector3(0f, 0.04f, 0f), new Vector3(0.75f, 0.03f, 0.75f), Quaternion.identity, _pingMat).transform;
            _pingChevron = CreatePart("PingChevron", PrimitiveType.Cube, _pingMarkerRoot.transform,
                new Vector3(0f, 0.75f, 0f), new Vector3(0.22f, 0.22f, 0.22f), Quaternion.Euler(45f, 45f, 45f), _pingMat).transform;

            var lGo = new GameObject("PingLight");
            lGo.transform.SetParent(_pingMarkerRoot.transform, false);
            lGo.transform.localPosition = new Vector3(0f, 0.65f, 0f);
            _pingLight = lGo.AddComponent<Light>();
            _pingLight.type = LightType.Point;
            _pingLight.range = 4.5f;
            _pingLight.intensity = 1.8f;
            _pingLight.shadows = LightShadows.None;

            _pingMarkerRoot.SetActive(false);
        }

        private void ShowPingMarker(Vector3 worldPos, PingTargetCategory category)
        {
            if (_pingMarkerRoot == null) return;
            _pingMarkerRoot.transform.position = worldPos;
            _pingMarkerRoot.SetActive(true);
            _pingMarkerTimer = PingMarkerLifetime;

            Color c = category switch
            {
                PingTargetCategory.Boss => new Color(1f, 0.22f, 0.22f),
                PingTargetCategory.ServerOrP1 => new Color(1f, 0.35f, 0.12f),
                PingTargetCategory.WaterPuddle => new Color(0.22f, 0.85f, 1f),
                PingTargetCategory.VibeCoder => new Color(0.32f, 0.98f, 0.55f),
                PingTargetCategory.SlotMachine777 => new Color(1f, 0.84f, 0.15f),
                _ => new Color(1f, 0.78f, 0.26f)
            };

            SetMaterialColor(_pingMat, c, c * 2.2f);
            if (_pingLight != null) _pingLight.color = c;
        }

        private void UpdatePingMarker(float dt)
        {
            if (_pingMarkerRoot == null || !_pingMarkerRoot.activeSelf) return;
            _pingMarkerTimer -= dt;
            if (_pingMarkerTimer <= 0f)
            {
                _pingMarkerRoot.SetActive(false);
                return;
            }

            float pulse = 1f + Mathf.Sin(Time.time * 7f) * 0.18f;
            if (_pingRing != null)
            {
                _pingRing.localScale = new Vector3(0.75f * pulse, 0.03f, 0.75f * pulse);
            }
            if (_pingChevron != null)
            {
                _pingChevron.localPosition = new Vector3(0f, 0.75f + Mathf.Sin(Time.time * 5.5f) * 0.14f, 0f);
                _pingChevron.Rotate(0f, 140f * dt, 0f, Space.World);
            }
        }

        private GameObject CreatePart(string partName, PrimitiveType type, Transform parent, Vector3 localPos, Vector3 localScale, Quaternion localRot, Material mat)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = partName;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            go.transform.localScale = localScale;

            var col = go.GetComponent<Collider>();
            if (col != null) Destroy(col);

            var rend = go.GetComponent<Renderer>();
            if (rend != null && mat != null) rend.sharedMaterial = mat;
            return go;
        }

        private static Material CreateUrpLitMaterial(Color baseColor, float metallic, float smoothness, Color? emission = null)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            if (shader == null) return null;

            var mat = new Material(shader);
            SetMaterialColor(mat, baseColor, emission);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", smoothness);
            return mat;
        }

        private static void SetMaterialColor(Material mat, Color baseColor, Color? emission)
        {
            if (mat == null) return;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseColor);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", baseColor);
            if (emission.HasValue && mat.HasProperty("_EmissionColor"))
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", emission.Value);
            }
        }
    }
}
