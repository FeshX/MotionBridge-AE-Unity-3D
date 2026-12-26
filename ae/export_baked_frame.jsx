/* MotionBridge whole-composition still bake: visual fallback, not native 3D.
 * Render a full-resolution PNG from a temporary duplicate of the active comp.
 * Never saves the project. The resulting bundle contains one 2D image. */
(function () {
    var options = $.global && $.global.FeshXMotionBridgeOptions;
    var mbText = options && options.localize || function (text) { return text; };
    var parentPath = options ? options.outputFolder : "";
    var duplicate = null, out = null;
    function fail(message) { throw new Error(message); }
    function quote(value) {
        return '"' + String(value === null || value === undefined ? "" : value)
            .replace(/\\/g, "\\\\").replace(/"/g, '\\"')
            .replace(/\r/g, "\\r").replace(/\n/g, "\\n").replace(/\t/g, "\\t")
            .replace(/[\x00-\x1f]/g, function (c) { return "\\u" + ("0000" + c.charCodeAt(0).toString(16)).slice(-4); }) + '"';
    }
    function num(value) {
        if (typeof value !== "number" || !isFinite(value)) { fail(mbText("数值无效")); }
        return String(Math.round(value * 1000000) / 1000000);
    }
    function mkdir(path) {
        var folder = new Folder(path);
        if (!folder.exists && !folder.create()) { fail(mbText("无法创建目录: ") + path); }
        return folder;
    }
    function write(path, content) {
        var file = new File(path);
        file.encoding = "UTF-8";
        if (!file.open("w")) { fail(mbText("无法写入文件: ") + path); }
        try { file.write(content); } finally { file.close(); }
    }
    function waitForPng(path) {
        var length = -1;
        for (var i = 0; i < 600; i++) {
            var file = new File(path);
            if (file.exists && file.length > 0 && file.length === length) { return; }
            length = file.exists ? file.length : -1;
            $.sleep(100);
        }
        fail(mbText("PNG 写入未完成: ") + path);
    }
    function verifyPng(path, width, height) {
        var file = new File(path);
        file.encoding = "BINARY";
        if (!file.open("r")) { fail(mbText("无法读取 PNG: ") + path); }
        var bytes;
        try { bytes = file.read(33); } finally { file.close(); }
        if (bytes.length < 33) { fail(mbText("PNG 文件不完整")); }
        var signature = [137, 80, 78, 71, 13, 10, 26, 10];
        for (var i = 0; i < signature.length; i++) {
            if ((bytes.charCodeAt(i) & 255) !== signature[i]) { fail(mbText("PNG 签名错误")); }
        }
        if (bytes.substr(12, 4) !== "IHDR") { fail(mbText("PNG 缺少 IHDR")); }
        function u32(offset) {
            return (bytes.charCodeAt(offset) & 255) * 16777216 + (bytes.charCodeAt(offset + 1) & 255) * 65536 +
                (bytes.charCodeAt(offset + 2) & 255) * 256 + (bytes.charCodeAt(offset + 3) & 255);
        }
        if (u32(16) !== width || u32(20) !== height) { fail(mbText("PNG 不是合成全分辨率: ") + u32(16) + "×" + u32(20)); }
        var colorType = bytes.charCodeAt(25) & 255;
        if (colorType !== 6 && colorType !== 4) { fail(mbText("PNG 未包含可验证的 alpha 通道（色彩类型 ") + colorType + "）"); }
    }
    function report(success, message, path) {
        if (options) { $.global.FeshXMotionBridgeResult = { success: success, message: message, path: path || "" }; }
        else { alert(message); }
    }
    try {
        if (!app.project) { fail(mbText("请先打开工程")); }
        var comp = null;
        if (options && options.compName) {
            for (var itemIndex = 1; itemIndex <= app.project.numItems; itemIndex++) {
                var candidate = app.project.item(itemIndex);
                if (candidate instanceof CompItem && candidate.name === options.compName) { comp = candidate; break; }
            }
        }
        if (!comp && app.project.activeItem instanceof CompItem) { comp = app.project.activeItem; }
        if (!comp) { fail(mbText("请先打开或选中要烘焙的合成")); }
        var time = comp.time;
        if (!(comp.width > 0 && comp.height > 0 && comp.duration > 0 && comp.frameRate > 0) ||
            !isFinite(time) || time < 0 || time >= comp.duration) { fail(mbText("合成尺寸、时长、帧率或当前时间无效")); }
        if (Math.abs(comp.pixelAspect - 1) > 0.00001) { fail(mbText("只支持方形像素合成")); }
        if (!parentPath) {
            var chosen = Folder.selectDialog(mbText("选择 MotionBridge 整帧烘焙的输出目录"));
            if (!chosen) { return; }
            parentPath = chosen.fsName;
        }
        var parent = new Folder(parentPath);
        if (!parent.exists) { fail(mbText("输出目录不存在: ") + parentPath); }
        out = new Folder(parent.fsName + "/MotionBridgeBakedFrame_" + new Date().getTime());
        if (out.exists || !out.create()) { fail(mbText("无法创建独立输出目录: ") + out.fsName); }
        var assets = mkdir(out.fsName + "/assets");
        var reference = mkdir(out.fsName + "/reference");
        duplicate = comp.duplicate();
        duplicate.resolutionFactor = [1, 1];
        duplicate.time = time;
        var frame = new File(assets.fsName + "/frame.png");
        duplicate.saveFrameToPng(time, frame);
        waitForPng(frame.fsName);
        verifyPng(frame.fsName, comp.width, comp.height);
        var referenceFile = new File(reference.fsName + "/handoff.png");
        if (!frame.copy(referenceFile.fsName)) { fail(mbText("无法复制参考图")); }
        verifyPng(referenceFile.fsName, comp.width, comp.height);
        var fpsDen = 1000, fpsNum = Math.round(comp.frameRate * fpsDen);
        var duration = 1 / comp.frameRate;
        var manifest = '{"format":"feshx.motionbridge","version":"1.0","sourceProjectId":"ae-baked-frame",' +
            '"samplingInterpolation":"linear","exportMode":"baked-frame-visual-only",' +
            '"composition":{"id":"baked-frame","name":' + quote(comp.name + "_BakedFrame") +
            ',"width":' + num(comp.width) + ',"height":' + num(comp.height) +
            ',"fps":{"numerator":' + fpsNum + ',"denominator":' + fpsDen + '},"rangeSeconds":[0,' + num(duration) + '],"handoffSeconds":0},' +
            '"assets":[{"id":"frame","path":"assets/frame.png","kind":"png","width":' + num(comp.width) +
            ',"height":' + num(comp.height) + ',"alpha":"premultiplied-black"}],' +
            '"layers":[{"id":"baked-frame","name":"Baked frame (visual only)","parentId":null,"orderTopFirst":1,"role":"layer",' +
            '"assetId":"frame","inSeconds":0,"outSeconds":' + num(duration) +
            ',"localImageRect":[0,0,' + num(comp.width) + ',' + num(comp.height) + '],"anchor":[' + num(comp.width / 2) + ',' + num(comp.height / 2) +
            '],"snapshot":{"position":[' + num(comp.width / 2) + ',' + num(comp.height / 2) +
            '],"scalePercent":[100,100],"rotationDegrees":0,"opacityPercent":100},"outputMode":"native_2d"}],' +
            '"transition":{"mode":"native"},"reference":{"handoffImage":"reference/handoff.png","alpha":"premultiplied-black"},' +
            '"requiredFeatures":["ui-image","canvas-group","handoff-reference","premultiplied-black-png"],' +
            '"exportReport":{"mode":"whole-frame-bake","sourceTimeSeconds":' + num(time) +
            ',"native3D":false,"independentLayers":false,"independentInteraction":false}}';
        write(out.fsName + "/manifest.json", manifest);
        report(true, mbText("整帧烘焙完成（仅视觉，单张 2D 图像；不含原生 3D、独立图层或交互）。\n") + out.fsName, out.fsName);
    } catch (e) {
        report(false, mbText("整帧烘焙失败: ") + e.toString() + (out ? mbText("\n不完整输出: ") + out.fsName : ""), "");
    } finally {
        if (duplicate) { try { duplicate.remove(); } catch (ignore) {} }
    }
})();
