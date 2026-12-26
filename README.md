# Editor FM27

[Português](README.pt-BR.md)

A save editor for Football Manager 27 that works while the game is open. It is a Windows app that talks to a mod installed in FM. The app is in English and Portuguese: pick the language in the bottom left corner.

**Test version.** So far it has only been used on its author's PC. Back up your save before editing. If something goes wrong, tell us in Issues, on the GitHub page.

Made for your own saves, outside online mode. It is a fan project, not affiliated with Sports Interactive or SEGA.

## What it does
- Players: attributes, hidden attributes, CA and PA, positions, feet, traits, height, age, morale, injury, contract and transfer.
- Club: finances, reputation, facilities, stadium and staff.
- Training: focus, intensity, position and the week's sessions.
- Youth: the youngsters of the next intake before they arrive.
- Analysis: team and player stats, comparison, search, similar players and lineup.
- Career album: every season with its best team, standouts, trophies and your own memory, plus career records.
- Legit mode: hides CA, PA and hidden attributes if you don't want to see them.

## What you need
- Windows 10 or 11, 64-bit, with Microsoft Edge.
- Football Manager 27 from Steam. Tested on version 27.2.1, with the game in English and in Portuguese.
- An internet connection the first time you open FM after installing.

BepInEx, a free program that loads mods into games, comes in the package. The installer adds it to FM if it is missing.

## How to install
1. Close FM.
2. Download the Editor FM27 zip from https://github.com/riyukixx/editor-fm27/releases (the green Code button only downloads the source code) and extract it to a folder of yours, such as Documents. Don't use the FM folder or Program Files.
3. Double-click "Instalar - Install.cmd". It finds FM by itself, adds BepInEx if it is missing, adds the mod and tells you if it worked.
4. Open FM. If BepInEx was just installed, the first time takes longer and needs an internet connection.

A black window will now open together with FM. It belongs to BepInEx: don't close it, because the game closes with it.

The app has no digital signature, so Windows may warn you that the program is unknown.

## How to use
1. Open FM and load your save.
2. Open "Editor FM27.exe". It connects to the game by itself.
3. Change what you want and click Save changes.
4. Advance a day in the game to see the change, and save the game in FM to keep it.

Before the first change, the mod stores a backup of the save in "backups do editor", inside the FM27 documents folder. To go back to a backup, use the Connection screen in the app, with FM closed. Even so, make your own copy of any important save.

## When FM gets an update
The app stops editing, because the places in memory change. This is on purpose, so your save isn't damaged.

1. Open FM in English or Portuguese, load a save where you have a club, and don't edit anything.
2. In the app, open Connection and click "Rebuild what is missing". It takes 7 to 15 minutes. Don't touch the game.
3. Close and open FM.

What may still be missing:
- Hidden attributes: they need a save with a big club and good coaches.
- CA warning: it has to be measured in two different saves.
- Youth: only in a save about three weeks from the youth intake.
- Players aged 30 or older: only in a save that has already gone from one season to the next.
- Training: the button doesn't rebuild it. It needs a new version of the editor.

If the update changes the game too much, the button may not be enough, and a new version of the editor will be needed.

## If something doesn't work
- The app doesn't connect to FM: check that the mod is installed and the save is loaded. Try closing and opening both.
- The installer says there is already another mod loader: it doesn't replace what is already there. The editor needs BepInEx 6 for IL2CPP games (tested with build 793, from https://builds.bepinex.dev/projects/bepinex_be). Ask the author of your other mod if it works with that version.
- A field is locked: the value in memory didn't match the game. Advance a day and try again.
- The game is in another language: only English and Portuguese were tested. The app should still work, but some maps can't be rebuilt after an update.

## How to remove
Close FM and double-click "Remover - Remove.cmd". Then delete the app folder. Your saves and backups are not touched.

BepInEx stays, because other mods may use it. If you want to remove it too, delete these from the FM folder: the BepInEx folder, the dotnet folder, winhttp.dll, doorstop_config.ini and .doorstop_version. This turns off every mod.

## Reporting a problem
Open an Issue on the GitHub page and tell us: the FM version (shown in the main menu), the game's language, what you did and what appeared on the screen. If the mod didn't load, attach the file BepInEx\LogOutput.log from the FM folder. Read the file before sending it, because it may mention folders on your PC.

## Privacy and trust
The app and the mod don't send anything to the internet: they only talk to each other, inside your PC. BepInEx downloads files from Unity the first time FM opens with it.

All the code is here, and GitHub builds the app from it and runs the tests after every change, in the Actions tab.

## Support
The editor is free and will stay free. If it helped you, you can buy me a coffee at https://ko-fi.com/riyukixx. It's optional and doesn't unlock anything.

## If you want to work on the code
The mod is in `mod`, the app in `app` and the scripts in `_tools`. The code comments are in Portuguese; the English texts are in `app/tela/ingles.js`. It compiles with the csc.exe that comes with Windows, with FM and BepInEx installed:

    powershell -ExecutionPolicy Bypass -File _tools\compilar.ps1
    powershell -ExecutionPolicy Bypass -File _tools\compilar_app.ps1

To build the zip (`_tools\empacotar.ps1`) you need Python 3.12 with numpy and the official BepInEx 793 zip in `_tools\pacote\bepinex`. The code is under the MIT license.

## What comes with it
- BepInEx 6, build 793, official and unchanged. The licenses and source addresses are in "mod\licencas do BepInEx".
- Python and numpy, used only to rebuild the maps. The licenses are in medidor\python.
