# STRAFTH changelog

## 1.5.5
- With TrueSens on, your cm/360 is posted with your runs and shows on the strafth.com leaderboards.

## 1.5.4
- Scenario page: no description, just the name, how it scores and play.
- Last runs graph: a smooth line with the area under it filled in; hover a run to see its date, time and score (runs from now on keep their date).
- Text on filled buttons like play is centered.

## 1.5.3
- Back to one font everywhere (the bold italic); small text keeps its little bit of letter spacing.

## 1.5.2
- One rule for the two fonts. Bold italic for what you read first or act on: titles, headers, names, buttons, the main number, short calls like paused or new best. Thin for what explains or measures: descriptions, captions, values, the other numbers, pills, tips and hints.
- Buttons, smash lives names and team names are now always bold italic; the trainer hint, "loading" and "under your best" are thin.

## 1.5.1
- Small text (captions, values, descriptions, pills, tips) uses a thinner second font, plain century gothic; headers, names and big numbers keep the bold italic one.

## 1.5.0
- Lobby with more than 4 players: no more players piled on top of each other. 5 players stand in one row, 6 to 8 in two rows, each with their own 3D player and a compact name card (name, ready, team, kick/ban, mute).
- The in-match tab screen does the same, with each player's score on their card.
- End of match screen: more than 4 players go in two columns instead of running off the bottom.
- Players 5 to 8 spawn a step to the side of the spawn they share with players 1 to 4.

## 1.4.9
- Small text (captions, labels, values, pills) is spaced out a little; headers and descriptions stay as they were.

## 1.4.8
- The menu, the trainer hud and the smash lives panel are solid again; only the scoreboards you hold up mid game are see-through.

## 1.4.7
- Sharper text edges in all STRAFTH menus, screens and the hud.

## 1.4.6
- Loading screen fade is quicker, and the 3 2 1 only starts once it has faded out (aim trainer and multiplayer).

## 1.4.5
- The STRAFTH loading screen fades out slowly once you're in, instead of vanishing.

## 1.4.4
- Text in menus, scoreboards and the hud is drawn crisp, without the soft outline and shadow the game's font carried.
- Scoreboard: no "player" column label, more room between the header, the column labels and the rows.

## 1.4.3
- Scoreboard: the "your place" line is gone, the player list starts right under the header.

## 1.4.2
- Scoreboard: your line says "your place" with the place big ("2nd of 6"), and it's hidden when you're the only player.

## 1.4.1
- Scoreboard: your own line at the top (your place and numbers), each player on their own bar, the first number bigger, the mode, map, player count, limit and clock in the header.
- Menu: every row on its own darker bar so text reads over any background, the selected tab and row marked with a mint edge, where you are shown bright at the top, small text brighter.
- Scenario result: score, accuracy, kills and headshots each with a small label, like the scoreboard.
- Trainer hud: labels above the numbers.
- Shorter descriptions and tips everywhere, none run past their box.

## 1.4.0
- Leaderboards on strafth.com: finished aim trainer runs are posted under your Steam name (on by default, settings / general / share my scores). The scenario page shows where your run placed and opens its board.
- Benchmarks: 18 scenarios in clicking, tracking and switching, with nine ranks (postman, sewer guy, fencer, chef, pirate, knight, stuntman, racer, aboubi), on your profile on strafth.com.
- New scenarios: ar ground plaza, smg frog killa (four leaping players up close), ar two targets (ground strafes and held slides), ar bounce house (two leaping, two on the ground).
- Renamed: kusma strafes ascended is kusma ascended, ar air leaps is ar leaptrack. Yangtse 360 switching is kusma 360 switching, with the kusma.
- Scenarios listed in benchmarks order.
- Menus and scoreboards are see-through with a thin edge, the same colors; fills inside them see-through too.
- Jump pad hex field: the text no longer moves while you type.
- Scenario page: "headshots" written out, the result line no longer overlaps; sky list without the extra "selected" text.

