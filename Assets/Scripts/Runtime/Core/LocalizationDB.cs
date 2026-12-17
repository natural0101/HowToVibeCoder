using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using PlayerPrefs = HowToVibeCoder.Core.GameProfile;
using UnityEngine;

namespace HowToVibeCoder.Core
{
    /// <summary>
    /// Extensible RU/EN/ZH (and future locale) localization system.
    /// Auto-loads Localization_RU_EN.json and Localization_ZH.json from GameAssetRegistry,
    /// StreamingAssets/Config, Assets/Config, or Resources/Config, and notifies all active UI elements via OnLanguageChanged.
    /// </summary>
    public static class LocalizationDB
    {
        public const string LangRu = "ru";
        public const string LangEn = "en";
        public const string LangZh = "zh";
        private const string PrefKey = "HTVC_Language";

        private static readonly Dictionary<string, Dictionary<string, string>> LocaleTables =
            new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);

        private static bool _initialized;
        private static string _requestedLanguage = LangRu;
        private static string _currentLanguage = LangRu;

        public static string CurrentLanguage
        {
            get
            {
                EnsureInitialized();
                return _currentLanguage;
            }
        }
        public static bool IsEn => CurrentLanguage == LangEn;
        public static bool IsRu => CurrentLanguage == LangRu;
        public static bool IsZh => CurrentLanguage == LangZh;

        public static event Action<string> OnLanguageChanged;

        public static void EnsureInitialized()
        {
            if (_initialized) return;
            _initialized = true;

            _requestedLanguage = NormalizeLanguage(PlayerPrefs.GetString(PrefKey, LangRu));
            _currentLanguage = ResolveLanguage(_requestedLanguage);

            var enTable = new Dictionary<string, string>(StringComparer.Ordinal);
            LocaleTables[LangEn] = enTable;
            SeedBuiltInFallbacks(enTable);
            TryLoadJsonSection("Localization_RU_EN", "ruToEn", enTable);

            var zhTable = new Dictionary<string, string>(StringComparer.Ordinal);
            LocaleTables[LangZh] = zhTable;
            SeedBuiltInZhFallbacks(zhTable);
            TryLoadJsonSection("Localization_ZH", "ruToZh", zhTable);
        }

        public static void SetLanguage(string languageCode)
        {
            EnsureInitialized();
            string normalized = NormalizeLanguage(languageCode);
            if (_requestedLanguage == normalized) return;

            _requestedLanguage = normalized;
            PlayerPrefs.SetString(PrefKey, normalized);
            PlayerPrefs.Save();
            RefreshLanguage();
        }

        public static void ToggleLanguage()
        {
            EnsureInitialized();
            if (IsRu) SetLanguage(LangEn);
            else if (IsEn) SetLanguage(LangZh);
            else SetLanguage(LangRu);
        }

        private static string NormalizeLanguage(string code)
        {
            return string.IsNullOrWhiteSpace(code) ? LangRu : code.Trim().Replace('_', '-').ToLowerInvariant();
        }

        internal static string ResolveLanguage(string code)
        {
            string normalized = NormalizeLanguage(code);
            if (LocaleTables.ContainsKey(normalized)) return normalized;
            int separator = normalized.IndexOf('-');
            if (separator > 0)
            {
                string primary = normalized.Substring(0, separator);
                if (primary == LangRu || primary == LangEn || primary == LangZh || LocaleTables.ContainsKey(primary)) return primary;
            }
            return normalized;
        }

        private static void RefreshLanguage(string updatedTable = null)
        {
            string language = ResolveLanguage(_requestedLanguage);
            bool usesUpdatedTable = language == updatedTable || (updatedTable == LangEn && language != LangRu);
            if (language == _currentLanguage && !usesUpdatedTable) return;
            _currentLanguage = language;
            OnLanguageChanged?.Invoke(language);
        }

        public static string T(string ru, string en) => T(ru, en, null);

        public static string T(string ru, string en, string zh) => Translate(CurrentLanguage, ru, en, zh);

