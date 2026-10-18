using System;

namespace BlockLeague.Core
{
    /// <summary>The coin balance. All coin changes go through here so listeners (HUD, save) see every one.</summary>
    public sealed class Wallet
    {
        private readonly PlayerState _state;

        public int Coins => _state.Coins;

        /// <summary>Raised with the new balance after every change.</summary>
        public event Action<int> Changed;

        public Wallet(PlayerState state)
        {
            _state = state;
        }

        public void Add(int amount)
        {
            if (amount <= 0) throw new ArgumentOutOfRangeException(nameof(amount));
            _state.Coins += amount;
            Changed?.Invoke(_state.Coins);
        }

        public bool TrySpend(int amount)
        {
            if (amount <= 0) throw new ArgumentOutOfRangeException(nameof(amount));
            if (_state.Coins < amount) return false;
            _state.Coins -= amount;
            Changed?.Invoke(_state.Coins);
            return true;
        }
    }
}
