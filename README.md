# Last Signal

> A single-player survival adventure on an abandoned tropical island off the coast of Sri Lanka.
> Find the parts, bring the old radio back to life, and send the signal before the night takes you.

**Last Signal** is Team OverClocked's entry for the **GAMORA Gaming Buildathon 2026**, organised by SESA and the IEEE Student Branch of the University of Kelaniya.

---

## The story

A storm leaves you washed up on a small island. The fishing camp here has been empty for a long time, but whoever lived in it, a fisherman named Sunil, left his radio, his notes and a few memories behind. Follow what he left, repair the radio, power it up and get a rescue signal out.

When the sun goes down, the island changes. Stay near the light.

## Gameplay

The game follows the buildathon's Game Flow, from the main menu and intro through to the rescue ending.

1. **Arrive.** Learn the controls on the beach.
2. **Explore.** Cover about 900 m of jungle, shoreline, reef and hills.
3. **Survive.** Keep your water and stamina up with king coconuts and the rain drum, and cross the bridge over the ravine.
4. **Collect and solve.** Find the radio parts, crack the padlock, fuel and start the generator, and dive for a part lost at sea.
5. **Restore communication.** Run power to the radio and raise the rusted aerial on the hilltop at night.
6. **Transmit.** Tune the radio, send the signal and wait for rescue.

### Features

- An open island with dense jungle, a reef you can dive on, and a full day and night cycle
- Survival meters for water and stamina
- A night-time threat that hunts players who leave the light. Crouch, carry a torch and stay close to the fire.
- Puzzles: a padlock, the generator and radio tuning
- Story told through journal pages and "echo" memories of Sunil
- Realistic ocean with Gerstner waves, planar reflections, depth absorption, underwater fog and bioluminescent plankton
- Every sound is synthesised in code while the game runs. There are no audio files.
- Sri Lankan touches throughout: coconut palms, king coconuts, a local fisherman's camp and a Sri Lankan castaway
- Settings, pause, credits and a success screen with Restart and Main Menu

## Controls

| Action | Key |
| --- | --- |
| Look | Mouse |
| Move | W A S D |
| Sprint (uses stamina) | Shift |
| Jump | Space |
| Crouch | C |
| Interact / pick up | E |
| Swim up / dive | Space / C |
| Pause and settings | Esc |

## Playing the game

Ready-to-play builds are on the [Releases](../../releases) page, or you can build the game yourself (see below).

- **macOS:** unzip `LastSignal-macOS.zip` and open `Last Signal.app`. If macOS blocks it, right-click the app and choose **Open**.
- - **Windows (64-bit):** unzip `LastSignal-Windows.zip` and run `Last Signal.exe`.

The first few seconds after launch can be slow while shaders compile.

## Building from source

### Requirements

- **Unity 6000.6.11f1** (Unity 6) with the Universal Render Pipeline
- The **Windows Build Support (Mono)** module if you want a Windows build

### Steps

1. Clone the repository:

   ```bash
   git clone https://github.com/GAMORA-Overclocked/Last-Signal.git
   ```

2. Open the folder in Unity Hub using editor version 6000.6.11f1. The first import takes a while.
3. Open `Assets/Scenes/Level_01.unity` and press Play, or build with:
   - **Tools → Last Signal → Build macOS (Universal)**
   - **Tools → Last Signal → Build Windows (64-bit)**

   Builds are written to `Builds/`.

## Project structure

```
Assets/
├── Scenes/Level_01.unity     The game: island, menus and quest
├── Scripts/
│   ├── Quest/                Quest stages, interactables, radio, generator, mast
│   ├── UI/                   Title, pause, settings, credits, puzzle screens, HUD
│   ├── Water/                Ocean waves, surface, reflections, plankton glow
│   ├── Audio/                Runtime sound synthesis and player audio
│   └── *.cs                  Player controller, camera, survival, time of day, underwater effects
├── Editor/                   "Tools → Last Signal" setup tools that build and dress the level
├── Environment/              GAMORA official asset pack and environment objects
└── Character/                The castaway model and animations
```

Most of the level was built by the editor tools under **Tools → Last Signal**, such as Grow Jungle, Build Bridge Crossing, Raise Radio Mast and Polish Graphics, so the scene can be rebuilt one step at a time.

## Credits

**Team OverClocked:** Dulnith Liyanage · Suneth Vidurasa · Thenul Sahansa

| | |
| --- | --- |
| GAMORA official asset pack | Military radio set, wooden crate, power cable, bridge, coconut palm |
| Free Island Collection | Terrain and ground textures |
| [Poly Haven](https://polyhaven.com) (CC0) | Rocks, driftwood, roots, ferns, plants, shell, army crate, jerry can, generator, barrel, lantern, pier |
| Broadleaf trees | A third-party low-poly tree pack |
| [MakeHuman / MPFB](http://www.makehumancommunity.org) (CC0) | The castaway, built in Blender |
| [Mixamo](https://www.mixamo.com) | Sunil's echoes and movement animations |
| Barlow Condensed | The Barlow Project Authors, SIL Open Font License 1.1 |

Built with Unity 6 (URP) and Blender. Code written with help from Claude (Anthropic).

Third-party assets keep their own licences.
