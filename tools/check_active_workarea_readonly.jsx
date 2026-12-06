/* Inspect the active, possibly unsaved AE composition without changing the project.
 * Uses the static exporter's validation logic at the work-area end, but returns
 * before the exporter creates any temporary composition or bundle. */
(function () {
    var root = new File($.fileName).parent.parent;
    var outputParent = new Folder(root.fsName + "/work/poc3d/active-workarea-check");
    if (!outputParent.exists && !outputParent.create()) { alert("无法创建检查目录: " + outputParent.fsName); return; }
    var out = new Folder(outputParent.fsName + "/check-" + new Date().getTime());
    if (!out.create()) { alert("无法创建检查目录: " + out.fsName); return; }
    function write(name, value) {
        var f = new File(out.fsName + "/" + name);
        f.encoding = "UTF-8";
        if (!f.open("w")) { throw new Error("无法写入 " + f.fsName); }
        try { f.write(value); } finally { f.close(); }
    }
    function read(path) {
        var f = new File(path);
        f.encoding = "UTF-8";
        if (!f.open("r")) { throw new Error("无法读取 " + f.fsName); }
        try { return f.read(); } finally { f.close(); }
    }
    function q(s) { return '"' + String(s).replace(/\\/g, "\\\\").replace(/"/g, '\\"').replace(/\r/g, "\\r").replace(/\n/g, "\\n") + '"'; }
    try {
        if (!app.project || !(app.project.activeItem instanceof CompItem)) { throw new Error("请先打开或选中需要测试的合成。"); }
        var comp = app.project.activeItem;
        var end = comp.workAreaStart + comp.workAreaDuration;
        var sampleTime = end - comp.frameDuration;
        if (!(comp.frameDuration > 0 && comp.workAreaDuration >= comp.frameDuration && sampleTime >= 0 && sampleTime < comp.duration)) {
            throw new Error("无法确定工作区内的最后一帧。");
        }
        write("metadata.json", '{"composition":' + q(comp.name) + ',"workAreaStart":' + comp.workAreaStart +
            ',"workAreaDuration":' + comp.workAreaDuration + ',"frameDuration":' + comp.frameDuration +
            ',"workAreaEndExclusive":' + end + ',"sampleTime":' + sampleTime +
            ',"previousCurrentTime":' + comp.time + ',"projectFile":' + q(app.project.file ? app.project.file.fsName : "") + '}');
        $.global.FeshXMotionBridgeOptions = { preflightPath: out.fsName + "/inventory.json" };
        eval(read(root.fsName + "/ae/preflight_bundle.jsx"));
        if (!$.global.FeshXMotionBridgeResult || !$.global.FeshXMotionBridgeResult.success) {
            throw new Error("只读图层预检失败: " + ($.global.FeshXMotionBridgeResult ? $.global.FeshXMotionBridgeResult.message : "无返回结果"));
        }
        var source = read(root.fsName + "/ae/export_static_layers_poc.jsx");
        var oldTime = "var time = comp.time;";
        var validationGate = "if (errors.length > 0) {";
        if (source.indexOf(oldTime) < 0 || source.indexOf(validationGate) < 0) { throw new Error("导出器结构已变化，无法安全执行只读检查。"); }
        source = source.replace(oldTime, "var time = " + sampleTime + ";");
        source = source.replace(validationGate,
            'writeText(' + q(out.fsName + "/last-frame-validation.json") + ', preflightJson); ' +
            'report("只读静态导出检查完成，错误数: " + errors.length, errors.length === 0); return;\n        ' + validationGate);
        $.global.FeshXMotionBridgeOptions = { outputFolder: out.fsName, layerIndices: null };
        $.global.FeshXMotionBridgeResult = null;
        eval(source);
        if (!$.global.FeshXMotionBridgeResult) { throw new Error("静态导出检查没有返回结果。"); }
        var result = $.global.FeshXMotionBridgeResult;
        write("result.txt", (result.success ? "SUPPORTED_BY_PREFLIGHT" : "REJECTED_BY_PREFLIGHT") + "\n" + result.message);
        // Render the original composition directly at the requested time; no layer or project is edited.
        comp.saveFrameToPng(sampleTime, new File(out.fsName + "/workarea-last-frame.png"));
        write("status.txt", "DONE\n" + out.fsName);
    } catch (e) {
        try { write("status.txt", "ERROR\n" + e.toString()); } catch (ignore) {}
    } finally {
        $.global.FeshXMotionBridgeOptions = null;
        $.global.FeshXMotionBridgeResult = null;
    }
})();
