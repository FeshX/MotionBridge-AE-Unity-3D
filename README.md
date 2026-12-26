**English** · [简体中文](README.zh-CN.md) · [日本語](README.ja.md) · [한국어](README.ko.md)

# MotionBridge · AE → Unity 3D

**Bring 3D layers and camera motion from After Effects into Unity, then let players click the menu you animated.**

**[Download both plugins v0.2.0](https://github.com/FeshX/MotionBridge-AE-Unity-3D/releases/download/v0.2.0/MotionBridge-AE-Unity-3D-v0.2.0.zip)** · [Install and import](INSTALL.md) · [Unity UPM](unity/Packages/com.feshx.motionbridge/) · [AE JSX](ae/)

| AE and Unity on the same frame | Interactive buttons in Unity |
| :---: | :---: |
| ![Moving divider with AE on the left and Unity on the right](docs/media/wipe.gif) | ![Clicking two buttons, visiting their scenes and returning to the menu](docs/media/click.gif) |

## Choose what to bring into Unity

| Goal | After Effects | Unity |
| --- | --- | --- |
| **Replay a shot in 3D (experimental)** | Sample layer transforms, anchor points, opacity and camera zoom across the work area. | Import the motion JSON, bind artwork and enable the camera. Play or seek with `MotionBridgeSamplePlayer`. |
| **Make a frame interactive** | Park on a frame and select the 3D precomps that should become buttons. Export a layered handoff. | Import the folder containing `manifest.json` to create a uGUI prefab with individual buttons. Bind their click events. |

Use either workflow on its own or preload the menu and reveal it when the animation ends. If you already have an intro video, you only need the layered handoff. Motion JSON holds evaluated samples. Artwork, nested compositions and effects need separate setup. Original easing curves and expression code stay in AE. Use one perspective camera per shot and split the export at cuts.

## Panel languages

Both panels start in **Auto / 自动**. Chinese locales use Simplified Chinese. Other locales use English. AE reads its scripting locale and Unity reads the system language. Choose **English** or **简体中文** in either panel to override it. Each app remembers its own choice. Layer names and artwork stay as authored.

<details>
<summary>View both panels in English and Simplified Chinese</summary>

| After Effects | Unity |
| :---: | :---: |
| ![MotionBridge AE (en)](docs/media/ae-panel-en.jpg) | ![MotionBridge Unity (en)](docs/media/unity-panel-en.jpg) |
| [AE · 简体中文](docs/media/ae-panel-zh.jpg) | [Unity · 简体中文](docs/media/unity-panel-zh.jpg) |

</details>

## Example · From AE views to a Unity scene

These captures come from a personal game project, 《代神行窃》. The download contains the AE export panel, Unity editor and runtime package, and installation guides. The game and its art are separate.

**After Effects**　The custom view on the left shows the spacing between layers. The active camera on the right shows the composition.

![After Effects · The custom view on the left shows the spacing between layers. The active camera on the right shows the composition.](docs/media/after-effects.png)

**Unity**　The Scene view hides the background so you can see the gap between the character and the UI planes. Game shows the camera output below. Expand the hierarchy on the right to select individual buttons.

[![Unity · Scene / Game / Hierarchy / Inspector](docs/media/unity-editor.jpg)](docs/media/unity-editor.jpg)

[Full Unity frame](docs/media/unity-game.png) · [Side-by-side video](comparisons/score-menu/Compare.mp4) · [Frame data and offline comparison](comparisons/score-menu/)

### How close is this shot?

Frames 749–1199 at 1920 × 1080 and 60 fps. The GIF shows an excerpt. The measurements use all **451 pairs of PNG frames**.

| Measurement | Mean | P99 |
| --- | ---: | ---: |
| [Projected corner error · 15 planes, 27,060 corners](comparisons/score-menu/geometry.json) | 0.000318 px | 0.000610 px |
| [Absolute difference per RGB channel](comparisons/score-menu/pixels.json) | 0.466 / 255 | 8 / 255 |

Corner error measures position only. This shot also uses masks, text and local wipe textures rendered in AE, with lens blur and displacement approximated in Unity. These measurements apply to this shot alone.

---

Tested on Windows with After Effects 2024/2025 and Unity 6.3 LTS. Unity package ID `com.feshx.motionbridge`.

[Development notes (Chinese)](docs/development.md) · [Sample bundles](fixtures/) · [Report an issue](https://github.com/FeshX/MotionBridge-AE-Unity-3D/issues)
