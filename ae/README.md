# AE 导出端（V1）

`export_bundle.jsx` 是一个 ExtendScript：在 After Effects 里建一个演示合成，逐层渲染 PNG、逐帧采样变换，写出与 Unity 导入器兼容的 bundle。

## 前置条件

在 AE 里打开 **编辑 → 首选项 → 脚本与表达式**，勾选 **允许脚本写入文件和访问网络**。否则脚本无法写文件，也写不出状态。

## 运行

方式一，双击 `tools\export-ae-bundle.cmd`。它会启动 AE 并等待导出完成。

方式二，在 AE 里 **文件 → 脚本 → 运行脚本文件…**，选择 `ae/export_bundle.jsx`。

运行结果写在 `F:\ae-motionbridge\status\run-<时间戳>.txt`（每次运行一个独立文件——AE 会长时间持有上次的文件句柄，固定文件名会让下一次打不开），bundle 在 `F:\ae-motionbridge\bundle\`。

> 输出目录固定为 ASCII 路径：ExtendScript 的 `File` 对中文路径支持不稳，仓库路径里有中文，直接写进去容易静默失败。

## 脚本做了什么

1. 新建 960×540 / 30fps / 2 秒的合成 `MotionBridgeDemo`：背景、卡片、两个按钮（形状层），按钮位置与不透明度带关键帧。
2. 预检：3D 图层、父级、调整层、轨道遮罩、非普通混合模式一律报错，不做静默近似。
3. 逐层复制合成、只启用当前层，用 `saveFrameToPng` 渲染终态帧。
4. 逐帧采样位置 / 缩放 / 旋转 / 不透明度。
5. 整幅合成渲染一张 `reference/handoff.png`，供 Unity 侧做像素比对。
6. 写 `manifest.json`。

## V1 限制

- 每层按**整幅合成尺寸**导出（不做局部裁切）。坐标与 pivot 因此没有歧义，但贴图内存偏大；局部裁切要求精确的光效外扩边界，留到后续。
- 只支持根级、无父级、非 3D、普通混合模式的图层。
- 只导出 native 路径；烘焙序列仍需要手工准备或后续扩展。
- 不调用 `app.quit()`：从菜单运行时关闭用户的 AE 是不可接受的。

## 导出之后

```bash
"F:/Unityanzhuang/6000.3.24f1/Editor/Unity.exe" -batchmode -quit -projectPath "work/UnityDev" -executeMethod FeshX.MotionBridge.Editor.CLI.ImportCommand.Run -mbBundle "F:\ae-motionbridge\bundle" -mbOut "Assets/Generated" -logFile "work\unity-ae-import.log"
```

再跑一次逐帧渲染就能看到 AE 的真实输出：

```bash
"F:/Unityanzhuang/6000.3.24f1/Editor/Unity.exe" -batchmode -quit -projectPath "work/UnityDev" -executeMethod FeshX.MotionBridge.Editor.Demo.StoryboardCommand.Run -mbBundle "F:\ae-motionbridge\bundle" -mbOutput "work/storyboard/ae" -mbFrames 16 -logFile "work\unity-ae-storyboard.log"
```
