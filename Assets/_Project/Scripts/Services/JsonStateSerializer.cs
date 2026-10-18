using BlockLeague.Core;
using UnityEngine;

namespace BlockLeague.Services
{
    /// <summary>PlayerState ⇄ JSON with Unity's JsonUtility (null strings come back as empty strings).</summary>
    public sealed class JsonStateSerializer : IStateSerializer
    {
        public string Serialize(PlayerState state) => JsonUtility.ToJson(state);

        public PlayerState Deserialize(string json) => JsonUtility.FromJson<PlayerState>(json);
    }
}
