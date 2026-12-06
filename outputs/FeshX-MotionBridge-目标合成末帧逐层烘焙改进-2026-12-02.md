# 目标合成末帧逐层烘焙改进

本轮对目标合成末帧 `14.983333` 秒执行逐层烘焙，成功生成 `23` 个独立 PNG 图层，并成功导入 Unity。

Unity 导入报告为 [import-20261202-225441.json](../work/poc3d/UnityDev/Logs/MotionBridge/import-20261202-225441.json)。Prefab 已生成，独立图层数量为 `23`。

第一次导入出现了角色重复叠加。随后将角色主图、轨道遮罩和阴影依赖组中的独立遮罩与重复阴影层移除，并重新编号层序。Unity 成功导入 `21` 个独立视觉层，生成 Prefab，截图归档在 [unity-all-layers-grouped](../work/poc3d/unity-all-layers-grouped/frame_000.png)。

当前截图已消除角色重复叠加，视觉结果接近末帧整帧参考。导入报告仍显示平均误差 `39.0438/255`，因为每层是全画布透明烘焙图，Unity 端的层序和透明边缘与 AE 的跨层合成仍有差异。

## 2026-12-04 继续验证

实验脚本 `tools/run_all_layers_bake_lastframe.jsx` 已将实验路径调整为纯烘焙 2D 语义。3D PNG 不再复制原始素材，改由 AE 隔离渲染。实验 bundle 不再声明 Unity 相机，避免已烘焙画面再次经过 Unity 3D 投影。

基于最新 AE 导出结果生成的验证副本位于 `work/poc3d/target-3d-inspection/all-layers-baked2d-20261204`。移除角色主图依赖组中重复的 `layer-12` 和 `layer-13` 后，Unity 成功导入 `21` 个图层并生成 Prefab。截图位于 `work/poc3d/unity-all-layers-baked2d-20261204/frame_000.png`。

本次 Unity 导入报告为平均通道误差 `31.2695/255`、P99 `86/255`、最大 `215/255`、超阈值像素 `95.642%`。相较上一次 `39.0438/255` 有改善，但仍未达到参考帧阈值，不能记录为最终视觉通过。该副本用于验证烘焙 2D 路径，不修改用户 AE 工程或原始 bundle。

下一步需要按轨道遮罩、调整层和预合成依赖建立图层组，把每个依赖组烘焙成一个独立层，再保留没有跨层依赖的文字、色块和按钮作为独立层。这样可以避免重复叠加并继续接入按钮命中区域。
