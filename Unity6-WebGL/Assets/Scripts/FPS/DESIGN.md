# FPS Shooter: design notes

## Pillars
1. **Threat is orange.** Everything hostile uses the accent colour; the world is cold steel. The player can read danger at a glance.
2. **Every shot talks back.** Hitscan rifle with crosshair spread, recoil, sway, muzzle light, shell-less tracer, hit ticks, kill X, enemy flash and burst.
3. **Readable pressure.** Three enemy archetypes with distinct silhouettes and distinct threats (rams, shoots, telegraphed heavy shot). Damage is always telegraphed.
4. **Short loop, quick retry.** Waves with a short break, a score and a best score in PlayerPrefs, and a one-click restart.

## Core loop
Start (click) -> 3 s break -> wave spawns in a staggered queue -> clear every enemy -> 4.5 s break, +15 HP, +50 x wave score, health drop -> next wave. Death shows score, best and NEW BEST, then one click restarts.

## What was weak in the prototype
- One enemy type (drone) that only shoots; no reason to move other than to dodge.
- Endless spawns with no break, no progression, no score, no best score, no pause.
- Full-screen red rectangle for damage; a dot crosshair that never changed; hit feedback was a colour flip.
- No pickups, so health only went down.
- Tracers created and destroyed a GameObject per shot; Invoke-based timers; OverlapSphere array allocation per call.
- Title screen was plain text; controls were a text wall.
- Hit-stop, screen shake, FOV and camera feel were missing.

## Changes made (by role)
- **Game designer:** three enemy types (chaser, ranged, tank); wave table; score (chaser 10, ranged 20, tank 40, wave clear 50 x wave); health drops from kills (chaser 12%, ranged 18%, tank always) and after each wave; best score in PlayerPrefs (`fps_best`); pause on P / Esc / touch button; lost pointer lock auto-pauses.
- **Level designer:** 80 x 80 arena with steel perimeter, two interior walls, 26 randomly placed crates (seeded so the layout is the same each load). Wave table:

| Wave | Chasers | Drones | Tanks |
|---|---|---|---|
| 1 | 3 | 0 | 0 |
| 2 | 4 | 1 | 0 |
| 3 | 5 | 2 | 1 |
| 4 | 6 | 3 | 1 |
| 5 | 7 | 4 | 2 |
| 6+ | 2+w | up to 6 | up to 3 |

  Enemies spawn one every 0.45 s, at least 16 m from the player and never inside cover. Enemy speed scales +3% per wave up to wave 10. First 20 s show control hints, which fade out; the first shot ends them early.
- **Graphic / tech artist:** palette below. Sketchfab models (CREDITS.md) replace the primitives: robot chaser, flying drone, heavy walker mech, sci-fi crates for cover, and a laser blaster viewmodel. Every model is loaded through glTFast from `Resources/Models` and tinted to the palette (one solid material per colour); if a model is missing the procedural primitives are used. Enemy threat colour stays orange: chaser body is orange, the drone and tank are steel with orange glowing cores. Procedural fallback meshes: cone spike, drone sphere with eye, armoured tank block. Enemy spawn-in scale with ease-out-back and a ground ring. Shard bursts and expanding rings from pooled objects. Pooled tracers with fade. Warm muzzle light. Accent strips on wall tops. Fog to the void colour. Vignette is a generated radial texture, not a rectangle.
- **UI/UX:** title with name, accent rule, enemy legend, controls, "click / tap to start" with pulse; HUD (score, best, kills, wave, enemies left, HP bar, 12-pip magazine, reloading state); wave banners; break countdown; pickup message; death screen with score, best and NEW BEST; pause screen; all overlays fade. Touch buttons added for pause and mute.
- **Audio:** fully procedural SFX (shot, hit, kill, hurt, reload, empty click, pickup, enemy shot, tank shot, jump, wave start, death, UI blip, spawn) and an 8 s synth bed (triangle bass, kick, hats, pad), started on the first click. M or the SND button toggles mute (saved).
- **QA:** see QA.md.

## Feel
- Movement: velocity eases toward input (fast on ground, slow in air).
- Crosshair spread: base + movement + shot bloom, smoothed; the tick gap shows it.
- Recoil: gun kick and head kick, decaying. Sway from mouse movement. Head bob while walking, larger while sprinting.
- Hit-stop: 0.06 s real time at 12% speed on a kill; 0.05 s at 5% for a tank. Death: 0.45 s at 15%.
- Screen shake: decaying offset on hits, kills and damage.

## Palette (hex)
| Role | Hex |
|---|---|
| Void / fog / clear colour | 0a0d13 |
| Floor | 161c26 |
| Floor grid | 232c3a |
| Steel (walls, drone ring) | 2b3445 |
| Steel light (drone body, shards) | 4a5569 |
| Crate (tank body) | 3a4456 |
| Gun | 1d232e |
| Accent, threat and hot highlights | ff5a1f |
| Hot (muzzle, tracer, core glow) | ffd7a8 |
| Ice (health, HUD text) | e4eefa |

## Out of scope
No URP post-processing. Models are limited to the five CC BY pieces in CREDITS.md.
