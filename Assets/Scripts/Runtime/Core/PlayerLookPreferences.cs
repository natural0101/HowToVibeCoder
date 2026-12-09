using PlayerPrefs = HowToVibeCoder.Core.GameProfile;
using UnityEngine;

namespace HowToVibeCoder.Core
{
    /// <summary>One preference contract for the controller and menu, including menus without a player.</summary>
    public static class PlayerLookPreferences
    {
        public const string FovKey = "HTVC_FOV", SensitivityKey = "HTVC_MouseSens";
        public const float MinimumFov = 60f, MaximumFov = 105f, DefaultFov = 74f;
        public const float MinimumSensitivity = .3f, MaximumSensitivity = 8f, DefaultSensitivity = 2f;

        static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
        static float Read(string key, float fallback, float min, float max)
        {
            float value = PlayerPrefs.GetFloat(key, fallback);
            return Finite(value) && value >= min && value <= max ? value : fallback;
        }
        static float Store(string key, float value, float fallback, float min, float max)
        {
            value = Finite(value) ? Mathf.Clamp(value, min, max) : fallback;
            PlayerPrefs.SetFloat(key, value);
            PlayerPrefs.Save();
            return value;
        }
        // Reading never silently overwrites the owner's stored values.
        public static float ReadFov() => Read(FovKey, DefaultFov, MinimumFov, MaximumFov);
        public static float ReadSensitivity() => Read(SensitivityKey, DefaultSensitivity, MinimumSensitivity, MaximumSensitivity);
        public static float StoreFov(float value) => Store(FovKey, value, DefaultFov, MinimumFov, MaximumFov);
        public static float StoreSensitivity(float value) => Store(SensitivityKey, value, DefaultSensitivity, MinimumSensitivity, MaximumSensitivity);
    }
}
