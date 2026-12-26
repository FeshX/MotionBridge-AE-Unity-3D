# MotionBridge 开发与验证

[项目主页](../README.zh-CN.md) · [安装双端插件](../INSTALL.zh-CN.md) · [方案文档](../outputs/FeshX-MotionBridge-方案.md)

以下命令用于本地开发。运行前请根据安装位置调整 Unity 路径，并准备已引用本包的 Unity 工程。仓库不含本机的 `work/` 目录。

运行 `python tools/package_plugin.py` 可在 `dist/` 生成双端插件 ZIP。打包脚本只收录安装说明、AE 面板和配套文件，以及 Git 跟踪的 Unity 包。

## 界面语言

在 [strings.json](../localization/strings.json) 维护双端共用、AE 和 Unity 的中英文文案。运行 `python tools/generate_localization.py` 更新 AE 面板内嵌词表和 Unity 的 `Editor/MBText.g.cs`，提交时同时包含源词表和生成结果。执行 `python tools/generate_localization.py --check` 可检查缺失的字面量、格式占位符和生成文件。打包时也会执行检查。

在 AE 面板中使用 `tr`，配套脚本使用 `mbText`，Unity 编辑器使用 `MBText.T`。项目名称、图层名称和路径应在查表后拼接。保留诊断代码、JSON 字段、枚举值和运行时数据。用 `node tools/test_ae_panel_mock.cjs` 和 Unity EditMode 的 `LocalizationTests` 检查语言选择和偏好保存。

## 目录

```text
unity/Packages/com.feshx.motionbridge/   Unity 包（Editor / Runtime / Tests）
ae/                                      AE 导出端（ExtendScript）与使用说明
fixtures/sample-native/                  原生动画示例 bundle（3 层 + 2 个按钮轨道）
fixtures/sample-baked/                   整画面烘焙示例 bundle（30 帧序列 + 分层终态）
fixtures/sample-partial/                 局部烘焙示例 bundle（只烘焙卡片+按钮区域，HUD 保持原生）
tools/make_fixture.py                    生成三个示例的 PNG
tools/import-bundle.cmd                  一条命令跑导入
tools/export-ae-bundle.cmd               一键启动 AE 并导出 bundle
work/UnityDev/                           开发用 Unity 工程（不入库）
outputs/                                 方案文档
```

普通静态帧导出先看 [`ae/README-StaticLayers-POC.md`](../ae/README-StaticLayers-POC.md)：先运行只读 `preflight_bundle.jsx`，再在工程副本上运行 `export_static_layers_poc.jsx`。相机父级可采样世界姿态，但当前暂不支持 2D/3D 混合或多个原生 3D 平面；带填充、蒙版、预合成和文字/形状效果的图层会由 AE 隔离渲染为 `baked_visual`，避免只复制源 PNG 时丢失视觉效果。面板中的“Fill Shader 候选”只对带 PNG 源素材的简单 Fill 保留原生变换并生成 Unity Shader 材质，其他复杂层继续回退到 AE 烘焙。“逐层视觉烘焙”会把当前帧的复杂图层分别输出为屏幕空间 PNG，并记录跨层隔离渲染警告。视觉层父级、调整层、跨层轨道遮罩、灯光和未经验证的渲染器仍会在标准导出中明确拒绝。重复导入会更新外壳的 `GeneratedRoot` 到最新版本，同时保留外壳根节点上的业务组件和回调。

## 已实现（Unity 侧）