        internal static string Translate(string language, string ru, string en, string zh)
        {
            // Baked sign captions double as lookup keys; clean only the displayed Russian text.
            if (language == LangRu && !string.IsNullOrWhiteSpace(ru)) return ru.Replace(" • ", " / ");
            if (language == LangZh && !string.IsNullOrWhiteSpace(zh)) return zh;
            if (language != LangEn && language != LangRu && TryLookup(language, ru, out var mapped))
            {
                return mapped;
            }
            if (!string.IsNullOrWhiteSpace(en)) return en;
            if (TryLookup(LangEn, ru, out var english)) return english;
            if (!string.IsNullOrWhiteSpace(ru)) return ru;
            return zh ?? ru ?? string.Empty;
        }

        // Unlike Tr, an audit lookup must distinguish the requested table from a fallback.
        internal static bool TryGetCurrentTranslation(string ru, out string translated)
        {
            return TryLookup(CurrentLanguage, ru, out translated);
        }

        internal static bool TryLookup(string language, string ru, out string translated)
        {
            if (!string.IsNullOrEmpty(ru) && LocaleTables.TryGetValue(language, out var table) &&
                table.TryGetValue(ru, out translated) && !string.IsNullOrWhiteSpace(translated)) return true;
            translated = null;
            return false;
        }

        public static string Tr(string ru)
        {
            return string.IsNullOrWhiteSpace(ru) ? ru : T(ru, null);
        }

        public static string Format(string ruTemplate, params object[] args)
        {
            return FormatT(ruTemplate, null, args);
        }

        public static string FormatT(string ruTemplate, string enTemplate, params object[] args)
        {
            string template = T(ruTemplate, enTemplate);
            if (args == null || args.Length == 0) return template;
            if (TryFormat(template, args, out var result)) return result;
            if (enTemplate != template && TryFormat(enTemplate, args, out result)) return result;
            if (TryLookup(LangEn, ruTemplate, out var mapped) && mapped != template && mapped != enTemplate &&
                TryFormat(mapped, args, out result)) return result;
            if (ruTemplate != template && TryFormat(ruTemplate, args, out result)) return result;
            return template;
        }

        private static bool TryFormat(string template, object[] args, out string result)
        {
            result = null;
            if (string.IsNullOrWhiteSpace(template)) return false;
            try
            {
                result = string.Format(CultureInfo.InvariantCulture, template, args);
                return true;
            }
            catch (FormatException)
            {
                return false;
            }
        }

        public static Font GetBodyFont(Font latinFallback = null)
        {
            EnsureInitialized();
            if (IsZh)
            {
                return RuntimeModelLoader.LoadFontOrBuiltin("NotoSansCJKsc-Bold.otf");
            }
            return latinFallback != null ? latinFallback : RuntimeModelLoader.LoadFontOrBuiltin("03_Golos_Text.ttf");
        }

        public static Font GetGameplayFont()
        {
            EnsureInitialized();
            return RuntimeModelLoader.LoadFontOrBuiltin(IsZh ? "NotoSansCJKsc-Bold.otf" : "03_Golos_Text.ttf");
        }

        public static Font GetMonoFont()
        {
            EnsureInitialized();
            return RuntimeModelLoader.LoadFontOrBuiltin("06_JetBrains_Mono.ttf");
        }

        public static Font GetWorldFont() => GetWorldFont(CurrentLanguage);

        internal static Font GetWorldFont(string language)
        {
            return RuntimeModelLoader.LoadFontOrBuiltin(language == LangZh ? "NotoSerifCJKsc-Regular.otf" : "01_Unbounded.ttf");
        }

        public static Font GetDisplayFont(Font latinFallback = null)
        {
            EnsureInitialized();
            if (IsZh)
            {
                return RuntimeModelLoader.LoadFontOrBuiltin("NotoSerifCJKsc-Bold.otf");
            }
            return latinFallback != null ? latinFallback : RuntimeModelLoader.LoadFontOrBuiltin("01_Unbounded.ttf");
        }

        public static Font GetCjkDisplayFont()
        {
            return RuntimeModelLoader.LoadFontOrBuiltin("NotoSerifCJKsc-Bold.otf");
        }

