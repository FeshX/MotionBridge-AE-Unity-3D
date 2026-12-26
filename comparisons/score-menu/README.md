# 代神行窃 · 原声版　AE 与 Unity 末段逐帧对照

这是 [MotionBridge · AE → Unity 3D](../../README.md) 的个人游戏测试案例。[下载双端插件](https://github.com/FeshX/MotionBridge-AE-Unity-3D/releases/latest)

**[下载离线对照包（442 MiB）](https://github.com/FeshX/MotionBridge-AE-Unity-3D/releases/download/score-menu-451-v1/MotionBridge-Score-Comparison.zip)** · [发布页](https://github.com/FeshX/MotionBridge-AE-Unity-3D/releases/tag/score-menu-451-v1) · [并排视频](Compare.mp4) · [逐帧数据](pixels.csv)

完整解压后双击 `inspect.html`，无需安装 AE 或 Unity。拖动分隔线比较同一帧，用左右方向键逐帧查看，点「AE 原图」或「Unity 原图」查看原始 PNG。第 759 帧的平均通道差最高，第 790 帧是按钮入场，第 1170 帧是交接基准。

| AE 与 Unity 同帧对照 | Unity 按钮跳转 |
| --- | --- |
| ![左侧为 AE，右侧为 Unity](../../docs/media/wipe.gif) | ![点击终端和任务，再返回菜单](../../docs/media/click.gif) |

![第 788 帧的并排预览，左侧是 AE，右侧是 Unity](compare-check.png)

## 测量结果

范围为第 749 至 1199 帧，共 451 帧，60 fps，1920 × 1080。像素测量使用两端原图。视频经过缩放和压缩，仅供预览。

| 指标 | 平均值 | P99 | 最大值 |
| --- | ---: | ---: | ---: |
| [RGB 单通道绝对差](pixels.json)（满量程 255） | 0.466405 | 8 | 231 |
| [15 个 3D 平面的角点投影误差](geometry.json)（像素） | 0.0003181 | 0.0006104 | 0.0563367 |

角点统计覆盖 27,060 次投影，只衡量几何位置。对照画面取自切换到交互菜单前的 Unity 动画场景。局部遮罩、卡片擦除、文字和数字使用 AE 导出的贴图，镜头模糊和位移由 Unity 近似计算。

完整包保留全部帧号，内容相同的 PNG 共用一个文件。页面会自动找到对应原图。包内另含 `native/geometry.csv` 角点明细。GitHub 自动生成的源码压缩包只包含预览和统计，请从上方链接下载完整对照包。
