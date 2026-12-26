# MotionBridge · AE → Unity 3D

**把 After Effects 里的 3D 图层和相机运动带进 Unity，让入场动画接上可点击的 UI。**

MotionBridge 由 **AE 导出面板**和 **Unity 编辑器与运行时包**组成。你可以在 AE 里设计镜头、视差和按钮入场，在 Unity 里回放这段运动，再为分层按钮绑定点击事件。

**[下载双端插件 v0.1.0](https://github.com/FeshX/MotionBridge-AE-Unity-3D/releases/download/v0.1.0/MotionBridge-AE-Unity-3D-v0.1.0.zip)**　·　[安装与首次导入](INSTALL.md)　·　[AE 面板说明](ae/README-Panel.md)　·　[Unity 包源码](unity/Packages/com.feshx.motionbridge/)

| 01　AE 与 Unity 同帧对照 | 02　Unity 接管按钮交互 |
| :---: | :---: |
| ![移动分隔线，左侧为 AE，右侧为 Unity 3D](docs/media/wipe.gif) | ![在 Unity 中点击终端和任务，进入对应场景后返回菜单](docs/media/click.gif) |
| 左侧是 AE 原图，右侧是 Unity 渲染 | 悬停、按压、跳转、返回 |

## 两条导入路径

| 目标 | After Effects | Unity |
| --- | --- | --- |
| **回放一段 3D 运动**（实验） | 选定工作区，逐帧采样图层变换、锚点、透明度和相机 Zoom | 选中运动 JSON，创建变换层级。绑定贴图、启用相机后，用 `MotionBridgeSamplePlayer` 播放或定位到指定帧 |
| **把某一帧变成可操作的菜单** | 停在目标帧，选中要做成按钮的 3D 预合成，导出分层交接帧 | 导入含 `manifest.json` 的目录，生成带独立按钮的 uGUI Prefab，绑定点击事件 |

两条路径可以单独使用，也可以在运动结束时切换到预加载的菜单。已有开场视频时，只需做分层交接。

**当前边界**　运动 JSON 保存逐帧计算结果，不含素材、原始缓动曲线和表达式源码。3D 片段需要一台贯穿工作区的透视相机，切镜时请分段导出。嵌套合成、局部效果和按钮事件需要在 Unity 工程里配置。

## 实例 · 从 AE 双视图到 Unity 场景

以下画面来自个人小游戏《代神行窃》。插件下载包只包含双端工具和说明，游戏工程与美术资源独立于插件。

**After Effects**　左侧自定义视图展示图层的空间关系，右侧是活动摄像机画面。

![AE 自定义视图与活动摄像机](docs/media/after-effects.png)

**Unity**　左上 Scene 视图隐藏背景，便于观察人物和 UI 平面的距离。左下 Game 视图显示相机合成结果。展开右侧 UI 层级，可以单独选中编队、干员、任务和基建等节点。

[![Unity 场景、游戏视图、图层层级与 3D 变换参数](docs/media/unity-editor.jpg)](docs/media/unity-editor.jpg)

[查看 Unity 运行时原图](docs/media/unity-game.png)　·　[查看并排视频](comparisons/score-menu/Compare.mp4)　·　[逐帧数据与离线对照包](comparisons/score-menu/)

### 还原精度

这段测试覆盖第 749 至 1199 帧，共 **451 帧**，分辨率 1920 × 1080，帧率 60 fps。左上动图节选了入场和静止画面，测量使用完整逐帧 PNG。

| 测量项 | 平均值 | P99 |
| --- | ---: | ---: |
| [15 个 3D 平面，共 27,060 个角点的投影误差](comparisons/score-menu/geometry.json) | 0.000318 px | 0.000610 px |
| [RGB 单通道绝对差](comparisons/score-menu/pixels.json) | 0.466 / 255 | 8 / 255 |

角点误差只衡量位置。这个案例另外使用了 AE 导出的遮罩、文字和局部擦除贴图，镜头模糊与位移在 Unity 中近似实现。表中结果仅适用于这个片段。

## 开发与测试

[开发文档](docs/development.md) · [示例数据](fixtures/) · [问题反馈](https://github.com/FeshX/MotionBridge-AE-Unity-3D/issues)

测试环境为 Windows、After Effects 2024／2025 和 Unity 6.3 LTS。Unity 包 ID 为 `com.feshx.motionbridge`，导入菜单位于 **Tools → FeshX MotionBridge**。
