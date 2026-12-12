# StayCrouchedMP

Space Engineers 2 prototype plugin. If you're crouched when you walk off a ledge, you land crouched instead of standing up.

## Before you run it

This is a prototype plugin, not part of the game. A plugin is code that runs inside Space
Engineers 2 with the same access to your PC as any program you start, and it is not signed or
checked by anyone. Only run it if you trust the person who gave you this zip, and back up any
save you care about first.

## Try it

1. Unzip anywhere.
2. Double-click `launch.cmd`. It finds Space Engineers 2 through Steam and starts it with the plugin.
   If it can't find Steam, run `.\find-game.ps1 -SteamDir "<folder containing steam.exe>"` once in PowerShell.
3. Load a world, crouch, and walk off a ledge or down a steep step. You land crouched.

Prefer starting from Steam? Add this to the game's Launch Options instead:
`-plugins:"C:\full\path\to\StayCrouchedMP.dll"`

## What it does

- Crouched when you leave the ground (walking off an edge, sliding off a slope): crouched again the moment you land.
- Standing up, jumping, turning on the jetpack or sitting down cancels it, as before.
- While in the air you still stand (the game forces that); only the landing changes.

## Keys

None. It uses the game's own crouch key.

## Known limits

- Single player or hosting only: it works on the in-process server. As a client on someone else's server it does nothing.
- Only characters you crouched with the crouch key since the world loaded are tracked (a save loaded already crouched starts tracking at your next crouch).
- Built against Space Engineers 2 4.1.1.97 (Steam). A game update can break it.

## Logs

- Plugin: `%APPDATA%\SpaceEngineers2\StayCrouchedMP\`
- Game: `%APPDATA%\SpaceEngineers2\Temp\Logs\` (search for "Plugin NOT loaded" if nothing happens)

## Third-party

Uses [Harmony](https://github.com/pardeike/Harmony) (`0Harmony.dll`), MIT licence - see
`0Harmony-LICENSE.txt`.

## Build from source

`run-game.ps1` builds, deploys a copy to `bin\Deploy` and launches the game.
`package.ps1` makes the shareable zip in `dist\`.

## Unofficial plugin and credits

This is an unofficial, fan-made plugin for Space Engineers 2. It is not made, endorsed or
supported by Keen Software House. Space Engineers 2 and its game code, assets and trademarks
belong to [Keen Software House](https://www.keenswh.com/).

The project was started from Keen's SE2 prototype plugin scaffold (the PrototypeEngineers
skill in [Se2PrototypeHubandSkill](https://github.com/KeenSoftwareHouse/Se2PrototypeHubandSkill)),
including the vendored `SE2Core\` folder (MIT licence, (c) Keen Software House s.r.o.; see
THIRD-PARTY-NOTICES.md), and has been modified. This repository contains no
game files, game assets or decompiled game code: the game's DLLs are referenced from your own
Steam install at build time.

## Licence

The plugin's own code is MIT-licensed: see `LICENSE`. Keen's `SE2Core\` and template scripts keep their own MIT licence (`THIRD-PARTY-NOTICES.md`).
