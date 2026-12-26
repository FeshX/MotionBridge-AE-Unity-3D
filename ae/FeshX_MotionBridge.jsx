/* FeshX MotionBridge ScriptUI panel. Backend scripts live beside it or in MotionBridge/. */
(function (host) {
    var scriptFolder = new File($.fileName).parent;
    var lastPath = "";
    var panel = (host instanceof Panel) ? host : new Window("palette", "MotionBridge | AE → Unity 3D", undefined, { resizeable: true });
    panel.orientation = "column";
    panel.alignChildren = ["fill", "top"];
    panel.spacing = 8;
    panel.margins = 12;

    // BEGIN GENERATED LOCALE
    var english = {
        "多个 3D 平面的遮挡和层序尚未验证": "Occlusion and layer order across multiple 3D planes are unverified.",
        "完成": "Done",
        "无法写入预检报告: ": "Could not write the preflight report: ",
        "请先在 AE 中选中或打开要测试的合成": "Open or select a composition in After Effects.",
        "只读预检完成。": "Preflight complete. The project was not modified.",
        "MotionBridge 只读预检完成。\n": "MotionBridge preflight complete.\n",
        "MotionBridge 只读预检失败：": "MotionBridge preflight failed: ",
        "数值无效": "Invalid number",
        "无法创建目录: ": "Could not create folder: ",
        "无法写入文件: ": "Could not write file: ",
        "PNG 写入未完成: ": "PNG write did not finish: ",
        "无法读取 PNG: ": "Could not read PNG: ",
        "PNG 文件不完整": "Incomplete PNG file",
        "PNG 签名错误": "Invalid PNG signature",
        "PNG 缺少 IHDR": "Missing PNG IHDR chunk",
        "PNG 不是合成全分辨率: ": "Expected a full-resolution PNG. Received ",
        "PNG 未包含可验证的 alpha 通道（色彩类型 ": "Cannot verify PNG alpha. Color type (",
        "请先打开工程": "Open a project first.",
        "请先打开或选中要烘焙的合成": "Open or select the composition to bake.",
        "合成尺寸、时长、帧率或当前时间无效": "Invalid composition dimensions, duration, frame rate or current time.",
        "只支持方形像素合成": "Only square pixels are supported.",
        "选择 MotionBridge 整帧烘焙的输出目录": "Choose a folder for the baked frame",
        "输出目录不存在: ": "Output folder not found: ",
        "无法创建独立输出目录: ": "Cannot create a new output folder: ",
        "无法复制参考图": "Cannot copy the reference image.",
        "整帧烘焙完成（仅视觉，单张 2D 图像；不含原生 3D、独立图层或交互）。\n": "Frame baked as a single 2D image without editable layers, a camera or interactions.\n",
        "整帧烘焙失败: ": "Frame bake failed: ",
        "\n不完整输出: ": "\nIncomplete output: ",
        "请打开目标合成。": "Open the target composition.",
        "选择运动数据的输出目录": "Select a folder for motion samples",
        "请按相机切换点分割工作区。": "Split the work area at each camera cut.",
        "工作区内没有可采样的可见图层。": "No visible layers to sample in the work area.",
        "请为 3D 图层添加贯穿工作区的相机。": "Add a camera that spans the entire work area for the 3D layers.",
        "已采样 ": "Sampled ",
        " 帧，包含 ": " frames with ",
        " 条图层和相机记录。素材需要单独绑定。": " layer and camera entries. Bind artwork separately.",
        "已导出运动采样\n": "Motion samples exported\n",
        "无法导出非有限数值: ": "Cannot export a non-finite number: ",
        "缺少变换属性 ": "Missing transform property ",
        "变换属性为空: ": "Empty transform property: ",
        "无法采样变换 ": "Cannot sample transform ",
        "实验视频路径要求素材包含视频流": "The experimental video workflow requires a video stream.",
        "实验视频路径要求 8 位且不启用线性混合或线性工作空间": "Video requires 8 bpc with linear blending and linear working space disabled.",
        "实验视频路径不支持代理或无法确认代理状态": "Proxies must be off and their state must be known.",
        "实验视频路径只接受无 alpha 的素材": "Video sources must have no alpha channel.",
        "实验视频路径不支持场分离、去除下拉或无法确认其设置": "Field separation and pulldown removal must both be off and verifiable.",
        "实验视频路径不支持循环或无法确认循环次数": "Video looping must be off and the loop count must be known.",
        "实验视频路径不支持解释帧率或无法确认解释设置": "Unsupported or unknown frame rate interpretation.",
        "实验视频路径要求素材和合成帧率一致且解释帧率已知": "The source and composition frame rates must match. Verify the interpreted rate.",
        "实验视频路径暂不支持时间重映射、时间拉伸、非零起始时间或无法确认这些设置": "Video requires no time remapping, no stretch and a zero start time. Verify these settings.",
        "无法确认视频解释与时间设置: ": "Could not verify footage interpretation and timing: ",
        "无法读取渲染的 PNG: ": "Cannot read the rendered PNG: ",
        "渲染结果不是有效的 PNG: ": "Invalid render output. Expected a PNG: ",
        "PNG 分辨率错误: ": "Wrong PNG resolution: ",
        "，预期 ": ", expected ",
        "无法重置素材提取用的变换属性": "Cannot reset the transform for artwork extraction.",
        "无法关闭素材提取副本的表达式": "Cannot disable expressions in the extraction copy.",
        "无法确认素材提取副本的自动朝向设置": "Cannot verify auto-orientation in the extraction copy.",
        "无法关闭素材提取副本的自动朝向": "Cannot disable auto-orientation in the extraction copy.",
        "AE 表达式错误: ": "AE expression error: ",
        "AE 表达式没有返回 3D 向量: ": "Expected a 3D vector from the AE expression: ",
        "AE 表达式返回非有限值: ": "AE expression returned a non-finite value: ",
        "无法读取相机属性: ": "Cannot read camera property: ",
        "请选择至少一个外层 3D 预合成作为按钮": "Select at least one top-level 3D precomp to use as a button.",
        "分层交接帧需要有效的方形像素合成、最大 8192 像素边长和关闭工作色彩空间": "A layered handoff requires square pixels, a maximum side of 8192 px and no working color space.",
        "分层交接帧需要经典 3D 渲染器": "Use the Classic 3D renderer for layered handoff.",
        "请关闭独奏和当前帧的外层 3D 灯光": "Disable solo and any top-level 3D lights active on this frame.",
        "分层交接帧需要一台活动相机并关闭景深": "Layered handoff requires one active camera with depth of field disabled.",
        "按钮图层索引无效": "Invalid button layer index.",
        "所选图层必须是可独立烘焙的普通外层 3D 预合成：": "Select a normal top-level 3D precomp that can be baked in isolation: ",
        "无法创建分层交接帧目录": "Cannot create the layered handoff folder.",
        "相机的世界基或 Zoom 超出支持范围": "Camera basis or Zoom outside the supported range.",
        "按钮在交接帧完全透明：": "This button is fully transparent on the handoff frame: ",
        "按钮包含剪切、镜像或退化变换：": "This button has shear, mirroring or a degenerate transform: ",
        "按钮超出相机裁剪范围：": "Button outside the camera clipping range: ",
        "预合成源时间超出范围：": "Precomp source time out of range: ",
        "分层交接帧已导出，按钮 ": "Exported a layered handoff with ",
        " 个。请在 Unity 查看参考帧误差和点击区域。": " button(s). Check the reference frame and hit areas in Unity.",
        "请先在 AE 中选中或打开要导出的合成": "Open or select the composition to export in AE.",
        "选择 MotionBridge bundle 的导出上级目录": "Choose a parent folder for the MotionBridge bundle",
        "合成尺寸、时长、帧率或当前帧无效": "Invalid composition dimensions, duration, frame rate or current frame.",
        "项目启用了工作色彩空间，PNG 色彩解释尚未验证": "Working color space enabled. PNG color interpretation has not been verified.",
        "无法读取项目色彩空间": "Could not read the project color space.",
        "存在独奏图层；当前 POC 不推断独奏后的可见性": "Solo layers detected. Disable solo before exporting.",
        "音频层不导出视觉资产": "Audio layers have no visual output.",
        "被过滤图层包含调整层或轨道遮罩依赖": "An excluded layer affects adjustment layers or track mattes.",
        "由 FESHX_MB_LAYER_NAMES 过滤": "Filtered by FESHX_MB_LAYER_NAMES.",
        "当前帧不在图层有效区间": "Current frame outside the layer's active interval.",
        "灯光不能映射到当前 Unity POC": "This Unity workflow does not support lights.",
        "Fill 效果保留为原生素材，Unity 可用 Fill Shader 重建": "Original artwork retained. Unity can reconstruct Fill with a shader.",
        "逐层烘焙保留当前帧的 AE 效果；跨层关系按单层隔离渲染": "Isolated baking preserves the current frame's effects. Cross-layer effects may differ.",
        "存在父子关系，当前 POC 不导出父级链": "Parent chains are unsupported for this export mode.",
        "调整层会跨图层影响结果": "Adjustment layers affect other layers.",
        "非普通混合模式无法安全拆层": "Non-normal blending prevents safe separation.",
        "轨道遮罩依赖相邻图层": "This track matte depends on an adjacent layer.",
        "轨道遮罩依赖其他图层": "This track matte depends on another layer.",
        "折叠变换无法安全拆分": "Cannot safely separate collapsed transformations.",
        "保留透明度依赖底层图像": "Preserve Underlying Transparency depends on layers below.",
        "帧混合未验证": "Frame blending has not been verified.",
        "分离维度的位置暂不支持": "Separated position dimensions are unsupported.",
        "图层含效果，将使用 AE 隔离渲染保留视觉结果": "AE will render this layer in isolation to preserve its effects.",
        "图层含蒙版，将使用 AE 隔离渲染保留视觉结果": "AE will render this layer in isolation to preserve its masks.",
        "运动模糊暂不支持": "Motion blur is unsupported.",
        "素材尺寸或像素纵横比不受支持": "Unsupported source dimensions or pixel aspect ratio.",
        "实验视频路径只接受合成帧边界上的时间": "Video export requires a composition frame boundary.",
        "3D 图层将烘焙为屏幕空间 PNG，不保留可编辑的 3D 平面": "The 3D layer will be baked to a screen-space PNG without editable 3D geometry.",
        "源素材文件不存在": "Source file missing.",
        "动态素材必须是可读取的 Footage 文件": "Animated sources require readable footage files.",
        "只支持直通 alpha；忽略或预乘 alpha 无法直接复制": "Direct copy requires straight alpha. Ignored and premultiplied alpha are unsupported.",
        "无法读取 PNG alpha 解释": "Could not read PNG alpha interpretation.",
        "整幅合成烘焙的按钮命中区域会覆盖全屏；请使用独立 PNG": "This baked button would cover the entire screen. Supply an isolated PNG.",
        "没有可导出的视觉图层": "No visual layers to export.",
        "混合 2D/3D 的屏幕空间及层序尚未验证": "Mixed 2D and 3D screen coordinates and layer order are unverified.",
        "3D 渲染器标识尚未验证: ": "Unverified 3D renderer: ",
        "存在 3D 图层时必须恰好有一台启用相机": "3D layers require exactly one enabled camera.",
        "当前 POC 只接受一台相机": "Only one camera is supported.",
        "无法确认相机景深设置": "Could not verify camera depth of field.",
        "相机景深尚未支持": "Camera depth of field is unsupported.",
        "预检失败，共 ": "Preflight failed with ",
        " 个错误；请查看 status/static-preflight-*.json": " error(s). See status/static-preflight-*.json",
        "相机世界空间基必须正交且为单位长度；不支持缩放、镜像或剪切": "The camera basis must be orthonormal. Scale, mirroring and shear are unsupported.",
        "相机 zoom 无效": "Invalid camera Zoom.",
        "无法创建导出目录: ": "Cannot create export folder: ",
        "视频源时间超出素材范围或时长不可确认: ": "Unknown footage duration or video source time out of range: ",
        "复制 PNG 失败: ": "Cannot copy PNG: ",
        "3D 图层无法安全保留为 Unity 平面: ": "Cannot preserve this 3D layer as a Unity plane: ",
        "3D 图层存在退化、镜像或剪切基: ": "Degenerate, mirrored or sheared 3D layer basis: ",
        "3D 图层超出 Unity 相机裁剪范围: ": "3D layer outside Unity camera clipping range: ",
        "运动数值无效": "Invalid motion value",
        "合成无效: ": "Invalid comp: ",
        "请使用方形像素并选择有效图层。": "Non-square pixels or empty pass",
        "采样前请按相机切换点分段。": "Split at camera cuts before sampling",
        "无效采样 ": "Invalid sample ",
        "采样字段为空，帧号 ": "Empty field in sample ",
        "导出范围无效。": "Invalid export range",
        "请选择新的输出路径。": "Choose a new output path",
        "无法完成文件写入。": "Cannot finalize file",
        "静态图层已导出\n": "Static layer bundle exported:\n",
        "\n图层数: ": "\nLayers: ",
        "\n帧: ": "\nFrame: ",
        "MotionBridge 静帧导出失败: ": "MotionBridge static export failed: ",
        "支持静帧、分层交接和工作区 3D 运动采样（实验）。": "Export stills, layered handoffs and sampled 3D motion (experimental).",
        "当前合成": "Active composition",
        "请在 AE 中打开合成，然后刷新。": "Open a composition in After Effects and refresh.",
        "刷新合成和选中图层": "Refresh composition and selection",
        "导出设置": "Export settings",
        "图层范围": "Layer range",
        "全部可见图层": "All visible layers",
        "AE 中当前选中的图层": "Selected layers in AE",
        "报告及 bundle 的输出目录": "Output folder for reports and bundles",
        "选择…": "Browse…",
        "按钮图层名称以 [button] 开头。带填充、蒙版、预合成和文字/形状效果的图层默认由 AE 隔离渲染为视觉 PNG。Fill Shader 候选只对带 PNG 源素材的简单 Fill 生效，其他图层继续自动回退到 AE 烘焙。": "Prefix button layers with [button]. AE bakes masks, precomps and complex effects into PNGs. Fill Shader keeps simple fills on PNG layers editable.",
        "只读预检": "Preflight",
        "导出当前帧": "Export current frame",
        "打开结果位置": "Open output",
        "整帧烘焙（仅视觉）": "Bake full frame",
        "逐层视觉烘焙": "Bake layers",
        "Fill Shader 候选": "Fill Shader",
        "导出分层交接帧（所选预合成为按钮）": "Export layered handoff · Selected precomps as buttons",
        "导出工作区运动采样（实验）": "Sample work area motion (experimental)",
        "状态": "Status",
        "就绪。先选择合成和输出目录。": "Ready. Choose a composition and an output folder.",
        "未找到当前合成。请打开或选中一个合成。": "Open or select a composition in After Effects.",
        "没有可读取的图层。": "No layers available.",
        " fps\n当前时间: ": " fps\nTime: ",
        " 秒  |  图层: ": " s  |  Layers: ",
        "已选 ": "Selected ",
        " 层: ": " layer(s): ",
        "AE 中未选中图层。": "No layers selected in AE.",
        "请选择已存在的输出目录。": "Choose an existing output folder.",
        "找不到配套脚本: ": "Companion script not found: ",
        "\n请将配套脚本放在面板旁或 MotionBridge 子目录。": "\nPlace the scripts beside the panel or in its MotionBridge subfolder.",
        "无法读取配套脚本: ": "Cannot read companion script: ",
        "脚本未返回结果，请检查 AE 脚本权限和配套文件。": "No result returned. Check script permissions and companion files.",
        "失败": "Failed",
        "\n\n位置: ": "\n\nLocation: ",
        "请先在 AE 中打开或选中合成。": "Open or select a composition in AE first.",
        "正在只读预检整个合成…": "Checking the entire composition without making changes…",
        "请至少选择一个需要采样的图层。": "Select at least one layer to sample.",
        "采样当前合成工作区的图层和相机变换，输出 JSON。素材、效果和嵌套合成需要单独处理。\n\n采样会临时复制合成，可能使工程显示为已修改。请使用工程副本。\n\n继续采样？": "Sample the layer and camera transforms in the current work area to JSON? Bind artwork, effects and nested compositions separately.\n\nUse a project copy. Temporary compositions may mark it as modified.",
        "正在逐帧采样当前合成的工作区…": "Sampling the work area frame by frame…",
        "请在 AE 中选择要成为按钮的外层 3D 预合成。": "Select the top-level 3D precomps to use as buttons.",
        "正在渲染分层交接帧…": "Rendering the layered handoff…",
        "逐层视觉烘焙会把当前帧的每个可见图层分别交给 AE 隔离渲染，保留填充、蒙版、预合成和文字效果。结果使用屏幕空间 PNG，不保留可编辑的 3D 平面或相机。父级和轨道遮罩按单层隔离渲染，可能产生跨层差异。\n\n请在工程副本中操作。\n\n继续烘焙当前帧？": "Bake each visible layer at this frame to a screen-space PNG? Isolated renders preserve fills, masks, precomps and text effects. They omit editable 3D planes and cameras. Parenting and mattes may look different.\n\nUse a project copy.",
        "正在逐层烘焙当前帧，AE 可能暂时无响应…": "Baking individual layers. AE may pause briefly…",
        "整帧烘焙已在目标工程副本中完成 AE→Unity 实机验收。它会将当前合成保存为一张 2D 图像，包含视频当前帧和 AE 渲染效果；结果不包含可编辑的 3D 图层、相机或独立交互。图层范围设置不适用。\n\n导出会创建和清理临时合成，可能使工程显示为已修改，请在工程副本中操作。\n\n继续烘焙当前帧？": "Render the entire composition to a single 2D image? This includes current video frames and effects, without an editable camera, layers or buttons. Layer range is ignored.\n\nUse a project copy. Temporary compositions may mark it as modified.",
        "正在以全分辨率烘焙整个合成的当前帧…": "Baking the full frame at composition resolution…",
        "Fill Shader 候选只保留带 PNG 源素材的简单 Fill 图层为原生 2D/3D 图层。文字、预合成、蒙版和其他效果仍会自动使用 AE 烘焙，不保证复杂跨层关系。\n\n请在工程副本中操作。\n\n继续导出当前帧？": "Export simple fills on PNG layers for native 2D or 3D playback? AE bakes text, precomps, masks and other effects. Cross-layer effects may differ.\n\nUse a project copy.",
        "正在导出 Fill Shader 候选图层，复杂图层会自动回退到 AE 烘焙…": "Exporting Fill Shader candidates and baking complex layers…",
        "请选择至少一个 AE 图层，或将范围改为全部可见图层。": "Select at least one layer or choose All visible layers.",
        "导出会创建和清理临时合成，可能使工程显示为已修改。请在工程副本中操作。\n\n继续导出当前帧？": "Export the current frame? Temporary compositions may mark the project as modified.\n\nUse a project copy.",
        "正在预检并导出当前帧，AE 可能暂时无响应…": "Checking and exporting the current frame. AE may pause briefly…",
        "失败\n": "Failed\n",
        "选择 MotionBridge 输出目录": "Choose the MotionBridge output folder",
        "无法打开目录: ": "Cannot open folder: ",
        "无法打开结果位置\n": "Cannot open output\n",
        "上次输出": "Last output",
        "无法保存偏好，本次切换仅在当前面板有效。": "Could not save this choice. It applies to this panel only."
    };
    // END GENERATED LOCALE
    var section = "FeshX.MotionBridge";
    var preferences = ["auto", "zh-CN", "en"];
    var mode = 0;
    try {
        if (app.settings.haveSetting(section, "language")) {
            var saved = app.settings.getSetting(section, "language");
            if (saved === "zh-CN") { mode = 1; }
            if (saved === "en") { mode = 2; }
        }
    } catch (ignored) {}
    function useChinese() {
        return mode === 1 || (mode === 0 && /^zh($|[_-])/i.test(String($.locale || app.isoLanguage || "")));
    }
    function tr(text) {
        return !useChinese() && english.hasOwnProperty(text) ? english[text] : text;
    }
    var localized = [];
    function label(parent, type, text, flags) {
        var control = parent.add(type, undefined, tr(text), flags);
        localized.push({ control: control, source: text });
        return control;
    }
    var header = panel.add("group");
    header.alignment = ["fill", "top"];
    header.alignChildren = ["left", "center"];
    var heading = header.add("statictext", undefined, "MotionBridge  |  AE → Unity 3D");
    heading.alignment = ["fill", "center"];
    var language = header.add("dropdownlist", undefined, ["Auto / 自动", "简体中文", "English"]);
    language.selection = mode;
    language.preferredSize.width = 118;
    var scope = label(panel, "statictext", "支持静帧、分层交接和工作区 3D 运动采样（实验）。", { multiline: true });
    scope.preferredSize = [408, 34];
    var compositionBox = label(panel, "panel", "当前合成");
    compositionBox.orientation = "column";
    compositionBox.alignChildren = ["fill", "top"];
    var compositionText = label(compositionBox, "statictext", "请在 AE 中打开合成，然后刷新。", { multiline: true });
    compositionText.preferredSize.height = 42;
    var refreshButton = label(compositionBox, "button", "刷新合成和选中图层");

    var exportBox = label(panel, "panel", "导出设置");
    exportBox.orientation = "column";
    exportBox.alignChildren = ["fill", "top"];
    label(exportBox, "statictext", "图层范围");
    var layerMode = exportBox.add("dropdownlist", undefined, [tr("全部可见图层"), tr("AE 中当前选中的图层")]);
    layerMode.selection = 0;
    var selectionText = exportBox.add("statictext", undefined, "", { multiline: true });
    selectionText.preferredSize.height = 36;
    label(exportBox, "statictext", "报告及 bundle 的输出目录");
    var folderRow = exportBox.add("group");
    folderRow.alignChildren = ["fill", "center"];
    var folderText = folderRow.add("edittext", undefined, Folder.myDocuments.fsName);
    folderText.characters = 28;
    folderText.alignment = ["fill", "center"];
    var browseButton = label(folderRow, "button", "选择…");
    var note = label(exportBox, "statictext", "按钮图层名称以 [button] 开头。带填充、蒙版、预合成和文字/形状效果的图层默认由 AE 隔离渲染为视觉 PNG。Fill Shader 候选只对带 PNG 源素材的简单 Fill 生效，其他图层继续自动回退到 AE 烘焙。", { multiline: true });
    note.preferredSize.height = 62;
    note.preferredSize.width = 408;

    var actionRow = panel.add("group");
    actionRow.alignment = ["fill", "top"];
    var preflightButton = label(actionRow, "button", "只读预检");
    var exportButton = label(actionRow, "button", "导出当前帧");
    var openButton = label(actionRow, "button", "打开结果位置");
    var bakeRow = panel.add("group");
    bakeRow.alignment = ["fill", "top"];
    var bakedButton = label(bakeRow, "button", "整帧烘焙（仅视觉）");
    var bakedLayersButton = label(bakeRow, "button", "逐层视觉烘焙");
    var shaderEffectsButton = label(bakeRow, "button", "Fill Shader 候选");
    var handoffButton = label(panel, "button", "导出分层交接帧（所选预合成为按钮）");
    var motionButton = label(panel, "button", "导出工作区运动采样（实验）");
    var rows = [actionRow, bakeRow];
    for (var r = 0; r < rows.length; r++) {
        rows[r].alignChildren = ["fill", "center"];
        for (var c = 0; c < rows[r].children.length; c++) {
            rows[r].children[c].preferredSize.width = 134;
        }
    }
    var statusBox = label(panel, "panel", "状态");
    statusBox.orientation = "column";
    statusBox.alignChildren = ["fill", "fill"];
    statusBox.alignment = ["fill", "fill"];
    var status = statusBox.add("edittext", undefined, tr("就绪。先选择合成和输出目录。"), { multiline: true, readonly: true, scrolling: true });
    status.preferredSize = [408, 92];
    status.alignment = ["fill", "fill"];

    language.onChange = function () {
        if (!language.selection || language.selection.index === mode) { return; }
        mode = language.selection.index;
        var remembered = true;
        try { app.settings.saveSetting(section, "language", preferences[mode]); }
        catch (ignored) { remembered = false; }
        for (var j = 0; j < localized.length; j++) {
            localized[j].control.text = tr(localized[j].source);
        }
        layerMode.items[0].text = tr("全部可见图层");
        layerMode.items[1].text = tr("AE 中当前选中的图层");
        refresh();
        status.text = lastPath ? tr("上次输出") + "\n" + lastPath : tr("就绪。先选择合成和输出目录。");
        if (!remembered) { status.text += "\n" + tr("无法保存偏好，本次切换仅在当前面板有效。"); }
        panel.layout.layout(true);
        panel.layout.resize();
    };
    function activeComp() {
        return app.project && app.project.activeItem instanceof CompItem ? app.project.activeItem : null;
    }
    function refresh() {
        var comp = activeComp();
        if (!comp) {
            compositionText.text = tr("未找到当前合成。请打开或选中一个合成。");
            selectionText.text = tr("没有可读取的图层。");
            return;
        }
        var selected = comp.selectedLayers;
        var names = [];
        for (var i = 0; i < selected.length; i++) { names.push("#" + selected[i].index + " " + selected[i].name); }
        compositionText.text = comp.name + "  |  " + comp.width + " × " + comp.height + "  |  " + comp.frameRate + tr(" fps\n当前时间: ") + comp.time.toFixed(3) + tr(" 秒  |  图层: ") + comp.numLayers;
        selectionText.text = selected.length ? tr("已选 ") + selected.length + tr(" 层: ") + names.join(useChinese() ? "、" : ", ") : tr("AE 中未选中图层。");
    }
    function outputFolder() {
        var folder = new Folder(folderText.text);
        if (!folderText.text || !folder.exists) { throw new Error(tr("请选择已存在的输出目录。")); }
        return folder;
    }
    function backend(name, options) {
        var script = new File(scriptFolder.fsName + "/MotionBridge/" + name);
        if (!script.exists) { script = new File(scriptFolder.fsName + "/" + name); }
        if (!script.exists) { throw new Error(tr("找不到配套脚本: ") + name + tr("\n请将配套脚本放在面板旁或 MotionBridge 子目录。")); }
        $.global.FeshXMotionBridgeResult = null;
        options.localize = tr;
        $.global.FeshXMotionBridgeOptions = options;
        try {
            script.encoding = "UTF-8";
            if (!script.open("r")) { throw new Error(tr("无法读取配套脚本: ") + script.fsName); }
            var source;
            try { source = script.read(); } finally { script.close(); }
            eval(source);
            if (!$.global.FeshXMotionBridgeResult) { throw new Error(tr("脚本未返回结果，请检查 AE 脚本权限和配套文件。")); }
            return $.global.FeshXMotionBridgeResult;
        } finally {
            $.global.FeshXMotionBridgeOptions = null;
            $.global.FeshXMotionBridgeResult = null;
        }
    }
    function display(result) {
        lastPath = result.path || result.reportPath || "";
        status.text = (result.success ? tr("完成") : tr("失败")) + "\n" + result.message +
            (lastPath ? tr("\n\n位置: ") + lastPath : "");
    }
    function invoke(kind) {
        try {
            var comp = activeComp();
            if (!comp) { throw new Error(tr("请先在 AE 中打开或选中合成。")); }
            var folder = outputFolder();
            refresh();
            var options = {};
            if (kind === "preflight") {
                options.preflightPath = folder.fsName + "/MotionBridge-preflight-" + new Date().getTime() + ".json";
                status.text = tr("正在只读预检整个合成…");
                panel.update();
                display(backend("preflight_bundle.jsx", options));
            } else if (kind === "motion") {
                options.outputFolder = folder.fsName;
                options.motionWorkArea = true;
                options.selectedOnly = !!(layerMode.selection && layerMode.selection.index === 1);
                if (options.selectedOnly && !comp.selectedLayers.length) { throw new Error(tr("请至少选择一个需要采样的图层。")); }
                if (!confirm(tr("采样当前合成工作区的图层和相机变换，输出 JSON。素材、效果和嵌套合成需要单独处理。\n\n采样会临时复制合成，可能使工程显示为已修改。请使用工程副本。\n\n继续采样？"))) { return; }
                status.text = tr("正在逐帧采样当前合成的工作区…");
                panel.update();
                display(backend("export_sampled_motion.jsx", options));
            } else if (kind === "layeredHandoff") {
                var chosen = comp.selectedLayers;
                if (!chosen.length) { throw new Error(tr("请在 AE 中选择要成为按钮的外层 3D 预合成。")); }
                options.outputFolder = folder.fsName;
                options.layerIndices = [];
                for (var selection = 0; selection < chosen.length; selection++) {
                    options.layerIndices.push(chosen[selection].index);
                }
                options.layeredHandoff = true;
                status.text = tr("正在渲染分层交接帧…");
                panel.update();
                display(backend("export_static_layers_poc.jsx", options));
            } else if (kind === "bakedLayers") {
                if (!confirm(tr("逐层视觉烘焙会把当前帧的每个可见图层分别交给 AE 隔离渲染，保留填充、蒙版、预合成和文字效果。结果使用屏幕空间 PNG，不保留可编辑的 3D 平面或相机。父级和轨道遮罩按单层隔离渲染，可能产生跨层差异。\n\n请在工程副本中操作。\n\n继续烘焙当前帧？"))) { return; }
                options.outputFolder = folder.fsName;
                options.layerIndices = null;
                options.experimentalLayerBake = true;
                status.text = tr("正在逐层烘焙当前帧，AE 可能暂时无响应…");
                panel.update();
                display(backend("export_static_layers_poc.jsx", options));
            } else if (kind === "baked") {
                if (!confirm(tr("整帧烘焙已在目标工程副本中完成 AE→Unity 实机验收。它会将当前合成保存为一张 2D 图像，包含视频当前帧和 AE 渲染效果；结果不包含可编辑的 3D 图层、相机或独立交互。图层范围设置不适用。\n\n导出会创建和清理临时合成，可能使工程显示为已修改，请在工程副本中操作。\n\n继续烘焙当前帧？"))) { return; }
                options.outputFolder = folder.fsName;
                status.text = tr("正在以全分辨率烘焙整个合成的当前帧…");
                panel.update();
                display(backend("export_baked_frame.jsx", options));
            } else if (kind === "shaderEffects") {
                var shaderConfirm = tr("Fill Shader 候选只保留带 PNG 源素材的简单 Fill 图层为原生 2D/3D 图层。文字、预合成、蒙版和其他效果仍会自动使用 AE 烘焙，不保证复杂跨层关系。\n\n请在工程副本中操作。\n\n继续导出当前帧？");
                if (!confirm(shaderConfirm)) { return; }
                options.outputFolder = folder.fsName;
                options.layerIndices = null;
                options.experimentalShaderEffects = true;
                status.text = tr("正在导出 Fill Shader 候选图层，复杂图层会自动回退到 AE 烘焙…");
                panel.update();
                display(backend("export_static_layers_poc.jsx", options));
            } else {
                var indices = null;
                if (layerMode.selection && layerMode.selection.index === 1) {
                    indices = [];
                    var selected = comp.selectedLayers;
                    for (var i = 0; i < selected.length; i++) { indices.push(selected[i].index); }
                    if (!indices.length) { throw new Error(tr("请选择至少一个 AE 图层，或将范围改为全部可见图层。")); }
                }
                if (!confirm(tr("导出会创建和清理临时合成，可能使工程显示为已修改。请在工程副本中操作。\n\n继续导出当前帧？"))) { return; }
                options.outputFolder = folder.fsName;
                options.layerIndices = indices;
                status.text = tr("正在预检并导出当前帧，AE 可能暂时无响应…");
                panel.update();
                display(backend("export_static_layers_poc.jsx", options));
            }
        } catch (e) {
            lastPath = "";
            status.text = tr("失败\n") + e.toString();
        }
    }
    refreshButton.onClick = refresh;
    browseButton.onClick = function () {
        var folder = Folder.selectDialog(tr("选择 MotionBridge 输出目录"));
        if (folder) { folderText.text = folder.fsName; }
    };
    preflightButton.onClick = function () { invoke("preflight"); };
    exportButton.onClick = function () { invoke("export"); };
    bakedButton.onClick = function () { invoke("baked"); };
    bakedLayersButton.onClick = function () { invoke("bakedLayers"); };
    handoffButton.onClick = function () { invoke("layeredHandoff"); };
    motionButton.onClick = function () { invoke("motion"); };
    shaderEffectsButton.onClick = function () { invoke("shaderEffects"); };
    openButton.onClick = function () {
        try {
            var path = lastPath || outputFolder().fsName;
            var folder = new Folder(path);
            if (!folder.exists) { folder = new File(path).parent; }
            if (!folder.exists || !folder.execute()) { throw new Error(tr("无法打开目录: ") + folder.fsName); }
        } catch (e) { status.text = tr("无法打开结果位置\n") + e.toString(); }
    };
    panel.onResizing = panel.onResize = function () { this.layout.resize(); };
    refresh();
    panel.layout.layout(true);
    if (panel instanceof Window) { panel.center(); panel.show(); }
})(this);
