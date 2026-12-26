**English** · [简体中文](INSTALL.zh-CN.md) · [日本語](INSTALL.ja.md) · [한국어](INSTALL.ko.md)

# MotionBridge · AE → Unity 3D

## Installation and first import

Extract the entire ZIP to a permanent folder. For your first test, use a copy of the AE project and an empty Unity scene. Tested on Windows with After Effects 2024/2025 and Unity 6.3 LTS (6000.3.24f1, uGUI 2.0).

1. **After Effects** — Choose **File → Scripts → Run Script File…** and open `ae/FeshX_MotionBridge.jsx`. Keep the four companion scripts beside it. To dock the panel, put the main script in `Scripts/ScriptUI Panels/` under the AE installation and its companions in a `MotionBridge/` subfolder there. Restart AE and open the panel from **Window**.
2. **Unity** — In Package Manager, choose **+ → Install package from disk…** and select `unity/Packages/com.feshx.motionbridge/package.json`. Keep that folder in place. After compilation, choose **Tools → FeshX MotionBridge → Open Window · 打开窗口**.
3. **Language** — Each panel remembers its own choice of **Auto / 自动**, **简体中文** or **English**. Auto uses the AE scripting locale or the system language reported by Unity. Chinese locales get Simplified Chinese, all others get English. Unity menu entries remain bilingual. Reimport to generate reports in the new language.

## Replay 3D motion · experimental

1. In AE, set a short work area with one 3D layer and one active perspective camera throughout. Use square pixels. Split the export at camera cuts.
2. Refresh the composition, choose a layer range and an existing writable output folder, then click **Sample work area motion (experimental)**.
3. Copy the finished `Motion-*.json` into Unity's `Assets` folder. Drag it from Project to **Motion JSON** in section **01** and click **Create motion hierarchy**.
4. Add a RawImage to each layer's RectTransform and assign a matching texture at the source dimensions. Set the imported camera's culling mask and output target, then enable it. Check that another camera does not draw over it.
5. Enter Play mode. `MotionBridgeSamplePlayer` uses work-area-relative frame numbers. Call `Seek(0)` to inspect the first frame or `Play(0)` to play from there.

The JSON stores evaluated transforms, opacity and camera samples. Supply artwork, nested composition connections and effects separately. Bake complex effects locally in AE when needed. Source expressions and editable easing curves stay in AE.

## Turn a frame into a clickable menu

1. In a Classic 3D composition, move to the handoff frame. Use square pixels, no working color space and one active camera with depth of field off. Select the outer 3D precomps that should become buttons. Disable Collapse Transformations and use Normal blending. Keep masks, track mattes and effects off those outer layers.
2. Click **Export layered handoff · Selected precomps as buttons**. In Unity section **02**, browse to the folder containing `manifest.json` and click **Import**.
3. Place the generated prefab in the scene. Check the camera, EventSystem and hit areas. Bind each Button's **On Click** to the desired action.
4. Preload the menu and reveal it on the player's `Completed` event or at the end of a video. Set hover effects, sounds and destinations in Unity.

## Troubleshooting

- **No output** — Check the active composition, AE script file access and destination permissions. Skip incomplete `.partial` files.
- **Empty hierarchy in Game view** — Bind textures and enable the imported camera. For a menu with artwork included, use the layered handoff.
- **Misalignment** — Match the frame, aspect ratio and camera. Look in `Logs/MotionBridge/` in the Unity project for bundle import reports.

[Project](https://github.com/FeshX/MotionBridge-AE-Unity-3D) · [Report an issue](https://github.com/FeshX/MotionBridge-AE-Unity-3D/issues)
