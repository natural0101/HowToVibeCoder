using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace HowToVibeCoder.Core
{
    // Keep opt-in standalone reviews isolated even if the player is killed
    // before its exit callbacks. Normal gameplay continues to use Unity's profile.
    internal static class GameProfile
    {
        internal static bool ReviewRequested { get; } =
            Environment.GetEnvironmentVariable("HTVC_AGENT_REVIEW") == "1";

        internal static bool IsMenuReviewArgument(string arg) =>
            arg == "-reviewMenus" || arg == "-reviewMenuSuite";

#if UNITY_EDITOR
        internal static bool IsCampaignAudit => false;
#else
        internal static bool IsCampaignAudit { get; } =
            ReviewRequested &&
            Array.Exists(Environment.GetCommandLineArgs(), arg => arg == "-reviewCampaignSuite" || arg == "-captureClaudeCrabVideo" || IsMenuReviewArgument(arg));
#endif
        private static readonly Dictionary<string, object> AuditPrefs =
            IsCampaignAudit ? new Dictionary<string, object>() : null;
        private static readonly string AuditDirectory = IsCampaignAudit
            ? Path.Combine(Path.GetTempPath(), "htvc-campaign-" + Guid.NewGuid().ToString("N"))
            : null;

        internal static string DataPath => IsCampaignAudit ? AuditDirectory : Application.persistentDataPath;

        internal static void ClearAuditData()
        {
            if (!IsCampaignAudit) return;
            AuditPrefs.Clear();
            if (!Directory.Exists(AuditDirectory)) return;
            foreach (string file in Directory.GetFiles(AuditDirectory)) File.Delete(file);
            Directory.Delete(AuditDirectory);
        }

        private static T Read<T>(string key, T fallback) =>
            AuditPrefs.TryGetValue(key, out var value) && value is T typed ? typed : fallback;

        internal static bool HasKey(string key) =>
            IsCampaignAudit ? AuditPrefs.ContainsKey(key) : PlayerPrefs.HasKey(key);

        internal static int GetInt(string key, int fallback) =>
            IsCampaignAudit ? Read(key, fallback) : PlayerPrefs.GetInt(key, fallback);

        internal static float GetFloat(string key, float fallback) =>
            IsCampaignAudit ? Read(key, fallback) : PlayerPrefs.GetFloat(key, fallback);

        internal static string GetString(string key, string fallback) =>
            IsCampaignAudit ? Read(key, fallback) : PlayerPrefs.GetString(key, fallback);

        internal static void SetInt(string key, int value)
        {
            if (IsCampaignAudit) AuditPrefs[key] = value;
            else PlayerPrefs.SetInt(key, value);
        }

        internal static void SetFloat(string key, float value)
        {
            if (IsCampaignAudit) AuditPrefs[key] = value;
            else PlayerPrefs.SetFloat(key, value);
        }

        internal static void SetString(string key, string value)
        {
            if (IsCampaignAudit) AuditPrefs[key] = value;
            else PlayerPrefs.SetString(key, value);
        }

        internal static void Save()
        {
            if (!IsCampaignAudit) PlayerPrefs.Save();
        }
    }
}
