using UnityEngine;

namespace BlockLeague.Data
{
    /// <summary>One sport: its block colour and celebration. A mode's sport order defines the Core sport index.</summary>
    [CreateAssetMenu(menuName = "Block League/Sport", fileName = "Sport")]
    public sealed class SportDefinition : ScriptableObject
    {
        public string id;
        public string displayName;
        public Color color = Color.white;
        public string celebration;
    }
}