## 1.3.4
- AR air leaps: the AR's kick now moves your aim itself, the same amount per shot as in a match. Long sprays no longer make the view wobble, letting go no longer snaps you around, and where you pulled your aim is where it stays.

## 1.3.3
- Trainer accuracy counts every bullet that hits, every shotgun pellet on its own: 5 of 10 sawed off pellets hitting is 50%. Before, a shotgun blast counted as one shot that hit if any pellet did. Scores and hit sounds stay one per blast.

## 1.3.2
- AR air leaps: letting go of the trigger no longer turns the camera back to where it was before the spray. Where you pulled your aim against the recoil is where it stays.

## 1.3.1
- Silenzzio ground strafes: headshots do the same damage as body shots, so aiming for the middle of the body pays off at that range.
- Double sawed off ramp: the ramp now climbs away from you, you stand at the bottom and the bot is always above you.
- Yangtse close strafes: the bot switches sides like a player, with a short step back or forward in between (a, s, d, then d, w, a), keeping its speed instead of turning around on the spot.
- Yangtse mid strafes: the bot no longer slows down to walk.
- All bots look where they're going when they slide jump (and in the air leaps), and back at you the rest of the time.
- Air leaps is now ar air leaps: the AR with no spread, its normal recoil, unlimited ammo, and no headshot multiplier in damage or score.

## 1.3.0
- New mode: gun game, up to 8 players. Every kill moves you on to the next of 32 guns, from the kusma to the golden impetus; a kill with the golden impetus wins (any hit with it kills). Two assists count as a kill. Normal health, the game's own guns with their reloads, ammo never runs out and isn't shown. 15 minutes, then the furthest along wins.
- New map: nuketown, two houses across a street with a bus, a cul-de-sac and a dead end, garages, backyards and two floor houses. Drawn as a handful of meshes so it stays light.
- The next gun waits ready for every player, so a level up swaps your gun the moment the kill counts.
- Gun game scoreboard shows the gun everyone is on, the top of the screen shows yours and the next one. The announcer calls the golden impetus as the last frag.

## 1.2.0
- New mode: vamp lg 1v1, lightning gun on a small platform (32m beam, 88 damage a second, health over 100 wears off), first to 5-20.
- New mode: instagib bounce, right click fires a rocket that only launches you.
- Announcer voice for the big moments in multiplayer, with its own volume.
- Instagib maps: atrium and canyon (6 in total). Smash maps: spire, strata, orbit, cascade, scaffold, bastion, drift, clockwork, galleon (12 in total), some with moving parts.
- Smash: knockback numbers off the players you hit, a detailed scoreboard per gun, gun icons.
- Visuals: jump pad color (hex), hazy and dark cloud skies, marble tiles, even light in roofed arenas.
- Arenas only draw out to 320m during a match; smoother map and lobby start (asks again if it doesn't start).
- Recorded leap moves for air leaps removed.
- Source rebuilt from the 1.2.0 dll on Oct 13: unchanged code is the original source, the rest was decompiled and checked to compile to the same thing.

## 1.1.0
- New mode: smash (knockback percent, 5 lives, kusma/smith/shotgun/rocket launcher on 1-4, double jump, free for all or teams).
- Lobbies up to 8 players. Vamp 1v1 with spectators (host picks who plays), 9 events, first to 10-30.
- Instagib map pick (crossfire, citadel, quarry, bastion), time and frag limits.
- Spawn protection rings, kill feed from the host, winner screen, lives panel, faster tab scoreboard.
- Trainer: bots capped at real strafing speed and easier movement, double sawed off flat and ramp, moving duel removed.
- Speedometer, landing shake, fly mode and chat commands off in STRAFTH; Steam status shows STRAFTH.
- Settings split into pages.

## 1.0.0
- Aim trainer, vamp playground, vamp 1v1 and instagib.
