# Warring!!! This version is IMPOSIBLE its granny but speed is 999, you can change hardest to the MegaCHROME

MegaCHROME is a fan mod for Granny (Steam, Windows). It is not made by DVloper, and the game itself is not included: you need your own copy from Steam.

## What it does

- New difficulty in the list: **MegaCHROME**
- Granny runs like a rocket when she hears or chases you, and opens doors much faster
- Traps everywhere: 18 at the start, up to 40
- **Chroma key**: on item preset 5 a rainbow key lies under one of the beds. Hide under that bed and press **F** to take it. The front door will not let you out without it.

## Install

1. Download **Granny-MegaCHROME.zip** from [Releases](https://github.com/mihaelvelota-collab/Granny-MegaCHROME/releases/latest) and unpack all of it.
2. Run `Install.bat`. It finds your Steam Granny, copies it into a new folder `Granny MegaCHROME` and adds the mod and BepInEx, which it downloads from the official site. The Steam game is not changed.
3. Start Steam, then run `Granny.exe` from that folder. The first start is slow and needs internet. MegaCHROME is already chosen.

Details in English and Russian are in `Instruction.txt` inside the ZIP.

**By hand:** install BepInEx 6 (Unity IL2CPP, win-x64, build be.794) into a copy of the game, create `steam_appid.txt` containing `962400` next to `Granny.exe`, start the game once, then put `MegaChromeMod.dll` into `BepInEx/plugins`.

## Build

.NET SDK 6 or newer: `dotnet build src -c Release -p:GameDir="path to your copy"`
