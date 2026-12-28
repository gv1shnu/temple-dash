# Temple Dash

![Unity](https://img.shields.io/badge/unity-6-222222)
![C#](https://img.shields.io/badge/C%23-scripts-68217A)
![Rendering](https://img.shields.io/badge/rendering-URP-0B7285)
![Web](https://img.shields.io/badge/web-WebGL-990000)

An endless 3D runner in the spirit of Temple Run, built in Unity 6 (URP). Run along a temple path over a misty jungle chasm, switch lanes, jump logs and gaps, slide under archways, grab coins and power-ups, and stay ahead of the rolling boulder.

**[Play in your browser](https://www.vishnugandarapu.in/temple-dash/)** - free, nothing to install, on a computer or a phone.

![Start screen](Docs/screenshots/menu.jpg)

## Screenshots

| Running through walls and coins | Sliding under an archway |
| --- | --- |
| ![Gameplay](Docs/screenshots/gameplay.jpg) | ![Slide](Docs/screenshots/slide.jpg) |

| Jumping a gap with a shield | Slide archways and log hurdles |
| --- | --- |
| ![Gap and shield](Docs/screenshots/gap-and-shield.jpg) | ![Archways](Docs/screenshots/archways.jpg) |

| Pause | Settings |
| --- | --- |
| ![Pause](Docs/screenshots/pause.jpg) | ![Settings](Docs/screenshots/settings.jpg) |

| Game over | Power-ups and the F1 tuning menu |
| --- | --- |
| ![Game over](Docs/screenshots/game-over.jpg) | ![Power-ups and tuning menu](Docs/screenshots/powerups-and-tuning.jpg) |

## Controls

| Action | Keyboard | Touch |
| --- | --- | --- |
| Change lane | A / D or ← / → | Swipe left / right |
| Jump | Space, W or ↑ | Swipe up |
| Slide (fast-fall in the air) | S or ↓ | Swipe down |
| Pause | Esc or P | Pause button |
| Tuning menu | F1 | — |

## Features

- **Movement:** three lanes, speed that ramps up over the run, jump buffering and coyote time, slide, and fast-fall.
- **Obstacles:** amber log hurdles (jump), red stone walls (change lane), teal archways (slide), and gaps in the floor (jump).
- **Patterns:** 26 hand-authored obstacle patterns, randomly mirrored. Harder patterns unlock at 150, 400 and 800 m, and spacing tightens with speed.
- **Pickups:** coins in trails and arcs, plus Magnet, Shield (absorbs one hit) and x2 coin power-ups.
- **The boulder:** a chaser that lunges in when your shield breaks and catches you when you die.
- **Game feel:** hit-stop and trauma-based screen shake, squash and stretch, dust and landing puffs, and a field of view that widens with speed.
- **Look:** fog, a warm sun with soft shadows, and URP post-processing (bloom, vignette, grading).
- **Audio:** every sound effect and the music loop are synthesised in code, so there are no audio files.
- **UI:** start screen, 3-2-1 countdown, HUD, pause, settings (music, sound, camera shake) and game over, all laid out inside the device safe area.
- **Saves:** best distance and total coins persist between sessions.
- **Performance:** pooled obstacles and pickups, and a floating-origin reset so long runs don't jitter.
- **Mobile:** 60 fps target, portrait lock, and vibration on hits.

Everything is built from primitives and code. The only imported asset is the robot character.

## Getting started

1. Open the project in **Unity 6000.5.4f1** or newer.
2. Open `Assets/Scenes/SampleScene.unity` and press Play.

To set it up in a fresh scene, use **Tools → Runner → Build Runner Scene**, then **Tools → Runner → Add Robot Character**.

## Web build

A push to `main` builds the web version with GitHub Actions and publishes it to GitHub Pages. The one-time setup is described at the top of `.github/workflows/deploy-web.yml`. To build it yourself, choose **File → Build Profiles → Web**; the page around the game is in `Assets/WebGLTemplates/TempleDash`.

## Project layout

```
Assets/Runner/
  Scripts/      Gameplay, track generation, UI, audio, effects
  Editor/       Scene builder, character setup, mobile settings, test tools
  Characters/   Robot model (CC0) and its animator
Docs/screenshots/
```

## Testing tools

**Tools → Runner → Testing** (in Play mode) has commands to start, pause or kill a run, grant power-ups, skip ahead 250 m, toggle invincibility, and turn on an autopilot bot that plays the game and logs its progress to the Console.

## Credits

The robot character is "Robot Expressive" by Tomás Laulhé (Quaternius), modified by Don McCurdy, released under CC0. It comes from the three.js examples and was converted to FBX.
