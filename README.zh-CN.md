[English](README.md) · **简体中文** · [日本語](README.ja.md) · [한국어](README.ko.md)

# MotionBridge · AE → Unity 3D

**把 After Effects 里的 3D 图层和相机运动带进 Unity，让入场动画接上可点击的 UI。**

**[下载双端插件 v0.2.0](https://github.com/FeshX/MotionBridge-AE-Unity-3D/releases/download/v0.2.0/MotionBridge-AE-Unity-3D-v0.2.0.zip)** · [安装与首次导入](INSTALL.zh-CN.md) · [Unity UPM](unity/Packages/com.feshx.motionbridge/) · [AE JSX](ae/)

| AE 与 Unity 同帧对照 | Unity 接管按钮交互 |
| :---: | :---: |
| ![移动分隔线，左侧是 AE 原图，右侧是 Unity 渲染](docs/media/wipe.gif) | ![点击终端和任务，进入对应场景后返回菜单](docs/media/click.gif) |

## 两条导入路径

| 目标 | After Effects | Unity |
| --- | --- | --- |
| **回放一段 3D 运动（实验）** | 选定工作区，逐帧采样图层变换、锚点、透明度和相机 Zoom。 | 导入运动 JSON，绑定贴图并启用相机。用 `MotionBridgeSamplePlayer` 播放或定位到指定帧。 |
| **把某一帧变成可操作的菜单** | 停在目标帧，选中要做成按钮的 3D 预合成，导出分层交接帧。 | 导入含 `manifest.json` 的目录，生成带独立按钮的 uGUI Prefab，绑定点击事件。 |

两条路径可以单独使用，也可以在运动结束时切换到预加载的菜单。已有开场视频时，只需做分层交接。运动 JSON 保存逐帧计算结果，素材、嵌套合成和效果需要单独配置。原始缓动曲线和表达式源码留在 AE。3D 片段需要一台贯穿工作区的透视相机，切镜时请分段导出。

## 面板语言

两端默认 **Auto / 自动**。AE 读取脚本环境语言，Unity 读取系统语言。中文环境显示简体中文，其他环境显示英文。可以手动选择 **简体中文** 或 **English**，两端各自记住选择。图层名和素材文字保持原样。

<details>
<summary>查看 AE 与 Unity 的中英文面板截图</summary>

| After Effects | Unity |
| :---: | :---: |
| ![MotionBridge AE (zh)](docs/media/ae-panel-zh.jpg) | ![MotionBridge Unity (zh)](docs/media/unity-panel-zh.jpg) |
| [AE · English](docs/media/ae-panel-en.jpg) | [Unity · English](docs/media/unity-panel-en.jpg) |

</details>

## 实例 · 从 AE 双视图到 Unity 场景

以下画面来自个人小游戏《代神行窃》。下载包包含 AE 导出面板、Unity 编辑器与运行时包以及安装说明。游戏工程和美术资源独立于插件。

**After Effects**　左侧自定义视图展示图层的空间关系，右侧是活动摄像机画面。

![After Effects · 左侧自定义视图展示图层的空间关系，右侧是活动摄像机画面。](docs/media/after-effects.png)

**Unity**　左上 Scene 视图隐藏背景，便于观察人物和 UI 平面的距离。左下 Game 视图显示相机合成结果。展开右侧 UI 层级，可以单独选中编队、干员、任务和基建等节点。

[![Unity · Scene / Game / Hierarchy / Inspector](docs/media/unity-editor.jpg)](docs/media/unity-editor.jpg)

[查看 Unity 运行时原图](docs/media/unity-game.png) · [查看并排视频](comparisons/score-menu/Compare.mp4) · [逐帧数据与离线对照包](comparisons/score-menu/)

### 还原精度

这段测试覆盖第 749 至 1199 帧，分辨率 1920 × 1080，帧率 60 fps。动图节选了入场和静止画面，测量使用完整的 **451 对 PNG 原图**。

| 测量项 | 平均值 | P99 |
| --- | ---: | ---: |
| [15 个 3D 平面，共 27,060 个角点的投影误差](comparisons/score-menu/geometry.json) | 0.000318 px | 0.000610 px |
| [RGB 单通道绝对差](comparisons/score-menu/pixels.json) | 0.466 / 255 | 8 / 255 |

角点误差只衡量位置。这个案例另用了 AE 导出的遮罩、文字和局部擦除贴图，镜头模糊与位移在 Unity 中近似实现。表中结果仅适用于这个片段。

---

测试环境为 Windows、After Effects 2024／2025 和 Unity 6.3 LTS。Unity 包 ID 为 `com.feshx.motionbridge`。

[开发文档](docs/development.md) · [示例数据](fixtures/) · [问题反馈](https://github.com/FeshX/MotionBridge-AE-Unity-3D/issues)