        public static void RegisterLocaleTable(string langCode, Dictionary<string, string> ruToTarget)
        {
            EnsureInitialized();
            if (string.IsNullOrWhiteSpace(langCode) || ruToTarget == null) return;
            string language = NormalizeLanguage(langCode);
            LocaleTables[language] = ruToTarget;
            RefreshLanguage(language);
        }

        // Baked JSON labels are static. Keep this numeric label in step with
        // the premium in the economy and register it in both language tables.
        internal static readonly string AgentStopStamp = $"ПРЕМИЯ ${GameStateManager.AgentStopPremium} ВКЛЮЧЕНА";

        private static void SeedBuiltInZhFallbacks(Dictionary<string, string> zh)
        {
            zh[AgentStopStamp] = $"已含 ${GameStateManager.AgentStopPremium} 奖金";
            zh["ЛИМИТ КАССЫ"] = "钱包限额";
            zh["Играть"] = "开始上班";
            zh["Начать смену"] = "开始上班";
            zh["Продолжить"] = "继续";
            zh["Персонаж"] = "角色外观";
            zh["Кооператив"] = "局域网联机";
            zh["Настройки"] = "设置";
            zh["Выход"] = "退出";
            zh["Пауза"] = "暂停";
            zh["ПАУЗА"] = "暂停";
            zh["Главное меню"] = "主菜单";
            zh["В главное меню"] = "主菜单";
            zh["Вернуться"] = "返回";
            zh["Язык"] = "语言";
            zh["Готово"] = "完成";
            zh["Случайный"] = "随机";
            zh["НАСТРОЙКИ"] = "设置";
            zh["ИИ-АГЕНТ v0.1"] = "AI 代理 v0.1";
            zh["КУС НЕ ПРОЙДЕН"] = "KYC 验证失败";
            zh["ЩИТ ПРОБИТ!"] = "护盾击碎！";
            zh["КРИТИЧЕСКИЙ СБОЙ"] = "核心严重故障";
            zh["V — голос    E — поднять напарника    R — нести\nF — бросить кадра    F1–F4 — эмоции 90-х"] = "V 语音　 E 扶起队友　 R 扛起\nF 投掷程序员　 F1–F4 复古表情";
        }

