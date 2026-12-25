# LEGENDARY LOVERS for Lethal Company

If you hear static, put some distance between you and the armor. Stay within **10 meters for 10 seconds** and LL vanishes, leaving a monster that knows exactly where you are.

Hit LL and **lightning strikes you** by default. The strike kills only the attacker, even indoors or in clear weather. LL keeps patrolling.

The host can change `OnHit = Lightning` to `OnHit = Teleport` under `[Retaliation]` in `BepInEx/config/legendarylovers.aurel.cfg`. Teleport sends the attacker 300 meters above the center of the ship with their gear. Normal fall damage applies. LL uses the host's setting when it spawns.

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

Coming within 10 meters fades in static audio and adds a faint static overlay. Both intensify while you stay in range. With neon words enabled, a small white **YOU!** appears near LL on entry and another appears every 0.5 seconds. Each word floats where it appeared, leaving a trail as LL walks. Leaving the radius resets your timer immediately and fades out the words and audio.

After any one player spends 10 continuous seconds in range, LL vanishes in a burst using the game's Gift Box smoke.

When the timer expires, LL summons one pursuer. The host can choose a specific enemy by changing `Summon` under `[Chase]` in `BepInEx/config/legendarylovers.aurel.cfg`. Use the value in the middle column, for example `Summon = Maneater`. The default is `Summon = Random`.

| Pursuer | Config value | Random chance |
| --- | --- | ---: |
| Hoarding Bug (enraged) | `HoardingBug` | 18% |
| Feiopar | `Feiopar` | 15% |
| Masked | `Masked` | 14% |
| Thumper | `Thumper` | 12% |
| Bunker Spider | `BunkerSpider` | 10% |
| Bracken | `Bracken` | 8% |
| Butler | `Butler` | 7% |
| Nutcracker | `Nutcracker` | 6% |
| Maneater (adult) | `Maneater` | 5% |
| Coil-Head | `CoilHead` | 3% |
| Jester | `Jester` | 2% |

Enemies that are harder to kill appear less often. The weights account for health, the danger of getting close and special attacks. They stay the same in solo and multiplayer. If an enemy is unavailable, LL divides the roll among the loaded enemies in the same proportions. Selecting an unavailable enemy falls back to that roll.

The pursuer spawns at the farthest safe indoor navigation point from the player. If the player is outside, the game measures from the main entrance. Three seconds after LL disappears, the Pilot Computer displays the pursuer's distance to the targeted player.

Only the player who triggered LL's disappearance hears the wind cue and loses background music and ambience. Footsteps, enemy cues and voice chat stay audible. The background audio returns when that player's last LL pursuer dies or despawns, or when the round ends.

The enemy hunts only the player who triggered the burst, even without line of sight. Other players can still get hurt on contact or in the line of fire. If the enemy and its target are on opposite sides of the facility entrance, the enemy runs to the main entrance, crosses through it and resumes the chase. It can follow the player back the same way.

The Maneater transforms immediately and finishes growing before it attacks. The Hoarding Bug starts enraged, the Butler draws its knife and the Jester starts popped. Coil-Head still freezes while watched and resumes without its usual cooldown.

If the player who triggered LL dies for any reason, their pursuer finishes any active kill animation and vanishes in the same burst of Gift Box smoke as LL. If they disconnect, it disappears without smoke. Removing LL manually skips the summon. All players should use the same DLL.

## Installation and controls

Install [BepInExPack](https://thunderstore.io/c/lethal-company/p/BepInEx/BepInExPack/), then import the package with your mod manager or copy `LegendaryLovers.dll` into `BepInEx/plugins`. Keep only one copy of the DLL per profile. Everyone in the lobby should install the same version.

Neon words are **off by default**. To enable them for yourself, launch the mod once, close the game and set `ShowNeonWords = true` under `[Visuals]` in `BepInEx/config/legendarylovers.aurel.cfg`. This setting only affects your view.

The host's manual spawn key defaults to `None`. Natural spawns still work. To enable manual placement, set `Toggle key` under `[Preview]` in the same config file to a key such as `F8`. Existing profiles keep their saved key.

1. Host a game and land the ship.
2. Face open ground and press your configured key to place LL manually, even on easy moons. Indoor placements patrol the facility. Outdoor placements use outdoor paths.
3. Press the same key again to remove LL. Manual placement cancels any remaining natural spawn for the day. You can still place LL again.

## Credits and source

- [Legendary Lovers on GitHub](https://github.com/Nayef06/LegendaryLovers) by Nayef06
- Based on [Distractic's MIT-licensed Lethal Company template](https://github.com/Distractic/LethalCompanyTemplate)
- Walk animation adapted with [Adobe Mixamo](https://www.mixamo.com/). The wind and smoke effects come from the installed game.
- AI disclosure — OpenAI Codex helped write the plugin code and documentation.
