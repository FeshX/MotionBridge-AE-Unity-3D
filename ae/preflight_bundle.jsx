/* FeshX MotionBridge - read-only AE preflight.
 *
 * Run this from the AE scripting menu with the target composition active.
 * It never duplicates, renders, or changes the project.  The report records
 * the layer match name and the properties needed by the static-layer exporter,
 * so a CameraLayer cannot be mistaken for an AVLayer just because the local
 * AE version exposes a different ExtendScript instanceof implementation.
 */
(function () {
    var options = $.global && $.global.FeshXMotionBridgeOptions;
    var mbText = options && options.localize || function (text) { return text; };
    var REPORT_PATH = (options && options.preflightPath) || $.getenv("FESHX_MB_PREFLIGHT_PATH") ||
        "F:/ae-motionbridge/status/preflight.json";
    var AUTO = $.getenv("FESHX_MB_AUTO") === "1";

    function quote(value) {
        return '"' + String(value === undefined || value === null ? "" : value)
            .replace(/\\/g, "\\\\").replace(/"/g, '\\"')
            .replace(/\r/g, "\\r").replace(/\n/g, "\\n")
            .replace(/\t/g, "\\t") + '"';
    }
    function bool(value) { return value ? "true" : "false"; }
    function number(value) {
        if (value === undefined || value === null || isNaN(value)) { return "null"; }
        return String(Math.round(value * 1000000) / 1000000);
    }
    function hasProperty(layer, name) {
        try { return layer.property(name) !== null; } catch (ignore) { return false; }
    }
    function safeString(fn) {
        try { return String(fn()); } catch (ignore) { return ""; }
    }
    function safeBool(fn) {
        try { return !!fn(); } catch (ignore) { return false; }
    }
    function safeNumber(fn) {
        try {
            var value = fn();
            return (value === undefined || value === null || isNaN(value)) ? null : value;
        } catch (ignore) { return null; }
    }
    function layerMatchName(layer) {
        return safeString(function () { return layer.matchName || ""; });
    }
    function isCamera(layer) {
        var byProperty = hasProperty(layer, "ADBE Camera Options Group") ||
            hasProperty(layer, "ADBE Camera Options");
        var byType = false;
        try { byType = (typeof CameraLayer !== "undefined" && layer instanceof CameraLayer); } catch (ignore) {}
        return byProperty || byType || layerMatchName(layer) === "ADBE Camera Layer";
    }
    function isLight(layer) {
        var byProperty = hasProperty(layer, "ADBE Light Options Group") ||
            hasProperty(layer, "ADBE Light Options");
        var byType = false;
        try { byType = (typeof LightLayer !== "undefined" && layer instanceof LightLayer); } catch (ignore) {}
        return byProperty || byType || layerMatchName(layer) === "ADBE Light Layer";
    }
    function sourceInfo(layer) {
        var result = { type: "none", name: "", file: "", isStill: null, width: null, height: null };
        var source = null;
        try { source = layer.source; } catch (ignore) {}
        if (!source) { return result; }
        result.name = safeString(function () { return source.name; });
        result.width = safeNumber(function () { return source.width; });
        result.height = safeNumber(function () { return source.height; });
        result.isStill = safeBool(function () { return source.mainSource && source.mainSource.isStill; });
        try {
            if (source instanceof CompItem) { result.type = "precomp"; }
            else if (source instanceof FootageItem) {
                result.type = "footage";
                try { if (source.file) { result.file = source.file.fsName; } } catch (ignore2) {}
            } else { result.type = "other"; }
        } catch (ignore3) { result.type = "other"; }
        return result;
    }
    function propertyNames(group) {
        var names = [];
        try {
            for (var i = 1; i <= group.numProperties; i++) {
                names.push(String(group.property(i).name));
            }
        } catch (ignore) {}
        return names;
    }
    function namesJson(values) {
        var parts = [];
        for (var i = 0; i < values.length; i++) { parts.push(quote(values[i])); }
        return "[" + parts.join(",") + "]";
    }
    function sourceJson(info) {
        return '{"type":' + quote(info.type) + ',"name":' + quote(info.name) +
            ',"file":' + quote(info.file) + ',"isStill":' +
            (info.isStill === null ? "null" : bool(info.isStill)) +
            ',"width":' + (info.width === null ? "null" : number(info.width)) +
            ',"height":' + (info.height === null ? "null" : number(info.height)) + '}';
    }
    function write(path, text) {
        var file = new File(path);
        var parent = file.parent;
        if (!parent.exists) { parent.create(); }
        file.encoding = "UTF-8";
        if (!file.open("w")) { throw new Error(mbText("无法写入预检报告: ") + path); }
        file.write(text);
        file.close();
    }

    try {
        if (!app.project || !(app.project.activeItem instanceof CompItem)) {
            throw new Error(mbText("请先在 AE 中选中或打开要测试的合成"));
        }
        var comp = app.project.activeItem;
        var layerJson = [];
        var counts = { camera: 0, light: 0, visual: 0, "null": 0, audio: 0, other: 0 };

        for (var i = 1; i <= comp.numLayers; i++) {
            var layer = comp.layer(i);
            var camera = isCamera(layer);
            var light = !camera && isLight(layer);
            var nullLayer = !camera && !light && safeBool(function () { return layer.nullLayer; });
            var hasVideo = safeBool(function () { return layer.hasVideo; });
            var kind = camera ? "camera" : (light ? "light" : (nullLayer ? "null" :
                (hasVideo ? "visual" : (safeBool(function () { return layer.hasAudio; }) ? "audio" : "other"))));
            counts[kind] = (counts[kind] || 0) + 1;
            var source = sourceInfo(layer);
            var effectGroup = null, maskGroup = null;
            try { effectGroup = layer.property("ADBE Effect Parade"); } catch (ignore1) {}
            try { maskGroup = layer.property("ADBE Mask Parade"); } catch (ignore2) {}
            layerJson.push(
                '{"index":' + i + ',"name":' + quote(layer.name) +
                ',"matchName":' + quote(layerMatchName(layer)) +
                ',"kind":' + quote(kind) + ',"enabled":' + bool(layer.enabled) +
                ',"guideLayer":' + bool(safeBool(function () { return layer.guideLayer; })) +
                ',"hasVideo":' + bool(hasVideo) +
                ',"hasAudio":' + bool(safeBool(function () { return layer.hasAudio; })) +
                ',"is3d":' + bool(safeBool(function () { return layer.threeDLayer; })) +
                ',"nullLayer":' + bool(nullLayer) +
                ',"adjustmentLayer":' + bool(safeBool(function () { return layer.adjustmentLayer; })) +
                ',"motionBlur":' + bool(safeBool(function () { return layer.motionBlur; })) +
                ',"parent":' + quote(safeString(function () { return layer.parent ? layer.parent.name : ""; })) +
                ',"inPoint":' + number(safeNumber(function () { return layer.inPoint; })) +
                ',"outPoint":' + number(safeNumber(function () { return layer.outPoint; })) +
                ',"blendMode":' + quote(safeString(function () { return layer.blendingMode; })) +
                ',"trackMatteType":' + quote(safeString(function () { return layer.trackMatteType; })) +
                ',"effects":' + (effectGroup ? effectGroup.numProperties : 0) +
                ',"effectNames":' + namesJson(effectGroup ? propertyNames(effectGroup) : []) +
                ',"masks":' + (maskGroup ? maskGroup.numProperties : 0) +
                ',"maskNames":' + namesJson(maskGroup ? propertyNames(maskGroup) : []) +
                ',"cameraOptions":' + bool(hasProperty(layer, "ADBE Camera Options Group")) +
                ',"lightOptions":' + bool(hasProperty(layer, "ADBE Light Options Group")) +
                ',"source":' + sourceJson(source) + '}'
            );
        }

        var json = '{"tool":"FeshX MotionBridge preflight","version":"1.1",' +
            '"composition":{"name":' + quote(comp.name) + ',"width":' + number(comp.width) +
            ',"height":' + number(comp.height) + ',"pixelAspect":' + number(comp.pixelAspect) +
            ',"duration":' + number(comp.duration) + ',"frameRate":' + number(comp.frameRate) +
            ',"currentTime":' + number(comp.time) + ',"renderer":' + quote(comp.renderer) +
            ',"layerCount":' + comp.numLayers + '},"counts":{"camera":' + counts.camera +
            ',"light":' + counts.light + ',"visual":' + counts.visual + ',"null":' + counts["null"] +
            ',"audio":' + counts.audio + ',"other":' + counts.other + '},"layers":[' +
            layerJson.join(",") + ']}';
        write(REPORT_PATH, json);
        if (options) {
            $.global.FeshXMotionBridgeResult = { success: true, message: mbText("只读预检完成。"), path: REPORT_PATH };
        } else if (AUTO) {
            var statusPath = $.getenv("FESHX_MB_STATUS_PATH");
            if (statusPath) { write(statusPath, "DONE\n" + REPORT_PATH); }
        } else { alert(mbText("MotionBridge 只读预检完成。\n") + REPORT_PATH); }
    } catch (e) {
        if (options) {
            $.global.FeshXMotionBridgeResult = { success: false, message: e.toString(), path: "" };
        } else if (AUTO) {
            var errorPath = $.getenv("FESHX_MB_STATUS_PATH");
            if (errorPath) { write(errorPath, "ERROR\n" + e.toString()); }
        } else { alert(mbText("MotionBridge 只读预检失败：") + e.toString()); }
    }
})();
