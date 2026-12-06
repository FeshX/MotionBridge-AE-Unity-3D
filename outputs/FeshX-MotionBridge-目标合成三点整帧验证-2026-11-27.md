# 目标合成三点整帧验证

重新按合成名称锁定“闪跳仿制合成 3d 动效实现”，在 AE 2024 工程副本中执行首帧、中帧和末帧整帧烘焙。

- 首帧：`0` 秒，成功
- 中帧：`7.5` 秒，成功
- 末帧：`14.983333` 秒，成功

三个时间点均生成了全分辨率 PNG、参考图和 `manifest.json`。结果归档在 [multipoint-bake-target-20261127](../work/poc3d/target-3d-inspection/multipoint-bake-target-20261127/)，汇总文件为 [summary.json](../work/poc3d/target-3d-inspection/multipoint-bake-target-20261127/summary.json)。

本次还把 PNG 稳定写入等待上限从 10 秒提高到 60 秒，避免复杂帧被误报为失败。导出结果采用 `baked-frame-visual-only`，每个时间点是独立的视觉快照。

此前同名的 `multipoint-bake-20261127` 目录实际记录的是活动合成“总和成”，不作为本目标合成的验证依据。
