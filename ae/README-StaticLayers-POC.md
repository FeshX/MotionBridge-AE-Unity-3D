# MotionBridge 静态混合图层 POC

`export_static_layers_poc.jsx` 是实验性静态导出器，导出 AE 当前时间的一帧。它支持单个 3D PNG 平面和世界相机姿态的格式，也可以处理符合限制的 2D 图层；2D 与 3D 混合、多个 3D 平面暂时被拒绝。

它的原则是“不能安全翻译就停止”：视觉层的父级、调整层、非普通混合、跨层轨道遮罩、运动模糊、灯光、景深、独奏和未经验证的渲染器会被拒绝。带填充、蒙版、预合成、文字或形状效果的图层会改用 AE 隔离渲染，写成 `baked_visual`，不再直接复制可能遗漏效果的源 PNG。相机可以有父级，导出时采样最终世界位置与三轴；只接受单位正交、非镜像的相机基向量。

## 先做只读预检

在 AE 里打开目标合成，运行 `文件 → 脚本 → 运行脚本文件… → ae/preflight_bundle.jsx`。报告默认写到：

```text
F:/ae-motionbridge/status/preflight.json
```

预检会记录 `matchName`、`kind`、`hasVideo`、`nullLayer`、相机/灯光属性组、父级、效果、蒙版、素材文件和尺寸。这样可以区分真正的 Camera Layer、Null 和普通 AVLayer。脚本只读当前合成，不创建副本，也不保存项目。

## 导出当前终态

1. 在 AE 中先用“文件 → 另存为”保存一个测试副本；不要直接在原工程上试验。
2. 把时间指针停在要交接的终态帧。
3. 运行 `export_static_layers_poc.jsx`。
4. 选择导出上级目录；结果会生成 `MotionBridgeStatic_<timestamp>/`。

结果结构：

```text
manifest.json
preflight.json
assets/layer_<index>.png
reference/handoff.png
```

带直通 alpha 且没有局部效果的静态 PNG 图层保留原始素材尺寸和 AE 变换。预合成、文字、形状以及带填充或蒙版的图层会渲染成透明的整幅合成 PNG，并标记为 `baked_visual`，避免 Unity 再次应用已经烘焙的变换。由于点击区域会覆盖全屏，这类层不能标记为按钮。未烘焙的 3D 图层必须是静态 PNG，导出为 `native_3d_plane`，并写入 `transform3d.origin/basisX/basisY/basisZ`；Unity 侧生成透视相机和世界空间平面。成功导出不代表视觉一致，必须检查导入报告中的参考帧比较。

每个图层还会写入可选的 `effectHints` 和 `fallbackMode`。`effectHints` 记录文字、预合成、填充、发光、着色、透明度和蒙版等来源提示。面板中的“Fill Shader 候选”只对带 PNG 源素材的简单 Fill 生效，导出 `shader_candidate` 和采样颜色，Unity 生成 Fill Shader 材质并保留原生 2D/3D 变换。文字、预合成、蒙版和其他效果仍会使用 `fallbackMode: "ae_baked_frame"`，避免把未实现的效果误当成 Unity 原生效果。

## 只测试几个图层

复杂工程可先只导出一个 3D UI 层和相机。在运行脚本前设置环境变量：

```text
FESHX_MB_LAYER_NAMES=右侧ui
```

也可以在脚本顶部直接修改 `LAYER_FILTER`。过滤后参考帧也只保留所选图层和相机，避免拿完整 AE 合成与局部 bundle 比较。

## 逐层视觉烘焙

复杂合成可以在 `FeshX MotionBridge` 面板中使用“逐层视觉烘焙”。该模式把当前时间的每个可见图层分别渲染成屏幕空间 PNG，继续保留填充、蒙版、预合成和文字效果，并关闭 Unity 相机与原生 3D 平面输出。父级、轨道遮罩、混合模式和调整层会继续导出，同时在 `preflight.json` 中写入 `experimental-layer-bake` 警告。逐层隔离渲染无法完整表达跨层关系，交接帧应以 AE 参考图和 Unity 导入报告复核。

## 当前边界

- 只导出当前时间，不含关键帧动画。
- 相机世界姿态已实现，已用 AE 2024 创建的两节点相机及 Null 父级进行单帧实测；其他相机设置和动画尚未覆盖。相机的缩放、镜像或剪切会被拒绝。
- 在本机 AE 2024 中，界面显示“经典 3D”的测试合成返回 `ADBE Advanced 3d`，现已允许该标识。此对应关系目前只在该版本实测，不代表支持界面中另一个“高级 3D”渲染器。
- 混合 2D/3D 和多个 3D 平面暂时拒绝：屏幕空间、图层排序与深度遮挡还没有可靠实现。Unity 导入器也会拒绝带相机的 2D 层。
- 非直通 alpha、开启色彩管理、非方形像素、平面跨越相机裁剪范围均会拒绝；参考帧和纹理色彩还需要实际 AE 验证。
- 导出成功只代表 bundle 结构通过；仍需运行 Unity 导入、参考帧比对和按钮射线测试。

下一步是在用户工程副本中预检并隔离单个符合条件的 3D PNG 平面，再验证按钮点击、其他相机姿态以及更复杂的图层。

## 本机验证状态（2026-11-10）

- AE 2024 内实际运行只读预检和静态导出。一个倾斜 3D 按钮在默认相机及 Null 父级相机下均成功导入 Unity 并通过参考帧比对。父级相机用例的平均通道误差 0.005/255、最大通道误差 7/255；真实 AE 测试包保存在 `fixtures/sample-ae-parented-camera`。
- 之前的混合 bundle 虽可导入，但未证明视觉正确，现在主动拒绝。
- Unity EditMode：54/54 通过。`node tools/test_static_export_mock.cjs` 验证了模拟 AE 的脚本执行与拒绝分支，不等同于 AE 实机测试。
- 此前自动启动 AE 曾报 CEP 错误；本次通过正常界面启动后完成测试。测试使用临时、未保存工程，没有打开或修改用户原工程。
