# MotionBridge | AE → Unity 3D

双端插件包含 After Effects 导出面板和 Unity 本地包。先将整个 ZIP 解压到固定位置。建议用 AE 工程副本和 Unity 空场景做第一次导入。

## 安装

1. **After Effects**　选择「文件 → 脚本 → 运行脚本文件…」，打开 `ae/FeshX_MotionBridge.jsx`。保留同目录的四个配套脚本。需要停靠面板时，按 [AE 面板说明](ae/README-Panel.md) 安装。
2. **Unity**　在 Package Manager 中通过「＋」选择从磁盘安装，打开 `unity/Packages/com.feshx.motionbridge/package.json`。等待编译完成，在 Tools 菜单中找到 **FeshX MotionBridge**。Unity 会引用这个本地目录，安装后请保留它。

测试环境为 Windows、After Effects 2024／2025 和 Unity 6.3 LTS（6000.3.24f1，uGUI 2.0）。

## 将一段 3D 运动导入 Unity

1. 在 AE 中打开合成，设置工作区。先选一个只有一台活动透视相机、一个 3D 图层的短片段。切镜时分段导出。
2. 在面板中刷新合成，选定图层范围和已有的输出文件夹。点击「导出工作区运动采样（实验）」，等待生成 `Motion-时间戳.json`。
3. 把 JSON 放进 Unity 的 Assets，在 Project 窗口中选中它，执行「Tools → FeshX MotionBridge → 从选中的运动 JSON 创建变换层级」。
4. 展开新层级。给图层的 RectTransform 添加 RawImage 并绑定同尺寸贴图。为导入的相机设置可见层和输出目标，再启用相机。避免让其他相机覆盖它。
5. 进入 Play 模式查看运动。`MotionBridgeSamplePlayer.Seek(0)` 定位到工作区首帧，`Play(0)` 从头播放。这里使用相对帧号。

运动 JSON 保存采样后的图层变换、透明度和相机参数。素材、效果、预合成之间的连接和按钮事件需要另行配置。复杂的镜头效果可以先在 AE 中局部烘焙。当前导出结果不含可编辑的原始缓动曲线。

## 把静止帧接成可点击的菜单

1. 在 AE 经典 3D 合成中停在目标帧。选中作为按钮的外层 3D 预合成，关闭折叠变换。外层使用普通混合，避免在外层添加蒙版、轨道遮罩或效果。
2. 点击「导出分层交接帧（所选预合成为按钮）」。在 Unity 中执行「Tools → FeshX MotionBridge → 打开窗口」，选择含 `manifest.json` 的整个目录并导入。
3. 把生成的 Prefab 放进场景，检查相机、EventSystem 和按钮点击区域。为 Button 的 On Click 绑定业务事件。
4. 要和入场动画衔接，可提前载入菜单，在运动播放器的 `Completed` 事件或视频结束时切换到它。悬停动效、音效和跳转目的地由 Unity 工程控制。

## 排查

- **没有导出结果**　确认已选择可写目录和活动合成，检查 AE 的脚本文件写入权限。忽略未写完的 `.partial` 文件。
- **Unity 中只有节点**　运动 JSON 需要另配贴图和相机。要导入带图的交接帧，请使用上面的分层导出入口。
- **导入位置有偏差**　核对帧号、宽高比和相机。分层导入报告位于 Unity 工程的 `Logs/MotionBridge/`。

[项目主页](https://github.com/FeshX/MotionBridge-AE-Unity-3D) · [问题反馈](https://github.com/FeshX/MotionBridge-AE-Unity-3D/issues)
