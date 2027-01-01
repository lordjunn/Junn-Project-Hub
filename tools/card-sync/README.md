# Our Notes Card Sync

A Windows app that reads your BanG Dream! Our Notes cards from an Android phone's screen and writes a JSON file for [Haneoka](https://haneoka.org/en/team-builder/?tab=box&fromTask=build). It uses the bundled Google Android Debug Bridge (ADB). It does not read game files, and it never presses upgrade, claim or shop purchase buttons.

## Use

1. On the phone, turn on USB debugging and approve the PC. Some phones switch it off when replugged, so check it again if the phone is not found. Windows may also need the phone maker's USB driver.
2. Set the game's text to English and turn on Do Not Disturb.
3. Extract the ZIP and run `JunnCardSync.exe`.
4. Choose what to read. Each step says which screen to open first:
   - **Member cards** and **Snapshots**: all cards or a number of cards, with optional video for Haneoka's own importer
   - **T.G.W card level**
   - **Character ranks**, with or without **bonds**
5. Choose **Check the results and save the JSON**. Fix anything marked on the page that opens, type your 11-digit player ID, save, and press **Copy JSON**.
6. In Haneoka's Team Builder, choose **Import**, then **Paste JSON, a code or a card list**. Its **Import JSON** file button did nothing when this was written. If you only read some of your cards, choose **Merge ownership**.

Leave the phone alone while it works. Press `Q` in the app to stop. Cards take about 3 to 4 seconds each, and all ranks with bonds take about 8 minutes.

If a character has a reward waiting (a red `!`), the game claims it by itself when the page opens. The app closes that message and tells you.

Files are saved in a `Captures` folder beside the app. They include screenshots of your account, so keep the app out of OneDrive or other synced folders, and delete the files when you no longer need them.

## Limits

- Screen positions were measured on one phone, an HONOR 200 (2664 x 1200). Other screen shapes are scaled from it and may miss; the app warns you.
- Videos are split into parts of about 140 seconds because Android stops a recording at 180. Haneoka takes one video at a time.
- A file named `-incomplete` ended early and may be missing cards.

## Build and test

GitHub Actions tests and packages the app with the official Android Platform Tools. A `card-sync-v*` tag publishes `junn-card-sync-win-x64.zip` as a release.

To run the tests locally with the .NET 10 SDK on Windows:

```powershell
dotnet test tools/card-sync/tests/CardSync.Tests.csproj
```

The tests need no phone and use invented data only. To also run the reader over your own screenshots, set `CARD_SYNC_CAPTURES` to a folder outside this repository.

Do not commit platform-tools binaries, `bin/`, `obj/`, recordings, screenshots or account exports.
