namespace BlockLeague.Core
{
    /// <summary>All game randomness goes through this so a seed (and a saved State) reproduces a game exactly.</summary>
    public interface IRandom
    {
        /// <summary>Returns a value in [0, maxExclusive).</summary>
        int Next(int maxExclusive);

        /// <summary>Returns a value in [0, 1).</summary>
        double NextDouble();

        uint State { get; set; }
    }
}
