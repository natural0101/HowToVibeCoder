using UnityEngine;

namespace HowToVibeCoder.Core
{
    // One small resource per distinct catalog asset. Multiple spelling and
    // folder aliases share this address. There is no reference back to the index.
    public sealed class GameAssetPage : ScriptableObject
    {
        public const string Folder = "OfficeShelf";
        public const string Index = Folder + "/Index";
        public Object Content;
    }
}
