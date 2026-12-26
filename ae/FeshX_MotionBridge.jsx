/* FeshX MotionBridge ScriptUI panel. Backend scripts live beside it or in MotionBridge/. */
(function (host) {
    var scriptFolder = new File($.fileName).parent;
    var lastPath = "";
    var panel = (host instanceof Panel) ? host : new Window("palette", "MotionBridge | AE → Unity 3D", undefined, { resizeable: true });
    panel.orientation = "column";
    panel.alignChildren = ["fill", "top"];
    panel.spacing = 8;
    panel.margins = 12;

    var heading = panel.add("statictext", undefined, "MotionBridge  |  AE → Unity 3D");
    var scope = panel.add("statictext", undefined, "支持静帧、分层交接和工作区 3D 运动采样（实验）。", { multiline: true });
    var compositionBox = panel.add("panel", undefined, "当前合成");
    compositionBox.orientation = "column";
    compositionBox.alignChildren = ["fill", "top"];
    var compositionText = compositionBox.add("statictext", undefined, "请在 AE 中打开合成，然后刷新。", { multiline: true });
    compositionText.preferredSize.height = 42;
    var refreshButton = compositionBox.add("button", undefined, "刷新合成和选中图层");

    var exportBox = panel.add("panel", undefined, "导出设置");
    exportBox.orientation = "column";
    exportBox.alignChildren = ["fill", "top"];
    exportBox.add("statictext", undefined, "图层范围");
    var layerMode = exportBox.add("dropdownlist", undefined, ["全部可见图层", "AE 中当前选中的图层"]);
    layerMode.selection = 0;
    var selectionText = exportBox.add("statictext", undefined, "", { multiline: true });
    selectionText.preferredSize.height = 36;
    exportBox.add("statictext", undefined, "报告及 bundle 的输出目录");
    var folderRow = exportBox.add("group");
    folderRow.alignChildren = ["fill", "center"];
    var folderText = folderRow.add("edittext", undefined, Folder.myDocuments.fsName);
    folderText.characters = 28;
    folderText.alignment = ["fill", "center"];
    var browseButton = folderRow.add("button", undefined, "选择…");
    var note = exportBox.add("statictext", undefined,
        "按钮图层名称以 [button] 开头。带填充、蒙版、预合成和文字/形状效果的图层默认由 AE 隔离渲染为视觉 PNG。Fill Shader 候选只对带 PNG 源素材的简单 Fill 生效，其他图层继续自动回退到 AE 烘焙。", { multiline: true });
    note.preferredSize.height = 48;

    var actionRow = panel.add("group");
    actionRow.alignment = ["fill", "top"];
    var preflightButton = actionRow.add("button", undefined, "只读预检");
    var exportButton = actionRow.add("button", undefined, "导出当前帧");
    var openButton = actionRow.add("button", undefined, "打开结果位置");
    var bakeRow = panel.add("group");
    bakeRow.alignment = ["fill", "top"];
    var bakedButton = bakeRow.add("button", undefined, "整帧烘焙（仅视觉）");
    var bakedLayersButton = bakeRow.add("button", undefined, "逐层视觉烘焙");
    var shaderEffectsButton = bakeRow.add("button", undefined, "Fill Shader 候选");
    var handoffButton = panel.add("button", undefined, "导出分层交接帧（所选预合成为按钮）");
    var motionButton = panel.add("button", undefined, "导出工作区运动采样（实验）");
    var statusBox = panel.add("panel", undefined, "状态");
    statusBox.orientation = "column";
    statusBox.alignChildren = ["fill", "fill"];
    statusBox.alignment = ["fill", "fill"];
    var status = statusBox.add("edittext", undefined, "就绪。先选择合成和输出目录。", { multiline: true, readonly: true, scrolling: true });
    status.preferredSize = [360, 110];
    status.alignment = ["fill", "fill"];

    function activeComp() {
        return app.project && app.project.activeItem instanceof CompItem ? app.project.activeItem : null;
    }
    function refresh() {
        var comp = activeComp();
        if (!comp) {
            compositionText.text = "未找到当前合成。请打开或选中一个合成。";
            selectionText.text = "没有可读取的图层。";
            return;
        }
        var selected = comp.selectedLayers;
        var names = [];
        for (var i = 0; i < selected.length; i++) { names.push("#" + selected[i].index + " " + selected[i].name); }
        compositionText.text = comp.name + "  |  " + comp.width + " × " + comp.height + "  |  " + comp.frameRate + " fps\n当前时间: " + comp.time.toFixed(3) + " 秒  |  图层: " + comp.numLayers;
        selectionText.text = selected.length ? "已选 " + selected.length + " 层: " + names.join("、") : "AE 中未选中图层。";
    }
    function outputFolder() {
        var folder = new Folder(folderText.text);
        if (!folderText.text || !folder.exists) { throw new Error("请选择已存在的输出目录。"); }
        return folder;
    }
    function backend(name, options) {
        var script = new File(scriptFolder.fsName + "/MotionBridge/" + name);
        if (!script.exists) { script = new File(scriptFolder.fsName + "/" + name); }
        if (!script.exists) { throw new Error("找不到配套脚本: " + name + "\n请将配套脚本放在面板旁或 MotionBridge 子目录。"); }
        $.global.FeshXMotionBridgeResult = null;
        $.global.FeshXMotionBridgeOptions = options;
        try {
            script.encoding = "UTF-8";
            if (!script.open("r")) { throw new Error("无法读取配套脚本: " + script.fsName); }
            var source;
            try { source = script.read(); } finally { script.close(); }
            eval(source);
            if (!$.global.FeshXMotionBridgeResult) { throw new Error("脚本未返回结果，请检查 AE 脚本权限和配套文件。"); }
            return $.global.FeshXMotionBridgeResult;
        } finally {
            $.global.FeshXMotionBridgeOptions = null;
            $.global.FeshXMotionBridgeResult = null;
        }
    }
    function display(result) {
        lastPath = result.path || result.reportPath || "";
        status.text = (result.success ? "完成" : "失败") + "\n" + result.message +
            (lastPath ? "\n\n位置: " + lastPath : "");
    }
    function invoke(kind) {
        try {
            var comp = activeComp();
            if (!comp) { throw new Error("请先在 AE 中打开或选中合成。"); }
            var folder = outputFolder();
            refresh();
            var options = {};
            if (kind === "preflight") {
                options.preflightPath = folder.fsName + "/MotionBridge-preflight-" + new Date().getTime() + ".json";
                status.text = "正在只读预检整个合成…";
                panel.update();
                display(backend("preflight_bundle.jsx", options));
            } else if (kind === "motion") {
                options.outputFolder = folder.fsName;
                options.motionWorkArea = true;
                options.selectedOnly = !!(layerMode.selection && layerMode.selection.index === 1);
                if (options.selectedOnly && !comp.selectedLayers.length) { throw new Error("请至少选择一个需要采样的图层。"); }
                if (!confirm("采样当前合成工作区的图层和相机变换，输出 JSON。素材、效果和嵌套合成需要单独处理。\n\n采样会临时复制合成，可能使工程显示为已修改。请使用工程副本。\n\n继续采样？")) { return; }
                status.text = "正在逐帧采样当前合成的工作区…";
                panel.update();
                display(backend("export_sampled_motion.jsx", options));
            } else if (kind === "layeredHandoff") {
                var chosen = comp.selectedLayers;
                if (!chosen.length) { throw new Error("请在 AE 中选择要成为按钮的外层 3D 预合成。"); }
                options.outputFolder = folder.fsName;
                options.layerIndices = [];
                for (var selection = 0; selection < chosen.length; selection++) {
                    options.layerIndices.push(chosen[selection].index);
                }
                options.layeredHandoff = true;
                status.text = "正在渲染分层交接帧…";
                panel.update();
                display(backend("export_static_layers_poc.jsx", options));
            } else if (kind === "bakedLayers") {
                if (!confirm("逐层视觉烘焙会把当前帧的每个可见图层分别交给 AE 隔离渲染，保留填充、蒙版、预合成和文字效果。结果使用屏幕空间 PNG，不保留可编辑的 3D 平面或相机。父级和轨道遮罩按单层隔离渲染，可能产生跨层差异。\n\n请在工程副本中操作。\n\n继续烘焙当前帧？")) { return; }
                options.outputFolder = folder.fsName;
                options.layerIndices = null;
                options.experimentalLayerBake = true;
                status.text = "正在逐层烘焙当前帧，AE 可能暂时无响应…";
                panel.update();
                display(backend("export_static_layers_poc.jsx", options));
            } else if (kind === "baked") {
                if (!confirm("整帧烘焙已在目标工程副本中完成 AE→Unity 实机验收。它会将当前合成保存为一张 2D 图像，包含视频当前帧和 AE 渲染效果；结果不包含可编辑的 3D 图层、相机或独立交互。图层范围设置不适用。\n\n导出会创建和清理临时合成，可能使工程显示为已修改，请在工程副本中操作。\n\n继续烘焙当前帧？")) { return; }
                options.outputFolder = folder.fsName;
                status.text = "正在以全分辨率烘焙整个合成的当前帧…";
                panel.update();
                display(backend("export_baked_frame.jsx", options));
            } else if (kind === "shaderEffects") {
                var shaderConfirm = "Fill Shader 候选只保留带 PNG 源素材的简单 Fill 图层为原生 2D/3D 图层。文字、预合成、蒙版和其他效果仍会自动使用 AE 烘焙，不保证复杂跨层关系。\\n\\n请在工程副本中操作。\\n\\n继续导出当前帧？";
                if (!confirm(shaderConfirm)) { return; }
                options.outputFolder = folder.fsName;
                options.layerIndices = null;
                options.experimentalShaderEffects = true;
                status.text = "正在导出 Fill Shader 候选图层，复杂图层会自动回退到 AE 烘焙…";
                panel.update();
                display(backend("export_static_layers_poc.jsx", options));
            } else {
                var indices = null;
                if (layerMode.selection && layerMode.selection.index === 1) {
                    indices = [];
                    var selected = comp.selectedLayers;
                    for (var i = 0; i < selected.length; i++) { indices.push(selected[i].index); }
                    if (!indices.length) { throw new Error("请选择至少一个 AE 图层，或将范围改为全部可见图层。"); }
                }
                if (!confirm("导出会创建和清理临时合成，可能使工程显示为已修改。请在工程副本中操作。\n\n继续导出当前帧？")) { return; }
                options.outputFolder = folder.fsName;
                options.layerIndices = indices;
                status.text = "正在预检并导出当前帧，AE 可能暂时无响应…";
                panel.update();
                display(backend("export_static_layers_poc.jsx", options));
            }
        } catch (e) {
            lastPath = "";
            status.text = "失败\n" + e.toString();
        }
    }
    refreshButton.onClick = refresh;
    browseButton.onClick = function () {
        var folder = Folder.selectDialog("选择 MotionBridge 输出目录");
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
            if (!folder.exists || !folder.execute()) { throw new Error("无法打开目录: " + folder.fsName); }
        } catch (e) { status.text = "无法打开结果位置\n" + e.toString(); }
    };
    panel.onResizing = panel.onResize = function () { this.layout.resize(); };
    refresh();
    panel.layout.layout(true);
    if (panel instanceof Window) { panel.center(); panel.show(); }
})(this);
