# 目标合成视频帧验证

目标合成包含视频素材图层“干扰波纹（配合反转）.mov”，有效区间为 `0.133333` 至 `0.266667` 秒。已在 `0.2` 秒执行整帧烘焙，成功生成 1920×1080 PNG 和参考图。

验证 bundle 归档在 [video-frame-bake-20261127](../work/poc3d/target-3d-inspection/video-frame-bake-20261127/)，其 manifest 的 `exportReport.sourceTimeSeconds` 为 `0.2`。视频画面会被包含在 AE 渲染后的整帧视觉结果中，再作为单张 2D 图像导入 Unity。

该 bundle 已实际导入 Unity，生成 Prefab、Controller 和空动画剪辑。导入报告为 [import-20261127-210612.json](../work/poc3d/UnityDev/Logs/MotionBridge/import-20261127-210612.json)，参考帧比对结果为平均通道误差 `0.1608/255`、P99 `1/255`、最大误差 `1/255`、超阈值像素 `0%`，`withinThreshold=true`。

该验证覆盖视频单帧视觉导出和 Unity 导入。视频仍作为 AE 渲染结果的一部分，不作为 Unity 中可独立播放或可编辑的原生视频图层。
