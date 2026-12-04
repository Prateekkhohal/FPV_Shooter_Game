# FPV_Shooter_Game

## ▶ Play in your browser
**[prateekkhohal.github.io/FPV_Shooter_Game](https://prateekkhohal.github.io/FPV_Shooter_Game/)** (no install, desktop browser)

**FPS Shooter**: a wave-based arena shooter built in **Unity 6** and exported to **WebGL**.

**Controls**
- **Keyboard:** WASD move, Shift sprint, Space jump, R reload, P / Esc pause, M mute
- **Mouse:** aim, hold left click to fire
- **Touch:** left stick move, drag the right side to aim, FIRE, JUMP, RELOAD, II (pause) and SND (mute) buttons

**Features**
- Hitscan rifle with crosshair bloom, recoil, sway, tracers, hit ticks and kill feedback
- Three enemy types (chasers, ranged drones, heavy tanks), each with a readable attack telegraph
- Waves with a short break between them, health drops, score and best-score tracking
- Threat-orange art direction on cold steel, with Sketchfab models tinted to the palette
- Procedural sound effects and synth bed; hit-stop, screen shake and a slow-motion death
- Title with controls, HUD with magazine and health bar, pause and death screens

How it is built: CharacterController movement with gravity and jumping, Physics.Raycast hitscan with spread, Physics.Linecast line of sight for enemy fire, a seeded arena layout, and models loaded through glTFast.

Credits: 3D models from Sketchfab under CC BY / CC0, see [CREDITS.md](Unity6-WebGL/CREDITS.md).

The web project is in [`Unity6-WebGL/`](Unity6-WebGL/), and the WebGL build is served from [`docs/`](docs/). Rebuild with **Build → WebGL** in the editor, or headless:
```
Unity -batchmode -quit -projectPath Unity6-WebGL -buildTarget WebGL -executeMethod WebGLBuilder.Build -outDir ../docs
```

First Person Shooting Game Development Using Unity Engine
