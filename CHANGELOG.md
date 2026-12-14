# STRAFTH changelog

## 2.3.3
Plainer README.
- README and changelog: shorter and plainer. Nothing changes in game.

## 2.3.2
Big lobbies look like the game's, and fixes.
- A lobby of 5 to 8 players looks like the game's lobby of 4: everyone stands in one row with their own stand, name, ready, buttons and picture. They keep the game's size while they fit and all get smaller together when they don't (was small cards in two rows, no stands).
- The tab screen in a match of 5 to 8 players shows each 3D player under its own name, a little smaller and inside the frame.
- Spectators of [Straftat Tournaments](https://thunderstore.io/c/straftat/p/Dorsth/Straftat_Tournaments/) no longer count as players, so 4 players and 2 spectators look like the game's lobby of 4.
- The lobby size dropdown in the lobby goes to 8 and shows what the host picked (was 4 in bigger lobbies).
- The update notice in the main menu has an x that hides it until you restart the game.
- Your aim trainer stats and route times are saved whole or not at all, so a crash while saving no longer loses them.
- In a multiplayer match with many players, everyone gets their gun at once (with 6 or more, the last ones got it after the fight started).
- Smaller fixes.

## 2.3.1
README: the F7 line names the main menu too. Nothing changes in game.

## 2.3.0
README: F8 now "restarts" the scenario. Nothing changes in game.

## 2.2.9
README: sharper, smoother moving pictures. Nothing changes in game.

## 2.2.8
README: rewritten, with moving pictures. Nothing changes in game.

## 2.2.7
Cleanup. Nothing changes in game.

## 2.2.6
The blood sparks option is gone, and hits always show no blood or sparks.

## 2.2.5
The update notice has a new place.
- The update notice sits under the play box (Training Ground, Tutorial, BABBDI) (was across the Leave, Start and Maps buttons).
- The notice is white with an underlined green link, and lights up with the button sound under the mouse.
- Only the notice can be clicked (a click anywhere on its strip, Start too, opened [Thunderstore](https://thunderstore.io)).
- The notice hides while the STRAFTH, [MONOLITH](https://thunderstore.io/c/straftat/p/Dorsth/MONOLITH/) or Straftat Tournaments menu is open.

## 2.2.4
The bass drop kill sound no longer clicks when it stops: it fades out, and so do deep kick, pop, bell and low bell when cut off.

## 2.2.3
Cleanup. Nothing changes in game.

## 2.2.2
Cleanup. Nothing changes in game.

## 2.2.1
Problems are written to the [BepInEx](https://thunderstore.io/c/straftat/p/BepInEx/BepInExPack/) log, once each (were skipped without a word).

## 2.2.0
The BepInEx console shows one STRAFTH line at start: name, version and "Dorsth was here.".

## 2.1.9
README: shorter, with install and use. Nothing changes in game.

## 2.1.8
The update notice says to close the game first, so the mod manager can replace the files.

## 2.1.7
The update notice no longer updates STRAFTH itself: a click opens the Thunderstore page, and with a mod manager it says to update there.

## 2.1.6
The main menu shows an update notice when a newer STRAFTH is on Thunderstore: a click updates and a second click restarts the game, and with a mod manager ([r2modman](https://thunderstore.io/c/straftat/p/ebkr/r2modman/), Thunderstore Mod Manager, [Gale](https://thunderstore.io/c/straftat/p/Kesomannen/GaleModManager/)) it says to update there.

## 2.1.5
No more weapon warning in the BepInEx log at start.

## 2.1.4
The aim trainer no longer does any work in a normal match.

## 2.1.3
Cleanup. Nothing changes in game.

## 2.1.2
Fewer freezes when players join.
- A STRAFTH player joining mid take no longer freezes your game for about 0.4 s. STRAFTH only connects to them when no take runs for you: in the menu, in explore, while dead or before the go.
- A player who joins mid take shows as having STRAFTH once the take is over.
- In a normal match STRAFTH listens for other STRAFTH players 10 times a second (was every frame).

## 2.1.1
No freeze when hosting.
- When you host, a player without STRAFTH joining no longer freezes the game for about 0.4 s.
- When you host a full game, the game no longer has to throw out connections STRAFTH opened with players without it.
- Holding the weapons still through the route trainer countdown does less work every frame.

## 2.1.0
Route trainer melees and swaps are right.
- The route trainer sets the tournament weapon swaps as the map loads, like the game's own swap presets, so every weapon is the swapped one from the start.
- Route spawners that start with a melee follow the swaps again: stylus on sonova the dome, couperet on basket crosshair alt, katana on dragonfly space.
- A swapped-in melee like the flamberge on dragonfly space has no collision when dropped, and the light/heavy cancel works.
- Melees on route spawners are held still through the countdown too, and every weapon spins and bobs again after it.
- A dropped melee goes back on its route spawner straight, not tilted.
- The impetus is called impetus (golden impetus is the gun game one).

## 2.0.9
Route tries play like a take's start.
- Melees in the route trainer act like at the start of a take on every try: each spawner gets its own melee back on restart, so the light/heavy cancel works.
- Keys do nothing through the route countdown (move, jump, crouch, slide, lean, pick up, shoot), like the start of a round. You can still look, and what you hold at the go counts right away.
- A route restart stands you up at once and sets the speed under the keys back to 0 (could start the next run crouched).
- Weapons on route spawners don't spin or bob through the countdown, floating ones too.
- Explore on a map you ran routes on is plain explore again (was the route trainer).
- Every bot in ar bounce house leaps, and leaping bots always leave the ground (some slid along the floor).
- Revolver ascended has no "headshot multiplier" tag, and the ar scenarios are listed right after the smith ones.

## 2.0.8
The countdown is in whole seconds again.
- Detailed countdown: shows the countdown as "2.47" in both trainers, off by default, in Settings > Aim trainer or Settings > Route trainer (one setting).
- The countdown and the route times at the top (time, your best, record) no longer shake, since every digit has the same width.

## 2.0.7
New icon.

## 2.0.6
Public release, and everyone starts fresh.
- Beta scores, run history, time trained, route times and ghosts move to a "beta" folder next to the config, nothing deleted. The aim, benchmark and route boards on [strafth.com](https://strafth.com) start empty.
- Instagib and instagib bounce are one mode, with a "mode" option: normal or bounce.
- The smith in instagib reloads by itself after its shot, with its own animation and sound, like in smash.
- Vamp playground is out of the multiplayer menu, and vamp lg 1v1 has no hit sparks, for now.
- Other players in every multiplayer mode move as in the game's own matches, and the STRAFTH option for it is gone.
- The route trainer shows no ghost until you click someone on the route leaderboard, and clicking them again removes it. The ghost setting is gone.
- The route trainer countdown shows hundredths ("2.47"), the seconds big and the hundredths smaller.
- Smaller fixes.

## 2.0.5
The route trainer gets ghosts and 2x routes.
- Route ghost: click anyone on the route leaderboard, you too, and a see-through aboubi with their name runs their best time beside you from the go. It moves like the player did, crouches, slides and jumps included (older runs only have the path, so their ghost guesses those).
- 2x routes: one weapon in each hand ("2x glock"), counted once both are held, each off a spawner. Offered where a map has the weapon on two spawners or more.
- A route counts once you have held the weapon for a second, and a thin bar under the crosshair fills while you hold it. The time is still the pickup, a drop or swap before then keeps the clock running, and dying starts the route again.
- Website: a box next to the search opens strafth.com, and a click on a profile picture opens that player's page. Profiles show tiles for aim trainer place, aim #1s, route trainer place, route #1s and time trained, and a list of their route times.
- "New record!" plays the moment a run ends when it beats the #1, in both trainers (waited for strafth.com).
- Adobe 00 has "balcony ak" and "ground ak" in place of "ak" (its times are gone), canliferous fluorspar has 2x revolver in place of its revolver routes, and the 1v1 tournament map pool is back next to 2v2.
- The aim trainer lists scenarios A to Z, with a "benchmark" checkbox that shows only the benchmark ones. Dual smg speed switching is now smg speed switching.
- Smaller fixes.

## 2.0.4
Only the route weapon off one of the map's spawners stops the route trainer timer, not one spawned any other way.

## 2.0.3
Route times post more reliably.
- Route times are never held, and every time goes on strafth.com right away.
- A posted route time that isn't a new #1 shows your place (was "strafth.com can't be reached").
- Two quick route times in a row no longer lose a new best: they're sent one after the other, and one turned away as too quick is sent again.
- The route cheat log no longer flags deceleration, which the game changes itself, and lists other mods that change player movement.

## 2.0.2
The route trainer is reworked.
- The route trainer is under the aim trainer on the play page, with the picked 2v2 routes, maps A to Z and a map picture on hover. A click on a route loads the map and starts the run. F3 and F4 (saved spots) are gone.
- A route restart puts everything back: dropped weapons gone, weapons on their spawners, barrels and doors reset. Dying restarts the route too.
- The route hud is like the aim trainer's: time, your best, record, countdown and the keys you press with your speed under them. Health and the game's speedometer are hidden, and each part can be turned off in Settings > Route trainer.
- A new route #1 plays the new record sound and the announcer.
- Route times are sent with a cheat log (game speed, flying, noclip, changed movement values), and a time that looks off is held for a look.
- The restart key is in Settings > General and restarts both trainers. Sharing aim scores and sharing route times are two switches there.
- A share switch turned off also hides your old scores or times on strafth.com, and on brings them back. strafth.com keeps the choice, so a reinstall doesn't undo it.
- Smaller fixes.

## 2.0.1
New route trainer, and bots jump like players.
- Route trainer: on the tournament maps with their weapon swaps, alone in explore, it times you from a spawn to a weapon. Your best per route is kept, and the time goes on strafth.com/routes with your path.
- New scenarios: fg double jump, two ground strafers who now and then double jump as recorded from a player, in place of fg leap flicks. Kusma uneven far strafes, one bot strafing 20 to 32 m away over hills and holes.
- Yangtse float track and yangtse air switching show only heads, 1.35 times player size, and only the head can be hit. Both start new leaderboards.
- Bot jumps are measured from a player: height 1.6 m → 1.1 m, air time 0.75 s → 0.55 s, and slide jumps come 0.12 to 0.28 s → 0.06 to 0.12 s into the slide. In the air bots steer a quarter as much as on the ground.
- Bots in the fg scenarios move like a player holding an fg: running speed 8.5 → 7.4, jump height 1.06 m → 1.4 m. Fg pillar flicks is unchanged.
- STRAFTH works without [Mod Menu](https://thunderstore.io/c/straftat/p/kestrel/Mod_Menu/) (parts of it stopped after going into a lobby).
- Pb bar colors: "on pace" (green) and "behind" (red) can be set in Visuals > Menu and hud > Colors.
- Smaller fixes.

## 2.0.0
Bots move like players, with new profiles.
- Bots move like a player: they only crouch to slide, top out at 8.5 on the ground, take 0.15 s → 0.3 s to turn from full speed, stop in about 0.05 s, and turn at a new point every strafe.
- New scenarios: kusma uneven strafes, yangtse float track, yangtse air switching, yangtse duo ts, fg pillar flicks, fg random flicks, yangtse super close strafes and fg leap flicks.
- The smith reloads 50% faster in every scenario, with its animation sped up to match.
- Pb bar: a bar under the stats hud fills to your best score while you play, green on pace and red behind, like KovaaK's. Turn it off in Settings > Aim trainer.
- Leaderboard panel: beside a scenario page, your place and the top 20 with picture, name, accuracy and score. Click a row for the run's card, or friends to see only you and your friends.
- Profile: your Steam picture, benchmark rank and place, average place, top 10s, time trained, and your best and place on each scenario. Friends and find a player sit under it, to invite or join your online Steam friends and to search strafth.com by name or Steam profile link.
- The menu is see-through with a live blur everywhere, moves when you drag its top bar, and closes with Escape without opening the pause menu.
- Smaller fixes.

## 1.9.8
Two new revolver scenarios and a menu search.
- New clicking scenarios: revolver leap flicks (dual revolvers, one hit kills), a bot leaping out from behind a CAUTION! JUMPER wall. Revolver ascended, three bots strafing on the kusma ascended steps.
- Fg reflex flicks is fairer: bots show 30 to 100 degrees from your aim, 10 to 18 m away, stand 0.3 s, then strafe one way. Scores run higher, so it has a new leaderboard.
- A run has three pauses, and after the third, opening a menu doesn't stop the run.
- Search: the box at the top of the menu finds any scenario, mode or setting.
- Menu and hud colors: pick any text and background color, or reset to the default. Every color picker has a hex field that works like any text field.
- Visuals, audio and settings are split into smaller pages.
- Every STRAFTH map is lit by one sun and an even fill.
- Smaller fixes.

## 1.9.7
The aim trainer run log for strafth.com also has when in each frame your view turned without the mouse, and which programs from outside BepInEx run inside the game. Nothing else from your computer.

## 1.9.6
Gun game gets weapon sets and new maps.
- Melee demotion: a host option on the gun game page. Everyone carries the stylus (1 for your gun, 2 for the stylus), and a stylus kill sends that player back a gun without moving you on. No taunts on the number keys while it's on.
- Guns: five gun game weapon sets the host picks, classic, sharpshooter, spray and pray, heavy and comp, each ending on the golden impetus.
- The rocket launcher, dual launcher and prophet in gun game hold 3 shots, one back every 1.5 s (were unlimited).
- New gun game maps: shipyard, plaza, foundry, rooftops, temple, subway, outpost and lodge. All gun game maps have textures, nuketown too.
- Gun game spawns no longer face a wall up close.
- Players on another continent, like an EU host with NA players, no longer teleport in the multiplayer modes, most of all in smash. They glide into place.
- A smash player no longer dies for real and comes back outside the match.
- Smaller fixes.

## 1.9.5
Spawn hitches are fixed, and the game closes.
- Bots no longer spawn with a burst of blood and a hitch that grew the longer you played (since 1.9.3).
- If the game still runs 15 s after you quit, a small hidden helper outside it ends the game (the 1.9.3 fix stopped along with the game).

## 1.9.4
Pausing no longer helps your score.
- While a run is paused, your view and your body stay put, and you carry on at the same speed after (you could line up each shot in the pause menu).
- On fg reflex flicks a pause waits until the bot that's up is killed or gone.
- Paused runs post to strafth.com as usual.
- A friend who was in your STRAFTH box is no longer sent back into it in a normal match (since 1.9.3).
- Bots no longer spawn crouched and stay that way (since 1.9.3).

## 1.9.3
Bots respawn again, and fewer lag spikes.
- Bots come back after a kill again with a bot outfit or hat picked (since 1.9.2), and a new look shows at once on every bot.
- Your first hit in the aim trainer and the multiplayer modes, and the first map you load, no longer lag with a few mods installed.
- Explore on arena_00 works again (put you in the STRAFTH box).
- Other players in the STRAFTH modes no longer show half inside walls, floors and ceilings, most of all in smash rocket jumps and instagib bounce.
- Netcode: a match option the host sets on or off next to map and rounds, on by default. Off shows other players with the game's own movement, a moment behind.
- The aim trainer run log for strafth.com also has how long your crosshair took to reach each bot, mods that change aiming or shooting, any program in the game that isn't the game or a BepInEx mod (name, version, file fingerprint and folder, no full paths), and how far each shot went from where you looked. Nothing else from your computer.
- If the game is still closing 10 s after you quit, STRAFTH ends it (Steam could stay on "stopping").
- Smaller fixes.

## 1.9.2
Runs post more reliably, and fairer bots.
- Runs no longer fail with "a run takes a minute, this one came too soon", and still post when your connection drops as a run starts.
- No more "this steam account posts from another install" after a new PC, a reinstall or a mod manager profile switch: a Steam login ticket goes with each run. Nothing to sign in to.
- Runs with a field of view under 90 aren't posted, but still count for your own best.
- No bot slides straight at you in any scenario: a slide only comes out of a running strafe and goes the same way. Same leaderboards.
- In the switching scenarios a new bot never shows up where you already aim. Same leaderboards.
- The "default" hit sound, headshot sound and kill sound play your [CombatSounds](https://thunderstore.io/c/straftat/p/Dorsth/CombatSounds/) sound if you use it, else the game's own (played nothing). New sounds: keycap hit sound, marble headshot sound, vice kill sound.
- Lobbies start at 8 → 2 players, since lobbies of 4 or more don't show in the game's lobby browser. You can still pick up to 8.
- Smaller fixes.

## 1.9.0
Bots strafe cleaner, and new sounds.
- Bots in silenzzio ground strafes no longer crouch, slide or flick left and right, and stay at the distance they showed up at. Same leaderboard.
- Players in the multiplayer modes no longer die in one hit by mistake, most of all in gun game.
- Normal STRAFTAT matches no longer show wrong round points or end of round scores, like -1.
- The vamp lg 1v1 beam stops at the first player in its way, like in Quake Live, and is 30% thinner.
- Countdown: 3, 2 or 1 seconds, or off, in Settings > Aim trainer. It replaces skip countdown, which turns off if it was on.
- New sounds: pop, tink and thock hit sounds, ding, chime and crack headshot sounds, rise, punch and bell kill sounds. The new "default" option plays the game's own and is the default now, and a sound you picked stays.
- "New record!" plays at the announcer volume when a run takes first place on strafth.com from someone else.
- Smaller fixes.

## 1.8.8
Ar ground plaza is reworked.
- In ar ground plaza the bot shows straight ahead in the middle, stays 12 s, is gone 3 s and comes back in the same spot, marked by a purple ring, four times a run. It never crouches, strafes longer and moves a little slower. Same leaderboard.
- You can't reload while a run is paused, and a reload going when you pause is called off, so you keep your magazine.

## 1.8.7
No viewmodel sway in STRAFTH.
- The aim trainer, every multiplayer mode and the STRAFTH box have no viewmodel sway, and keep the walking bob.
- Headshots in silenzzio ground strafes do head damage again.
- In ar ground plaza the bot never slides, changes direction much more often with shorter strafes, and a head hit is worth two.

## 1.8.6
Multiplayer is safer against edited games.
- Broken numbers (NaN or huge) in messages between players are thrown out, so an edited game can't put players or beams out of the world.
- The host only takes as many hits as the guns can give, and positions only from players in the match.
- A player's own Steam name only stands in for a nickname you gave them, so nobody can pass as someone else.

## 1.8.5
Runs are sent to strafth.com at a fraction of the size, and nothing changes in how they are checked or scored.

## 1.8.4
The smash kusma hits harder, and fixes.
- Player models in vamp lg 1v1 animate as before 1.8.3 (always walked).
- The vamp lg 1v1 beam is a quarter thicker than in 1.8.3 and fully solid again.
- The smash kusma pushes players in the air 1.2 → 1.5 times its normal push, and its hits stack to a speed of 9 (was 8 in the air, 7 on the ground).

## 1.8.3
Nicknames no longer show in matches.
- Every player model in vamp lg 1v1 always walks, played faster to keep up with running speed.
- The vamp lg 1v1 beam is 80% solid and a quarter thinner than in 1.8.2.
- Everyone shows with their own Steam name, never a nickname you gave them, in the hud, scoreboards, kill feed, and the game's lobby list and tab (as host, your nicknames went into the kill feed everyone sees).

## 1.8.2
Vamp lg 1v1 beams are thicker.
- The vamp lg 1v1 beam is 2.5 times as thick and half see-through.
- Vamp lg 1v1 beams go as far as they reach, a wall or the full 32 m, through the player they hit, with no change in angle or size with distance. The other player needs 1.8.2 for their beam to show this way.

## 1.8.1
Vamp lg 1v1 beams no longer swell up close: the parts closer than 8 m are thinned, so a beam stays about the same size on screen.

## 1.8.0
The smash kusma pushes players in the air 20% harder, and its hits on them stack to a speed of 8 (7 on the ground), while on someone standing it stays at half.

## 1.7.9
Vamp lg 1v1 beams are fixed.
- Vamp lg 1v1 beams go to what they hit again, undoing 1.7.6 and 1.7.8 (beams from the barrel went into the floor or over your head).
- Your beam points where your crosshair is this frame, so it no longer trails your aim.
- The other player's beam turns with them between their messages instead of sliding after them. Both players need 1.7.9.

## 1.7.8
The other player's vamp lg 1v1 beam goes straight out of their gun too, the way it faces right then.

## 1.7.7
The smash kusma and double jump are stronger.
- Smash kusma hits push about 20% harder, growing with percent, and stack to a speed of 6 → 7.
- The smash double jump takes off 50% → 65% of a launch's sideways push, goes higher and steers harder, so you come back from far launches more often.

## 1.7.6
Your vamp lg 1v1 beam goes straight out of the barrel, the way your gun faces, as far as what you hit, while hits still count along your crosshair.

## 1.7.5
The vamp lg 1v1 beam starts at the gun's muzzle flash, for you and the other player.

## 1.7.4
New icon.

## 1.7.3
Other players always show where they are.
- The "lg netcode" switch is gone: in every STRAFTH mode the movement of other players comes from them 64 times a second, so you see them where they are now.
- Every shot, game guns and the lightning beam, is checked against exactly what you see.
- Everyone needs 1.7.3, and for someone on an older version the game's own movement is used.

## 1.7.2
Runs no longer fail with "that run has no ticket from its start": STRAFTH keeps the start ticket, only the latest run counts, and it asks up to 4 times.

## 1.7.1
Players banned for cheating can't use STRAFTH: the menu, the aim trainer, the multiplayer modes and the leaderboards are off for them.

## 1.7.0
Runs are checked before they count.
- Every run goes to strafth.com with its full log (shots, hits, kills, how your view moved, the game clock) and is checked there. Runs that don't add up are turned away, and runs past what a person can do are held for a look. Nothing of the log shows on the site.
- A run needs a ticket from strafth.com taken when it starts.
- Your local stats file is signed, and scores edited into it by hand are left out.
- Older versions can't post anymore, so update to keep posting.

## 1.6.7
Vamp lg 1v1 hit sparks come 7.5 → about 11 times a second while you hit someone.

## 1.6.6
Lg netcode shows players where they are now.
- With lg netcode, the other player is moved on by their speed and turning for the measured ping, and direction changes ease out over a few frames. Walking behind someone shows on their screen that much sooner.
- A few seconds into a match, the BepInEx log says whether lg netcode runs and the ping, or that the other player needs STRAFTH 1.6.6.
- The vamp lg 1v1 beam starts at the gun's own muzzle point, not a guessed spot.

## 1.6.5
Vamp lg 1v1 hit sparks come 5 → 7.5 times a second while you hit someone.

## 1.6.4
Vamp lg 1v1 hit sparks come about 8 → 5 times a second while you hit someone.

## 1.6.3
Vamp lg 1v1 hit sparks come every other beam hit → every fifth, about 8 a second.

## 1.6.2
Vamp lg 1v1 hit sparks are twice as big, last twice as long and come every other beam hit.

## 1.6.1
Vamp lg 1v1 hit sparks are warm white, bigger and blurrier, and pop out a bit higher.

## 1.6.0
Vamp lg 1v1 gets lg netcode and sparks.
- Lg netcode: a switch on the vamp lg 1v1 page to try new movement for the other player, sent from them 64 times a second with only the delay your connection needs.
- Vamp lg 1v1 has Quake Live style hit sparks, small blurry dots that pop out of the player you hit, fall and fade.
- The slide sound of a bot appearing out of sight plays every time.

## 1.5.9
The play and multiplayer pages have no hint line at the bottom (like "end the gun game first").

## 1.5.8
The countdown's first tick no longer repeats while the loading screen fades: the countdown waits for the fade, and with skip countdown on, so does the run.

## 1.5.7
The welcome voice toggle has no hover text.

## 1.5.6
A "Welcome to STRAFTH" voice line plays at the announcer volume the first time you open the menu after starting the game, and Audio > Welcome voice turns it off.

## 1.5.5
With [TrueSens](https://thunderstore.io/c/straftat/p/Dorsth/TrueSens/) on, your cm/360 is posted with your runs and shows on the strafth.com leaderboards.

## 1.5.4
The scenario page and runs graph are cleaner.
- The scenario page has no description, just the name, how it scores and play.
- The last runs graph is a smooth line with the area under it filled. Hover a run for its date, time and score (dates are kept from now on).
- Text on filled buttons like play is centered.

## 1.5.3
One font everywhere again, the bold italic, and small text keeps a little letter spacing.

## 1.5.2
Each of the two fonts has one job.
- Bold italic is for what you read first or act on: titles, headers, names, buttons, the main number, short calls like paused or new best.
- Thin is for what explains or measures: descriptions, captions, values, other numbers, pills, tips and hints.
- Buttons, smash lives names and team names are always bold italic, and the trainer hint, "loading" and "under your best" are thin.

## 1.5.1
Small text (captions, values, descriptions, pills, tips) uses a thin second font, plain century gothic, and headers, names and big numbers keep the bold italic.

## 1.5.0
Lobbies of more than 4 players fit.
- A lobby of 5 players stands in one row and 6 to 8 in two rows, each with their own 3D player and a compact card (name, ready, team, kick/ban, mute) (were piled up).
- The tab screen in a match does the same, with each score on the card.
- The end of match screen puts more than 4 players in two columns instead of running off the bottom.
- Players 5 to 8 spawn a step to the side of the spawn they share with players 1 to 4.

## 1.4.9
Small text (captions, labels, values, pills) is spaced out a little, and headers and descriptions are unchanged.

## 1.4.8
The menu, trainer hud and smash lives panel are solid again, and only the scoreboards held up mid game are see-through.

## 1.4.7
Text edges are sharper in all STRAFTH menus, screens and the hud.

## 1.4.6
The loading screen fades quicker, and the 3 2 1 starts once it has faded, in the aim trainer and multiplayer.

## 1.4.5
The STRAFTH loading screen fades out slowly once you're in, instead of vanishing.

## 1.4.4
Text is crisper.
- Text in menus, scoreboards and the hud is crisp, without the game font's soft outline and shadow.
- The scoreboard has no "player" column label, and more room between the header, the labels and the rows.

## 1.4.3
The scoreboard's "your place" line is gone, and the list starts right under the header.

## 1.4.2
Your scoreboard line says "your place" with the place big ("2nd of 6"), hidden when you're the only player.

## 1.4.1
The scoreboard and menu read clearer.
- The scoreboard has your own line at the top (place and numbers), each player on a bar with the first number bigger, and the mode, map, player count, limit and clock in the header.
- Every menu row is on a darker bar so text reads on any background, the selected tab and row have a mint edge, and small text is brighter.
- The scenario result shows score, accuracy, kills and headshots, each with a small label.
- The trainer hud has labels above the numbers.
- Descriptions and tips are shorter, and none run past their box.

## 1.4.0
Leaderboards and benchmarks come to strafth.com.
- Leaderboards: finished aim trainer runs post under your Steam name, on by default (Settings > General > Share my scores). The scenario page shows where your run placed and opens its board.
- Benchmarks: 18 scenarios in clicking, tracking and switching give one of nine ranks (postman, sewer guy, fencer, chef, pirate, knight, stuntman, racer, aboubi) on your strafth.com profile.
- New scenarios: ar ground plaza, smg frog killa (four leaping bots up close), ar two targets (ground strafes and held slides) and ar bounce house (two leaping, two on the ground).
- Kusma strafes ascended is now kusma ascended, ar air leaps is ar leaptrack, and yangtse 360 switching is kusma 360 switching, with the kusma.
- Scenarios are listed in benchmark order.
- Menus and scoreboards are see-through with a thin edge.
- Smaller fixes.

## 1.3.4
In ar air leaps the AR kick moves your aim itself, the same per shot as in a match, so long sprays don't wobble, letting go doesn't snap, and your aim stays where you pulled it.

## 1.3.3
Trainer accuracy counts every bullet and every shotgun pellet, so 5 of 10 sawed off pellets is 50% (a blast counted as one shot), while scores and hit sounds stay one per blast.

## 1.3.2
In ar air leaps, letting go of the trigger no longer turns the camera back, so your aim stays where you pulled it against the recoil.

## 1.3.1
Bots and scenarios are tweaked.
- Headshots in silenzzio ground strafes do the same damage as body shots, so aim at the body at that range.
- The double sawed off ramp climbs away from you: you stand at the bottom, the bot always above.
- The bot in yangtse close strafes switches sides like a player, with a short step back or forward (a, s, d, then d, w, a), keeping its speed.
- The bot in yangtse mid strafes no longer slows to walk.
- Every bot looks where it's going when it slide jumps (and in air leaps), and at you the rest of the time.
- Air leaps is now ar air leaps: the AR with no spread, its normal recoil, unlimited ammo, and no headshot multiplier in damage or score.

## 1.3.0
Gun game arrives, with nuketown.
- Gun game: a new mode for up to 8 players. Every kill moves you to the next of 32 guns, from the kusma to the golden impetus, and a kill with the golden impetus wins (any hit with it kills). Two assists count as a kill.
- Gun game has normal health and the game's own guns with their reloads, and ammo never runs out. After 15 minutes the furthest along wins.
- Nuketown: a new gun game map with two houses across a street with a bus, a cul-de-sac and a dead end, garages, backyards and two floor houses.
- In gun game the next gun waits ready, so a level up swaps your gun the moment the kill counts.
- The gun game scoreboard shows everyone's gun, the top of the screen shows yours and the next, and the announcer calls the golden impetus as the last frag.

## 1.2.0
Two new modes and an announcer.
- Vamp lg 1v1: a new mode with the lightning gun on a small platform (32 m beam, 88 damage a second, health over 100 wears off), first to 5 to 20.
- Instagib bounce: a new mode where right click fires a rocket that only launches you.
- Announcer: a voice for the big moments in multiplayer, with its own volume.
- New maps: atrium and canyon for instagib (6 in all), and spire, strata, orbit, cascade, scaffold, bastion, drift, clockwork and galleon for smash (12 in all), some with moving parts.
- Smash shows knockback numbers off the players you hit, a detailed scoreboard per gun and gun icons.
- Visuals: jump pad color (hex), hazy and dark cloud skies, marble tiles, and even light in roofed arenas.
- Arenas only draw out to 320 m in a match, and maps and lobbies start smoother, asking again if one doesn't start.
- The recorded leap moves for air leaps are gone.

## 1.1.0
Smash arrives, with 8 player lobbies.
- Smash: a new mode with knockback percent, 5 lives, the kusma, smith, shotgun and rocket launcher on 1 to 4, double jump, free for all or teams.
- Lobbies hold up to 8 players.
- Vamp 1v1 has spectators (the host picks who plays) and 9 events, first to 10 to 30.
- Instagib has a map pick (crossfire, citadel, quarry, bastion) and time and frag limits.
- Matches have spawn protection rings, a kill feed from the host, a winner screen, a lives panel and a faster tab scoreboard.
- Aim trainer bots are capped at real strafing speed with easier movement, double sawed off flat and ramp are new, and moving duel is gone.
- The speedometer, landing shake, fly mode and chat commands are off in STRAFTH, and your Steam status shows STRAFTH.
- Settings are split into pages.

## 1.0.0
First release, with the aim trainer, vamp playground, vamp 1v1 and instagib.
