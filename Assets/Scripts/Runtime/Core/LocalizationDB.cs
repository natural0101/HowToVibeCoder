using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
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
        private static string _currentLanguage = LangRu;

        public static string CurrentLanguage => _currentLanguage;
        public static bool IsEn => string.Equals(_currentLanguage, LangEn, StringComparison.OrdinalIgnoreCase);
        public static bool IsRu => string.Equals(_currentLanguage, LangRu, StringComparison.OrdinalIgnoreCase);
        public static bool IsZh => string.Equals(_currentLanguage, LangZh, StringComparison.OrdinalIgnoreCase);

        public static event Action<string> OnLanguageChanged;

        public static void EnsureInitialized()
        {
            if (_initialized) return;
            _initialized = true;

            _currentLanguage = PlayerPrefs.GetString(PrefKey, LangRu);
            if (string.IsNullOrEmpty(_currentLanguage)) _currentLanguage = LangRu;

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
            if (string.IsNullOrWhiteSpace(languageCode)) languageCode = LangRu;
            string normalized = languageCode.Trim().ToLowerInvariant();
            if (string.Equals(_currentLanguage, normalized, StringComparison.OrdinalIgnoreCase)) return;

            _currentLanguage = normalized;
            PlayerPrefs.SetString(PrefKey, _currentLanguage);
            PlayerPrefs.Save();
            OnLanguageChanged?.Invoke(_currentLanguage);
        }

        public static void ToggleLanguage()
        {
            EnsureInitialized();
            if (IsRu) SetLanguage(LangEn);
            else if (IsEn) SetLanguage(LangZh);
            else SetLanguage(LangRu);
        }

        public static string T(string ru, string en)
        {
            EnsureInitialized();
            if (IsRu) return ru;
            if (IsEn) return en;
            if (!string.IsNullOrEmpty(ru) && LocaleTables.TryGetValue(_currentLanguage, out var table) &&
                table.TryGetValue(ru, out var mapped) && !string.IsNullOrEmpty(mapped))
            {
                return mapped;
            }
            return en;
        }

        public static string T(string ru, string en, string zh)
        {
            EnsureInitialized();
            if (IsRu) return ru;
            if (IsEn) return en;
            if (IsZh)
            {
                if (!string.IsNullOrEmpty(zh)) return zh;
                if (!string.IsNullOrEmpty(ru) && LocaleTables.TryGetValue(LangZh, out var zhTable) &&
                    zhTable.TryGetValue(ru, out var zhMapped) && !string.IsNullOrEmpty(zhMapped))
                {
                    return zhMapped;
                }
                return en;
            }
            if (!string.IsNullOrEmpty(ru) && LocaleTables.TryGetValue(_currentLanguage, out var table) &&
                table.TryGetValue(ru, out var mapped) && !string.IsNullOrEmpty(mapped))
            {
                return mapped;
            }
            return en;
        }

        // Unlike Tr, an audit lookup must distinguish the requested table from a fallback.
        internal static bool TryGetCurrentTranslation(string ru, out string translated)
        {
            EnsureInitialized();
            translated = null;
            return !string.IsNullOrEmpty(ru) && LocaleTables.TryGetValue(_currentLanguage, out var table) &&
                table.TryGetValue(ru, out translated) && !string.IsNullOrEmpty(translated);
        }

        public static string Tr(string ru)
        {
            EnsureInitialized();
            if (string.IsNullOrEmpty(ru) || IsRu) return ru;
            if (TryGetCurrentTranslation(ru, out var mapped))
            {
                return mapped;
            }
            if (LocaleTables.TryGetValue(LangEn, out var enTable) &&
                enTable.TryGetValue(ru, out var enMapped) && !string.IsNullOrEmpty(enMapped))
            {
                return enMapped;
            }
            return ru;
        }

        public static string Format(string ruTemplate, params object[] args)
        {
            EnsureInitialized();
            string template = Tr(ruTemplate);
            if (args == null || args.Length == 0) return template;
            try
            {
                return string.Format(CultureInfo.InvariantCulture, template, args);
            }
            catch (FormatException)
            {
                try
                {
                    return string.Format(CultureInfo.InvariantCulture, ruTemplate, args);
                }
                catch (FormatException)
                {
                    return template;
                }
            }
        }

        public static string FormatT(string ruTemplate, string enTemplate, params object[] args)
        {
            EnsureInitialized();
            string template = T(ruTemplate, enTemplate);
            if (args == null || args.Length == 0) return template;
            try
            {
                return string.Format(CultureInfo.InvariantCulture, template, args);
            }
            catch (FormatException)
            {
                try
                {
                    return string.Format(CultureInfo.InvariantCulture, IsRu ? ruTemplate : enTemplate, args);
                }
                catch (FormatException)
                {
                    return template;
                }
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

        public static Font GetWorldFont()
        {
            EnsureInitialized();
            return RuntimeModelLoader.LoadFontOrBuiltin(IsZh ? "NotoSerifCJKsc-Regular.otf" : "01_Unbounded.ttf");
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
            LocaleTables[langCode.Trim().ToLowerInvariant()] = ruToTarget;
        }

        private static void SeedBuiltInZhFallbacks(Dictionary<string, string> zh)
        {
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
        }

        private static void SeedBuiltInFallbacks(Dictionary<string, string> en)
        {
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
        }

        private static void TryLoadJsonSection(string configBaseName, string sectionName, Dictionary<string, string> target)
        {
            string json = null;

            // 1. Standalone-safe GameAssetRegistry FIRST (guarantees bundled localization tables in EXE)
            var registry = GameAssetRegistry.Instance;
            if (registry != null)
            {
                var regAsset = registry.GetConfig(configBaseName);
                if (regAsset != null) json = regAsset.text;
            }

            // 2. StreamingAssets/Config fallback (also supports external modder/override files)
            if (string.IsNullOrEmpty(json))
            {
                string streamingPath = Path.Combine(Application.streamingAssetsPath, "Config", configBaseName + ".json");
                if (File.Exists(streamingPath))
                {
                    json = File.ReadAllText(streamingPath, Encoding.UTF8);
                }
            }

            // 3. Assets/Config fallback (Editor)
            if (string.IsNullOrEmpty(json))
            {
                string dataPath = Path.Combine(Application.dataPath, "Config", configBaseName + ".json");
                if (File.Exists(dataPath))
                {
                    json = File.ReadAllText(dataPath, Encoding.UTF8);
                }
            }

            // 4. Resources fallback
            if (string.IsNullOrEmpty(json))
            {
                var textAsset = Resources.Load<TextAsset>("Config/" + configBaseName);
                if (textAsset != null) json = textAsset.text;
            }

            if (string.IsNullOrEmpty(json)) return;

            try
            {
                ParseStringMapSection(json, sectionName, target);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[LocalizationDB] JSON parse warning ({configBaseName}/{sectionName}): {ex.Message}");
            }
        }

        private static void ParseStringMapSection(string json, string sectionName, Dictionary<string, string> target)
        {
            int anchor = json.IndexOf("\"" + sectionName + "\"", StringComparison.Ordinal);
            if (anchor < 0) return;
            int openBrace = json.IndexOf('{', anchor);
            if (openBrace < 0) return;

            int i = openBrace + 1;
            int len = json.Length;
            while (i < len)
            {
                SkipWhitespace(json, ref i);
                if (i >= len || json[i] == '}') break;
                if (json[i] == ',') { i++; continue; }
                if (json[i] != '"') { i++; continue; }

                string key = ReadJsonString(json, ref i);
                SkipWhitespace(json, ref i);
                if (i >= len || json[i] != ':') break;
                i++;
                SkipWhitespace(json, ref i);
                if (i >= len || json[i] != '"') break;
                string val = ReadJsonString(json, ref i);
                if (!string.IsNullOrEmpty(key))
                {
                    target[key] = val;
                }
            }
        }

        private static void SkipWhitespace(string s, ref int i)
        {
            while (i < s.Length && char.IsWhiteSpace(s[i])) i++;
        }

        private static string ReadJsonString(string s, ref int i)
        {
            if (i >= s.Length || s[i] != '"') return string.Empty;
            i++; // skip opening quote
            var sb = new StringBuilder(64);
            while (i < s.Length)
            {
                char c = s[i++];
                if (c == '"') break;
                if (c == '\\' && i < s.Length)
                {
                    char esc = s[i++];
                    switch (esc)
                    {
                        case '"': sb.Append('"'); break;
                        case '\\': sb.Append('\\'); break;
                        case '/': sb.Append('/'); break;
                        case 'n': sb.Append('\n'); break;
                        case 'r': sb.Append('\r'); break;
                        case 't': sb.Append('\t'); break;
                        case 'u':
                            if (i + 4 <= s.Length)
                            {
                                string hex = s.Substring(i, 4);
                                if (int.TryParse(hex, System.Globalization.NumberStyles.HexNumber, null, out int code))
                                    sb.Append((char)code);
                                i += 4;
                            }
                            break;
                        default: sb.Append(esc); break;
                    }
                }
                else
                {
                    sb.Append(c);
                }
            }
            return sb.ToString();
        }
    }
}
