# FeshX MotionBridge：AE → Unity 动画与分层 UI 同步方案（V1）

> 文档状态：方案，尚未实现。面向后续开发 agent。调研日期：2026-11-07；评审修订日期 2026-11-07；3D 目标补充日期 2026-11-09。
>
> **3D 范围已更新**：本文第 1 节把 3D 列为"V1 不承诺"，那指的是 2D 竖切阶段。Classic 3D（3D 图层、相机、透视按钮）现为最终目标的一部分，目标定义、分阶段路线与验收清单见同目录的《FeshX-MotionBridge-经典3D目标与实现.md》，两者冲突时以 3D 补充文档为准。
>
> 本次修订把评审发现的硬约束写进了正文对应位置而非附录：逐层隔离渲染的实现代价、局部图边界的不可知性、运动模糊与原生路径的冲突、烘焙序列的内存门槛、工程标识与“不改源工程”的冲突、“用户外壳 + 生成子树”结构、采样插值语义，并同步落到 P0/P1/P2 与验收项。这些约束中任何一条不成立都会改变 V1 的支持范围，必须先验证再排期。

## 1. 产品目标与交付定义

**AE 负责创作，MotionBridge 负责翻译，Unity 负责运行。** 让设计师在 After Effects 中完成一段 UI 入场/转场，导出一个版本化资源包；Unity 导入后生成可播放的原生动画和可编辑的最终 UI。最终界面中的背景、按钮、装饰等应是独立节点，可移动、替图、加 Unity 组件或效果、绑定交互。

