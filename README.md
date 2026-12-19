# LEGENDARY LOVERS for Lethal Company

If you hear static, put some distance between you and the armor. Stay within **10 meters for 10 seconds** and LL vanishes, leaving a monster that knows exactly where you are.

## The patrol

LL follows a repeating circuit through the facility, opening unlocked doors along the way. It chooses up to six widely spaced checkpoints and retries a blocked path before skipping that stop for one lap. In a narrow layout, LL may double back along the same hallway. Its hitbox matches a standing player, so the upper part of the armor may pass through low doorways.

The host rolls once per day. LL can appear in any indoor enemy spawn window, with at most one natural spawn per day.

| Moon risk | Daily chance |
| --- | ---: |
| C and easier | 0% |
| B | 2% |
| A | 5% |
| S | 10% |
| S+ | 12% |
| S++ and S+++ | 15% |

## The chase

Coming within 10 meters fades in static audio and adds a faint static overlay. Both intensify while you stay in range. Leaving fades the audio out and resets your timer. After any one player spends 10 continuous seconds in range, the mob vanishes in a burst using the game's Gift Box smoke.

When that timer expires, the game randomly picks a Nutcracker, Bracken (Flowerman), Coil-Head, Thumper or Jester. It spawns at the farthest safe indoor navigation point from the player. If the player is outside, the game measures from the main entrance. Three seconds after LL disappears, the Pilot Computer displays the pursuer's distance to the targeted player.

Only the player who triggered LL's disappearance hears the wind cue and loses background music and ambience. Footsteps, enemy cues and voice chat stay audible. The background audio returns when that player's last LL pursuer dies or despawns, or when the round ends.

The enemy tracks the player who triggered the burst even without line of sight. If they are on opposite sides of the facility entrance, the enemy runs to the main entrance, crosses through it and resumes the chase. It can follow the player back the same way.

Jester starts popped. Coil-Head still freezes while watched and resumes without its usual cooldown. The forced chase ends if the target dies or disconnects. Removing LL with **F8** skips the spawn. All players should use the same DLL.

## Installation and controls

Install [BepInExPack](https://thunderstore.io/c/lethal-company/p/BepInEx/BepInExPack/), then import the package with your mod manager or copy `LegendaryLovers.dll` into `BepInEx/plugins`. Keep only one copy of the DLL per profile. Everyone in the lobby should install the same version.

The host can also place LL manually.

1. Host a game and land the ship.
2. Face open ground and press **F8** to place LL manually, even on easy moons. Indoor placements patrol the facility. Outdoor placements use outdoor paths.
3. Press **F8** again to remove LL. Manual placement cancels any remaining natural spawn for the day. You can still use F8 again. The key can be changed in the BepInEx config under Preview.

## Credits and source

- [Legendary Lovers on GitHub](https://github.com/Nayef06/LegendaryLovers) by Nayef06
- Based on [Distractic's MIT-licensed Lethal Company template](https://github.com/Distractic/LethalCompanyTemplate)
- Walk animation adapted with [Adobe Mixamo](https://www.mixamo.com/). The wind and smoke effects come from the installed game.
- AI disclosure — OpenAI Codex helped write the plugin code and documentation.
