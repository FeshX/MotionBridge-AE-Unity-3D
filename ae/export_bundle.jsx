/**
 * FeshX MotionBridge —— AE 导出端（V1，原生路径）
 *
 * 用法：
 *   AfterFX.exe -r "<此文件>" [-- 参数]
 *
 * 本脚本会：
 *   1. 新建一个演示合成（960x540 / 30fps / 2s），包含背景、卡片和两个按钮；
 *   2. 逐层单独渲染终态画面，导出为 PNG；
 *   3. 逐帧采样位置/缩放/旋转/不透明度；
 *   4. 写 manifest.json 与 reference/handoff.png。
 *
 * V1 限制（与 Unity 导入器一致）：
 *   - 只支持根级、无父级、非 3D、普通混合模式的图层；
 *   - 每层按整幅合成尺寸导出（不做局部裁切），保证坐标与 pivot 计算无歧义；
 *   - 调整层、轨道遮罩、跨层混合会被拒绝，而不是静默近似。
 */

(function () {
    var OUT_DIR = "F:/ae-motionbridge/bundle";
    var WIDTH = 960;
    var HEIGHT = 540;
    var FPS = 30;
    var DURATION = 2;

    // 每次运行写独立的状态文件：AE 会长时间持有上次的文件句柄，
    // 固定文件名会让下一次运行打不开、只能报“权限被拒绝”。
    var RUN_ID = new Date().getTime();
    var STATUS_DIR = "F:/ae-motionbridge/status";
    var STATUS_PATH = STATUS_DIR + "/run-" + RUN_ID + ".txt";

    function log(message) {
        var folder = new Folder(STATUS_DIR);
        if (!folder.exists) {
            folder.create();
        }

        var f = new File(STATUS_PATH);
        if (f.open("a")) {
            f.writeln(message);
            f.close();
        }
    }

    function num(value) {
        if (value === undefined || value === null || isNaN(value)) {
            return "0";
        }
        return String(Math.round(value * 10000) / 10000);
    }

    function numArray(values, count) {
        var parts = [];
        for (var i = 0; i < count; i++) {
            parts.push(num(values[i]));
        }
        return "[" + parts.join(",") + "]";
    }

    function ensureFolder(path) {
        var folder = new Folder(path);
        if (!folder.exists) {
            folder.create();
        }
        return folder;
    }

    function fail(message) {
        log("ERROR: " + message);
        return false;
    }

    try {
        log("start " + new Date().toString());

        if (!app.project) {
            app.newProject();
        }

        // ---- 1. 建演示合成 -------------------------------------------------
        var comp = null;
        for (var i = 1; i <= app.project.numItems; i++) {
            var item = app.project.item(i);
            if (item instanceof CompItem && item.name === "MotionBridgeDemo") {
                comp = item;
                break;
            }
        }

        if (!comp) {
            comp = app.project.items.addComp("MotionBridgeDemo", WIDTH, HEIGHT, 1, DURATION, FPS);

            var bg = comp.layers.addSolid([0.04, 0.05, 0.09], "BG", WIDTH, HEIGHT, 1);
            bg.moveToEnd();

            var card = comp.layers.addShape();
            card.name = "Card";
            addRoundedRect(card, 360, 200, 18, [0.10, 0.13, 0.19, 1]);
            card.transform.position.setValue([WIDTH / 2, HEIGHT / 2]);

            var play = comp.layers.addShape();
            play.name = "Play";
            addRoundedRect(play, 200, 64, 16, [0.29, 0.56, 1.0, 1]);
            animateButton(play, 360, 300, 420, 0.0, 1.2);

            var settings = comp.layers.addShape();
            settings.name = "Settings";
            addRoundedRect(settings, 200, 64, 16, [1.0, 0.59, 0.24, 1]);
            animateButton(settings, 600, 300, 460, 0.2, 1.4);
        }

        // ---- 2. 预检 -------------------------------------------------------
        var handoff = comp.duration - 1.0 / comp.frameRate;

        for (var l = 1; l <= comp.numLayers; l++) {
            var layer = comp.layer(l);
            if (layer.threeDLayer) {
                fail("图层 " + layer.name + " 是 3D 图层，V1 不支持");
                return;
            }
            if (layer.parent) {
                fail("图层 " + layer.name + " 有父级，V1 只支持根级图层");
                return;
            }
            if (layer.adjustmentLayer) {
                fail("图层 " + layer.name + " 是调整层，V1 不支持");
                return;
            }
            if (layer.trackMatteType !== TrackMatteType.NO_TRACK_MATTE) {
                fail("图层 " + layer.name + " 使用了轨道遮罩，V1 不支持");
                return;
            }
            if (layer.blendingMode !== BlendingMode.NORMAL) {
                fail("图层 " + layer.name + " 使用了非普通混合模式，V1 不支持");
                return;
            }
        }
        log("preflight ok, layers=" + comp.numLayers);

        // ---- 3. 导出 -------------------------------------------------------
        ensureFolder(OUT_DIR);
        ensureFolder(OUT_DIR + "/assets");
        ensureFolder(OUT_DIR + "/reference");

        var assetsJson = [];
        var layersJson = [];
        var frameCount = Math.round(comp.duration * comp.frameRate);

        for (var n = 1; n <= comp.numLayers; n++) {
            var subject = comp.layer(n);
            var pngName = "assets/layer_" + n + ".png";
            var pngPath = OUT_DIR + "/" + pngName;

            var dup = comp.duplicate();
            try {
                for (var d = 1; d <= dup.numLayers; d++) {
                    if (d !== n) {
                        dup.layer(d).enabled = false;
                    }
                }

                var file = new File(pngPath);
                dup.saveFrameToPng(handoff, file);
                log("rendered " + pngName);
            } finally {
                dup.remove();
            }

            var assetId = "asset-" + n;
            assetsJson.push(
                "{\"id\":\"" + assetId + "\",\"path\":\"" + pngName + "\",\"kind\":\"png\"," +
                "\"width\":" + WIDTH + ",\"height\":" + HEIGHT + ",\"alpha\":\"straight\"}"
            );

            // 逐帧采样。AE 的 TransformGroup 在不同图层类型上暴露的属性名不完全一致，
            // 例如 zRotation 在部分图层上是 undefined，需要回退到 rotation。
            log("sampling " + subject.name);

            var positionSamples = [];
            var opacitySamples = [];
            var scaleSamples = [];
            var rotationSamples = [];

            for (var f = 0; f < frameCount; f++) {
                var t = f / comp.frameRate;
                var pos = sampleLayer(subject, "position", null, t, [0, 0]);
                var scl = sampleLayer(subject, "scale", null, t, [100, 100]);
                var rot = sampleLayer(subject, "zRotation", "rotation", t, 0);
                var opa = sampleLayer(subject, "opacity", null, t, 100);

                positionSamples.push("{\"time\":" + num(t) + ",\"value\":" + numArray(pos, 2) + "}");
                scaleSamples.push("{\"time\":" + num(t) + ",\"value\":" + numArray(scl, 2) + "}");
                rotationSamples.push("{\"time\":" + num(t) + ",\"value\":[" + num(rot) + "]}");
                opacitySamples.push("{\"time\":" + num(t) + ",\"value\":[" + num(opa) + "]}");
            }

            var terminalPos = sampleLayer(subject, "position", null, handoff, [0, 0]);
            var terminalScale = sampleLayer(subject, "scale", null, handoff, [100, 100]);
            var terminalRot = sampleLayer(subject, "zRotation", "rotation", handoff, 0);
            var terminalOpa = sampleLayer(subject, "opacity", null, handoff, 100);

            var role = (subject.name === "Play" || subject.name === "Settings") ? "button" : "layer";

            layersJson.push(
                "{\"id\":\"layer-" + n + "\",\"name\":" + quote(subject.name) +
                ",\"parentId\":null,\"orderTopFirst\":" + n +
                ",\"role\":\"" + role + "\",\"assetId\":\"" + assetId + "\"" +
                ",\"inSeconds\":0,\"outSeconds\":" + num(comp.duration) +
                ",\"localImageRect\":[0,0," + WIDTH + "," + HEIGHT + "]" +
                ",\"anchor\":" + numArray(terminalPos, 2) +
                ",\"snapshot\":{\"position\":" + numArray(terminalPos, 2) +
                ",\"scalePercent\":" + numArray(terminalScale, 2) +
                ",\"rotationDegrees\":" + num(terminalRot) +
                ",\"opacityPercent\":" + num(terminalOpa) + "}" +
                ",\"tracks\":[" +
                "{\"property\":\"position\",\"interpolation\":\"sampled_linear\",\"samples\":[" + positionSamples.join(",") + "]}," +
                "{\"property\":\"scale\",\"interpolation\":\"sampled_linear\",\"samples\":[" + scaleSamples.join(",") + "]}," +
                "{\"property\":\"rotation\",\"interpolation\":\"sampled_linear\",\"samples\":[" + rotationSamples.join(",") + "]}," +
                "{\"property\":\"opacity\",\"interpolation\":\"sampled_linear\",\"samples\":[" + opacitySamples.join(",") + "]}" +
                "]}"
            );
        }

        // 参考帧：整幅合成的终态
        var refFile = new File(OUT_DIR + "/reference/handoff.png");
        comp.saveFrameToPng(handoff, refFile);
        log("rendered reference/handoff.png");

        // ---- 4. manifest ---------------------------------------------------
        var manifest =
            "{\n" +
            "  \"format\": \"feshx.motionbridge\",\n" +
            "  \"version\": \"1.0\",\n" +
            "  \"sourceProjectId\": \"ae-demo-project\",\n" +
            "  \"samplingInterpolation\": \"linear\",\n" +
            "  \"composition\": {\n" +
            "    \"id\": \"comp-demo\", \"name\": \"MotionBridgeDemo\",\n" +
            "    \"width\": " + WIDTH + ", \"height\": " + HEIGHT + ",\n" +
            "    \"fps\": { \"numerator\": " + FPS + ", \"denominator\": 1 },\n" +
            "    \"displayStartSeconds\": 0,\n" +
            "    \"rangeSeconds\": [0, " + num(comp.duration) + "],\n" +
            "    \"handoffSeconds\": " + num(handoff) + "\n" +
            "  },\n" +
            "  \"assets\": [" + assetsJson.join(",") + "],\n" +
            "  \"layers\": [" + layersJson.join(",") + "],\n" +
            "  \"transition\": { \"mode\": \"native\" },\n" +
            "  \"reference\": { \"handoffImage\": \"reference/handoff.png\" },\n" +
            "  \"requiredFeatures\": [\"ui-image\",\"canvas-group\",\"button\",\"position-track\",\"opacity-track\",\"native-animation\",\"handoff-reference\"]\n" +
            "}\n";

        var manifestFile = new File(OUT_DIR + "/manifest.json");
        manifestFile.encoding = "UTF-8";
        manifestFile.open("w");
        manifestFile.write(manifest);
        manifestFile.close();

        log("DONE layers=" + comp.numLayers + " frames=" + frameCount);
    } catch (e) {
        log("EXCEPTION: " + e.toString() + " line " + e.line);
    }

    // 不调用 app.quit()：从 AE 菜单运行时关闭用户的应用是不可接受的。
    // 运行结果写在 F:/ae-motionbridge/export-status.txt。

    // ---- helpers ----------------------------------------------------------
    function quote(text) {
        return "\"" + String(text).replace(/\\/g, "\\\\").replace(/"/g, "\\\"") + "\"";
    }

    function sampleLayer(layer, propertyName, fallbackName, time, fallbackValue) {
        var group = layer.transform;
        var prop = group ? group[propertyName] : null;

        if (!prop && fallbackName && group) {
            prop = group[fallbackName];
        }

        if (!prop) {
            return fallbackValue;
        }

        var value = prop.valueAtTime(time, false);
        return (value === undefined || value === null) ? fallbackValue : value;
    }

    function addRoundedRect(layer, width, height, radius, color) {
        var root = layer.property("ADBE Root Vectors Group");
        var group = root.addProperty("ADBE Vector Group");
        var contents = group.property("ADBE Vectors Group");

        var rect = contents.addProperty("ADBE Vector Shape - Rect");
        rect.property("ADBE Vector Rect Size").setValue([width, height]);
        rect.property("ADBE Vector Rect Roundness").setValue(radius);

        var fill = contents.addProperty("ADBE Vector Graphic - Fill");
        fill.property("ADBE Vector Fill Color").setValue(color);
    }

    function animateButton(layer, x, y, startY, startTime, endTime) {
        var position = layer.transform.position;
        position.setValueAtTime(startTime, [x, startY]);
        position.setValueAtTime(endTime, [x, y]);

        var opacity = layer.transform.opacity;
        opacity.setValueAtTime(startTime, 0);
        opacity.setValueAtTime(endTime, 100);
    }
})();
