# Changelog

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
