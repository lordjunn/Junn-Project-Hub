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
- **Corrections:** a page on `localhost`, protected by a one-time key, shows each screenshot with its values, 12 cards at a time. Cards can be searched, filtered and sorted, and the finished JSON can be copied for pasting. Unread values stay empty and are left out of the file.
- **Recording parts:** Android stops a recording at 180 seconds. Long captures are split at about 140 seconds, and a part that ended early is named `-incomplete` and reported.

## JSON fields

| On screen | Field |
|---|---|
| Member card | `_memberCards[]`: `_masterId`, `_exp`, `_awakeCount` (training), `_rank` (awakening), `_liveSkillLevel`, `_performanceSkillLevel` (GEKISO) |
| Snapshot | `_supportCards[]`: `_masterId`, `_exp`, `_rank` (limit break) |
| Character rank | `_characters[]`: `_masterId`, `_exp`, `_rank` |
| Bond rank | `_characterFriendships[]`: `_masterCharacterFriendshipId`, `_exp`, `_rank` |
| T.G.W card level | `playerModifiers.vipRank` |

The format needs the 11-digit player ID. The user types it on the correction page, and it is written only to the local file.

## Lessons for builders

As of 1 January 2027, 23:08 (UTC+8), with Our Notes 1.3.1 or later on the Global server. Haneoka and the game change often, so check these again before relying on them.

### Haneoka

| What happens | What to do |
|---|---|
| The Team Builder's **Import JSON** file button does nothing and shows no error. Its code hands a game save to an empty function. | Use **Paste JSON, a code or a card list**. |
| A character rank without `_exp` is ignored, although the docs say `_rank` is enough. | Write both. `/api/v1/progression` has the EXP for each rank in `characterRanks` and `friendshipRanks`. |
| A save with no cards is refused with "No supported card entries found". | Include at least one card. |
| **Replace member and Snapshot ownership** marks every card missing from the file as not owned. | Choose **Merge ownership** for a partial file. |
| The Team Builder does not use bond ranks. | They belong to the account's game saves. Importing them there has not been tried. |
| The card API returns 10 cards a page even with `limit=100`. | Follow `nextCursor` until it is empty. |
| The snapshot total can be one higher than the list. | Unreleased cards are counted but not listed. |
| Level tables are at `/api/v1/progression/views/member-card-levels` and `support-card-levels`. | Use them to turn levels into EXP. |

### Reading the screen

- Windows' text recognition skips a single digit that stands alone and never reads a lone "1".
- Text over artwork needs several brightness cut-offs. No single one suits every card.
- A card title is not unique. Title plus name is, and the proportions of a member's three power values identify almost every card without any text.
- A level cap belongs to exactly one training or limit break stage, so that stage never has to be read.
- Bonus badges glow and sparkle, so two pictures of a still list are never identical.

### The phone and the game

- The game's package is `com.bilibili.sirius` and it runs in landscape. Nothing in the name says BanG Dream.
- Some phones switch USB debugging off when the cable is replugged. Windows then sees only file transfer.
- The next arrow on cards loops through all of them. On characters it loops within one band.
- Opening a character with a red `!` makes the game claim that reward by itself.
- On a bond page, the small arrows beside the names open that character's page. They do not change the pair.
- Notification banners cover the title bar, so check the screen before every tap.
- `screenrecord` stops at 180 seconds, and one screenshot takes about 1.3 seconds on the phone used.
- Windows' Documents folder may be inside OneDrive, so do not save account screenshots there.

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
- The JSON was pasted into Haneoka's Team Builder, which took all 77 members and 86 snapshots. That file had character ranks without EXP, which Haneoka ignores; the app now writes EXP as well.

Not tried yet:

- importing the videos in Haneoka
- importing character ranks with EXP from a real account (a made-up file showed them correctly in Haneoka's preview)
- any other phone or tablet, or the Japan server

## Reference

Haneoka's Team Builder accepts screen recordings through its built-in card-data importer. Its documented save JSON format is `haneoka-game-save-v1` (<https://docs.haneoka.org/guides/game-import/>). Any account export kept beside the repository is a private structure reference only. It is git-ignored and must not be bundled in builds or test fixtures.
