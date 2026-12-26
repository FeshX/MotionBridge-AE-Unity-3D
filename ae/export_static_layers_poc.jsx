/* FeshX MotionBridge - static mixed 2D/3D layer exporter (safe POC).
 *
 * The active composition is sampled at the current frame only.  PNG footage
 * keeps its native pixels and transform; simple 2D shape/text/solid/precomp
 * layers are rendered to a transparent full-comp PNG. Experimental video
 * sampling requires FeshXMotionBridgeOptions.experimentalVideo === true;
 * default behavior rejects dynamic sources until real AE validation.
 * Mixed 2D/3D is rejected until screen-space ordering and perspective are
 * validated. The optional experimentalLayerBake mode renders each visible
 * layer in AE screen space so cross-layer effects remain visible.
 * The optional experimentalShaderEffects mode keeps a PNG source native for
 * the small set of effects that have a safe Unity shader representation.
 *
 * Optional environment variables for batch use:
 *   FESHX_MB_STATIC_OUT       existing parent folder for the new bundle
 *   FESHX_MB_LAYER_NAMES      comma-separated exact names; empty = all visuals
 *   FESHX_MB_AUTO=1            write DONE/ERROR to FESHX_MB_STATUS_PATH
 */
(function () {
    var options = $.global && $.global.FeshXMotionBridgeOptions;
    var mbText = options && options.localize || function (text) { return text; };
    var OUT_PARENT = options ? options.outputFolder : ($.getenv("FESHX_MB_STATIC_OUT") || "");
    var FILTER_INDICES = options ? options.layerIndices : null;
    var EXPERIMENTAL_VIDEO = !!(options && options.experimentalVideo === true);
    var EXPERIMENTAL_LAYER_BAKE = !!(options && options.experimentalLayerBake === true);
    var EXPERIMENTAL_SHADER_EFFECTS = !!(options && options.experimentalShaderEffects === true);
    var LAYER_FILTER = options ? "" : ($.getenv("FESHX_MB_LAYER_NAMES") || "");
    var AUTO = $.getenv("FESHX_MB_AUTO") === "1";
    var STATUS_PATH = $.getenv("FESHX_MB_STATUS_PATH") || "";
    var duplicate = null;

    function fail(message) { throw new Error(message); }
    function quote(value) {
        return '"' + String(value === undefined || value === null ? "" : value)
            .replace(/\\/g, "\\\\").replace(/"/g, '\\"')
            .replace(/\r/g, "\\r").replace(/\n/g, "\\n")
            .replace(/\t/g, "\\t").replace(/[\x00-\x1f]/g, function (c) {
                return "\\u" + ("0000" + c.charCodeAt(0).toString(16)).slice(-4);
            }) + '"';
    }
    function num(value) {
        if (typeof value !== "number" || !isFinite(value)) { fail(mbText("无法导出非有限数值: ") + value); }
        return String(Math.round(value * 1000000) / 1000000);
    }
    function arr(values, count) {
        var result = [];
        for (var i = 0; i < count; i++) { result.push(num(values[i])); }
        return "[" + result.join(",") + "]";
    }
    function vec(values) { return arr(values, 3); }
    function bool(value) { return value ? "true" : "false"; }
    function hasProperty(layer, name) {
        try { return layer.property(name) !== null; } catch (ignore) { return false; }
    }
    function safeBool(fn) { try { return !!fn(); } catch (ignore) { return false; } }
    function safeString(fn) { try { return String(fn()); } catch (ignore) { return ""; } }
    function isCamera(layer) {
        var byProperty = hasProperty(layer, "ADBE Camera Options Group") || hasProperty(layer, "ADBE Camera Options");
        var byType = false;
        try { byType = (typeof CameraLayer !== "undefined" && layer instanceof CameraLayer); } catch (ignore) {}
        return byProperty || byType || safeString(function () { return layer.matchName || ""; }) === "ADBE Camera Layer";
    }
    function isLight(layer) {
        var byProperty = hasProperty(layer, "ADBE Light Options Group") || hasProperty(layer, "ADBE Light Options");
        var byType = false;
        try { byType = (typeof LightLayer !== "undefined" && layer instanceof LightLayer); } catch (ignore) {}
        return byProperty || byType || safeString(function () { return layer.matchName || ""; }) === "ADBE Light Layer";
    }
    function isSelected(layer, index) {
        if (FILTER_INDICES !== null && FILTER_INDICES !== undefined) {
            for (var j = 0; j < FILTER_INDICES.length; j++) {
                if (FILTER_INDICES[j] === index) { return true; }
            }
            return false;
        }
        if (!LAYER_FILTER) { return true; }
        var tokens = LAYER_FILTER.split(",");
        for (var i = 0; i < tokens.length; i++) {
            if (String(layer.name) === String(tokens[i]).replace(/^\s+|\s+$/g, "")) { return true; }
        }
        return false;
    }
    function activeAt(layer, time) {
        return time >= layer.inPoint - 0.000001 && time < layer.outPoint - 0.000001;
    }
    function getTransformProperty(layer, name, fallback) {
        var group = null;
        try { group = layer.transform; } catch (ignore) {}
        if (!group) { return null; }
        var prop = null;
        try { prop = group[name]; } catch (ignore2) {}
        if (!prop && fallback) { try { prop = group[fallback]; } catch (ignore3) {} }
        return prop;
    }
    function sample(layer, name, fallback, time, defaultValue) {
        var prop = getTransformProperty(layer, name, fallback);
        if (!prop) { fail(mbText("缺少变换属性 ") + name + ": " + layer.name); }
        try {
            var value = prop.valueAtTime(time, false);
            if (value === undefined || value === null) { fail(mbText("变换属性为空: ") + name); }
            return value;
        } catch (error) { fail(mbText("无法采样变换 ") + name + " (" + layer.name + "): " + error.toString()); }
    }
    function getSource(layer) {
        try { return layer.source; } catch (ignore) { return null; }
    }
    function getFile(source) {
        try { return source && source.file ? source.file : null; } catch (ignore) { return null; }
    }
    function sourceKind(source) {
        if (!source) { return "none"; }
        try { if (source instanceof CompItem) { return "precomp"; } } catch (ignore) {}
        try { if (source instanceof FootageItem) { return "footage"; } } catch (ignore2) {}
        return "other";
    }
    function propertyCount(layer, name) {
        var group = null;
        try { group = layer.property(name); } catch (ignore) {}
        if (!group) { return 0; }
        try { return group.numProperties || 0; } catch (ignore2) { return 0; }
    }
    function canUseShaderEffect(layer, source, file) {
        if (!EXPERIMENTAL_SHADER_EFFECTS || sourceKind(source) !== "footage" || !file || !file.exists ||
            !/\.png$/i.test(file.name) || propertyCount(layer, "ADBE Mask Parade") > 0) { return false; }
        var effects = null;
        try { effects = layer.property("ADBE Effect Parade"); } catch (ignore) {}
        if (!effects || !(effects.numProperties > 0)) { return false; }
        for (var i = 1; i <= effects.numProperties; i++) {
            var effect = null;
            try { effect = effects.property(i); } catch (ignoreEffect) {}
            var matchName = safeString(function () { return effect && effect.matchName; });
            if (matchName !== "ADBE Fill") { return false; }
        }
        return true;
    }
    function needsRasterizedPixels(layer, source, file) {
        // Text, shape and precomp layers have no standalone file to copy.  A
        // PNG with masks/effects also cannot use its source pixels because
        // that would silently discard the AE appearance (for example Fill,
        // Gradient Fill, Glow or a layer style).  Render these layers in an
        // isolated duplicate of the composition instead.
        if (propertyCount(layer, "ADBE Effect Parade") > 0 && !canUseShaderEffect(layer, source, file)) {
            return true;
        }
        if (propertyCount(layer, "ADBE Mask Parade") > 0) {
            return true;
        }
        if (sourceKind(source) === "precomp" || !file || !file.exists) { return true; }
        if (/\.png$/i.test(file.name)) { return false; }
        return !(EXPERIMENTAL_VIDEO && isVideoFootage(source, file));
    }
    function isVideoFootage(source, file) {
        return sourceKind(source) === "footage" && !!(file && file.exists) &&
            /\.(mp4|mov)$/i.test(file.name) && !!(source.mainSource && source.mainSource.isStill === false);
    }
    function videoRestrictions(layer, source, comp, issues) {
        // This conservative subset prevents silent approximations until AE/Unity
        // multi-frame tests establish the behavior of the other interpretations.
        try {
            var media = source.mainSource;
            if (source.hasVideo !== true) { issue(issues, "error", "video-stream-unknown", layer, mbText("实验视频路径要求素材包含视频流")); }
            if (app.project.linearBlending !== false || app.project.linearizeWorkingSpace !== false || app.project.bitsPerChannel !== 8) {
                issue(issues, "error", "video-color-unverified", layer, mbText("实验视频路径要求 8 位且不启用线性混合或线性工作空间"));
            }
            if (source.useProxy !== false) { issue(issues, "error", "video-proxy", layer, mbText("实验视频路径不支持代理或无法确认代理状态")); }
            if (media.hasAlpha !== false) { issue(issues, "error", "video-alpha-unverified", layer, mbText("实验视频路径只接受无 alpha 的素材")); }
            if (typeof FieldSeparationType === "undefined" || media.fieldSeparationType !== FieldSeparationType.OFF ||
                typeof PulldownPhase === "undefined" || media.removePulldown !== PulldownPhase.OFF) {
                issue(issues, "error", "video-fields-unverified", layer, mbText("实验视频路径不支持场分离、去除下拉或无法确认其设置"));
            }
            if (media.loop !== 1) { issue(issues, "error", "video-loop-unverified", layer, mbText("实验视频路径不支持循环或无法确认循环次数")); }
            if (media.conformFrameRate !== 0) { issue(issues, "error", "video-conform-unverified", layer, mbText("实验视频路径不支持解释帧率或无法确认解释设置")); }
            if (!(media.nativeFrameRate > 0) || Math.abs(media.nativeFrameRate - comp.frameRate) > 0.0001 ||
                !(media.displayFrameRate > 0) || Math.abs(media.displayFrameRate - media.nativeFrameRate) > 0.0001) {
                issue(issues, "error", "video-fps-unverified", layer, mbText("实验视频路径要求素材和合成帧率一致且解释帧率已知"));
            }
            if (layer.timeRemapEnabled !== false || layer.stretch !== 100 || layer.startTime !== 0) {
                issue(issues, "error", "video-time-unverified", layer, mbText("实验视频路径暂不支持时间重映射、时间拉伸、非零起始时间或无法确认这些设置"));
            }
        } catch (error) {
            issue(issues, "error", "video-interpretation-unknown", layer, mbText("无法确认视频解释与时间设置: ") + error.toString());
        }
    }
    function issue(list, severity, code, layer, message) {
        list.push({ severity: severity, code: code, layer: layer ? String(layer.name) : "", message: message });
    }
    function issuesJson(list) {
        var parts = [];
        for (var i = 0; i < list.length; i++) {
            parts.push('{"severity":' + quote(list[i].severity) + ',"code":' + quote(list[i].code) +
                ',"layer":' + quote(list[i].layer) + ',"message":' + quote(list[i].message) + '}');
        }
        return "[" + parts.join(",") + "]";
    }
    function effectHintsJson(layer, source) {
        var hints = [];
        function add(kind, name, matchName, strategy, color) {
            var json = '{"kind":' + quote(kind) + ',"name":' + quote(name) +
                ',"matchName":' + quote(matchName) + ',"strategy":' + quote(strategy);
            if (color && color.length >= 3) { json += ',"color":' + arr(color, 3); }
            hints.push(json + '}');
        }
        if (hasProperty(layer, "ADBE Text Properties")) {
            add("text", "Text Layer", "ADBE Text Layer", "baked_visual");
        }
        if (sourceKind(source) === "precomp") {
            add("precomp", "Precomposition", "ADBE Precomp Layer", "baked_visual");
        }
        var effects = null;
        try { effects = layer.property("ADBE Effect Parade"); } catch (ignoreEffects) {}
        if (effects && effects.numProperties > 0) {
            for (var e = 1; e <= effects.numProperties; e++) {
                var effect = effects.property(e);
                var name = safeString(function () { return effect.name; });
                var matchName = safeString(function () { return effect.matchName; });
                var token = (name + " " + matchName).toLowerCase();
                var kind = "other";
                var strategy = "baked_visual";
                if (token.indexOf("fill") >= 0 || token.indexOf("填充") >= 0) {
                    kind = "fill";
                    strategy = "shader_candidate";
                } else if (token.indexOf("glow") >= 0 || token.indexOf("发光") >= 0) {
                    kind = "glow";
                    // Glow parameters are not imported by the current Unity path.
                    strategy = "baked_visual";
                } else if (token.indexOf("tint") >= 0 || token.indexOf("着色") >= 0) {
                    kind = "tint";
                    strategy = "baked_visual";
                } else if (token.indexOf("opacity") >= 0 || token.indexOf("透明") >= 0) {
                    kind = "opacity";
                    strategy = "baked_visual";
                }
                var color = null;
                if (kind === "fill") {
                    try {
                        var colorProperty = effect.property("ADBE Fill-0002");
                        if (colorProperty) { color = colorProperty.valueAtTime(time, false); }
                    } catch (ignoreFillColor) {}
                }
                add(kind, name, matchName, strategy, color);
            }
        }
        var masks = null;
        try { masks = layer.property("ADBE Mask Parade"); } catch (ignoreMasks) {}
        if (masks && masks.numProperties > 0) {
            add("mask", "Mask", "ADBE Mask Parade", "baked_visual");
        }
        return "[" + hints.join(",") + "]";
    }
    function ensureFolder(path) {
        var folder = new Folder(path);
        if (!folder.exists && !folder.create()) { fail(mbText("无法创建目录: ") + path); }
        return folder;
    }
    function writeText(path, text) {
        var file = new File(path);
        if (!file.parent.exists) { file.parent.create(); }
        file.encoding = "UTF-8";
        if (!file.open("w")) { fail(mbText("无法写入文件: ") + path); }
        file.write(text);
        file.close();
    }
    function report(message, success, resultPath) {
        if (options) { $.global.FeshXMotionBridgeResult = { success: success, message: message, path: resultPath || "", reportPath: failureReportPath }; }
        else if (AUTO && STATUS_PATH) { writeText(STATUS_PATH, (success ? "DONE\n" : "ERROR\n") + message); }
        else { alert(message); }
    }
    function waitForPng(path) {
        var previousLength = -1;
        for (var attempt = 0; attempt < 100; attempt++) {
            var current = new File(path);
            if (current.exists && current.length > 0 && current.length === previousLength) { return; }
            previousLength = current.exists ? current.length : -1;
            $.sleep(100);
        }
        fail(mbText("PNG 写入未完成: ") + path);
    }
    function verifyPngSize(file, width, height) {
        var png = new File(file.fsName);
        png.encoding = "BINARY";
        if (!png.open("r")) { fail(mbText("无法读取渲染的 PNG: ") + png.fsName); }
        var header;
        try { header = png.read(24); } finally { png.close(); }
        if (header.length < 24 || header.charCodeAt(0) !== 137 || header.substr(1, 3) !== "PNG" || header.substr(12, 4) !== "IHDR") {
            fail(mbText("渲染结果不是有效的 PNG: ") + png.fsName);
        }
        function u32(offset) {
            return header.charCodeAt(offset) * 16777216 + header.charCodeAt(offset + 1) * 65536 +
                header.charCodeAt(offset + 2) * 256 + header.charCodeAt(offset + 3);
        }
        if (u32(16) !== width || u32(20) !== height) {
            fail(mbText("PNG 分辨率错误: ") + u32(16) + "×" + u32(20) + mbText("，预期 ") + width + "×" + height);
        }
    }
    function renderIsolated(comp, layerIndex, time, file) {
        var dup = comp.duplicate();
        try {
            dup.resolutionFactor = [1, 1];
            for (var i = 1; i <= dup.numLayers; i++) {
                var keepCamera = isCamera(dup.layer(i));
                if (!keepCamera) {
                    dup.layer(i).enabled = (i === layerIndex);
                    try { dup.layer(i).solo = false; } catch (ignoreSolo) {}
                }
            }
            dup.saveFrameToPng(time, file);
            waitForPng(file.fsName);
            verifyPngSize(file, comp.width, comp.height);
        } finally { try { dup.remove(); } catch (ignore) {} }
    }
    function setStaticProperty(property, value) {
        if (!property) { fail(mbText("无法重置素材提取用的变换属性")); }
        if (property.canSetExpression) {
            property.expressionEnabled = false;
            if (property.expressionEnabled) { fail(mbText("无法关闭素材提取副本的表达式")); }
        }
        while (property.numKeys > 0) { property.removeKey(property.numKeys); }
        property.setValue(value);
    }
    function renderVideoSourceFrame(comp, item, sourceTime, file) {
        var dup = comp.duplicate();
        try {
            dup.resolutionFactor = [1, 1];
            dup.width = item.layer.source.width;
            dup.height = item.layer.source.height;
            for (var i = 1; i <= dup.numLayers; i++) { dup.layer(i).enabled = i === item.index; }
            var target = dup.layer(item.index);
            target.threeDLayer = false;
            if (typeof AutoOrientType === "undefined") { fail(mbText("无法确认素材提取副本的自动朝向设置")); }
            target.autoOrient = AutoOrientType.NO_AUTO_ORIENT;
            if (target.autoOrient !== AutoOrientType.NO_AUTO_ORIENT) { fail(mbText("无法关闭素材提取副本的自动朝向")); }
            var transform = target.transform;
            setStaticProperty(transform.anchorPoint, [dup.width / 2, dup.height / 2]);
            setStaticProperty(transform.position, [dup.width / 2, dup.height / 2]);
            setStaticProperty(transform.scale, [100, 100]);
            setStaticProperty(transform.rotation, 0);
            setStaticProperty(transform.opacity, 100);
            if (!target.timeRemapEnabled) { target.timeRemapEnabled = true; }
            setStaticProperty(target.property("ADBE Time Remapping"), sourceTime);
            dup.saveFrameToPng(comp.time, file);
            waitForPng(file.fsName);
            verifyPngSize(file, dup.width, dup.height);
        } finally { try { dup.remove(); } catch (ignore) {} }
    }
    function renderReference(comp, selected, time, file) {
        var dup = comp.duplicate();
        try {
            dup.resolutionFactor = [1, 1];
            if (LAYER_FILTER || FILTER_INDICES !== null && FILTER_INDICES !== undefined) {
                for (var i = 1; i <= dup.numLayers; i++) {
                    var candidate = dup.layer(i);
                    if (!isCamera(candidate) && safeBool(function () { return candidate.hasVideo; })) {
                        candidate.enabled = false;
                    }
                }
                for (var s = 0; s < selected.length; s++) {
                    dup.layer(selected[s].index).enabled = true;
                }
            }
            dup.saveFrameToPng(time, file);
            waitForPng(file.fsName);
            verifyPngSize(file, comp.width, comp.height);
        } finally { try { dup.remove(); } catch (ignore) {} }
    }
    function dot(a, b) { return a[0] * b[0] + a[1] * b[1] + a[2] * b[2]; }
    function length(a) { return Math.sqrt(dot(a, a)); }
    function determinant(a, b, c) {
        return a[0] * (b[1] * c[2] - b[2] * c[1]) - a[1] * (b[0] * c[2] - b[2] * c[0]) + a[2] * (b[0] * c[1] - b[1] * c[0]);
    }
    function near(a, b) {
        return Math.abs(a[0] - b[0]) < 0.0001 && Math.abs(a[1] - b[1]) < 0.0001 && Math.abs(a[2] - b[2]) < 0.0001;
    }
    function sourceJson(source, file) {
        var width = 0, height = 0;
        try { width = source.width; height = source.height; } catch (ignore) {}
        return '{"width":' + num(width) + ',"height":' + num(height) + ',"file":' + quote(file ? file.fsName : "") + '}';
    }
    function evalPoint(sampleLayer, sampleProperty, expression, time) {
        var p = sampleLayer.property("ADBE Effect Parade").addProperty("ADBE Point3D Control").property("ADBE Point3D Control-0001");
        p.expression = expression;
        if (p.expressionError) { fail(mbText("AE 表达式错误: ") + p.expressionError); }
        var value = p.valueAtTime(time, false);
        if (p.expressionError) { fail(mbText("AE 表达式错误: ") + p.expressionError); }
        if (!value || value.length < 3) { fail(mbText("AE 表达式没有返回 3D 向量: ") + sampleProperty); }
        for (var i = 0; i < 3; i++) { if (typeof value[i] !== "number" || !isFinite(value[i])) { fail(mbText("AE 表达式返回非有限值: ") + sampleProperty); } }
        return [value[0], value[1], value[2]];
    }
    function sampleWorld(sampleLayer, index, method, value, time) {
        return evalPoint(sampleLayer, method, "thisComp.layer(" + index + ")." + method + "([" + num(value[0]) + "," + num(value[1]) + "," + num(value[2]) + "])", time);
    }
    function sampleLayerBasis(probe, index, time) {
        // Measure displacement over 100 source pixels. On scaled precomps
        // toWorldVec can return the reciprocal of the actual layer scale.
        var start = sampleWorld(probe, index, "toWorld", [0, 0, 0], time);
        function axis(point) {
            var end = sampleWorld(probe, index, "toWorld", point, time);
            return [(end[0]-start[0])/100, (end[1]-start[1])/100, (end[2]-start[2])/100];
        }
        return [axis([100,0,0]), axis([0,100,0]), axis([0,0,100])];
    }
    function sampleScreenPoint(sampleLayer, index, value, time) {
        return evalPoint(sampleLayer, "toComp", "thisComp.layer(" + index + ").toComp([" + num(value[0]) + "," + num(value[1]) + "," + num(value[2]) + "])", time);
    }
    function screenCornersJson(sampleLayer, index, width, height, time) {
        var points = [[0, 0, 0], [width, 0, 0], [0, height, 0], [width, height, 0]];
        var values = [];
        for (var i = 0; i < points.length; i++) {
            var point = sampleScreenPoint(sampleLayer, index, points[i], time);
            values.push(num(point[0]), num(point[1]));
        }
        return "[" + values.join(",") + "]";
    }
    function sampleSourceTime(sampleLayer, index, time) {
        return evalPoint(sampleLayer, "sourceTime", "var t=thisComp.layer(" + index + ").sourceTime(time); [t,0,0]", time)[0];
    }
    function cameraNumber(camera, name, fallback, time) {
        var group = null;
        try { group = camera.property("ADBE Camera Options Group"); } catch (ignore) {}
        if (!group) { return fallback; }
        var p = null;
        try { p = group.property(name); } catch (ignore2) {}
        if (!p) { return fallback; }
        try { return p.valueAtTime(time, false); } catch (ignore3) { fail(mbText("无法读取相机属性: ") + name); }
    }

    function renderHandoffPng(comp, time, file) {
        comp.resolutionFactor = [1, 1];
        comp.saveFrameToPng(time, file);
        waitForPng(file.fsName);
        verifyPngSize(file, comp.width, comp.height);
    }

    function exportLayeredHandoff(comp, time) {
        if (!FILTER_INDICES || !FILTER_INDICES.length) { fail(mbText("请选择至少一个外层 3D 预合成作为按钮")); }
        if (!isFinite(time) || time < 0 || time >= comp.duration || comp.frameRate <= 0 ||
            Math.abs(comp.pixelAspect - 1) > 0.00001 ||
            comp.width > 8192 || comp.height > 8192 ||
            (app.project.workingSpace && app.project.workingSpace !== "None")) {
            fail(mbText("分层交接帧需要有效的方形像素合成、最大 8192 像素边长和关闭工作色彩空间"));
        }
        var renderer = String(comp.renderer);
        if (renderer !== "ADBE Advanced 3d" && renderer !== "Classic 3D" && renderer !== "经典 3D") {
            fail(mbText("分层交接帧需要经典 3D 渲染器"));
        }

        for (var k = 1; k <= comp.numLayers; k++) {
            var candidate = comp.layer(k);
            if (candidate.solo || (isLight(candidate) && candidate.enabled && activeAt(candidate, time))) {
                fail(mbText("请关闭独奏和当前帧的外层 3D 灯光"));
            }
        }
        var originalCamera = comp.activeCamera;
        var depthOfField = originalCamera ? cameraNumber(originalCamera, "ADBE Camera Depth of Field", null, time) : null;
        if (depthOfField !== 0 && depthOfField !== false) {
            fail(mbText("分层交接帧需要一台活动相机并关闭景深"));
        }

        var indices = FILTER_INDICES.slice(0);
        indices.sort(function (a, b) { return a - b; });
        for (var i = 0; i < indices.length; i++) {
            var index = indices[i];
            if (index < 1 || index > comp.numLayers || index !== Math.floor(index) ||
                (i > 0 && index === indices[i - 1])) { fail(mbText("按钮图层索引无效")); }
            var layer = comp.layer(index);
            var source = getSource(layer);
            if (!(source instanceof CompItem) || !layer.threeDLayer || !layer.enabled ||
                !activeAt(layer, time) || layer.guideLayer || layer.collapseTransformation ||
                layer.adjustmentLayer || layer.hasTrackMatte || layer.isTrackMatte ||
                layer.preserveTransparency || (comp.motionBlur && layer.motionBlur) ||
                (comp.frameBlending && layer.frameBlending) ||
                layer.blendingMode !== BlendingMode.NORMAL ||
                propertyCount(layer, "ADBE Mask Parade") > 0 ||
                propertyCount(layer, "ADBE Effect Parade") > 0 ||
                Math.abs(source.pixelAspect - 1) > 0.00001 ||
                source.width > 8192 || source.height > 8192) {
                fail(mbText("所选图层必须是可独立烘焙的普通外层 3D 预合成：") + layer.name);
            }
        }

        var folder = new Folder(OUT_PARENT + "/MotionBridgeHandoff_" + new Date().getTime());
        if (!folder.create()) { fail(mbText("无法创建分层交接帧目录")); }
        var assets = ensureFolder(folder.fsName + "/assets");
        var reference = ensureFolder(folder.fsName + "/reference");
        var copy = comp.duplicate();
        try {
            copy.time = time;
            renderHandoffPng(copy, time, new File(reference.fsName + "/handoff.png"));
            var probe = copy.layers.addNull();
            probe.moveToEnd();
            probe.enabled = false;
            var ci = originalCamera.index;
            var camOrigin = sampleWorld(probe, ci, "toWorld", [0, 0, 0], time);
            var camX = sampleWorld(probe, ci, "toWorldVec", [1, 0, 0], time);
            var camY = sampleWorld(probe, ci, "toWorldVec", [0, 1, 0], time);
            var camZ = sampleWorld(probe, ci, "toWorldVec", [0, 0, 1], time);
            var zoom = cameraNumber(originalCamera, "ADBE Camera Zoom", 0, time);
            if (!(zoom > 1 && zoom < 20000) || Math.abs(length(camX)-1) > 0.0001 ||
                Math.abs(length(camY)-1) > 0.0001 || Math.abs(length(camZ)-1) > 0.0001 ||
                Math.abs(dot(camX,camY)) > 0.0001 || Math.abs(dot(camX,camZ)) > 0.0001 ||
                Math.abs(dot(camY,camZ)) > 0.0001 || Math.abs(determinant(camX,camY,camZ)-1) > 0.0001) {
                fail(mbText("相机的世界基或 Zoom 超出支持范围"));
            }

            function asset(id, width, height) {
                return '{"id":' + quote(id) + ',"path":' + quote("assets/" + id + ".png") +
                    ',"kind":"png","alpha":"premultiplied-black","width":' + num(width) + ',"height":' + num(height) + '}';
            }
            var images = [asset("plate", comp.width, comp.height)], buttons = [];
            for (var n = 0; n < indices.length; n++) {
                var li = indices[n], selected = copy.layer(li), name = "button-" + li;
                var src = selected.source, w = src.width, h = src.height;
                var anchor = sample(selected, "anchorPoint", null, time, null);
                var opacity = sample(selected, "opacity", null, time, 100);
                if (!(opacity > 0)) { fail(mbText("按钮在交接帧完全透明：") + selected.name); }
                var origin = sampleWorld(probe, li, "toWorld", anchor, time);
                var basis = sampleLayerBasis(probe, li, time);
                var bx = basis[0], by = basis[1], bz = basis[2];
                var lx = length(bx), ly = length(by), lz = length(bz);
                if (lx < 0.000001 || ly < 0.000001 || lz < 0.000001 || determinant(bx, by, bz) <= 0 ||
                    Math.abs(dot(bx,by)/(lx*ly)) > 0.0001 || Math.abs(dot(bx,bz)/(lx*lz)) > 0.0001 ||
                    Math.abs(dot(by,bz)/(ly*lz)) > 0.0001) { fail(mbText("按钮包含剪切、镜像或退化变换：") + selected.name); }
                var delta = [origin[0]-camOrigin[0], origin[1]-camOrigin[1], origin[2]-camOrigin[2]];
                for (var c = 0; c < 4; c++) {
                    var depth = dot(delta,camZ) + (c%2 ? w-anchor[0] : -anchor[0])*dot(bx,camZ) +
                        (c>=2 ? h-anchor[1] : -anchor[1])*dot(by,camZ);
                    if (!(depth > 1 && depth < 20000)) { fail(mbText("按钮超出相机裁剪范围：") + selected.name); }
                }
                var corners = screenCornersJson(probe, li, w, h, time);
                // AE sourceTime includes the precomp's display start, saveFrameToPng uses local seconds.
                var sourceTime = sampleSourceTime(probe, li, time) - (src.displayStartTime || 0);
                if (Math.abs(sourceTime) < 0.000001) { sourceTime = 0; }
                if (sourceTime < 0 || sourceTime >= src.duration) { fail(mbText("预合成源时间超出范围：") + selected.name); }
                var sourceCopy = src.duplicate();
                try {
                    // saveFrameToPng mattes translucent pixels against the composition background.
                    sourceCopy.bgColor = [0, 0, 0];
                    renderHandoffPng(sourceCopy, sourceTime, new File(assets.fsName + "/" + name + ".png"));
                }
                finally { sourceCopy.remove(); }
                images.push(asset(name,w,h));
                buttons.push('{"id":"layer-' + li + '","name":' + quote(selected.name) + ',"orderTopFirst":' + (n+1) +
                    ',"role":"button","assetId":' + quote(name) + ',"localImageRect":[0,0,' + num(w) + ',' + num(h) +
                    '],"anchor":' + arr(anchor,2) + ',"snapshot":{"position":' + arr(origin,2) +
                    ',"scalePercent":[100,100],"rotationDegrees":0,"opacityPercent":' + num(opacity) +
                    '},"outputMode":"native_3d_plane","transform3d":{"origin":' + vec(origin) + ',"basisX":' + vec(bx) +
                    ',"basisY":' + vec(by) + ',"basisZ":' + vec(bz) + '},"aeScreenCorners":' + corners + '}');
            }

            probe.remove();
            for (var j = 0; j < indices.length; j++) { copy.layer(indices[j]).enabled = false; }
            renderHandoffPng(copy, time, new File(assets.fsName + "/plate.png"));
            var manifest = '{"format":"feshx.motionbridge","version":"1.0","sourceProjectId":"ae-layered-handoff",' +
                '"composition":{"id":"layered-handoff","name":' + quote(comp.name) + ',"width":' + num(comp.width) +
                ',"height":' + num(comp.height) + ',"fps":{"numerator":' + Math.round(comp.frameRate*1000) +
                ',"denominator":1000},"rangeSeconds":[0,' + num(comp.duration) + '],"handoffSeconds":' + num(time) +
                '},"assets":[' + images.join(",") + '],"layers":[' + buttons.join(",") + '],"handoffPlateAssetId":"plate",' +
                '"camera":{"type":"single-node","position":' + vec(camOrigin) + ',"basisX":' + vec(camX) +
                ',"basisY":' + vec(camY) + ',"basisZ":' + vec(camZ) + ',"zoom":' + num(zoom) + ',"nearClip":1,"farClip":20000},' +
                '"transition":{"mode":"native"},"reference":{"handoffImage":"reference/handoff.png","alpha":"premultiplied-black"},' +
                '"requiredFeatures":["layered-handoff","native-3d-plane","classic-3d-camera","world-camera-basis","premultiplied-black-png"]}';
            writeText(folder.fsName + "/manifest.json", manifest);
            report(mbText("分层交接帧已导出，按钮 ") + buttons.length + mbText(" 个。请在 Unity 查看参考帧误差和点击区域。"), true, folder.fsName);
        } finally { copy.remove(); }
    }

    var failureReportPath = "";
    try {
        if (!app.project || !(app.project.activeItem instanceof CompItem)) { fail(mbText("请先在 AE 中选中或打开要导出的合成")); }
        var comp = app.project.activeItem;
        if (!OUT_PARENT) {
            var selectedParent = Folder.selectDialog(mbText("选择 MotionBridge bundle 的导出上级目录"));
            if (!selectedParent) { return; }
            OUT_PARENT = selectedParent.fsName;
        }
        var time = comp.time;
        if (options && options.layeredHandoff === true) { exportLayeredHandoff(comp, time); return; }
        var issues = [];
        var visuals = [];
        var cameras = [];
        var lights = [];
        var renderer = String(comp.renderer || "");
        if (!(comp.width > 0 && comp.height > 0 && comp.duration > 0 && comp.frameRate > 0) ||
            !isFinite(time) || time < 0 || time >= comp.duration) {
            issue(issues, "error", "composition-range", null, mbText("合成尺寸、时长、帧率或当前帧无效"));
        }
        if (Math.abs(comp.pixelAspect - 1) > 0.00001) {
            issue(issues, "error", "pixel-aspect", null, mbText("只支持方形像素合成"));
        }
        try {
            var workingSpace = app.project.workingSpace;
            if (workingSpace && String(workingSpace) !== "None") {
                issue(issues, "error", "color-management", null, mbText("项目启用了工作色彩空间，PNG 色彩解释尚未验证"));
            }
        } catch (ignoreColor) {
            issue(issues, "error", "color-management-unknown", null, mbText("无法读取项目色彩空间"));
        }

        for (var i = 1; i <= comp.numLayers; i++) {
            var layer = comp.layer(i);
            if (!EXPERIMENTAL_LAYER_BAKE && safeBool(function () { return layer.solo; })) {
                issue(issues, "error", "solo", layer, mbText("存在独奏图层；当前 POC 不推断独奏后的可见性"));
            }
            if (!layer.enabled || safeBool(function () { return layer.guideLayer; })) { continue; }
            if (isCamera(layer)) { if (activeAt(layer, time)) { cameras.push({ layer: layer, index: i }); } continue; }
            if (isLight(layer)) { if (activeAt(layer, time)) { lights.push({ layer: layer, index: i }); } continue; }
            if (safeBool(function () { return layer.nullLayer; })) { continue; }
            if (!safeBool(function () { return layer.hasVideo; })) {
                if (safeBool(function () { return layer.hasAudio; })) { issue(issues, "warning", "audio-layer-skipped", layer, mbText("音频层不导出视觉资产")); }
                continue;
            }
            if (!isSelected(layer, i)) {
                if (!EXPERIMENTAL_LAYER_BAKE && activeAt(layer, time) && (safeBool(function () { return layer.adjustmentLayer; }) ||
                    safeBool(function () { return layer.hasTrackMatte; }) ||
                    safeBool(function () { return layer.isTrackMatte; }))) {
                    issue(issues, "error", "filtered-cross-layer", layer, mbText("被过滤图层包含调整层或轨道遮罩依赖"));
                }
                issue(issues, "warning", "layer-filtered", layer, mbText("由 FESHX_MB_LAYER_NAMES 过滤")); continue;
            }
            if (!activeAt(layer, time)) { issue(issues, "warning", "layer-not-visible", layer, mbText("当前帧不在图层有效区间")); continue; }
            visuals.push({ layer: layer, index: i });
        }

        if (lights.length > 0) { issue(issues, "error", "light-layer", lights[0].layer, mbText("灯光不能映射到当前 Unity POC")); }
        var has3d = false, has2d = false, planeCount = 0;
        for (var v = 0; v < visuals.length; v++) {
            var item = visuals[v], l = item.layer;
            var sourceForMode = getSource(l), fileForMode = getFile(sourceForMode);
            item.rasterize = EXPERIMENTAL_LAYER_BAKE || needsRasterizedPixels(l, sourceForMode, fileForMode);
            if (!item.rasterize && canUseShaderEffect(l, sourceForMode, fileForMode)) {
                issue(issues, "warning", "shader-effect-candidate", l, mbText("Fill 效果保留为原生素材，Unity 可用 Fill Shader 重建"));
            }
            if (EXPERIMENTAL_LAYER_BAKE) {
                issue(issues, "warning", "experimental-layer-bake", l, mbText("逐层烘焙保留当前帧的 AE 效果；跨层关系按单层隔离渲染"));
            }
            // A 3D layer that is rendered into a full-composition PNG is a
            // baked 2D visual in the bundle.  It must not turn on the Unity
            // camera path or trigger the unsupported 2D/3D mixed-layout check.
            if (l.threeDLayer && !item.rasterize) { has3d = true; planeCount++; } else { has2d = true; }
            if (!EXPERIMENTAL_LAYER_BAKE && l.parent) { issue(issues, "error", "parent", l, mbText("存在父子关系，当前 POC 不导出父级链")); }
            if (!EXPERIMENTAL_LAYER_BAKE && l.adjustmentLayer) { issue(issues, "error", "adjustment-layer", l, mbText("调整层会跨图层影响结果")); }
            if (!EXPERIMENTAL_LAYER_BAKE && l.blendingMode !== BlendingMode.NORMAL) { issue(issues, "error", "blend-mode", l, mbText("非普通混合模式无法安全拆层")); }
            if (!EXPERIMENTAL_LAYER_BAKE && l.trackMatteType !== TrackMatteType.NO_TRACK_MATTE) { issue(issues, "error", "track-matte", l, mbText("轨道遮罩依赖相邻图层")); }
            if (!EXPERIMENTAL_LAYER_BAKE && (safeBool(function () { return l.hasTrackMatte; }) || safeBool(function () { return l.isTrackMatte; }))) {
                issue(issues, "error", "track-matte", l, mbText("轨道遮罩依赖其他图层"));
            }
            if (!EXPERIMENTAL_LAYER_BAKE && safeBool(function () { return l.collapseTransformation; })) { issue(issues, "error", "collapse-transform", l, mbText("折叠变换无法安全拆分")); }
            if (!EXPERIMENTAL_LAYER_BAKE && safeBool(function () { return l.preserveTransparency; })) { issue(issues, "error", "preserve-transparency", l, mbText("保留透明度依赖底层图像")); }
            if (!EXPERIMENTAL_LAYER_BAKE && comp.frameBlending && safeBool(function () { return l.frameBlending; })) { issue(issues, "error", "frame-blending", l, mbText("帧混合未验证")); }
            var positionProp = getTransformProperty(l, "position", null);
            if (positionProp && safeBool(function () { return positionProp.dimensionsSeparated; })) {
                issue(issues, "error", "separated-position", l, mbText("分离维度的位置暂不支持"));
            }
            var effects = null, masks = null;
            try { effects = l.property("ADBE Effect Parade"); } catch (ignore1) {}
            try { masks = l.property("ADBE Mask Parade"); } catch (ignore2) {}
            if (effects && effects.numProperties > 0 && !(EXPERIMENTAL_SHADER_EFFECTS && canUseShaderEffect(l, sourceForMode, fileForMode))) {
                issue(issues, "warning", "effects-rasterized", l, mbText("图层含效果，将使用 AE 隔离渲染保留视觉结果"));
            }
            if (masks && masks.numProperties > 0) {
                issue(issues, "warning", "masks-rasterized", l, mbText("图层含蒙版，将使用 AE 隔离渲染保留视觉结果"));
            }
            if (!EXPERIMENTAL_LAYER_BAKE && comp.motionBlur && l.motionBlur) { issue(issues, "error", "motion-blur", l, mbText("运动模糊暂不支持")); }
            var source = getSource(l);
            var file = getFile(source);
            if (source && (!(source.width > 0) || !(source.height > 0) || Math.abs(source.pixelAspect - 1) > 0.00001)) {
                issue(issues, "error", "source-dimensions", l, mbText("素材尺寸或像素纵横比不受支持"));
            }
            var videoFootage = EXPERIMENTAL_VIDEO && isVideoFootage(source, file);
            if (videoFootage) {
                videoRestrictions(l, source, comp, issues);
                if (Math.abs(time * comp.frameRate - Math.round(time * comp.frameRate)) > 0.00001) {
                    issue(issues, "error", "video-subframe-unverified", l, mbText("实验视频路径只接受合成帧边界上的时间"));
                }
            }
            if (item.rasterize && l.threeDLayer) {
                issue(issues, "warning", "3d-rasterized", l, mbText("3D 图层将烘焙为屏幕空间 PNG，不保留可编辑的 3D 平面"));
            }
            if (file && !file.exists) { issue(issues, "error", "missing-source", l, mbText("源素材文件不存在")); }
            if (source && source.mainSource && source.mainSource.isStill === false && !videoFootage) {
                issue(issues, "error", "animated-source", l, mbText("动态素材必须是可读取的 Footage 文件"));
            }
            if (file && /\.png$/i.test(file.name)) {
                try {
                    var alphaMode = source.mainSource.alphaMode;
                    if (typeof AlphaMode === "undefined" || alphaMode !== AlphaMode.STRAIGHT) {
                        issue(issues, "error", "alpha-mode", l, mbText("只支持直通 alpha；忽略或预乘 alpha 无法直接复制"));
                    }
                } catch (ignoreAlpha) { issue(issues, "error", "alpha-mode-unknown", l, mbText("无法读取 PNG alpha 解释")); }
            } else if (!videoFootage && /^\s*\[button\]/i.test(l.name)) {
                issue(issues, "error", "baked-button", l, mbText("整幅合成烘焙的按钮命中区域会覆盖全屏；请使用独立 PNG"));
            }
        }
        if (visuals.length === 0) { issue(issues, "error", "no-visual-layers", null, mbText("没有可导出的视觉图层")); }
        if (!EXPERIMENTAL_LAYER_BAKE && has2d && has3d) { issue(issues, "error", "mixed-2d-3d", null, mbText("混合 2D/3D 的屏幕空间及层序尚未验证")); }
        if (!EXPERIMENTAL_LAYER_BAKE && planeCount > 1) { issue(issues, "error", "multiple-3d-planes", null, mbText("多个 3D 平面的遮挡和层序尚未验证")); }
        // AE 2024 exposes the Classic 3D renderer with this historical match name.
        if (!EXPERIMENTAL_LAYER_BAKE && has3d && renderer !== "ADBE Advanced 3d" && renderer !== "Classic 3D" && renderer !== "经典 3D") {
            issue(issues, "error", "renderer-unverified", null, mbText("3D 渲染器标识尚未验证: ") + renderer);
        }
        if (!EXPERIMENTAL_LAYER_BAKE && has3d && cameras.length !== 1) { issue(issues, "error", "camera-count", null, mbText("存在 3D 图层时必须恰好有一台启用相机")); }
        if (!EXPERIMENTAL_LAYER_BAKE && !has3d && cameras.length > 1) { issue(issues, "error", "camera-count", null, mbText("当前 POC 只接受一台相机")); }
        var camera = cameras.length > 0 ? cameras[0] : null;
        if (!has3d || EXPERIMENTAL_LAYER_BAKE) { camera = null; }
        if (camera) {
            var depthOfField = cameraNumber(camera.layer, "ADBE Camera Depth of Field", null, time);
            if (depthOfField === null) { issue(issues, "error", "camera-options-unknown", camera.layer, mbText("无法确认相机景深设置")); }
            else if (depthOfField) { issue(issues, "error", "camera-depth-of-field", camera.layer, mbText("相机景深尚未支持")); }
        }

        var errors = [];
        for (var e = 0; e < issues.length; e++) { if (issues[e].severity === "error") { errors.push(issues[e]); } }
        var preflightJson = '{"tool":"FeshX MotionBridge static-layer exporter","version":"1.0",' +
            '"composition":' + quote(comp.name) + ',"renderer":' + quote(renderer) +
            ',"currentTime":' + num(time) + ',"layerFilter":' + quote(FILTER_INDICES ? "indices:" + FILTER_INDICES.join(",") : LAYER_FILTER) +
            ',"issues":' + issuesJson(issues) + '}';
        if (errors.length > 0) {
            var reportParent = ensureFolder(OUT_PARENT + "/status");
            failureReportPath = reportParent.fsName + "/static-preflight-" + new Date().getTime() + ".json";
            writeText(failureReportPath, preflightJson);
            fail(mbText("预检失败，共 ") + errors.length + mbText(" 个错误；请查看 status/static-preflight-*.json"));
        }

        var sampleComp = null, sampleNode = null;
        var hasVideoFootage = false;
        for (var vi = 0; vi < visuals.length; vi++) {
            var candidateSource = getSource(visuals[vi].layer);
            if (isVideoFootage(candidateSource, getFile(candidateSource))) { hasVideoFootage = true; break; }
        }
        if (camera || has3d || hasVideoFootage) {
            sampleComp = comp.duplicate();
            sampleNode = sampleComp.layers.addNull();
            sampleNode.moveToEnd();
            sampleNode.enabled = false;
            var camPos = camera ? sampleWorld(sampleNode, camera.index, "toWorld", [0, 0, 0], time) : null;
            var camX = camera ? sampleWorld(sampleNode, camera.index, "toWorldVec", [1, 0, 0], time) : null;
            var camY = camera ? sampleWorld(sampleNode, camera.index, "toWorldVec", [0, 1, 0], time) : null;
            var camZ = camera ? sampleWorld(sampleNode, camera.index, "toWorldVec", [0, 0, 1], time) : null;
            if (camera && (Math.abs(length(camX) - 1) > 0.0001 || Math.abs(length(camY) - 1) > 0.0001 ||
                Math.abs(length(camZ) - 1) > 0.0001 || Math.abs(dot(camX, camY)) > 0.0001 ||
                Math.abs(dot(camX, camZ)) > 0.0001 || Math.abs(dot(camY, camZ)) > 0.0001 ||
                Math.abs(determinant(camX, camY, camZ) - 1) > 0.0001)) {
                fail(mbText("相机世界空间基必须正交且为单位长度；不支持缩放、镜像或剪切"));
            }
            var zoom = camera ? cameraNumber(camera.layer, "ADBE Camera Zoom", 0, time) : 0;
            if (camera && !(zoom > 0)) { fail(mbText("相机 zoom 无效")); }
        }

        var parent = ensureFolder(OUT_PARENT);
        var out = new Folder(parent.fsName + "/MotionBridgeStatic_" + new Date().getTime());
        if (!out.create()) { fail(mbText("无法创建导出目录: ") + out.fsName); }
        var assets = ensureFolder(out.fsName + "/assets");
        var reference = ensureFolder(out.fsName + "/reference");
        var assetsJson = [], layersJson = [], required = ["premultiplied-black-png"];
        if (has3d && !EXPERIMENTAL_LAYER_BAKE) { required.push("native-3d-plane"); }
        if (camera) { required.push("classic-3d-camera"); required.push("world-camera-basis"); }

        for (var n = 0; n < visuals.length; n++) {
            var item = visuals[n], layer = item.layer, source = getSource(layer), file = getFile(source);
            var videoPixels = !EXPERIMENTAL_LAYER_BAKE && !item.rasterize && isVideoFootage(source, file);
            var nativePixels = !!(!EXPERIMENTAL_LAYER_BAKE && !item.rasterize && file && file.exists && /\.png$/i.test(file.name) && !videoPixels);
            var assetId = "asset-" + item.index;
            var assetName = "layer_" + item.index + ".png";
            var assetFile = new File(assets.fsName + "/" + assetName);
            var width = comp.width, height = comp.height, anchor, position, scale, rotation, opacity;
            var outputMode = (item.rasterize || EXPERIMENTAL_LAYER_BAKE) ? "baked_visual" : (layer.threeDLayer ? "native_3d_plane" : "native_2d");
            if (nativePixels || videoPixels) {
                width = source.width; height = source.height;
                if (videoPixels) {
                    var sourceTime = sampleSourceTime(sampleNode, item.index, time);
                    if (!(source.duration > 0) || sourceTime < 0 || sourceTime >= source.duration) {
                        fail(mbText("视频源时间超出素材范围或时长不可确认: ") + layer.name);
                    }
                    renderVideoSourceFrame(comp, item, sourceTime, assetFile);
                } else if (!file.copy(assetFile.fsName)) { fail(mbText("复制 PNG 失败: ") + file.fsName); }
                anchor = sample(layer, "anchorPoint", null, time, [width / 2, height / 2]);
                position = sample(layer, "position", null, time, [0, 0]);
                scale = sample(layer, "scale", null, time, [100, 100]);
                rotation = sample(layer, "zRotation", "rotation", time, 0);
                opacity = sample(layer, "opacity", null, time, 100);
            } else {
                if (layer.threeDLayer && !item.rasterize && !EXPERIMENTAL_LAYER_BAKE) { fail(mbText("3D 图层无法安全保留为 Unity 平面: ") + layer.name); }
                renderIsolated(comp, item.index, time, assetFile);
                anchor = [comp.width / 2, comp.height / 2];
                position = [comp.width / 2, comp.height / 2];
                scale = [100, 100]; rotation = 0; opacity = 100;
            }
            // AE's saveFrameToPng stores rendered RGB associated with alpha over black.
            // Copied PNGs retain their verified straight alpha; supported video is opaque.
            var alpha = nativePixels || videoPixels ? "straight" : "premultiplied-black";
            assetsJson.push('{"id":' + quote(assetId) + ',"path":"assets/' + assetName +
                '","kind":"png","width":' + num(width) + ',"height":' + num(height) + ',"alpha":' + quote(alpha) + '}');
            var layerJson = '{"id":"layer-' + item.index + '","name":' + quote(layer.name) +
                ',"parentId":null,"orderTopFirst":' + (n + 1) + ',"role":' +
                quote(/^\s*\[button\]/i.test(layer.name) ? "button" : "layer") +
                ',"assetId":' + quote(assetId) + ',"inSeconds":' + num(layer.inPoint) +
                ',"outSeconds":' + num(layer.outPoint) + ',"localImageRect":[0,0,' + num(width) + ',' + num(height) +
                '],"anchor":' + arr(anchor, 2) + ',"snapshot":{"position":' + arr(position, 2) +
                ',"scalePercent":' + arr(scale, 2) + ',"rotationDegrees":' + num(rotation) +
                ',"opacityPercent":' + num(opacity) + '},"outputMode":' + quote(outputMode) +
                ',"effectHints":' + effectHintsJson(layer, source) +
                ',"fallbackMode":' + quote(outputMode === "baked_visual" ? "ae_baked_frame" : "none");
            if (layer.threeDLayer && !item.rasterize && !EXPERIMENTAL_LAYER_BAKE) {
                var origin = sampleWorld(sampleNode, item.index, "toWorld", anchor, time);
                var layerBasis = sampleLayerBasis(sampleNode, item.index, time);
                var basisX = layerBasis[0], basisY = layerBasis[1], basisZ = layerBasis[2];
                var lx = length(basisX), ly = length(basisY), lz = length(basisZ);
                if (lx < 0.000001 || ly < 0.000001 || lz < 0.000001 || determinant(basisX, basisY, basisZ) <= 0 ||
                    Math.abs(dot(basisX, basisY) / (lx * ly)) > 0.0001 || Math.abs(dot(basisX, basisZ) / (lx * lz)) > 0.0001 ||
                    Math.abs(dot(basisY, basisZ) / (ly * lz)) > 0.0001) {
                    fail(mbText("3D 图层存在退化、镜像或剪切基: ") + layer.name);
                }
                // The generated Unity camera clips at [1, 20000]; AE has no
                // equivalent configurable clip planes. Reject crossing planes.
                for (var corner = 0; corner < 4; corner++) {
                    var px = (corner % 2 ? width : 0) - anchor[0];
                    var py = (corner >= 2 ? height : 0) - anchor[1];
                    var relative = [origin[0] + px * basisX[0] + py * basisY[0] - camPos[0],
                        origin[1] + px * basisX[1] + py * basisY[1] - camPos[1],
                        origin[2] + px * basisX[2] + py * basisY[2] - camPos[2]];
                    var depth = dot(relative, camZ);
                    if (!(depth > 1 && depth < 20000)) { fail(mbText("3D 图层超出 Unity 相机裁剪范围: ") + layer.name); }
                }
                layerJson += ',"transform3d":{"origin":' + vec(origin) + ',"basisX":' + vec(basisX) +
                    ',"basisY":' + vec(basisY) + ',"basisZ":' + vec(basisZ) + '}';
                // toComp() is AE's evaluated screen-space result. Keep it as
                // ground truth for an independent Unity projection comparison.
                layerJson += ',"aeScreenCorners":' + screenCornersJson(sampleNode, item.index, width, height, time);
            }
            layersJson.push(layerJson + '}');
        }
        var refFile = new File(reference.fsName + "/handoff.png");
        renderReference(comp, visuals, time, refFile);

        var fpsDen = 1000, fpsNum = Math.round(comp.frameRate * fpsDen);
        var manifest = '{"format":"feshx.motionbridge","version":"1.0","sourceProjectId":"ae-static-poc",' +
            '"samplingInterpolation":"linear","exportMode":"static-layer-poc","composition":{"id":"comp-static-poc",' +
            '"name":' + quote(comp.name) + ',"width":' + num(comp.width) + ',"height":' + num(comp.height) +
            ',"fps":{"numerator":' + fpsNum + ',"denominator":' + fpsDen + '},"rangeSeconds":[0,' + num(comp.duration) +
            '],"handoffSeconds":' + num(time) + '},"assets":[' + assetsJson.join(",") + '],"layers":[' + layersJson.join(",") + ']';
        if (camera) {
            manifest += ',"camera":{"type":"single-node","position":' + vec(camPos) + ',"zoom":' + num(zoom) +
                ',"basisX":' + vec(camX) + ',"basisY":' + vec(camY) + ',"basisZ":' + vec(camZ) +
                ',"nearClip":1,"farClip":20000}';
        }
        manifest += ',"transition":{"mode":"native"},"reference":{"handoffImage":"reference/handoff.png","alpha":"premultiplied-black"},"requiredFeatures":[';
        for (var r = 0; r < required.length; r++) { if (r > 0) { manifest += ","; } manifest += quote(required[r]); }
        manifest += '],"exportReport":{"renderer":' + quote(renderer) + ',"issues":' + issuesJson(issues) + '}}';
        writeText(out.fsName + "/manifest.json", manifest);
        writeText(out.fsName + "/preflight.json", preflightJson);
        report(mbText("静态图层已导出\n") + out.fsName + mbText("\n图层数: ") + visuals.length + mbText("\n帧: ") + num(time), true, out.fsName);
    } catch (e) {
        report(mbText("MotionBridge 静帧导出失败: ") + e.toString(), false);
    } finally {
        if (sampleComp) { try { sampleComp.remove(); } catch (ignore) {} }
        if (duplicate) { try { duplicate.remove(); } catch (ignore2) {} }
    }
})();

