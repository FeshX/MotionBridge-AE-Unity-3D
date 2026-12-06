# AE Classic 3D 静态竖切（实验）

这里验证“一张开启 AE 经典 3D 的 PNG 平面和相机 → 当前帧导出 → Unity 3D 透视重建”。这不是用户工程通用导出器，也不导出动画；当前是否可用以真实 AE/Unity 验证结果为准。

## 最小输入

- AE 合成使用 Classic 3D、方形像素；一个开启 3D 图层的 PNG 静态素材，以及一台明确创建、最终朝向为 AE 默认 +Z 的相机。
- 素材与相机无父级，无其他启用的可见图层或灯光；禁止蒙版、效果、混合模式、track matte、运动模糊和相机景深。相机、图层必须在当前时刻可见。源 PNG 应为 straight alpha；目前不会自动判断其解释设置或色彩空间。
- 如要标记按钮，将图层名前缀设为 `[button]`；否则按普通图层处理。此约定仅服务于 POC。

## 手动制作自测素材

打开一个**新建、空白、未保存**的 AE 工程，通过“文件 → 脚本 → 运行脚本文件”运行 `ae/create_classic3d_fixture.jsx`；脚本检查工程无路径、无素材后创建一张带 Y 旋转的 `[button] Play` 3D 平面与一台摄像机。它会导入仓库内 `fixtures/sample-native/assets/play.png` 并在工程内创建合成，不会保存；请勿覆盖用户工程。

接着打开这个合成，停在期望的时间点（fixture 默认为 1 秒），通过同一菜单运行 `ae/export_classic3d_poc.jsx` 并选择导出的上级目录。结果保存在新建的 `MotionBridge3D_<timestamp>/`，包括：

```text
manifest.json
assets/plane.png
reference/handoff.png
```

将该文件夹交给 Unity 的 MotionBridge 导入器；manifest 使用现有 `feshx.motionbridge` 1.0、`native_3d_plane` 和 `classic-3d-camera`。导出的是单帧，没有动画轨道。`origin` 是 AE 中图层锚点的 `toWorld(anchorPoint)`，三个 `basis` 分别是局部单位轴的 `toWorldVec`（包括旋转与缩放）。AE 局部 Y 向下；Unity RectTransform 的局部 Y 向上，导入时需在基向量与轴手性转换中处理。相机位置由相机表达式算出，zoom 为 AE 像素值；以实际相机基向量检查朝向。

导出器会在当前项目中创建一个临时合成副本供表达式采样，再在 `finally` 清理；不修改原合成图层，但 AE 仍可能把工程标为已修改。优先在副本或上述空工程操作。失败可能留下不完整的导出文件夹；不要拿它当有效 bundle。脚本使用 AE 自带保存当前帧 PNG 生成参考图，严格视觉差异应在 Unity 中重新验证，不能只根据存在图片认定成功。

不支持多个图层、非默认相机朝向/相机切换、灯光、阴影、混合、父级、导入 AE 3D 模型、复杂效果和动画。`handoffSeconds` 是 AE 当前时间，尚未针对非零显示起点、边界帧、非整数帧率或色彩管理验证。缺少颜色配置、稳定跨版本 ID、资源 hash、完整原子导出等正式产品能力。本演示不要用于生产场景或冒充全部支持。

2026-11-10：Unity 导入器新增透视相机参考帧捕获，已通过合成 UI 渲染测试；真实 AE 与 Unity 的最终画面比对仍未验证。多层、预合成和相机父级依旧不在该脚本支持范围。
