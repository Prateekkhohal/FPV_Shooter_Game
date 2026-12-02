# FPV_Shooter_Game

## ▶ Play in your browser
**[prateekkhohal.github.io/FPV_Shooter_Game](https://prateekkhohal.github.io/FPV_Shooter_Game/)** (no install, desktop browser)

A wave-based arena **FPS** rebuilt in **Unity 6** and exported to **WebGL**.
- **WASD** move, **Shift** sprint, **Space** jump, **mouse** aim
- **Click / hold** to fire, **R** to reload (12-round magazine). Survive waves of hovering drones that chase, strafe and shoot back.

How it is built: CharacterController movement with gravity and jumping, Physics.Raycast hitscan with spread, recoil, muzzle flash and tracers, and drones that only fire with line of sight (Physics.Linecast). The web project is in [`Unity6-WebGL/`](Unity6-WebGL/), and the WebGL build is served from [`docs/`](docs/). Rebuild with **Build → WebGL** in the editor, or headless:
```
Unity -batchmode -quit -projectPath Unity6-WebGL -buildTarget WebGL -executeMethod WebGLBuilder.Build -outDir ../docs
```
The original Unity project is at the repo root.

First Person Shooting Game Development Using Unity Engine
