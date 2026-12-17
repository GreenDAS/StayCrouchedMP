# StayCrouchedMP

Space Engineers 2 prototype plugin. If you're crouched when you walk off a ledge, you land crouched instead of standing up.

## Before you run it

This is a prototype plugin, not part of the game. A plugin is code that runs inside Space
Engineers 2 with the same access to your PC as any program you start, and it is not signed or
checked by anyone. Only run it if you trust where you got it from, and back up any
save you care about first.

**Playtests:** plugins should ideally not be used in Keen's playtests, because they can interfere
with the data Keen collects there. If you use them in a playtest anyway, that is at your own discretion.

## Download and install (no building needed)

**Needs greensutil:** this plugin requires `GreensUtil.dll` (greensutil, GreenDAS's shared helper plugin). GreensUtil is a **separate plugin and is not in this zip**: download it from **[GreensUtil releases](https://github.com/GreenDAS/GreensUtil/releases/latest)** and put `GreensUtil.dll` **first** in `-plugins:`, ahead of this plugin.

**This build is untested in game.**

This copy is for the Space Engineers 2 **multiplayer playtest**, which is its own app in your
Steam library.

You only need the plugin zip below. The source code is separate: get it from the green **Code**
button if you want it (see [Build it yourself](#build-it-yourself)).

1. Download **[StayCrouchedMP.zip](https://github.com/GreenDAS/StayCrouchedMP/releases/latest/download/StayCrouchedMP.zip)**. It holds only the plugin, no source code.
   (It's also on this repo's [Releases](https://github.com/GreenDAS/StayCrouchedMP/releases) page, on the right.)
2. Unzip it anywhere. Keep `StayCrouchedMP.dll` and `0Harmony.dll` together in the same folder;
   the plugin needs Harmony next to it. Download greensutil separately from
   [GreensUtil releases](https://github.com/GreenDAS/GreensUtil/releases/latest) (once, for all GreenDAS plugins).
3. In your Steam library, right-click the Space Engineers 2 playtest, choose **Properties**, and in
   **Launch Options** add the full paths to greensutil and the plugin, **greensutil first**:
   `-plugins:"C:\full\path\to\GreensUtil.dll;C:\full\path\to\StayCrouchedMP.dll"`
   To run several plugins at once, list every DLL inside one `-plugins:"..."`, separated by
   semicolons. `GreensUtil.dll` is listed once, at the start, however many GreenDAS plugins you use.
4. Start the playtest from Steam.
5. Load a world, crouch, and walk off a ledge or down a steep step. You land crouched.

**Multiplayer:** each player who wants it installs it in their own game. The host (or server)
needs nothing, and players without it are not affected.

## What it does

- Crouched when you leave the ground (walking off an edge, sliding off a slope): crouched again the moment you land.
- Standing up, jumping, turning on the jetpack or sitting down cancels it, as before.
- While in the air you still stand (the game forces that); only the landing changes.
- How: it runs only in your own game and only on your own character. About 0.1 s after you land
  it presses "crouch" for you once (the same signal as your crouch key). If the crouch doesn't
  show up within about half a second it tries once more, then gives up.
- Pressing crouch yourself right after landing cancels its re-crouch, so it never undoes your key.

## greensutil

`GreensUtil.dll` is greensutil, the shared helper plugin all GreenDAS plugins build on (players,
grids, logs). It is a separate plugin, not in this zip: get it from
[GreensUtil releases](https://github.com/GreenDAS/GreensUtil/releases/latest). It must come first in the `-plugins:` line. If it's missing, Stay Crouched does
nothing and its log says "Put GreensUtil.dll first in the -plugins: line".

## Keys

None. It uses the game's own crouch key.

## Known limits

- Client-side: works in single player, as host and as a guest. Only your own character is affected.
- Expect a short stand-then-crouch on landing (about 0.1 s plus your ping on a server).
- Playtest, on a laggy server: if the server drops the re-crouch (it ignores crouch while it still
  thinks you are falling), your screen may show you crouched while the server has you standing.
  Press crouch twice to resync.
- Built against the multiplayer playtest 4.2.0.1561; also checked against the regular game 4.1.1.97. A game update can break it.

## Logs

- Plugin: `%APPDATA%\SpaceEngineers2\StayCrouchedMP\StayCrouchedMP.log` (one file, started fresh each launch)
- greensutil: `%APPDATA%\SpaceEngineers2\GreensUtil\GreensUtil.log`
- Game: `%APPDATA%\SpaceEngineers2\Temp\Logs\` (search for "Plugin NOT loaded" if nothing happens)

## Third-party

Uses [Harmony](https://github.com/pardeike/Harmony) (`0Harmony.dll`), MIT licence - see
`0Harmony-LICENSE.txt`.

## Build it yourself

You only need this if you want to change the code: the plugin zip above already has a built copy.

1. Install the Space Engineers 2 multiplayer playtest from Steam. The build uses the game's DLLs
   from your own install; none are included in this repo.
2. Build greensutil first: get the greensutil source ([GreenDAS/GreensUtil](https://github.com/GreenDAS/GreensUtil)) into
   a `GreensUtil` folder next to this one and run its `deploy.cmd` (or pass
   `-p:GreensUtilDll="path\to\GreensUtil.dll"` to the build below).
3. Install the [.NET SDK](https://dotnet.microsoft.com/download), version 9 or newer
   (the game runs on .NET 9).
4. Download this repo (green **Code** button, then **Download ZIP**, or `git clone`), open
   PowerShell in its folder and run this, with your own Steam library path:

   ```powershell
   dotnet build -c Release -p:Game2Dir="C:\Program Files (x86)\Steam\steamapps\common\SpaceEngineers2Playtest\Game2"
   ```

   Give the playtest's path: without it, the build finds the regular game instead, and a DLL
   built against the regular game may not load in the playtest. `StayCrouchedMP.dll` and
   `0Harmony.dll` appear in `bin\Release\`. Use them like the files in the plugin zip.

Handy scripts in the repo:

- `run-game.ps1` builds, deploys a copy to `bin\Deploy` and launches the game.
- `publish-release.ps1 -Version <x.y.z>` builds the plugin zip and publishes it as a GitHub release.
- `package.ps1` makes a shareable zip in `dist\`.

## Unofficial plugin and credits

This is an unofficial, fan-made plugin for Space Engineers 2. It is not made, endorsed or
supported by Keen Software House. Space Engineers 2 and its game code, assets and trademarks
belong to [Keen Software House](https://www.keenswh.com/).

The project was started from Keen's SE2 prototype plugin scaffold (the PrototypeEngineers
skill in [Se2PrototypeHubandSkill](https://github.com/KeenSoftwareHouse/Se2PrototypeHubandSkill)),
including the vendored `SE2Core\` folder (MIT licence, (c) Keen Software House s.r.o.; see
THIRD-PARTY-NOTICES.txt), and has been modified. This repository contains no
game files, game assets or decompiled game code: the game's DLLs are referenced from your own
Steam install at build time.

## Licence

The plugin's own code is MIT-licensed: see `LICENSE`. Keen's `SE2Core\` and template scripts keep their own MIT licence (`THIRD-PARTY-NOTICES.txt`).
