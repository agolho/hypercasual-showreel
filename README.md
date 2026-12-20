# Hypercasual Showreel: code highlights

Selected Unity/C# from mobile games I built as the sole developer at On Off Games (2022–2024), from an unreleased top-down hybrid-casual action game where I was lead developer (working title StreetCat, so its folder is `streetcat/`), and from the browser showreel that plays the games back to back.

This repo is for reading. It holds only my own scripts, picked for the ideas in them. The full projects, their art, and every third-party or paid plugin they use (DOTween, Odin, Easy Save, VFX packs and so on) are not here, so the files will not compile on their own.

The game scripts come straight from the original projects. The showreel framework is new: I designed it and built it with Claude Code as a pair programmer, and the architecture and every review decision are mine.

<p align="center">
  <img src="media/showreel.gif" width="240" alt="The showreel: Alphabet Rush, Guitar Hi Rush, Seesaw Idle, Toy Car Run, Medusa and Dragon Action Master played live by bots">
</p>
<p align="center"><a href="media/showreel.mp4">Full 60-second reel (MP4)</a> · <a href="https://agolho.github.io">Play it in the browser</a></p>

---

## 1. From the games

| Game | Technique | Where |
|---|---|---|
| **Guitar Hi Rush** | **Adaptive music.** The song is split into stems (drums, bass, two rhythm, two lead). Your combo picks a "music level", and the stems switch on or off only on the next 8-beat boundary, so the band always changes on the bar. A beat clock publishes beat, half-beat, 8 and 16 events that gameplay and VFX subscribe to. | [`BeatManager.cs`](games/guitar-hi-rush/BeatManager.cs#L130), [quantized switch](games/guitar-hi-rush/BeatManager.cs#L206) |
| **Toy Car Run** | **Shoot-to-upgrade gates.** Bullets raise a gate's bonus up to per-level caps, the gate turns green or red with the sign, punches on every hit, and completed brick gates fill up and launch a craftable brick onto the conveyor. | [`Gate.cs`](games/toy-car-run/Gate.cs#L158) |
| **Medusa Action Master** | **Skill-to-effect table.** Hit effects are looked up from a `Skills → Action` dictionary, so adding a skill is one line; snake-hair strikes cycle through six bone chains with a cooldown. | [`Snakes.cs`](games/medusa-action-master/Snakes.cs#L44) |

## 2. Unreleased hybrid-casual action game (lead developer)

A top-down game where the player clears districts, collects resources and directs helpers against enemy types.

| Technique | Where |
|---|---|
| **Visibility checks that schedule themselves.** Each world object works out the soonest moment the player could possibly reach its view distance (distance left ÷ player speed) and sleeps until then. Far objects are checked rarely and near ones often, without a global per-frame loop. | [`VisibilityBehaviour.cs`](streetcat/world/VisibilityBehaviour.cs#L89) |
| **Logic stays, looks stream.** World objects keep their gameplay state alive, but their cosmetic models are taken from a pool when they become visible and handed back when they don't. | [`OmniObject.cs`](streetcat/world/OmniObject.cs#L42), [`BasePoolObject.cs`](streetcat/world/BasePoolObject.cs) |
| **A task stack for player states.** Zones push a `StateData` (collect, fight, give resources) when the player walks in and remove it on exit; the player always runs the newest task still in the stack and falls back to free roam when it's empty. Overlapping zones resolve themselves. | [`Player.cs` task list](streetcat/player/Player.cs#L290), [`StateData.cs`](streetcat/player/StateData.cs), [`PlayerState.cs`](streetcat/player/PlayerState.cs) |
| **One enemy base, many behaviours.** Detection, chase, return-to-post and animation live in an abstract base; each enemy only overrides how it attacks. The Jumper telegraphs with a ground decal that tracks you for a second, then lands on that spot. | [`BaseEnemyAI.cs`](streetcat/ai/BaseEnemyAI.cs#L167), [`JumperAI.cs`](streetcat/ai/JumperAI.cs), [`BomberAI.cs`](streetcat/ai/BomberAI.cs) |

## 3. The showreel: six games, one seamless reel

`showreel/` is a small framework that loads old games, each written separately on Unity 2021, into one Unity 6 project and plays them back to back in the browser with no loading screens. Every beat is the real game running live, played by a bot.

| Technique | Where |
|---|---|
| **One contract per game.** Each game slice implements four methods: prepare, "is the good moment on screen yet?", play the beat, tear down. The director never knows anything else about a game. | [`IShowcaseGame.cs`](showreel/IShowcaseGame.cs) |
| **Hidden fast-forward.** The next game loads additively behind a frozen frame of the previous one, then runs at 10x time (with bigger physics steps so it stays cheap) until it reports showtime. The reel always cuts in on action, never on a menu. A hitch can't eat the budget, because game time is clamped per frame. | [`ReelDirector.cs` `CutTo`](showreel/ReelDirector.cs#L246), [physics step](showreel/ReelDirector.cs#L270), [hitch clamp](showreel/ReelDirector.cs#L300) |
| **The camera carry.** The last frame of a game is captured as a texture and leaves the screen in one of three moves (rush past, whip, drop) while the next game is already moving underneath. That same frame becomes the game's card in the menu. | [`Freeze`](showreel/ReelDirector.cs#L359), [carry styles](showreel/ReelDirector.cs#L321) |
| **Per-game render pipeline.** Some games shipped on the built-in renderer, others on their own URP asset. The director swaps pipelines between games and restores URP's global settings that the built-in path drops. | [`ApplyPipeline`](showreel/ReelDirector.cs#L110) |
| **Lean mode for the browser.** In WebGL there is no preload: each game's assets are freed before the next loads, so only one game is ever in memory. | [`_lean`](showreel/ReelDirector.cs#L46) |
| **Bots that play like a thumb.** No recorded video. The Seesaw bot steers the flying ragdoll toward the nearest car with the same force the game's joystick applies, with a dead zone so it leans instead of twitching. Old games are driven through small seams (a `Pointer` override, a `BotTap`) instead of rewriting them. | [`SeesawShowcase.cs`](showreel/bots/SeesawShowcase.cs#L103), [`Pointer.cs`](showreel/Pointer.cs), [all bots](showreel/bots) |
| **Data-driven running order.** Each game is a ScriptableObject: scene, pipeline, beat length, level to open on, music bed, title styling. | [`ShowcaseEntry.cs`](showreel/ShowcaseEntry.cs) |

### Build tooling

| Technique | Where |
|---|---|
| **Porting by GUID walk.** A Python tool follows every GUID reference out from a game's root scenes (scenes, prefabs, materials, animators, .meta files) and copies only what is actually reachable, with GUIDs intact so every reference survives. | [`port_game.py`](showreel/build/port_game.py#L30) |
| **Build-time asset diet.** Alphabet Rush ships 30+ level prefabs, but the reel opens three. For WebGL builds only, unused level slots are remapped to kept levels and their assets are parked outside `Resources`, then everything is restored after the build. | [`WebTrim.cs`](showreel/build/WebTrim.cs#L28) |
| **Getting past GitHub's 100 MB limit.** The build's data file is split into 48 MB parts; the page template fetches them in parallel with progress and joins them into a Blob for the Unity loader. | [`DevBuild.SplitData`](showreel/build/DevBuild.cs#L11), [`webgl-template.html`](showreel/build/webgl-template.html#L47) |
| **Unattended smoke tests.** Run any build with `-autoshot <dir>` and it captures timed screenshots with fps and quits, so a port can be checked without anyone at the keyboard. | [`AutoShot.cs`](showreel/AutoShot.cs) |

---

Yusuf Bektas · [agolho.github.io](https://agolho.github.io)
