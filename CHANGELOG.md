# Changelog

## 0.8.0

- New profiles default to `OnHit = Lightning` and keep manual spawning disabled with `Toggle key = None`. Existing profiles keep their saved settings.

## 0.7.3

- Hitting LL now sends the attacker 300 meters above the ship by default.
- Hosts can set `OnHit = Lightning` under `[Retaliation]` to electrocute only the attacker, even indoors or in clear weather.

## 0.7.2

- Hitting LL teleports the attacker 1,000 meters above the center of the ship. LL keeps patrolling.

## 0.7.1

- An LL Butler's theme stops when it dies or despawns, unless another Butler is still using the music.

## 0.7.0

- LL can now send an adult Maneater, Butler, Masked, enraged Hoarding Bug, Bunker Spider or Feiopar. The Nutcracker and four other existing pursuers remain in the pool.
- Hosts can set `Summon` under `[Chase]` to choose any of the 11 pursuers. The default `Random` favors easier kills.
- Pursuers keep animating out of sight and can finish a kill before disappearing.
- Pursuers use their previous landing spot to return through the main entrance, avoiding paths to the floor below raised doors.

## 0.6.8

- The manual spawn key defaults to `None` on new profiles. Existing key bindings are preserved and remain editable under `[Preview]`.

## 0.6.7

- Each neon **YOU!** floats where it appeared, leaving a trail as LL moves through the facility.

## 0.6.6

- Neon **YOU!** signs are off by default. Enable `ShowNeonWords` under `[Visuals]` to see one every 0.5 seconds while in range.

## 0.6.5

- Smaller neon **YOU!** signs appear in random spots around LL, one per second throughout the countdown.

## 0.6.4

- Four white neon **YOU!** signs light up around LL over each player's 10-second countdown and fade out when they leave the radius.

## 0.6.3

- LL now summons a Thumper 40% of the time, Bracken 25%, Coil-Head 20%, Nutcracker 10% and Jester 5%.

## 0.6.2

- LL's summon vanishes in Gift Box smoke when the player who triggered LL dies from any cause. It disappears quietly if they disconnect.
- Summons stay focused on that player. Teammates can still get hurt on contact or in the line of fire.

## 0.6.1

- Updated the Thunderstore description. Gameplay is unchanged.

## 0.6.0

- LL walks a repeating circuit of distant facility checkpoints. It retries blocked paths before skipping a checkpoint for one lap.
- Moved gameplay, F8 placement and the HUD off the BepInEx plugin object.
- Play the wind cue from the installed game without bundling a copy of the audio.

## 0.5.2

- Limit the wind cue and background audio mute to the player who triggered LL. Keep voice chat and gameplay sound effects audible throughout the chase.

## 0.5.1

- Reduced LL's proximity radius from 15 to 10 meters.

## 0.5.0

- Added rare daily facility spawns based on moon risk, with one natural spawn at most. F8 still works on every moon.
- LL patrols between navigation points, opens unlocked doors and retries blocked routes. Its collision capsule matches a standing player while its model retains the original scale.

## 0.4.7

- Mute all game audio except the disappearance wind while any LL pursuer is alive.
- Removed the F9 Jester-only toggle and restored random selection from all five enemies.

## 0.4.6

- Play v50ShipWind.ogg once on a proximity timeout and silence music while any LL-spawned monster is alive.

## 0.4.5

- Fixed LL's Jester chasing with its box closed, including when its animator wakes up after spawning out of sight.

## 0.4.4

- Capitalized the spelled-out distance in the Pilot Computer announcement.
- Enabled Jester-only pursuers by default. Hosts can press F9 to toggle random selection back on.

## 0.4.3

- Favor the farthest safe facility spawn from the target, or from the main entrance when the target is outside.
- Announce the pursuer's current distance three seconds after LL disappears.

## 0.4.2

- The Pilot Computer tells the targeted player how far away their pursuer spawned, with the distance spelled out.

## 0.4.1

- Check physical floor height and clearance at pursuer spawns and entrance arrivals. Recover nearby if the enemy cannot start moving.

## 0.4.0

- Added a random facility enemy that hunts the player who triggered the proximity timeout and follows them through the main entrance in either direction.

## 0.3.1

- Increased the proximity radius to 15 meters and added smooth audio fades on entry and exit.
- Enlarged the Gift Box smoke and made the burst emit explicitly.

## 0.3.0

- Added a local static overlay and audio that build over 10 seconds of continuous proximity.
- When a player reaches the threshold, the mob disappears with the stock Gift Box poof.

## 0.2.0

- Renamed the mob to LEGENDARY LOVERS and set its scale to 2.25×.
- Added the Walk.fbx loop and straight-line movement from the placement direction.
- The mob stops at walls and drops.

## 0.1.0

- Added Aurel as a stationary mob with a host placement toggle.
- Embedded the approved five-color model in the plugin.
