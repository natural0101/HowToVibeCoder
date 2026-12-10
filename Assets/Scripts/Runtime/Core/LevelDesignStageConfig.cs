using UnityEngine;

namespace HowToVibeCoder.Core
{
    /// <summary>
    /// Floor 1 scene builders and character controllers read the same production stage.
    /// Choose the stage before building the scene or initializing its characters.
    /// </summary>
    public static class LevelDesignStageConfig
    {
        public enum Stage
        {
            FloorArchitecture = 1,
            CharactersAndCombat = 2
        }

        private static Stage _currentStage = Stage.CharactersAndCombat;

        public static Stage CurrentStage
        {
            get => _currentStage;
            set
            {
                if (value != Stage.FloorArchitecture && value != Stage.CharactersAndCombat)
                {
                    Debug.LogWarning($"Ignoring unknown Floor 1 production stage {(int)value}; keeping {_currentStage}.");
                    return;
                }
                _currentStage = value;
            }
        }

        public static bool HideAllCharacters
        {
            get => CurrentStage == Stage.FloorArchitecture;
            set => CurrentStage = value ? Stage.FloorArchitecture : Stage.CharactersAndCombat;
        }

        public static void HideGameObjectIfStageActive(GameObject go)
        {
            if (HideAllCharacters && go != null)
            {
                go.SetActive(false);
            }
        }
    }
}