- **bundle 校验**：严格 JSON 解析（拒绝重复键、尾随逗号、前导零）、格式与主版本检查、路径穿越防护、资源存在性、PNG 尺寸与色彩类型、ID 唯一性、层序、采样的单调性与区间、终态快照一致性。
- **资源导入**：PNG 以 Sprite (Single)、无压缩、无 mipmap、关闭 NPOT 缩放导入，保证像素不被重采样。
- **层级生成**：按 AE 语义生成 `Canvas + CanvasScaler + GraphicRaycaster` 与逐层 `RectTransform + Image + CanvasGroup`，按钮层生成 `Button`。
- **动画**：由轨道生成 `AnimationClip`（anchoredPosition / localScale / localEulerAnglesRaw.z / CanvasGroup.alpha），并生成 `AnimatorController`。
- **外壳结构**：每次导入写入新的版本目录，首次导入额外创建 `*_Shell.prefab`；重复导入只替换其 `GeneratedRoot` 子树并保留外壳根节点上的业务组件和回调。
- **烘焙转场**：`transition.mode = "baked"` 时按 `{index}` 模板导入整段序列，生成全屏 `TransitionSequence` 覆盖层（始终位于最后一个子节点、静止时隐藏）；播放期间隐藏被覆盖的终态层，交接时同帧隐藏序列、显示终态。帧按“已过时间 × fps”选取，掉帧只跳帧不会拖慢。
- **局部区域烘焙**：序列声明 `bakedRect` 时只烘焙合成中的一块区域，覆盖层按该矩形定位（左上角轴心），并插到“最上面那个被覆盖层”的位置——未被覆盖且位于其上的层（如 HUD）继续画在覆盖层之上，层序保持不变。
- **内存预算**：导入时按 `帧数 × 宽 × 高 × 4` 估算常驻内存，超过 512 MB 直接拒绝，超过 256 MB 告警，并把实际 PNG 体积一并写进报告。
- **参考帧比对**：bundle 可声明 `reference.handoffImage`（AE 渲染的终态画面）。导入时把生成的 Prefab 用临时相机渲染成合成分辨率的图像，与参考帧逐像素比较，指标（平均通道误差、99 分位、最大值、超阈值像素比例）写进导入报告；超阈值只告警、不阻断导入。没有图形设备时降级为警告并跳过。
- **运行时**：`MotionBridgePlayback` 在交接点停用 Animator、还原每层终态、再启用按钮。
- **交接分支**：自然结束、`Skip()`、播放中被禁用、重播四种入口都汇到同一条幂等的交接路径。重播从第 0 帧重新开始并重新禁用按钮；播放中被禁用（包括销毁前）立即交接，避免 UI 停在“按钮不可点、序列停住”的半途状态。
- **导入报告**：`Logs/MotionBridge/import-<时间戳>.json`，含诊断码、计数与生成路径。
- **批处理入口**：`FeshX.MotionBridge.Editor.CLI.ImportCommand.Run`，退出码 0/1/2/3。
- **测试**：EditMode 用例（JSON 解析、校验器、原生/整画面/局部烘焙导入、效果提示、Shader 候选材质、重复导入、比对阈值与失配检测）+ 6 个 PlayMode 用例。
- **运行时验证（PlayMode）**：
  - 原生路径：起播帧为 -980、过程中位置确有位移、交接后停用 Animator 并回到终态 -700、按钮由不可交互变为可交互、静态层不受影响、交接后不再被动画覆写。
  - 整画面烘焙：静止时序列隐藏；播放中序列显示且帧序号随时间推进、被覆盖的终态层隐藏；交接后序列隐藏、终态层显示并回到终态位置、按钮可交互。
  - 局部烘焙：播放中被覆盖的卡片与按钮隐藏，未覆盖的背景与 HUD 保持显示；交接后覆盖层隐藏、两层恢复，HUD 不透明度回到终态。
  - 重播：交接后再次 `Play()` 会回到起始帧、重新禁用按钮、Animator 重新启用，并能再次交接到同一终态。
  - 跳过：`Skip()` 立即交接并隐藏序列；重复调用幂等。
  - 中途禁用：播放中把对象 `SetActive(false)` 会立即交接，重新启用后停在终态、按钮可用、Animator 保持停用。

## 运行

```bash
tools\import-bundle.cmd
```

或直接调用 Unity：

