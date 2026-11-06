# Credits

## Fonts

All fonts are licensed under the SIL Open Font License 1.1. The licence texts sit next to the font files in
`Assets/_Project/Art/Fonts/` (`OFL-LilitaOne.txt`, `OFL-Nunito.txt`) and `Assets/TextMesh Pro/Fonts/` (`LiberationSans - OFL.txt`).

| Font | Used for | Author | Files | Source |
|---|---|---|---|---|
| Lilita One (Regular) | Titles, buttons, score | Juan Montoreano | `LilitaOne-Regular.ttf` | https://raw.githubusercontent.com/google/fonts/main/ofl/lilitaone/LilitaOne-Regular.ttf |
| Nunito (Bold 700, ExtraBold 800) | Body text | The Nunito Project Authors | `Nunito-Bold.ttf`, `Nunito-ExtraBold.ttf` | https://fonts.gstatic.com/s/nunito/v32/XRXI3I6Li01BKofiOc5wtlZ2di8HDFwmRTM.ttf (Bold), https://fonts.gstatic.com/s/nunito/v32/XRXI3I6Li01BKofiOc5wtlZ2di8HDDsmRTM.ttf (ExtraBold) |
| Liberation Sans (Regular) | Fallback and currency glyphs | Red Hat, Inc. (Liberation Fonts) | `LiberationSans.ttf` (`Assets/TextMesh Pro/Fonts/`) | Bundled with TextMesh Pro, SIL OFL 1.1 |

Licence texts downloaded from:

- https://raw.githubusercontent.com/google/fonts/main/ofl/lilitaone/OFL.txt
- https://raw.githubusercontent.com/google/fonts/main/ofl/nunito/OFL.txt

The Nunito static weights come from the Google Fonts host because the upstream `googlefonts/nunito` repository only
ships a variable font. The in-game TMP assets are built from `LilitaOne-Regular.ttf` and `Nunito-ExtraBold.ttf`
(`Block League > Build Font Assets`); `Nunito-Bold.ttf` is kept as the lighter weight for later use.

## Sounds

Sound effects are either CC0 files by Kenney (https://kenney.nl, licence CC0 1.0 Universal, no attribution required) or
generated in-project by `SoundRecipes` (`Block League > Generate Sounds`). The CC0 files sit in
`Assets/_Project/Audio/CC0/` under their original names.

| Pack | Source | Files used (SoundId) |
|---|---|---|
| Interface Sounds 1.0 | https://kenney.nl/assets/interface-sounds | `tick_004.ogg` (Tap), `select_007.ogg` (ButtonDown), `select_008.ogg` (ButtonUp), `open_001.ogg` (PopupOpen), `close_001.ogg` (PopupClose), `pluck_001.ogg` (PickUp), `error_001.ogg` (Invalid) |
| Impact Sounds 1.0 | https://kenney.nl/assets/impact-sounds | `impactSoft_medium_000.ogg` (Place), `impactWood_light_000.ogg` (Clear1), `impactWood_medium_000.ogg` (Clear2), `impactWood_heavy_000.ogg` (Clear3), `impactPlate_heavy_001.ogg` (Clear4), `impactSoft_heavy_000.ogg` (NoSpace), `impactPunch_heavy_002.ogg` (Spike) |
| Casino Audio | https://kenney.nl/assets/casino-audio | `chips-handle-4.ogg` (Coins) |
| Music Jingles | https://kenney.nl/assets/music-jingles | `jingles_HIT15.ogg` (Fanfare), `jingles_HIT01.ogg` (Praise), `jingles_SAX15.ogg` (Revive) |

Each pack's `License.txt` states CC0 (Creative Commons Zero). Generated in-project: the combo notes, Whistle, CrowdShort,
CrowdLong, Swish, Racket, BatCrack and the two music loops.

Music (synthesized in code, no samples): the menu loop `Music` is "Stadium Anthem" (`SoundRecipes`, option D) and the in-game loop
`MusicGame` is "Warm-Up Groove" (option E); both are original and deterministic.

Announcer voice: recorded by the developer (placeholder until the recordings are imported).
