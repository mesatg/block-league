namespace BlockLeague.Core
{
    public enum SoundId
    {
        Tap, ButtonDown, ButtonUp, PopupOpen, PopupClose, Coins, Fanfare, PickUp, Place, Invalid,
        Clear1, Clear2, Clear3, Clear4, Combo, Praise, NoSpace, Revive,
        Whistle, CrowdShort, CrowdLong, Swish, Racket, Spike, BatCrack, Music,
        // Announcer voice: recorded by the developer, never synthesized. Appended last so serialized ids keep their values.
        VoiceGoal, VoiceSwish, VoiceAce, VoiceSpike, VoiceHomeRun, VoicePerfect, VoiceCleanSheet, VoiceNicePlay, VoiceGreatShot, VoiceUnstoppable, VoiceNewBest,
        // The in-game music loop; Music stays the menu loop. Appended last so serialized ids keep their values.
        MusicGame,
    }
}