```bash
"F:/Unityanzhuang/6000.3.24f1/Editor/Unity.exe" -batchmode -quit -projectPath "work/UnityDev" -executeMethod FeshX.MotionBridge.Editor.CLI.ImportCommand.Run -mbBundle "<bundle 目录>" -mbOut "Assets/Generated" -logFile "work/unity-import.log"
```

跑测试：

```bash
"F:/Unityanzhuang/6000.3.24f1/Editor/Unity.exe" -batchmode -projectPath "work/UnityDev" -runTests -testPlatform EditMode -testResults "work/test-results.xml" -logFile "work/unity-tests.log"
```

```bash
"F:/Unityanzhuang/6000.3.24f1/Editor/Unity.exe" -batchmode -projectPath "work/UnityDev" -runTests -testPlatform PlayMode -testResults "work/playmode-results.xml" -logFile "work/unity-playmode.log"
```

PlayMode 测试依赖 `Assets/Generated*/` 下已有的生成物，所以顺序是：先导入（`tools\import-bundle.cmd`）或先跑 EditMode 测试，再跑 PlayMode 测试。找不到生成物时该测试会跳过并写明原因，不会伪装成通过。

## 坐标系约定

| AE | Unity |
| --- | --- |
| 合成左上角原点，X 右 / Y 下 | Canvas 左上角锚点 (0,1)，Y 向上 |
| `position`（锚点落点） | `anchoredPosition = (x, -y)` |
| `localImageRect` + `anchor` | `pivot = ((ax-left)/w, 1-(ay-top)/h)` |
| 旋转角（顺时针为正） | `localEulerAngles.z = -rotation` |
| 缩放百分比 | `localScale = percent / 100` |
| 不透明度百分比 | `CanvasGroup.alpha = percent / 100` |
| `orderTopFirst = 1` 为最上层 | 同级中后加入者绘制在上层 |

`assets` 的像素尺寸必须等于 `localImageRect` 的宽高：安全边距（辉光、投影外扩）应计入裁切矩形本身，这样 pivot 计算没有歧义。

## 烘焙序列字段

```json
"transition": {
  "mode": "baked",
  "sequence": {
    "pathPattern": "assets/transition/frame_{index}.png",
    "indexStart": 0,
    "indexDigits": 6,
    "frameCount": 30,
    "fps": { "numerator": 30, "denominator": 1 },
    "startSeconds": 0,
    "bakedRect": [40, 100, 400, 140],
    "width": 400,
    "height": 140,
    "alpha": "straight",
    "coveredLayerIds": ["layer-play"]
  }
}
```

`{index}` 替换为从 `indexStart` 起、按 `indexDigits` 补零的序号，其余帧字段（尺寸、帧数、fps）逐帧校验。

`bakedRect` 是合成坐标里的烘焙区域 `[left, top, width, height]`，省略时等于整幅合成。声明后序列尺寸必须等于该矩形，且必须同时声明 `coveredLayerIds`（否则播放时会把所有终态层都藏起来，导入会直接报错）。`coveredLayerIds` 为空表示覆盖整幅画面；非空则只隐藏列出的层，并要求这些层在层序上连续——不连续会告警，因为覆盖层只能占据其中最高的那个位置。

## 参考帧比对

```json
"reference": { "handoffImage": "reference/handoff.png" }
```

参考帧尺寸必须等于合成尺寸。判定阈值：

| 指标 | 阈值 |
| --- | --- |
| 平均通道误差（RGBA 四通道） | ≤ 2 / 255 |
| 像素级最大通道误差的 99 分位 | ≤ 8 / 255 |

`fixtures/sample-native` 的实测基线：平均 **0.0022**/255、99 分位 **0**、最大 **2**/255——参考图由 Python 独立合成，与 Unity 渲染几乎逐像素一致，说明坐标、pivot、层序与 straight alpha 合成是对的。

## Demo

三种方式看效果，从轻到重：

**1. 逐帧渲染**（不需要进 Play 模式，也不需要人工截图）

