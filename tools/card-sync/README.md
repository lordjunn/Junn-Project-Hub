# Our Notes Card Sync

A Windows app that reads your BanG Dream! Our Notes cards from an Android phone's or tablet's screen and writes a JSON file for [Haneoka](https://haneoka.org/en/team-builder/?tab=box&fromTask=build). It uses the bundled Google Android Debug Bridge (ADB). It does not read game files, and it never presses upgrade, claim or shop purchase buttons.

## Read this first

- **Unofficial fan project, use it at your own risk.** That includes anything the game decides to do to your account. Nobody official has checked or approved it.
- **There is an official warning** against third-party tools that read the game's files and logs, some of them through ADB. It is on Haneoka's [download page](https://haneoka.org/en/download/). Card Sync does not read those. It is still an unofficial tool that uses ADB and taps through the game for you, so the general advice not to use such tools covers it too. Nobody has checked what the game's terms say about automatic tapping.
- **On your device** it checks which device is connected and which app is in front, starts the game, takes screenshots, taps and swipes. If you ask for video it also records the screen, and deletes the temporary file from the `Movies` folder after copying it. It installs nothing and changes no settings.
- **It never** reads game files, logs or login details, uses root, or presses upgrade, claim, use, gacha or purchase buttons.
- **On your PC** stays everything it captures. It only downloads Haneoka's public card lists and pictures, without any account data. Your data goes to Haneoka only when you paste it there yourself.
- **When you are done**, turn USB debugging off, and wireless debugging too if you used it. Do not share the `Captures` folder. It has your player ID in it.
- **Do not just take my word for it.** [The source code is right there](https://github.com/lordjunn/junn-project-hub/tree/main/tools/card-sync), and the [full note](https://github.com/lordjunn/junn-project-hub/blob/main/docs/projects/our-notes-card-sync.md#read-this-before-you-use-it) has the details.

## Use

1. On the phone, turn on USB debugging and approve the PC. Some phones switch it off when replugged, so check it again if the phone is not found. Windows may also need the phone maker's USB driver.
2. Set the game's text to English and turn on Do Not Disturb.
3. Extract the ZIP and run `JunnCardSync.exe`. Its page opens in your browser. It runs on your PC only.
4. Connect the phone or tablet. The page finds it by itself, and says what to do if it does not.
5. Tick what you want to read, then press **Read**. The page shows about how long it takes. It reads from top to bottom. To change the order, drag the dots beside a part, or move to them with Tab and use the up and down arrow keys.
   - **Player ID**
   - **T.G.W card level**
   - **Band items**, such as Tomori's Mic
   - **Character ranks**, with or without **bonds**
   - **Member cards** and **Snapshots**: all cards or only the first few. You can also record video, but see the limits below
6. When it is done, press **Check and save**. Fix anything under **To check**, save, and press **Copy JSON**. The left and right arrow keys change pages. Click a number box to change it with the mouse wheel, or hold its `+` or `-`.
7. In Haneoka's Team Builder, choose **Import**, then **Paste JSON, a code or a card list**. Its **Import JSON** file button did nothing when this was written. If you only read some of your cards, choose **Merge ownership**.

Card Sync starts the game and opens its screens for you. Untick **Open the game's screens for me** to open them yourself. If it meets a screen it does not know, it stops tapping, the whole page turns yellow, and it says what to open.

After members and snapshots, the app lists the cards the game marks as ready to awaken, limit break or level up, and after band items the ones it marks as ready to upgrade. It can also check that an Awaken mark is not only there because of general pieces. It never upgrades anything for you.

Leave the phone alone while it works. Everything together takes about 20 to 25 minutes. **Stop reading** ends the run after the current step, and **Skip** ends only one part. What was read is kept either way. Cards take about 3 to 4 seconds each, and all ranks with bonds take about 8 minutes.

If a character has a reward waiting (a red `!`), the game claims it by itself when the page opens, which can also raise the character's rank. The app closes those messages and tells you.

A small black window stays open beside the page. It asks nothing.

- **If you close the page**, reading goes on. Press Enter in the small window to open the page again. It also opens by itself when Card Sync needs you or is done.
- **If you close the small window**, Card Sync stops at once. Screenshots stay, but results you have not saved are lost.

Reading member cards or snapshots again replaces the ones read before. Corrections you saved are kept until then. Point at a time under **What happened** to see the clock time.

Files are saved in a `Captures` folder beside the app. They include screenshots of your account, so keep the app out of OneDrive or other synced folders, and delete the files when you no longer need them.

## Limits

- It was tried on an HONOR 200 phone (2664 x 1200) and a Galaxy Tab S7 FE tablet (2560 x 1600). Screens with the same shape as one of them should work. For any other shape the positions are worked out from these and may miss; the app warns you, and leaves opening the screens to you.
- On a Samsung device, **Auto Blocker** can grey out USB debugging. Turn it off while you use the app.
- Videos are split into parts of about 140 seconds because Android stops a recording at 180. Haneoka takes one video at a time.
- **Use the JSON rather than the videos.** From the list videos, Haneoka read 77 of 77 members and 85 of 86 snapshots, all with the right level and awakening or limit break. It takes no training or skill levels from a video, and it refused the member details video. The [guide](https://github.com/lordjunn/junn-project-hub/blob/main/docs/projects/our-notes-card-sync.md#videos-in-haneoka) has the details.
- A file named `-incomplete` ended early and may be missing cards.

## Build and test

GitHub Actions tests and packages the app with the official Android Platform Tools. A `card-sync-v*` tag publishes `junn-card-sync-win-x64.zip` as a release.

To run the tests locally with the .NET 10 SDK on Windows:

```powershell
dotnet test tools/card-sync/tests/CardSync.Tests.csproj
```

The page's own script is tested in Chrome, together with the site. This needs no phone and no Windows:

```sh
npm run build
npm run test:browser
```

The tests need no phone and use invented data only. To also run the reader over your own screenshots, set `CARD_SYNC_CAPTURES` to a folder outside this repository.

Do not commit platform-tools binaries, `bin/`, `obj/`, recordings, screenshots or account exports.
