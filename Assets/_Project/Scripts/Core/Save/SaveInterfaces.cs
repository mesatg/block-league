namespace BlockLeague.Core
{
    /// <summary>Turns the player state into text and back (JsonUtility in the game, fakes in tests).</summary>
    public interface IStateSerializer
    {
        string Serialize(PlayerState state);
        PlayerState Deserialize(string json);
    }

    /// <summary>Named byte slots ("main", "backup"). Writes must be atomic.</summary>
    public interface ISaveStore
    {
        /// <returns>The stored bytes, or null when the slot does not exist.</returns>
        byte[] Read(string slot);

        void Write(string slot, byte[] data);
    }
}
