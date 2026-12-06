# FeshX MotionBridge：静态混合图层 POC 交接

日期：2026-11-10

## 当前目标

把 AE 终态的一组 2D 图层与静态 3D PNG 平面导出到统一 bundle，再由 Unity 生成可编辑节点。导出器遇到暂不支持的结构时必须明确拒绝，不能静默丢效果。

## 新增内容

- `ae/preflight_bundle.jsx`：只读 AE 预检，记录图层 `matchName`、`hasVideo`、Null/Camera/Light 类型、父级、效果、蒙版、源文件和尺寸。Camera 识别优先看 Camera Options 属性组，兼容 `instanceof CameraLayer` 识别差异。
- `ae/export_static_layers_poc.jsx`：当前帧静态导出器。可将普通 2D 素材保留为单独图层；无直用 PNG 的简单 2D 图层（例如形状/文字/纯色/预合成）逐层渲染成透明整幅 PNG；静态 PNG 3D 层输出仿射基供 Unity 生成透视平面。
- `ae/README-StaticLayers-POC.md`：运行说明、支持边界和本机验证状态。
- Unity `BundleLoader`：3D 图层的世界位置不再触发仅适用于 2D position/anchor 的告警。
- Unity `BundleValidatorTests`：新增该 3D 校验回归测试。
- `work/poc3d/static-mixed-fixture/`：2D 背景 + 倾斜 3D 按钮的可重复混合 bundle，用于 Unity 集成验证。

## 验证结果

- JSX 副本通过 Node JavaScript 语法解析；这只能说明语法结构正确，不能代替 After Effects ExtendScript API 运行验证。
- Unity 6000.3.24f1 EditMode：**48/48 通过**，报告位于 `work/poc3d/UnityDev/work/poc3d/final-static-layer-editmode.xml`。
- 混合 bundle 已成功导入 Unity：2 层、2 张贴图、0 错误。报告位于 `work/poc3d/UnityDev/Logs/MotionBridge/import-20261110-103024.json`（后续如重跑，时间戳会变化）。
- 这只证明 Unity 对合成 bundle 的导入路径；还没有真实 AE→Unity 端到端结果，也没有真实 AE 与 Unity 的像素误差数据。

## AE 启动问题

尝试自动启动 AE 2024 以打开 `work/poc3d/user-project-test-copy.aep` 并执行只读预检时，AE 在启动阶段弹出 CEP 套件无法加载提示，随后报告意外错误并关闭。脚本没有执行，未生成新的预检报告。测试只指向工程副本，没有保存或写入原始 AE 工程。为避免重复触发关闭，不再自动启动 AE；下一轮应由用户正常打开 AE 后，从菜单先运行 `ae/preflight_bundle.jsx`。

## 当前拦截与边界

已知真实工程使用 `ADBE Advanced 3d`，启用的 3D UI/人物图层里还有摄像机 Null 和父子关系；其余层存在效果、遮罩和调整层。当前导出器会拒绝这些不支持项。只筛选一个简单 3D UI 层仍会因为摄像机父级被拒绝。

导出器当前支持静态帧；相机必须无父级且默认朝向；3D 素材限静态 PNG；效果、蒙版、混合、调整层、灯光、运动模糊和父子链都不会自动翻译。Advanced 3D 的渲染器名称会写入预检信息，但没有把 AE 高级灯光、材质、阴影或效果转换成 Unity 同等效果。

## 下一轮建议

1. 正常打开 AE 后只运行只读预检，确认 `摄像机 1` 被识别为 `camera`，并审阅当前帧可选图层的完整支持清单。
2. 在预检报告中选出一个无效果、无蒙版的 3D UI PNG 和对应相机；当前相机挂 Null，所以下一步需要在中间格式里增加相机 world basis（position + 三轴），Unity 相机按基向量重建姿态，然后再允许相机父级。
3. 先完成这一层 + 父级相机的 AE 导出与 Unity 透视截图比对，再扩展人物、多个 3D UI 和图层遮挡。
4. 动画采样和 Advanced 3D 效果烘焙应作为后续单独能力，不要和当前静态导出混在一个未验证路径里。

## 文件完整性

此交接包不含用户 `.aep`、素材原文件或 Adobe 配置/日志，仅含 POC 源码、合成测试素材、Unity 侧导入报告和测试结果。