        private static void SeedBuiltInFallbacks(Dictionary<string, string> en)
        {
            en[AgentStopStamp] = $"${GameStateManager.AgentStopPremium} BONUS INCLUDED";
            en["ЛИМИТ КАССЫ"] = "WALLET LIMIT";
            en["Начать смену"] = "Start Shift";
            en["Продолжить"] = "Continue";
            en["Персонаж"] = "Character";
            en["Кооператив"] = "Co-op LAN";
            en["Настройки"] = "Settings";
            en["Выход"] = "Exit";
            en["Ателье персонажа"] = "Character Atelier";
            en["Случайный"] = "Random";
            en["Готово"] = "Done";
            en["Тон кожи"] = "Skin Tone";
            en["Пиджак"] = "Blazer";
            en["Глаза и очки"] = "Eyes & Eyewear";
            en["Головной убор"] = "Headwear";
            en["Наживка"] = "Bait";
            en["ИИ-АГЕНТ v0.1"] = "AI AGENT v0.1";
            en["ЭНЕРГОЩИТ"] = "ENERGY SHIELD";
            en["ПЕРЕГРЕВ — БЕЙ!"] = "OVERHEATED — STRIKE!";
            en["КРИТИЧЕСКИЙ ПЕРЕГРЕВ"] = "CORE MELTDOWN";
            en["ОТОЙДИ ОТ ВЗРЫВА!"] = "STAND BACK — DETONATION!";
            en["ТЕХНО-СИТИ, 2026"] = "TECHNO-CITY, 2026";
            en["ЭТАЖ 01"] = "FLOOR 01";
            en["БАШНЯ «ЭНТРОПИК»"] = "ENTROPIC TOWER";
            en["Пауза"] = "Paused";
            en["Вернуться в игру"] = "Resume";
            en["В главное меню"] = "Main Menu";
            en["Язык"] = "Language";
            en["Громкость"] = "Master Volume";
            en["Музыка"] = "Music";
            en["Эффекты"] = "SFX";
            en["Голоса"] = "Voices";
            en["Чувствительность"] = "Mouse Sensitivity";
            en["Арсенал Вероники"] = "Veronika's Arsenal";
            en["Оружие"] = "Weapons";
            en["Апгрейды"] = "Upgrades";
            en["Скины"] = "Weapon Skins";
            en["Сачок-ловушка"] = "Capture Net";
            en["Ремень 90-х"] = "90s Leather Belt";
            en["Паяльник 90-х"] = "90s Soldering Iron";
            en["Микро-Узи 90-х"] = "90s Micro-Uzi";
            en["Обрез 12-го калибра"] = "12-Gauge Sawed-Off";
            en["Ключ-карта СБ (2-й этаж)"] = "Security Keycard (Floor 2)";
            en["Вайб-Чек"] = "Vibe Check";
            en["Кулер пуст"] = "Water cooler is empty";
            en["Опрокинуть кулер"] = "Kick water cooler";
            en["Сдать Джаба-жаб в Баг-трекер"] = "Deposit Jaba-frogs into Bug-Tracker";
            en["Заварить эспрессо"] = "Brew espresso";
            en["Включить бесплатный Wi-Fi"] = "Activate Free Wi-Fi Bait";
            en["Поговорить с Вероникой"] = "Talk to HR Veronika";
            en["Сдать вайб-кодера Веронике"] = "Turn in Vibe Coder to Veronika";
            en["Посадить в Опенспейс"] = "Seat at Open-Space Desk";
            en["Перепаять щиток Северного лифта"] = "Solder North Elevator Panel";
            en["Захлопнуть двери лифта — ПРОРЫВ НА 2-Й ЭТАЖ!"] = "Slam Elevator Doors — BREAKOUT TO FLOOR 2!";
            en["[ENTER] НАДЕТЬ СКИН"] = "[ENTER] EQUIP SKIN";
            en["[ESC] В КОЛЛЕКЦИЮ"] = "[ESC] STORE IN COLLECTION";
            en["V — голос    E — поднять напарника    R — нести\nF — бросить кадра    F1–F4 — эмоции 90-х"] = "V — voice    E — revive teammate    R — carry\nF — throw coder    F1–F4 — ’90s emotes";
        }

        private static void TryLoadJsonSection(string configBaseName, string sectionName, Dictionary<string, string> target)
        {
            // Keep the registry first for standalone; a damaged source must not hide a usable mirror.
            var registry = GameAssetRegistry.Instance;
            var bundled = registry != null ? registry.GetConfig(configBaseName) : null;
            if (bundled != null && TryReadTable(bundled.text, sectionName, target)) return;
            if (TryReadFile(Application.streamingAssetsPath) || TryReadFile(Application.dataPath)) return;

            var resource = Resources.Load<TextAsset>("Config/" + configBaseName);
            if (resource != null) TryReadTable(resource.text, sectionName, target);

            bool TryReadFile(string root)
            {
                string path = Path.Combine(root, "Config", configBaseName + ".json");
                try
                {
                    return File.Exists(path) && TryReadTable(File.ReadAllText(path, Encoding.UTF8), sectionName, target);
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                {
                    Debug.LogWarning($"[LocalizationDB] Could not read {path}: {ex.Message}");
                    return false;
                }
            }
        }

        private static bool TryReadTable(string json, string sectionName, Dictionary<string, string> target)
        {
            if (string.IsNullOrWhiteSpace(json)) return false;
            try
            {
                var document = JsonConvert.DeserializeObject<JObject>(json,
                    new JsonSerializerSettings { DateParseHandling = DateParseHandling.None });
                if (!(document?[sectionName] is JObject entries)) return false;

                bool loaded = false;
                foreach (var entry in entries.Properties())
                {
                    if (entry.Value.Type != JTokenType.String) continue;
                    string value = (string)entry.Value;
                    if (string.IsNullOrWhiteSpace(entry.Name) || string.IsNullOrWhiteSpace(value)) continue;
                    target[entry.Name] = value;
                    loaded = true;
                }
                return loaded;
            }
            catch (JsonException ex)
            {
                Debug.LogWarning($"[LocalizationDB] Invalid {sectionName} table: {ex.Message}");
                return false;
            }
        }
    }
}
