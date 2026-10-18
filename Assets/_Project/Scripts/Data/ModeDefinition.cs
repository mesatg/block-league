using UnityEngine;

namespace BlockLeague.Data
{
    /// <summary>A playable mode: which sports are in it and the board size. New modes are new assets, not code.</summary>
    [CreateAssetMenu(menuName = "Block League/Mode", fileName = "Mode")]
    public sealed class ModeDefinition : ScriptableObject
    {
        public string id;
        public string displayName;
        public SportDefinition[] sports;
        public int width = 8;
        public int height = 8;
    }
}
