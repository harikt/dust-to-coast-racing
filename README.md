# Dust to Coast Racing
A car racing game for Android, made with Unity: two circuits (2.5 km through the desert and along the sea, 3.6 km through a green valley), 5 rivals, 3 difficulty levels, car damage and touch controls.
It holds 30 fps on a Samsung Galaxy M21.

**[Get it on Google Play](https://play.google.com/store/apps/details?id=com.tanvish.carracing)**: free, works offline, no ads.

![Racing side by side with a rival in the green valley](docs/race.png)

| | |
|---|---|
| ![The Coast: a desert road by the sea](Assets/Game/Art/track_0.jpg) | ![The Pass: a green valley and river](Assets/Game/Art/track_1.jpg) |
| The Coast, 2.5 km | The Pass, 3.6 km |

![The menu, with a picture of the chosen track](docs/menu.png)

## Build
1. Install Unity 6000.7.1f1 with Android Build Support, SDK & NDK Tools and OpenJDK.
2. Open this folder and the scene `Assets/Game/Desert.unity`. Press Play to drive in the editor.

Short commands for macOS (they need `pnpm`, and the project must be closed in Unity):

| Command | What it does |
|---|---|
| `pnpm apk` | Builds the test version, `Builds/CarRacing.apk` |
| `pnpm apk:install` | Builds it and installs it on the phone connected by USB. Add `last` to install the last build again |

**Game > Build desert scene** rebuilds the scene and everything in `Assets/Game/Generated`.
`Tools/make_sounds.py` remakes the sounds (needs numpy, scipy and ffmpeg). `Tools/make_signs.py` draws the road signs.

## Controls
Touch buttons, tilt steering (left half of the screen brakes, right half is the gas), arrow keys or WASD, or a gamepad. Holding the brake after the car has stopped reverses.

## How to help
Improvements are welcome.
- **Found a problem?** Open an [issue](../../issues). Say which phone you have, what you did and what happened.
- **Want to change something?** For a bigger change, open an issue first so we can agree on it. Then make a branch and send a pull request with a short note on how you tested it.
- **Please test on a phone.** The game has to stay near 30 fps on a Galaxy M21.
- **New pictures, models or sounds** need a licence that allows sharing. Add them to the credits below and to `Assets/Game/CREDITS.txt`.

Ideas: more cars to drive, better sounds.

By sending a change, you agree that it is shared under the MIT licence.

## Licence
The code is under the MIT licence, see `LICENSE`. The assets are not: they keep their own licences, below.
Files in `Assets/Settings` and `Assets/Scenes` come from Unity's project template.

## Asset credits
- **Car** (`car.glb` and the car meshes and materials in `Generated`): "Car Concept" by Eric Chadwick, Darmstadt Graphics Group GmbH, 2024, from the
  [Khronos glTF Sample Assets](https://github.com/KhronosGroup/glTF-Sample-Assets/tree/main/Models/CarConcept).
  Licence: [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/).
  Changed: Khronos and 3D Commerce logos, interior and plate removed, repainted, simplified; rear wing, lights, vents, exhausts and fins added.
- **Engine sound** (`Tools/source/v10.opus` and the engine clips in `Art/Audio`): "BMW M5 V10 Exhaust Sound" by asTUBE (YouTube), via Wikimedia Commons.
  Licence: [CC BY 3.0](https://creativecommons.org/licenses/by/3.0/). Changed: short loops, pitch and volume evened out.
- **Sky, ground, road, rocks and trees**: [Poly Haven](https://polyhaven.com), [CC0](https://creativecommons.org/publicdomain/zero/1.0/).
- **App icon** (`Assets/Game/Art/Icon`): made with Google Gemini (AI).

The name "Dust to Coast Racing" and the app icon are not covered by the MIT licence. Please use your own name and icon if you publish a changed version.

This game is not connected with or endorsed by the authors above, Khronos or any car maker.