这类似“把 AE 最后一帧作为保留层级的 PSD 导入 Unity”，但主方案使用 **JSON 描述 + 分层 PNG + 可选 PNG 序列**，并不要求输出 PSD。AE 自身已有“保存帧为 Photoshop 图层”功能，可用于人工对照或后续适配；它只解决单帧，且某些效果在 PSD 中可能变化，不能替代动画数据及导入协议。[Adobe 官方说明](https://helpx.adobe.com/after-effects/desktop/render-and-export/render-and-export-images/rendering-exporting-still-images-still.html)

**为什么自研而不是换工具**：本方案成立的前提是“设计师的工作流必须留在 AE 里”。若团队可以接受换工具，Rive 一类自带 Unity 运行时、专为交互式 UI 动画设计的方案，可能以更低成本覆盖更多场景；Lottie 系运行时覆盖的是“在 Unity 里播放一段 AE 动画”，但不产出可编辑的 uGUI 层。V1 选择自研，是因为只有“AE 端创作 + 终态分层重建”这一组合同时满足“设计师不离开 AE”和“终态是真实 UI”两个条件。这个前提若被推翻，应当先重新评估投入产出，而不是继续按本方案排期。

V1 的成功场景：1920×1080、30 fps 合成，含背景、两个按钮、若干装饰和一段复杂转场。导入 Unity 后可播放转场，停止在指定终态；按钮及背景能在 Hierarchy 中分别选择和修改，两个按钮可绑定不同点击事件，不需要 Photoshop 手工拆图。

### 交付范围和边界

- **支持**：2D 平面 UI、普通混合模式、独立可分离图层、每层 2D 位置/缩放/Z 旋转/透明度动画；可选择导出为图片的静态形状、文字和素材；Unity uGUI 的 Image、CanvasGroup、Button；动画轨道生成 Unity 原生 AnimationClip。
- **复杂效果**：对明确指定的独立层或隔离组输出透明 PNG 序列；效果跨层依赖背景、调整层、复杂混合或遮罩时，按依赖组烘焙并报告哪些层将失去组内独立性，无法保证还原则阻止导出或要求修改 AE 工程。禁止把所有 AE 效果都承诺为可拆分图层。
- **动画和终态可分开处理**：转场可作为预渲染整体播放，但终态另行重建为独立层；仅当终态本身可分离时才能保证这些层独立。图层可编辑指 Unity 节点、贴图和组件可编辑，不代表其文字、矢量路径或 AE 特效参数仍可编辑。
- **V1（2D 竖切阶段）不承诺**：双向同步、运行时读取 AEP、完整 AE 特效、音频、表达式语义、可编辑文字和矢量路径、自动响应式布局、任意跨层蒙版及混合模式、所有第三方插件、远程实时同步。3D 图层与相机不在本阶段实现，但属于最终目标，见《FeshX-MotionBridge-经典3D目标与实现》。预合成及父子变换若超出下文范围，给出烘焙/阻塞提示。
- 首次平台目标：Windows AE 桌面 + Unity 6.3 LTS、uGUI；macOS 和其他 Unity 版本先标记待验证。运行时 Unity 构建不依赖 AE。

## 2. 使用流程

1. 设计师选定一个 AE 合成，确定导出范围与终态帧。将按钮背景、文字、图标、静态背景等分层，并为可交互区域指定 `button` 语义；允许一个按钮拥有背景和文本等子节点，但 V1 交互分组采用显式标注，不能从名称猜测。
2. AE 面板执行预检：逐项列出原生转换、按组烘焙、阻塞项；显示最终将合并的层和造成的问题。设计师确认烘焙范围及导出目录，再执行导出。
3. 生成 `*.motionbridge/` 目录、manifest、图片、可选过渡序列及导出报告。默认不改动源合成；渲染在临时副本中进行，并在失败或取消时清理副本、恢复现场。
4. 在 Unity Editor 中选择资源包，通过导入器校验并预览，生成独立的 Prefab、AnimationClip 和必要的素材。导入结果报告包含支持级别、警告、帧数和资源体积。
5. 在场景实例中播放入场动画；播放过程中禁止最终按钮接收输入；到达交接点后同帧隐藏过渡画面并显示最终分层界面，启用按钮。原生动画路径中，停止动画驱动并保持终态后启用按钮。
6. 开发者在场景中绑定按钮事件、修改层、添加特效。回调、脚本与自定义组件都挂在外壳上（见第 6 节第 6 条）。之后重新导入时，工具新建版本化生成子树，不改写外壳 Prefab，并提供变更清单供用户确认后切换子树版本；图层内部的用户改动仍不自动合并。

## 3. 两条播放路径

### A. 原生动画路径（首选）

所有层均满足可分离和受支持的 2D 属性时，直接生成可编辑的 uGUI 层及 AnimationClip，播放完固定在终态。线性和保持（Hold）关键帧保留相应语义；复杂缓动、空间路径及表达式计算结果可按可配置采样频率导出为位置等数值曲线，再生成原生曲线。采样曲线仅在采样点保证与 AE 数值一致；帧间可能有误差，需要检验或提高采样率。表达式本身不会在 Unity 运行。

**采样插值与 AE 真实观感存在目标冲突**：AE 在 N fps 下每帧保持 1/N 秒，观感等价于 Hold；若采样曲线采用线性插值，在 60 Hz 屏幕上会得到比 AE 更平滑的运动——看起来更好，但不等于“与 AE 一致”。这是产品决策而非实现细节：bundle 中必须显式声明 `samplingInterpolation: "linear" | "hold"`，导入器按声明生成切线，导出报告回显所选语义；验收对照也以同一语义为准，不得把“更平滑”判为缺陷、也不得把“更平滑”当成“一致”。默认值在 P0 用同一段转场做成双版本对照后定案。

**运动模糊与原生路径天然冲突**：运动模糊的强度由该帧速度决定，且作用于变换之后，无法用“一张静态层图 + Unity 侧变换”重建；层图上烘焙的模糊还会随缩放被一并放大。预检必须识别 `comp.motionBlur` 与逐层的运动模糊开关，对启用了运动模糊的动画层只允许两种处理：该层转逐帧烘焙（失去原生可编辑性），或阻止导出并要求关闭运动模糊。不得静默忽略或近似。

本路径使用 Unity Editor API 创建并保存 AnimationClip；不是在运行时生成非 legacy 动画。[Unity AnimationUtility](https://docs.unity3d.com/ScriptReference/AnimationUtility.SetEditorCurves.html)

### B. 烘焙转场 + 分层终态路径

针对复杂转场，把完整合成或用户明确指定的可独立合成组渲染为透明 PNG 序列，在 Unity 中逐帧播放；指定终态帧另外导出可分离的 UI 图层。完整画面序列播放时，隐藏它所覆盖的终态层，避免双重 alpha 叠加；交接时同帧隐藏序列并显示终态。若仅烘焙一个局部组，则只隐藏该组对应的重建层，并保持原始层序。

默认终态为导出区间最后一个有效采样帧，允许手动指定更早的稳定保持帧。序列交接帧必须与终态是同一 AE 时间点、同样的画面内容和合成条件。先比较 AE 交接参考图与 Unity 终态；超过阈值时提示并停止自动交接，供修改工程或选择整体静态烘焙。对背景依赖型混合、调整层等，不可假定“透明叠加”保真：应把依赖内容一并烘焙，或拒绝导出。若依赖组包含按钮，则无法同时保证组内视觉精确与按钮像素独立，须在报告中明确。

V1 序列采用 PNG + Unity Sprite 帧切换。这里的开销是硬门槛，不是可调预算：1920×1080 RGBA 每帧未压缩约 8.3 MB，60 帧即约 500 MB；ASTC/BC7（8 bit/像素）压缩后仍有约 125 MB，且压缩块会在 UI 渐变与光效边缘产生可见色块。由此确定几条不可协商的规则：

- **“只烘焙转场中真正发生变化的局部区域”与整画面烘焙并列，是 V1 的一等策略**，不是 P3 的优化项。整画面序列只在“依赖无法切分”时作为兜底。
- 预算检查必须给出具体数字（帧数 × 宽 × 高 × 4 字节为未压缩，× 1 字节为压缩后），并同时报告目标平台与目标构建的可用内存；超限时阻止导出，或要求降低分辨率、帧率、时长或烘焙区域。
- 序列在播放期间必须整段常驻内存（Sprite 换图不释放旧帧），因此不得把“分块流式加载”当成默认前提；若确有必要，须作为独立能力验证后再承诺。
- 透明视频解码的可行性评估从 P3 提前到 P2。若通过，作为高帧数场景的备选通道；在此之前不得假设任何目标平台支持透明视频。
- 图集优化仍属后续能力。

序列与终态资源必须使用相同色彩/透明度约定。

## 4. 架构和项目目录建议

```text
After Effects                         Unity Editor                    Unity Runtime
ScriptUI / ExtendScript exporter  →  manifest + PNG + report  →  importer → Prefab
预检 / 属性采样 / 安全渲染             校验 / 坐标转换 / 资源生成        AnimationClip
                                      版本化导入报告                    交接控制 / uGUI
```

```text
FeshX-MotionBridge/
  ae/                     # AE ScriptUI 面板及 ExtendScript 导出器
  unity/Packages/com.feshx.motionbridge/
    Editor/               # 校验、导入器、AnimationClip 与 Prefab 生成
    Runtime/              # 转场播放、状态切换等最小运行时
    Tests/                # 必要的导入、转换、播放测试
  schema/                 # 规范、JSON Schema、版本迁移说明、示例包
  fixtures/               # 自制/明确授权的测试工程和参考图
  docs/                   # 安装、使用、支持矩阵、许可
  THIRD_PARTY_NOTICES.md
  LICENSE
  README.md
```

AE 端先用 Adobe 支持的 ExtendScript + ScriptUI 面板，避免在 V1 同时实现多套 UI。文件写入需用户在 AE 首选项启用脚本写文件权限；提供本地安装与操作说明。[Adobe 脚本说明](https://helpx.adobe.com/after-effects/desktop/automate-in-after-effects/automate-animation/scripts.html) 渲染使用 AE 渲染队列和已验证的 RGBA PNG 输出模板，模板不可用时提示安装/选择，不能假定机器已配置。输出前检查所需字体、素材与插件；禁止悄悄更改原工程或原队列中的任务。

**逐层隔离渲染的实现约束**：AE 的渲染队列只能渲染整个合成，不存在“渲染单个图层”的 API。可编辑层的图只能通过“复制合成为 N 份临时合成、每份仅保留一个层启用”后逐份提交渲染队列获得。由此产生三个必须在预检中呈现的后果：

1. 层与层之间的效果依赖（调整层、轨道遮罩、混合模式、拾取引用）在隔离渲染时被切断——这正是“依赖组必须整体烘焙”的根本原因，不是可选的优化项。
2. 渲染时长与临时磁盘占用随“层数 × 帧数”增长，预检须给出预估耗时与体积，由用户确认后再执行。
3. 复制合成可能改变对外部合成、表达式与素材的引用上下文，P0 须验证副本内的解析结果与源工程一致；若不一致，改为逐帧切换层可见性并整段渲染（更慢但更保守）。

**迁移预留**：ExtendScript + ScriptUI 是 V1 的选择，但 Adobe 正把脚本能力移向 UXP。AE 端只承担“读工程、隔离渲染、写包”三件事，应集中到少数模块中，使未来迁移 UXP 的成本可控；不要把业务逻辑散落在面板 UI 代码里。

## 5. 中间数据格式：MotionBridge Bundle v1

### 5.1 设计原则

- 文件夹作为 V1 标准格式，必要时可压缩分发；manifest UTF-8 JSON，图片使用 PNG RGBA。Unity 不直接解析 AEP，也不依赖 Lottie 格式。
- 版本采用 `major.minor`：未知 major 拒绝导入；较新 minor 的未知可选字段可忽略，但未知必需能力须拒绝。JSON Schema 为语法基准，另有语义校验；schema 与实现共同版本化，提供示例和迁移测试。
- 资源路径仅允许相对 bundle 根目录，拒绝绝对路径、`..` 越界、重复 ID、引用缺失、循环父级、无效数值、异常大小和解压路径穿越。导出先写临时目录、校验完整后再发布；导入先做完整校验，在临时目录生成，成功后再提交，失败清理。
- ID 独立于显示名称：`sourceProjectId` 与 `compositionId` 稳定保存，`layerId` 利用支持版本中的 AE 持久 layer ID 并结合工程身份；复制/导入工程导致 ID 变化或冲突时提示重新关联，禁止只用层名匹配。导出器首次创建工程标识的持久化方式须在技术验证中确定；不得未经用户允许修改源工程。这里要正视一个直接冲突：AE 没有工程级 UUID 的 API，`layer.id`/`item.id` 只保证在单个工程内稳定。要跨版本关联同一工程，实际上只能把标识写进工程文件（隐藏层、注释或自定义元数据），而写入本身就是“修改源工程”。因此必须做成导出时的显式勾选项，并在导出报告中记录该工程已被写入标识；用户拒绝时降级为“只支持新版本导入”，禁止后台静默写入。

### 5.2 包结构

```text
MainMenu.motionbridge/
  manifest.json
  assets/
    background.png
    play.png
    settings.png
    transition/frame_000000.png
  reports/export-report.json
  reference/handoff.png       # 可选，用于对照
```

### 5.3 数据约定

- 合成记录设计尺寸、帧率有理数、显示起始时间、导出区间 `[start, end)` 和终态采样时间（秒）。层的 in/out 也是半开区间；是否显示以采样时可见性为准。终态默认选择区间内最后一个采样时间 `start + k/fps < end`，不是直接在 `end` 取样；支持手选有画面的稳定帧。
- 图层自上而下的 AE 层序及显式 parentId、类型、可见性、语义、素材引用、局部基准矩形、锚点、位置、缩放、旋转、透明度及动画轨道写入。每个资源带尺寸、内容 hash、相对路径、alpha 类型；序列含 frameCount、fps、起始时间及命名表。层序转换到 Unity 时，uGUI 同级后面的对象绘制在上面。
- 渲染到独立图片的可编辑层，图片应处于**图层局部坐标**，并记录局部裁切矩形及包含光效的边界；动画变换仅应用一次。不得对已包含合成世界变换的整画面图再次应用原始层变换。不能可靠提取局部图的层标记为需要烘焙或阻塞。
- V1 首先支持根级 2D 无父级图层；允许非渲染的标注组，但不承诺任意 AE 父级、预合成、collapse transformations 或嵌套非等比缩放产生的剪切。对此预检提示并选择烘焙/阻塞。图层顺序和按钮所属关系单独存储，不能靠 Transform 树默认推断绘制顺序。
- PNG 约定输出 **straight alpha**，透明区域的颜色、AE 工作色彩空间、输出色彩配置和 Unity sRGB/Linear 设定要记录并验证；任何 premultiplied 素材须明确转换或报错。通过对浅色、深色背景的截图发现黑边/白边，不能宣称所有项目颜色逐像素相同。
- 位图/形状/文字默认均可被栅格化；字体名和原始文本可作为可选元数据，但不承诺 TMP 字体、排版、换行、文字内容可编辑。

**局部图边界只能估算**：AE 无法给出“包含效果外扩的准确视觉边界”——`sourceRectAtTime()` 只反映源尺寸（文字/形状在计入外扩时可包含描边），辉光、投影、锐化等效果会向外扩散且随参数变化，运动模糊的外扩更是逐帧不同。因此裁切矩形只能由“源尺寸 + 可配置安全边距”推导，或由用户在预检中手动指定；边距不足会硬裁光效，过大则浪费显存与填充率。默认边距必须在 P0 用带辉光/投影的 fixture 标定，并逐层写入导出报告，注明是自动推导还是人工指定。

### 5.4 示例（字段展示，不是完整 JSON Schema）

```json
{
  "format": "feshx.motionbridge",
  "version": "1.0",
  "sourceProjectId": "project-uuid",
  "composition": {
    "id": "comp-1", "name": "MainMenu", "width": 1920, "height": 1080,
    "fps": { "numerator": 30, "denominator": 1 },
    "displayStartSeconds": 0, "rangeSeconds": [0, 2], "handoffSeconds": 1.966666667
  },
  "assets": [{ "id": "img-play", "path": "assets/play.png", "kind": "png", "width": 400, "height": 120, "alpha": "straight", "sha256": "<64 hex characters>" }],
  "layers": [{
    "id": "layer-42", "name": "Play", "parentId": null, "orderTopFirst": 1,
    "role": "button", "assetId": "img-play", "inSeconds": 0, "outSeconds": 2,
    "localImageRect": [0, 0, 400, 120], "anchor": [200, 60],
    "snapshot": { "position": [960, 720], "scalePercent": [100, 100], "rotationDegrees": 0, "opacityPercent": 100 },
    "tracks": [{ "property": "position", "interpolation": "sampled_linear", "samples": [{ "time": 0, "value": [960, 900] }, { "time": 1.966666667, "value": [960, 720] }] }]
  }],
  "transition": { "mode": "native" },
  "requiredFeatures": ["ui-image", "position-track", "button"]
}
```

示例仅说明结构；`<64 hex characters>` 是占位符，实际资源包必须填入真实 hash；示例轨道仅展示两个点，不代表逐帧采样。实现前须补全所有必需字段、动画属性类型、`samplingInterpolation` 与轨道插值定义、visibility 语义、序列结构、颜色信息、导入警告结构及 JSON Schema，不能把此示例当成完整契约。

## 6. Unity 构建规则

1. 建立固定设计分辨率的 Canvas 根节点；V1 验收先固定 `CanvasScaler` 的参考分辨率与运行分辨率一致，其他长宽比适配由使用者配置，不保证自动还原布局。
2. 以 AE 合成左上角为原点、X 向右/Y 向下。对于**无父级且锚点位于 Canvas 左上角**的节点，`anchoredPosition = (x, -y)`；Z 旋转取 `-AE_rotation`；缩放为百分比除以 100。所有公式须用实际 uGUI 坐标系验证，不得推广到未支持的嵌套矩阵。
3. 对源局部裁切矩形 `(left, top, width, height)` 和同一坐标空间的 AE 锚点 `(ax, ay)`，Unity pivot 为 `((ax-left)/width, 1-(ay-top)/height)`；pivot 可落在图片外。素材尺寸、trim 和局部 pivot 保持一致，防止位置偏移或光效被裁切。相反的 AE 层顺序映射到 Unity sibling order。
4. 为可见层建 `RectTransform + Image`；按层生成 CanvasGroup 或等价受控透明度组件。标记的按钮通过明确的按钮根节点和点击区域建 Button；图标/文字子图 Raycast Target 默认为关闭，避免遮挡按钮。事件不自动推断，供 Unity 用户绑定。透明度优先绑定 `CanvasGroup.m_Alpha` 而不是逐层 `Image.m_Color.a`：前者便于整组控制、曲线更稳定，也不受材质变体影响；代价是每个节点多一个组件，须同时设置 `blocksRaycasts` 与 `interactable`，避免整组透明时仍然拦截点击。若某层因特殊原因改用 Image 颜色 alpha，须在导入报告中注明实际绑定路径。
5. 动画结束时显式应用终态并停用驱动，避免 Animator 持续覆盖用户在运行中修改的属性。序列播放帧选择以导出时间基准计算，帧落后时按时间寻帧，而不是按 Update 次数递增；自然结束、跳过、重播、禁用/销毁均定义交接行为。V1 只保证自然结束与重播，其他动作需测试后明确策略。驱动剪辑的 Animator 必须设为 `cullingMode = AlwaysAnimate`：默认的“基于渲染器”在 Canvas 被裁剪或移出屏幕时会停止求值，在 UI 上表现为“动画偶尔不播”，且难以复现。同时关闭 `applyRootMotion`，并把脚本更新与 Animator 求值的顺序固定下来（先求值、后采样终态）。
6. **生成结构固定为“用户外壳 + 生成子树”两层。** 工具产出两样东西：其一是版本化的生成子树 Prefab（写入 `Generated/<version>/…`，每次导入新建、从不覆盖）；其二是首次导入时创建一次的“外壳”Prefab（根节点 + 用于挂载子树的占位节点 + MotionBridge 组件），此后归用户所有，工具不再写入。用户的按钮回调、业务脚本和额外组件都挂在外壳上；工具只提供“切换子树版本”的操作和变更清单，由用户确认后再重建外壳中的引用。这样重导时用户改动天然保留，不必把“自动合并”推迟到 P3 才解决。

   生成节点 ID 存储在组件中，供未来按 ID 合并变更使用。V1 仍不自动覆盖、合并或删除已有资源，也不修改场景。

## 7. 开发阶段与验收

以下规模估算基于一名同时熟悉 AE 脚本与 Unity 编辑器扩展的开发者：P0 约 2–3 周；P1 到可供设计师日常使用约 2–3 个月；P2 另需 1 个月上下。风险主要不在架构，而在 P1 的细节打磨（pivot、扩边、alpha、版本化导入与子树切换）。若只有单人且需要并行其他项目，应按此倍数上浮。

### P0：技术验证（先于全面开发）

- 在目标 AE/Unity 版本做最小竖切：导出 3 个独立 PNG、图层数据和位置轨道，Unity 重建及播放。
- **四条决定 V1 支持范围的硬约束必须单独验证，任一不成立都要改写范围，不能用近似绕过**：
  1. **隔离渲染**：验证“复制 N 份临时合成、逐层启用后提交渲染队列”是否可行，效果依赖被切断后的视觉差异能否被预检正确识别；实测 20 层 × 60 帧的渲染耗时与临时体积，形成预检的预估模型。
  2. **局部图边界**：用带辉光、投影、运动模糊的层标定安全边距，确认既不硬裁光效也不过度膨胀；同时确认 `sourceRectAtTime()` 在目标版本的可用范围与局限。
  3. **运动模糊**：确认带运动模糊的层在隔离渲染下的输出形态，并定下该层的处理规则（逐帧烘焙，还是禁止原生/阻止导出）。
  4. **序列内存**：以 1920×1080、60 帧实测整段 Sprite 序列在目标机构建上的峰值内存，产出可执行的分辨率/帧率/局部区域预算。
- 同时验证：AE 输出模板可配置性、透明度与色彩约定、节点坐标/pivot 公式、导出时临时副本与渲染队列恢复、工程标识持久化（须用户授权）、以及两种 `samplingInterpolation` 的实际观感差异。
- 做一个含复杂转场的序列→分层终态交接样例，测峰值内存和误差。任一基础假设不成立则调整方案和支持范围，不用静默近似冒充支持。

### P1：可用 MVP

- AE 面板：选合成和时间范围、设置终态帧、标注 button、预检、导出与报告。
- 标注项：button、可选的 **9-slice 边距**（不提供则须在支持矩阵中写明“终态 UI 锁定在设计分辨率，栅格按钮无法随窗口拉伸”）、可选的逐层安全边距覆盖、可选的运动模糊处理方式。
- V1 schema/校验器；仅根级可分离 2D 层；位置/缩放/旋转/透明度轨道；静态栅格图片；显式记录 `samplingInterpolation`。
- Unity 编辑器：导入、创建 Prefab 和 AnimationClip、版本化输出，并按第 6 节第 6 条落地“用户外壳 + 生成子树”结构；运行时：播放、终态保持、按钮启用。
- 交付自制示例工程、安装文档、最小测试和已知限制。

### P2：复杂转场

- 用户指定整段或独立组生成 PNG 序列、预估资源、播放与交接验证；背景依赖检测、组烘焙和拒绝机制。
- **局部区域烘焙**作为与整画面烘焙并列的一等选项，包含区域自动推导（按层包围盒并集）与手动指定两条路径。
- 透明视频解码可行性评估；通过则作为高帧数场景的备选通道。
- 导出参考帧、差异报告；补齐常见失败诊断与导入回滚。

### P3：扩展（另行排期）

- 安全的 ID 增量合并、parent/precomp、可编辑文本、更多混合/遮罩、图集与压缩、macOS、UI Toolkit、自动化发布。每项先验证数据与许可，再扩大支持矩阵。

### 验收测试

- 使用自制 AE fixture：背景、两个独立按钮、非居中锚点、旋转和缩放、透明边缘及复杂转场；分别覆盖 native 和烘焙交接。父级/跨层依赖作为拒绝或烘焙提示测试，不假装 V1 已支持。
- 固定相同分辨率、色彩设置与透明背景，比较 AE 和 Unity 的首帧、中间帧、交接帧及终态；位置误差目标 ≤1 px。图像阈值以同平台基线先标定，建议初始目标平均通道误差 ≤2/255、99% 像素通道误差 ≤8/255；因抗锯齿/色彩差异未达标要记录原因而非降低标准掩盖缺陷。对照必须按导出报告声明的 `samplingInterpolation` 进行：`hold` 下应与 AE 逐帧一致，`linear` 下允许插值更平滑；两者不得互相判为缺陷，也不得把“更平滑”当成“一致”。
- 检查交接前后连续帧无闪烁或双重叠加，播放期间按钮不触发，交接后两个按钮分别触发；最终层可单独移动、替图、加材质/组件，动画不再覆写终态上的运行时改动。
- 检查 duplicate name、ID 冲突、缺图、非法路径、错误版本、零尺寸、损坏文件、取消和渲染失败；不得留下半成品或破坏源工程/原 Unity 资源。再次导入同包应生成独立版本，外壳 Prefab 不被写入，原场景回调和修改仍在；切换生成子树版本后，按钮回调仍指向正确对象。
- 对采样动画检查采样点和半帧；复杂缓动偏差超阈值时提示提高采样率。检查大序列的体积和内存预算、目标平台构建和播放。
- 专项回归：带运动模糊的层必须按预检规则处理（烘焙或阻止导出），不得出现模糊被缩放放大；带辉光/投影的层在安全边距下不被裁切；导入报告给出的内存预算与实测峰值偏差控制在 20% 以内。

## 8. 可参考的 GitHub 项目与许可

原则：优先借鉴思路或复用少量明确授权的代码，不以第三方运行时作为 V1 必需依赖。下列许可仅针对链接所示仓库相应许可文件，实际使用前应固定 commit 并逐项检查子目录、依赖、字体、示例素材、商标及许可证更新；保留版权声明和许可文本。开源许可证不等于素材、Adobe 软件或所有商标都有商用授权。

- [OliverTaki/ae-export-layers](https://github.com/OliverTaki/ae-export-layers)：MIT，按 AE 图层分别渲染并记录部分参数；最贴近分层导出需求，可先评估其渲染队列和模板管理，再按本方案重写局部坐标、透明度、交接与依赖检测；它本身不保证跨层效果可以独立拆分。
- [Experience-Monks/ae-to-json](https://github.com/Experience-Monks/ae-to-json)：MIT，将 AE 工程信息序列化为 JSON，可研究图层遍历及序列化；不是 Unity UI 导入成品，需验证当前 AE 版本的兼容性。
- [SubjectNerd-Unity/Psd2UnityImporter](https://github.com/SubjectNerd-Unity/Psd2UnityImporter)：MIT，可研究 Unity 中 PSD 图层与布局重建；主要支持栅格层，不解决 AE 动画。仓库引用的 PSD Parser 等依赖需逐项核对许可，不能只看项目根目录。
- [airbnb/lottie-web / Bodymovin](https://github.com/airbnb/lottie-web)：[MIT 许可证](https://github.com/airbnb/lottie-web/blob/master/LICENSE.md)。AE 导出、关键帧采样、效果支持矩阵方面值得研究；MIT 通常允许修改、商业使用和再分发，需保留版权及许可。Lottie 是播放格式，不天然提供可编辑 uGUI 层、按钮重建或完整 AE 特效；不建议直接把它当 MotionBridge 数据契约。
- [leetful/u.movin](https://github.com/leetful/u.movin)：MIT；Unity 使用 Bodymovin 数据渲染部分 AE 形状动画，可用于评估坐标与曲线的实现；其自身列出预合成、遮罩、混合模式等限制。使用前必须检查仓库根目录许可证及依赖的 Unity Vector Graphics 包许可和当前兼容性，若无明确许可不得复制代码；也不能假设它生成原生 uGUI AnimationClip。

### 上传 GitHub 建议

自有代码可选择 MIT 或 Apache-2.0（由项目所有者决定）；实际发布时添加 LICENSE、第三方 NOTICE、具体 commit/版本及许可证副本，记录代码来源与改动；不要将付费插件、商业字体、客户 AEP、受限图片或未授权安装文件上传。依赖项目若是 GPL 等强 copyleft，先评估其分发义务和兼容性，再决定是否引入。此方案不构成法律意见。

## 9. Agent 执行说明

- 开始编码前先检查仓库现状、Unity/AE 实际版本和授权、项目级约束；不要创建或覆盖用户已有工程。
- 优先完成 P0 竖切，确认支持矩阵和数据约定，再实现 P1；若需求、软件环境或实际 AE API 不支持某项，写明阻塞和可验证的替代方案。
- P0 的四条硬约束（隔离渲染、局部图边界、运动模糊、序列内存）未全部通过前，不要固化 schema 或开始 P1 的界面工作；通过后若有范围调整，先更新本文档的支持矩阵再写代码。
- 在 schema 中保持源数据与 Unity 派生数据的职责清晰；所有导入必须可重复、可诊断、可回滚；测试结果和未支持内容写进文档。
- 原生和烘焙必须在导出报告中逐层可追踪，未经用户确认不要把可交互层合并为不可拆分的画面。

## 10. 主要资料

- [Adobe：AE 脚本](https://helpx.adobe.com/after-effects/desktop/automate-in-after-effects/automate-animation/scripts.html)
- [Adobe：渲染队列及输出模块](https://helpx.adobe.com/after-effects/desktop/render-and-export/basics-of-rendering-and-exporting/basics-rendering-exporting.html)
- [Adobe：单帧和 Photoshop 图层导出](https://helpx.adobe.com/after-effects/desktop/render-and-export/render-and-export-images/rendering-exporting-still-images-still.html)
- [Adobe：混合模式](https://helpx.adobe.com/my_en/after-effects/desktop/work-with-layers/work-with-layer-blending-modes/blending-modes-layer-styles.html)
- [Adobe：轨道遮罩](https://helpx.adobe.com/after-effects/desktop/work-with-transparency-and-compositing/work-with-track-mattes-and-traveling-mattes/track-mattes-and-traveling-mattes.html)
- [Unity：RectTransform](https://docs.unity3d.com/ScriptReference/RectTransform.html)
- [Unity：AnimationUtility.SetEditorCurves](https://docs.unity3d.com/ScriptReference/AnimationUtility.SetEditorCurves.html)

