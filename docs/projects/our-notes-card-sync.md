# BanG Dream! Our Notes Card Sync

This is the second project in [Junn Project Hub](../../README.md). It is a Windows app that reads your member cards, snapshots and account bonuses from an Android phone's screen over USB debugging, lets you correct them, and writes a JSON file for Haneoka. It can also record videos for Haneoka's own importer, but that importer takes only [part of the data](#videos-in-haneoka). Use the JSON.

Since Our Notes 1.3.1 the game save sits in app-private storage, so StarMoe Box needs root to export it (<https://bdon.moe/en/account/box/guide>). Card Sync stays screen-only and does not use that route.

## Read this before you use it

Card Sync is an unofficial fan project. It is not made, checked or approved by BanG Dream!, the game's publisher or Haneoka. You use it at your own risk, and that includes anything the game decides to do to your account. If that bothers you, do not use it. Typing your cards into Haneoka by hand still works.

**There is an official warning.** On 12 December 2026 the game's Discord posted "Do Not Use Third-Party Tools to Access Local Game Files or Logs". Haneoka's [download page](https://haneoka.org/en/download/) now shows the same text. It is about tools that get at the game's files and logs through things like Wireless Debugging, ADB and Shizuku, because those can hold login details. Card Sync does not read them. It is still an unofficial third-party tool, it does use ADB, and it taps through the game for you, so the general advice not to use such tools covers it too. Nobody has checked what the game's terms say about automatic tapping.

**What it does on your device**

- checks which device is connected and which app is in front
- starts the game if it is not open
- takes screenshots, which go straight to your PC
- taps and swipes between the game's own screens, and closes the game's news, notices, and reward and rank-up messages
- records the screen, only if you ask for video. The video sits in the device's `Movies` folder as `junn-card-sync-….mp4` until it is copied to your PC, then it is deleted. If the cable comes out halfway, one may be left there.

It installs nothing and changes no settings.

**What it never does**

- read the game's files, logs, databases or login details, or use root
- press upgrade, claim, use, gacha or purchase buttons. It does walk through the Shop screen, because that is where the T.G.W card is.

One thing happens without a button: if a character has a red `!`, the game claims that reward by itself when the page opens, and that can raise the character's rank and hand out that rank's rewards too. It would do the same if you opened the page yourself.

**What stays on your PC**

Everything it captures: screenshots, videos and the JSON, which has your player ID in it. They are in the `Captures` folder beside the app. Do not share that folder. Card Sync's own pages also run on your PC only. Your data goes to Haneoka only when you paste it there yourself.

The only things it downloads are Haneoka's public card lists and pictures, and those requests carry no account data.

**When you are done**, turn USB debugging off, and wireless debugging too if you used it.

Do not just take my word for it. [The source code is right there](https://github.com/lordjunn/junn-project-hub/tree/main/tools/card-sync), so check it, and if something looks wrong, come and tell me.

## Non-negotiable data boundary

The app is screen-only. It may check device status and the foreground app, take screenshots, record the visible display, start the game, and send scrolling and navigation gestures: the ways between the game's own screens, next card, next character, band tabs, open bonds, open one bond, close it, back, selecting an item in the Piece list, and closing the game's news, notices, and reward and rank-up messages. It must not:

- press level-up, Lv. Enhance, training, awakening, skill-upgrade, limit break, use, claim, story, gacha or purchase buttons, or spend anything
- pull game-private files, read logs or databases, or use root
- upload captures or account data to Junn Project Hub or anywhere else

The only network requests are for Haneoka's public card lists and pictures: general pieces, character faces and rarity icons. They carry no account data. Faces and icons are fetched once, kept beside the app in `Pictures`, and not committed here. Text is shown when one is missing.

## What it reads

| Data | How | Goes to Haneoka through |
|---|---|---|
| Member: card, level, training, awakening, LIVE skill, GEKISO skill | Member Details, card by card | JSON. A list video gives only the card, level and awakening |
| Snapshot: card, level, limit break | Snapshot Details, card by card | JSON, or a list video |
| Player ID | Profile | JSON |
| T.G.W card level | Shop > T.G.W card | JSON |
| Band items, such as Tomori's Mic | Band > Band Enhance, one page per band | JSON |
| Character ranks | Character Details, character by character | JSON |
| Bond ranks | Select Bond, each pair once (50 on the Global server) | JSON |

## How it works

- **Finding screens:** the app can start the game and open each screen by itself. It recognises a screen by its title, Home by its fixed labels because the scene changes, and only taps places it knows. On an unknown screen, or a screen shape it was not tried on, it taps nothing and asks the user to open the screen.
- **Player ID:** two separate readings must agree, because one wrong digit is another player.
- **Paging:** the next arrow loops, so "all cards" stops when the first card returns. Before every tap it checks that the game is in front and the right screen is showing. A notification banner is waited out, not tapped through. The same goes for the card list, before its first card is opened.
- **Text:** Windows' built-in text recognition runs on the PC. The game's text must be in English.
- **Card:** matched on title plus name. Members are also matched on the proportions of their three power values, which do not change as a card grows. If the two disagree, the card is flagged.
- **Training and limit break:** taken from the level cap, because Haneoka's tables give each stage one cap.
- **Awakening:** counted from the lit petals of the star.
- **Skills:** each level is tied to its own heading. When a long leader skill hides GEKISO, the skill box is scrolled once.
- **Upgrade suggestions:** a red `!` on a card's buttons shows that it can be awakened, limit broken or levelled up. An Awaken badge can also come from general or band pieces. The app can read those counts at the top of Items > Piece and compare them with what the next stage needs: 60, 120, 180 or 240. If they do not cover it, the card's own pieces are behind the badge and the card is suggested. If they do, it is only flagged, because its own pieces may or may not be enough. This check is optional and takes about 25 seconds. The app only tells the user. Training and skills are left out, because nearly every card has those badges.
- **EXP:** Haneoka keeps the higher EXP when merging, so the JSON holds the EXP that the level starts at, not the level itself.
- **Characters:** the next arrow loops within one band, so the app goes through the five band tabs. Opening a character can make the game claim a waiting reward by itself; the app closes only that box and says so.
- **Band items:** the app only taps the five band tabs and reads the names and levels on each page. It finds the columns by the word "Enhance" on their buttons, but never presses those. The level is white with a purple outline over the instrument, so everything outside the outline is removed first. Two readings must agree, otherwise the level stays empty. Each level adds 0.1% to the whole band, and Haneoka works that out itself. A red `!` on an item's button means it can be upgraded, and the app lists those. On the tablet it listed exactly the 15 of 25 items that had one.
- **Single digits:** Windows' text recognition skips a digit that stands alone, so such a number is shown to it three times in a row, and a lone 1 is recognised by its narrow shape.
- **List end:** card badges glow while the list is still, so small changes are ignored when looking for the end.
- **Files:** captures are saved beside the app, not in Documents, because OneDrive often uploads that folder.
- **Bonds:** heads are visited in character order and each pair is opened once. The page title decides which pair a rank belongs to.
- **The page:** the app is used on a page on `localhost`. One server shows that page and the correction page, and every request needs the one-time key in the address and the right host name. Starting, stopping and answering also have to be a POST, so a link cannot do it. The page asks for news with a request that waits until something changes, which also works in a background tab.
- **Order:** the parts do not depend on each other, so the page sends them in the order of its list and the run follows that. The order goes back to the usual one when the app starts again.
- **Stop and questions:** the run works on its own thread and reports to `RunBoard.cs`, which also holds Stop, Skip and questions. Stop ends the whole run, Skip only the part it names. An answer belongs to one question, so a late click cannot answer the next. While a question is open nothing is tapped.
- **The small window:** closing it ends the app. When no page has asked for news for 4 seconds after a question or the end of a run, the app opens the page again.
- **Ready to upgrade:** the page lists cards and band items the game marks as ready as soon as their part is done, and keeps the list after the run. Marks that general pieces alone could explain have a line of their own. When all items of a band are ready, only the band is named.
- **Progress:** characters, bonds and band items have a known total. Cards do not, because the run ends when the first card returns, so the page shows a count without a percentage.
- **Corrections:** the correction page shows each screenshot with its values, 12 cards at a time. Saved corrections are kept in the app, so they are still there after reading another part. Cards can be searched, filtered and sorted. Choosing a character also finds group snapshots they are in, and a band button above the names ticks the whole band. Ranks, bonds and band items can be sorted and filtered by character or band, and the finished JSON can be copied for pasting. A level cannot go past what the card's training or limit break allows. Unread values stay empty and are left out of the file.
- **Recording parts:** Android stops a recording at 180 seconds. Long captures are split at about 140 seconds, and a part that ended early is named `-incomplete` and reported.

## Videos in Haneoka

Use the JSON. The list videos are a good alternative for card levels only: Haneoka stores that you own a card, its level, and its awakening or limit break. It stores no training and no skill levels from a video, and a video has no T.G.W card level, ranks, bonds or band items.

Haneoka's importer is in the Team Builder under **Import > Screenshots or screen recording**. It works on the PC itself: no upload larger than 20 kB was seen during the tests. On 2027-01-02 these whole, unchanged files from an HONOR 200 were tried as a guest and compared with the JSON from the same evening:

| Video | Result |
|---|---|
| Member list (21 MB) | All 77 cards, with every level and awakening right, in about 15 seconds |
| Snapshot list (28 MB) | 85 of 86 cards, with every level and limit break right. One card was missed |
| Member details, part 1 (62 MB) | Refused after about two and a half minutes: "No reliable card grid found" |
| Snapshot details, part 1 (75 MB) | 20 cards. 13 levels were right and 7 were not read |

Both list imports were confirmed, and the guest profile then owned 77 members and 85 snapshots.

Haneoka asks for one video that scrolls through the full list and then pauses on each card's details. This app saves the list and the details as separate files. Joining 3 seconds of the list and 11 seconds of details into one clip worked, but added no training or skill levels.

Not tried: videos from a tablet, and importing into a signed-in account.

## JSON fields

| On screen | Field |
|---|---|
| Member card | `_memberCards[]`: `_masterId`, `_exp`, `_awakeCount` (training), `_rank` (awakening), `_liveSkillLevel`, `_performanceSkillLevel` (GEKISO) |
| Snapshot | `_supportCards[]`: `_masterId`, `_exp`, `_rank` (limit break) |
| Character rank | `_characters[]`: `_masterId`, `_exp`, `_rank` |
| Bond rank | `_characterFriendships[]`: `_masterCharacterFriendshipId`, `_exp`, `_rank` |
| Band item | `_bandItems[]`: `_masterId`, `_level` |
| T.G.W card level | `playerModifiers.vipRank` |

The format needs the 11-digit player ID. It is read from the profile screen or typed on the correction page, and it is written only to the local file.

## Lessons for builders

As of 1 January 2027, 23:08 (UTC+8), with Our Notes 1.3.1 or later on the Global server. Haneoka and the game change often, so check these again before relying on them.

### Haneoka

| What happens | What to do |
|---|---|
| The Team Builder's **Import JSON** file button does nothing and shows no error. Its code hands a game save to an empty function. | Use **Paste JSON, a code or a card list**. |
| A character rank without `_exp` is ignored, although the docs say `_rank` is enough. | Write both. `/api/v1/progression` has the EXP for each rank in `characterRanks` and `friendshipRanks`. |
| A save with no cards is refused with "No supported card entries found". | Include at least one card. |
| **Replace member and Snapshot ownership** marks every card missing from the file as not owned. | Choose **Merge ownership** for a partial file. |
| The Team Builder does not use bond ranks. | They belong to the account's game saves. Sign in, then use **Account > Game accounts > Account data** and choose the file or paste it. There the file button works. On 2 January 2027 all 50 bonds came in with the right ranks, and the same import filled the Team Builder's cards, character ranks, T.G.W card level and band items. |
| That import also stores the save on Haneoka and links the player ID to the account. | Each part has its own switch. The linked game account was marked **Private**. |
| The card API returns 10 cards a page, and the band item list 8, even with `limit=100`. | Follow `nextCursor` until it is empty. |
| `/api/v1/band-items` lists effects up to level 50, but levels only up to 30. | Take the highest level from `levels`, not `effects`. |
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
- A listener in .NET that was refused a port cannot be started again, so each try needs a new one.
- Some phones switch USB debugging off when the cable is replugged. Windows then sees only file transfer.
- The next arrow on cards loops through all of them. On characters it loops within one band.
- Opening a character with a red `!` makes the game claim that reward by itself.
- The Piece list stays scrolled where it was left, and a long swipe can skip a row. General and band pieces always come first.
- After the daily reset the game can show a gacha trailer and "TAP TO NEXT" notices before Home. The trailer ends by itself, but skipping it saves about a minute. "TAP TO NEXT" fades in and out, so it takes a few looks to recognise it.
- Every member card has its own piece, item `10000000 + card ID`. Snapshots only take copies of themselves.
- Recognition can drop or cut off a digit in a count. Count the digits by their shapes first, and only accept a reading with that many.
- A snapshot's `characterIds` lists everyone on it, including whole bands, so 25 characters are enough to filter by.
- The rarity icons have no API field. Their addresses were read from the site and may change.
- The game's layout follows one rule. Its scale is the smaller of height / 1080 and width / 1920. Each part is anchored to the left, middle or right, and to the top, middle or bottom, so height left over on a squarer screen goes between them. Only the title screen's start text and the player ID sit in between.
- On the phone the game keeps 100 pixels free on the left for the camera, which also moves the middle. A tablet has no such gap.
- Card lists and the Piece list fit fewer columns on a 16:10 screen, so the first card's place depends on the number of columns.
- Short titles such as "Shop" are often misread. Compare each reading with the titles the game has, and keep trying until one fits.
- Recognition often reads the slash in `7/21` as a 1. Knowing the highest value, 21, makes `7121` readable.
- On a bond page, the small arrows beside the names open that character's page. They do not change the pair.
- Notification banners cover the title bar, so check the screen before every tap.
- `screenrecord` stops at 180 seconds, and one screenshot takes about 1.3 seconds on the phone used.
- Windows' Documents folder may be inside OneDrive, so do not save account screenshots there.

## Approaches considered

| Approach | Trade-off |
|---|---|
| Own JSON, plus videos (chosen) | The JSON carries everything. The list videos are a second route for levels, awakening and limit break |
| Videos only | Least code, but no T.G.W card, character or bond ranks, training or skills, and Haneoka refused a member details video |
| Own JSON only | Drops a route that Haneoka partly supports |
| User pages by hand while recording | Smallest change, most work for the user |

For the user interface:

| Approach | Trade-off |
|---|---|
| One browser page with a list of parts (chosen) | No extra package size, and one look with the correction page. The page can start a run, so it needs the same key. A small window has to stay open |
| Browser page, one step at a time | Also no extra size, with less to see during a run |
| Windows window | Can sit beside other windows, but adds about 43 MB to the app (14 MB zipped), and corrections still open in the browser, so there are two looks to maintain |

## Current status

Built on 2027-01-01. No release has been published.

Tried on an HONOR 200 phone (2664 x 1200), Global server, game text in English:

- On 2027-01-02 "Everything" ran from a closed game to the correction page in 19 minutes without help: player ID, T.G.W card level, 25 character ranks, all 50 bonds, 77 members and 86 snapshots. One snapshot with a partly Japanese title was flagged for checking; no other card was.
- Compared with the run of the evening before, no card was missing, and only the cards, ranks and bond raised that morning had changed. Against an older account export, nothing was lower.
- The skill-box scroll read the GEKISO level of the three members with long leader skills.
- The check for general pieces flagged two birthday cards whose marks the player's 75 general birthday pieces explain.
- Videos were saved at full resolution in parts of up to 146 seconds.
- The correction page was used in a browser at desktop and phone widths.
- JSONs from the evening before were pasted into Haneoka's Team Builder, which took all members, snapshots, the T.G.W card level and, once EXP was included, all 25 character ranks.
- That afternoon the version with band items and tablet support ran "Everything" in 20 minutes without help. Every value was the same as in the tablet's file: 77 members, 87 snapshots, 25 character ranks, 50 bonds, 25 band items and the T.G.W card level.
- A first try of that run stopped at the shop, because the title "Shop" was read as "snoo". The app now tries more ways until it reads a title it knows.
- After the daily reset the app went past a "TAP TO NEXT" notice and the news by itself. Its Skip for the trailer was only checked on screenshots.
- Login bonus screens have not been met; the app would stop and ask.

Tried on a Galaxy Tab S7 FE (2560 x 1600) with the same account on 2027-01-02:

- "Everything" took 23 minutes without help: player ID, T.G.W card level, 25 band items, 25 character ranks, all 50 bonds, 77 members and 87 snapshots. Again only the snapshot with a partly Japanese title was flagged.
- Compared with the phone's file from that morning, nothing was missing and nothing was lower. One snapshot was new, and one awakening, one character rank and three bonds were higher. The new snapshot, the awakening, the character rank and one of the bonds were checked against the game's screen.
- All 25 band item levels match the screen. The check for general pieces gave the same two birthday cards as on the phone.
- The 25 band items from that run were pasted into Haneoka's Team Builder as a guest, with one card and a made-up player ID. All 25 levels came in on the right items.
- A waiting reward raised a character from rank 25 to 26. The app closed the three messages that followed: the reward, Rank Up, and the items the new rank gave.

The page that replaced the console menu was used in a browser at desktop and phone widths with invented data and no device: connecting, two devices, a whole run, a question, Stop, corrections, and closing the app. Its tests need no phone, and the page's own script is tested in Chrome.

On 2027-01-02 it was also used for short runs on the HONOR 200: the player ID, all 25 band items, 3 members and 3 snapshots took 1 minute 56. A notification then covered the title bar while the member list opened, so the page turned yellow and nothing was tapped. The app now waits for a notification to clear there, for about 20 seconds. That wait has only automated tests so far. Skip ended that part. In the next run, Stop took 2.7 seconds and kept the 5 cards read until then. The correction page opened with those results.

Then everything was read from the new page on the same phone, in 20 minutes 36 and without help: player ID, T.G.W card level, 25 band items, 25 character ranks, 50 bonds, 77 members and 87 snapshots. The saved JSON has exactly the same values as the run from the console version 20 minutes earlier.

The Galaxy Tab S7 FE did the same from the new page in 25 minutes 17, starting from a closed game and without help. Its JSON has the same values as the phone's.

A later run of only the member cards on the tablet took 6 minutes 54. The page listed the one card that had been made ready on purpose under "can be awakened", and the two birthday cards on the line for general pieces.

The order was changed on the tablet too. Snapshots, band items and the player ID were chosen and dragged into that order, and only those three were read, in that order. Before that run the tablet had not allowed this PC. The page said so, and went on by itself once it was allowed.

Not tried yet:

- videos from a tablet in Haneoka. See [Videos in Haneoka](#videos-in-haneoka)
- any other phone or tablet, or the Japan server
- a phone with another screen shape than 20:9

## Reference

Haneoka's Team Builder accepts some screen recordings through its built-in card-data importer. See [Videos in Haneoka](#videos-in-haneoka). Its documented save JSON format is `haneoka-game-save-v1` (<https://docs.haneoka.org/guides/game-import/>). Any account export kept beside the repository is a private structure reference only. It is git-ignored and must not be bundled in builds or test fixtures.
