# BanG Dream! Our Notes Card Sync

This is the second project in [Junn Project Hub](../../README.md). It is a Windows app that reads your member cards, snapshots and account bonuses from an Android phone's screen over USB debugging, lets you correct them, and writes a JSON file for Haneoka. It can also record videos for Haneoka's own importer.

Since Our Notes 1.3.1 the game save sits in app-private storage, so StarMoe Box needs root to export it (<https://bdon.moe/en/account/box/guide>). Card Sync stays screen-only and does not use that route.

## Non-negotiable data boundary

The app is screen-only. It may check device status and the foreground app, take screenshots, record the visible display, and send scrolling and navigation gestures: next card, next character, open bonds, open one bond, close it, and back. It must not:

- press level-up, training, awakening, skill-upgrade, claim, story, gacha or shop buttons, or spend anything
- pull game-private files, read databases or use root
- upload captures or account data to Junn Project Hub or anywhere else

The only network requests are for Haneoka's public card lists. They carry no account data.

## What it reads

| Data | How | Goes to Haneoka through |
|---|---|---|
| Member: card, level, training, awakening, LIVE skill, GEKISO skill | Member Details, card by card | JSON or video |
| Snapshot: card, level, limit break | Snapshot Details, card by card | JSON or video |
| T.G.W card level | Shop > T.G.W card | JSON |
| Character ranks | Character Details, character by character | JSON |
| Bond ranks | Select Bond, each pair once (50 on the Global server) | JSON |

## How it works

- **Paging:** the next arrow loops, so "all cards" stops when the first card returns. Before every tap it checks that the game is in front and the right screen is showing. A notification banner is waited out, not tapped through.
- **Text:** Windows' built-in text recognition runs on the PC. The game's text must be in English.
- **Card:** matched on title plus name. Members are also matched on the proportions of their three power values, which do not change as a card grows. If the two disagree, the card is flagged.
- **Training and limit break:** taken from the level cap, because Haneoka's tables give each stage one cap.
- **Awakening:** counted from the lit petals of the star.
- **Skills:** each level is tied to its own heading. When a long leader skill hides GEKISO, the skill box is scrolled once.
- **EXP:** Haneoka keeps the higher EXP when merging, so the JSON holds the EXP that the level starts at, not the level itself.
- **Characters:** the next arrow loops within one band, so the app goes through the five band tabs. Opening a character can make the game claim a waiting reward by itself; the app closes only that box and says so.
- **Single digits:** Windows' text recognition skips a digit that stands alone, so such a number is shown to it three times in a row, and a lone 1 is recognised by its narrow shape.
- **List end:** card badges glow while the list is still, so small changes are ignored when looking for the end.
- **Files:** captures are saved beside the app, not in Documents, because OneDrive often uploads that folder.
- **Bonds:** heads are visited in character order and each pair is opened once. The page title decides which pair a rank belongs to.
- **Corrections:** a page on `localhost`, protected by a one-time key, shows each screenshot beside its values. Unread values stay empty and are left out of the file.
- **Recording parts:** Android stops a recording at 180 seconds. Long captures are split at about 140 seconds, and a part that ended early is named `-incomplete` and reported.

## JSON fields

| On screen | Field |
|---|---|
| Member card | `_memberCards[]`: `_masterId`, `_exp`, `_awakeCount` (training), `_rank` (awakening), `_liveSkillLevel`, `_performanceSkillLevel` (GEKISO) |
| Snapshot | `_supportCards[]`: `_masterId`, `_exp`, `_rank` (limit break) |
| Character rank | `_characters[]`: `_masterId`, `_rank` |
| Bond rank | `_characterFriendships[]`: `_masterCharacterFriendshipId`, `_rank` |
| T.G.W card level | `playerModifiers.vipRank` |

The format needs the 11-digit player ID. The user types it on the correction page, and it is written only to the local file.

## Approaches considered

| Approach | Trade-off |
|---|---|
| Record details, plus own JSON (chosen) | Two routes from one run; the JSON reader is the larger part |
| Record details only | Least code, but no fallback, and no T.G.W card, character or bond ranks |
| Own JSON only | Drops a route Haneoka already supports |
| User pages by hand while recording | Smallest change, most work for the user |

## Current status

Built on 2027-01-01. No release has been published.

Tried on one phone, an HONOR 200 (2664 x 1200), Global server, game text in English:

- The app went through 77 member cards and 86 snapshots twice and stopped at the first card each time. One snapshot with a partly Japanese title was flagged for checking; no other card was.
- The saved JSON was compared with an older account export: no card was missing, and no level, skill, character rank or bond rank was lower.
- The skill-box scroll read the GEKISO level of the three members with long leader skills.
- Videos were saved at full resolution in parts of up to 146 seconds.
- T.G.W card level, all 25 character ranks and 48 of 50 bonds were read in one run. The two missed bonds had misread names. That is fixed, and the fix reads the same pages correctly from screenshots, but the bond run has not been repeated since.
- Closing the game's own reward box was done by a test script and by automated tests, not yet by the app itself.
- The correction page was used in a browser and saved a file in the documented format.

Not tried yet:

- importing the JSON or the videos in Haneoka
- any other phone or tablet, or the Japan server

## Reference

Haneoka's Team Builder accepts screen recordings through its built-in card-data importer. Its documented save JSON format is `haneoka-game-save-v1` (<https://docs.haneoka.org/guides/game-import/>). Any account export kept beside the repository is a private structure reference only. It is git-ignored and must not be bundled in builds or test fixtures.
