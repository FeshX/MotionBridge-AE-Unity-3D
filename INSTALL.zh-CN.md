[English](INSTALL.md) · **简体中文** · [日本語](INSTALL.ja.md) · [한국어](INSTALL.ko.md)

# MotionBridge · AE → Unity 3D

## 安装与首次导入

将整个 ZIP 解压到固定目录。第一次建议使用 AE 工程副本和 Unity 空场景。测试环境为 Windows、After Effects 2024／2025 和 Unity 6.3 LTS（6000.3.24f1，uGUI 2.0）。

1. **After Effects**　选择「文件 → 脚本 → 运行脚本文件…」，打开 `ae/FeshX_MotionBridge.jsx`。四个配套脚本保留在同一目录。需要停靠时，把主脚本放到 AE 安装目录下的 `Scripts/ScriptUI Panels/`，配套脚本放进该目录的 `MotionBridge/` 子目录。重启 AE，从「窗口」打开面板。
2. **Unity**　在 Package Manager 中点击「＋」，选择从磁盘安装，打开 `unity/Packages/com.feshx.motionbridge/package.json`。安装后保留该目录。编译完成后选择 **Tools → FeshX MotionBridge → Open Window · 打开窗口**。
3. **语言**　两个面板分别记住 **Auto / 自动**、**简体中文** 或 **English**。自动模式读取 AE 脚本环境的语言或 Unity 检测到的系统语言。中文环境显示简体中文，其他环境显示英文。Unity 顶部菜单固定中英双语。需要新版语言的报告时，请重新导入。

## 回放 3D 运动（实验）

1. 在 AE 里设置一个短工作区，先用一个 3D 图层和一台贯穿全程的透视相机测试。使用方形像素，切镜时分段导出。
2. 在面板中刷新合成，选择图层范围和已存在的可写目录，点击「导出工作区运动采样（实验）」。
3. 将生成的 `Motion-*.json` 放进 Unity 的 `Assets`。从 Project 拖到 **01 工作区运动** 的「运动 JSON」，点击「创建变换层级」。
4. 给图层的 RectTransform 添加 RawImage 并绑定同尺寸贴图。设置导入相机的可见层和输出目标，再启用相机。避免其他相机覆盖它。
5. 进入 Play 模式。`MotionBridgeSamplePlayer` 使用相对帧号。调用 `Seek(0)` 定位到工作区首帧，`Play(0)` 从首帧开始播放。

JSON 保存逐帧计算的变换、透明度和相机参数。素材、嵌套合成之间的连接和效果需要单独配置。复杂效果可在 AE 中局部烘焙。原始表达式和可编辑的缓动曲线留在 AE 工程里。

## 把静止帧接成可点击的菜单

1. 在经典 3D 合成中停在交接帧。使用方形像素，工作色彩空间设为「无」，保留一台活动相机并关闭景深。选中要做成按钮的外层 3D 预合成，关闭折叠变换。外层使用普通混合，避免添加蒙版、轨道遮罩或效果。
2. 点击「导出分层交接帧（所选预合成为按钮）」。在 Unity 面板的 **02 分层交接与动画** 中选择含 `manifest.json` 的目录，点击「导入」。
3. 把生成的 Prefab 放进场景，检查相机、EventSystem 和按钮点击区域。为 Button 的 **On Click** 绑定事件。
4. 提前加载菜单，在播放器触发 `Completed` 事件或视频结束时显示。悬停动效、音效和跳转目的地由 Unity 工程控制。

## 排查

- **没有输出**　确认活动合成、AE 脚本文件写入权限和目录权限。忽略未写完的 `.partial` 文件。
- **Game 视图看不到图层**　检查贴图绑定和相机启用状态。要导入带图的菜单，请使用分层交接。
- **位置有偏差**　核对帧号、宽高比和相机。分层导入报告位于 Unity 工程的 `Logs/MotionBridge/`。

[项目主页](https://github.com/FeshX/MotionBridge-AE-Unity-3D) · [问题反馈](https://github.com/FeshX/MotionBridge-AE-Unity-3D/issues)
