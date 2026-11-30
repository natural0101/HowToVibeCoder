using UnityEngine;

namespace HowToVibeCoder.Core
{
    /// <summary>
    /// Stage switch for incremental Floor 1 production:
    /// - Stage 1 (Level Design / Floor Architecture): HideAllCharacters = true
    ///   Hides all characters (HR Veronika, Vibe-Coders, Boss AI-Agent v0.1, Bug Frogs,
    ///   and Entrance Voxel Mascots) non-destructively so floor architecture, lighting,
    ///   furniture, workstations, zoning, and navigation can be iterated in isolation.
    /// - Stage 2 (Characters & Combat): flip HideAllCharacters = false to restore every hero.
    /// </summary>
    public static class LevelDesignStageConfig
    {
        public static bool HideAllCharacters = false;

        public static void HideGameObjectIfStageActive(GameObject go)
        {
            if (HideAllCharacters && go != null)
            {
                go.SetActive(false);
            }
        }
    }
}
