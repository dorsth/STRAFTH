# STRAFTH

Aim and route trainer for STRAFTAT, with leaderboards and player profiles on strafth.com.

Press F7 in game to open the menu.

Everyone who plays a multiplayer mode needs the same STRAFTH version.

![The STRAFTH menu](https://raw.githubusercontent.com/dorsth/STRAFTH/main/screenshots/menu.webp)

![A scenario in the aim trainer](https://raw.githubusercontent.com/dorsth/STRAFTH/main/screenshots/aim-trainer.webp)

![A run in the route trainer](https://raw.githubusercontent.com/dorsth/STRAFTH/main/screenshots/route-trainer.webp)

## Features

- **Aim trainer:** 34 scenarios of clicking, tracking and switching against moving bots, 60 seconds each.
- **Benchmark:** 18 of the scenarios give you a rank, shown on your profile and on strafth.com.
- **Route trainer:** race the clock from a spawn to a weapon on the tournament maps. Click a player on the route leaderboard to race their ghost.
- **Gun game:** every kill gives you the next gun, and the first kill with the golden impetus wins.
- **Vamp 1v1:** each kill ends the round, and each round is a new event, an arena with its own gun.
- **Vamp LG 1v1:** the lightning gun on a small platform, and your hits heal you.
- **Instagib:** the smith, and every hit kills.
- **Smash:** hits raise your percent, and the higher it is, the further you fly.
- **Friends:** Profile > Friends shows your online Steam friends, with Invite and Join buttons.
- **Visuals and audio:** your own arena, bot look, colors, hit sound, headshot sound and kill sound.

## How to use

| Key | Does |
|---|---|
| F7 | Opens or closes the menu |
| F8 | Restarts the scenario or the route |

- **Settings:** in the STRAFTH menu or the config file. Keys change in Settings > General.
- **Aim trainer:** Play > Aim trainer, pick a scenario and press Play.
- **Route trainer:** Play > Route trainer, pick 2v2 or 1v1 and a map, then click a route.
- **Multiplayer:** the host opens Play > Multiplayer, picks a mode and presses Start. Players without STRAFTH stay out of the match.

## Installation

1. Mod manager: install it with [r2modman](https://thunderstore.io/c/straftat/p/ebkr/r2modman/) or the Thunderstore Mod Manager and start the game through it. BepInEx is installed for you.
2. Manual: install [BepInExPack](https://thunderstore.io/c/straftat/p/BepInEx/BepInExPack/), then put the files from the zip in the game folder.

## Privacy

- Each finished aim trainer run with a FOV of 90 or more goes to [strafth.com](https://strafth.com) with your Steam ID, name, score, accuracy, kills and training time, and your cm/360 if you use [TrueSens](https://thunderstore.io/c/straftat/p/Dorsth/TrueSens/).
- Each route time goes there with your Steam ID, name, time, path and training time.
- A log for cheat checks goes with both and is not shown on the site. For a run: shots, view movement, sensitivity, FOV, frame rate, game speed, mods and other code in the game. For a route time: frame rate, game speed, movement values and mods.
- At start, STRAFTH asks strafth.com whether your Steam ID is banned, and [Thunderstore](https://thunderstore.io) for the newest version. Leaderboards, profiles, ghosts and run tickets come from strafth.com, some asked for with your Steam ID.
- Your Steam friends can see that you run STRAFTH and which version.
- To stop sending, turn off Share my aim scores or Share my route times in Settings > General. This also hides what is already on the site.