```bash
"F:/Unityanzhuang/6000.3.24f1/Editor/Unity.exe" -batchmode -quit -projectPath "work/UnityDev" -executeMethod FeshX.MotionBridge.Editor.Demo.StoryboardCommand.Run -mbBundle "<bundle 目录>" -mbOutput "<输出目录>" -mbFrames 16
```

导入 bundle 后把整段转场渲染成 `frame_000.png …`，用来肉眼检查动画与配色。

**2. 交互场景**：`work/UnityDev/Assets/Demo/Showcase.unity`，在 Unity 里打开直接 Play。场景里有重播/跳过按钮和一行状态文字；入场播放期间按钮是锁的，交接后解锁。

重新生成场景：

```bash
"F:/Unityanzhuang/6000.3.24f1/Editor/Unity.exe" -batchmode -quit -projectPath "work/UnityDev" -executeMethod FeshX.MotionBridge.Editor.Demo.DemoSceneBuilder.BuildFromCommandLine -mbShell "Assets/MotionBridge/MainMenu_Shell.prefab"
```

**3. 独立包**

```bash
"F:/Unityanzhuang/6000.3.24f1/Editor/Unity.exe" -batchmode -quit -projectPath "work/UnityDev" -buildWindows64Player "work/Builds/FeshXMotionBridgeDemo.exe"
```

## 限制和测试范围

- 局部烘焙的覆盖层只能占据一个位置：被覆盖层在层序上不连续时会告警，但不会自动重排；需要把要烘焙的层整理成连续组。
- 常规导入报告自动比对交接帧。多帧验证需要另行采集两端画面，详见[逐帧对照](../comparisons/score-menu/)。
- 比对在导入流程里同步执行，大分辨率会多花几百毫秒；目前没有“只出报告不渲染”的开关。
- 运行时分支已覆盖自然结束、跳过、中途禁用与重播；但“禁用后自动恢复播放”没有实现——重新启用后停在终态，需要显式调用 `Play()` 才会重播。
- `hold` 插值语义尚未做逐帧对照测试。
- **AE 导出端**：`ae/export_bundle.jsx` 在 AE 里建演示合成（背景 + 卡片 + 两个动画按钮），预检不支持的特性、逐层渲染 PNG、逐帧采样位置/缩放/旋转/不透明度、导出参考帧并写 manifest；`tools/export-ae-bundle.cmd` 一键运行。已在 AE 2024（24.2）上验证：4 层 / 60 帧的合成导出后导入 Unity，参考帧比对平均误差 **0.23/255**、99 分位 1/255。
- `schema/` 下的 JSON Schema 尚未落地，当前以校验器实现为准。

## 交接帧误差基准

在 AE 面板选定交接帧并导出原生 3D 平面，再用 Unity 的 MotionBridge 窗口导入。导入报告位于开发工程的 `Logs/MotionBridge/import-*.json`。

- `accuracy` 对比 AE `toComp()` 和 Unity Prefab 实际矩形的投影。四角顺序为左上、右上、左下、右下，单位为合成像素。报告列出每角的欧氏距离，以及平均、RMS、P99 和最大值。初始目标为平均 ≤ 0.5 px、P99 ≤ 1 px。旧包及全画布烘焙层缺少独立几何采样。
- `reference` 比较同尺寸交接参考图和 Unity 渲染图的 RGBA。平均值按全部通道计算，P99 按每个像素最大的通道差计算。目标平均 ≤ 2/255、P99 ≤ 8/255。复测时应保持输入 bundle、采样时刻、输出尺寸和 Unity 色彩设置一致。

目标合成的 25 层烘焙样本和输入指纹见 [交接帧实测基准](../outputs/handoff-accuracy-baseline.json)。

## 环境

- Unity 6000.3.24f1（方案中的 Unity 6.3）
- uGUI 2.0.0、Test Framework 1.6.0（均随编辑器内置，可离线）
- 开发工程 `work/UnityDev` 通过 `file:../../../unity/Packages/com.feshx.motionbridge` 引用本包；注意 Unity 的相对路径是相对 `Packages/` 解析的。
