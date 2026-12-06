/* Snapshot inventory and exporter validation of the named open-project comp.
 * Does not change the project or create an export bundle. */
(function () {
    var root = new File($.fileName).parent.parent;
    var out = new Folder(root.fsName + "/work/poc3d/target-3d-inspection");
    function read(path) { var f = new File(path); f.encoding = "UTF-8"; if (!f.open("r")) throw new Error("read " + path); try { return f.read(); } finally { f.close(); } }
    function write(name, text) { var f = new File(out.fsName + "/" + name); f.encoding = "UTF-8"; if (!f.open("w")) throw new Error("write " + name); try { f.write(text); } finally { f.close(); } }
    function q(s) { return '"' + String(s).replace(/\\/g, "\\\\").replace(/"/g, '\\"').replace(/\r/g, "\\r").replace(/\n/g, "\\n") + '"'; }
    try {
        var target = null, matches = 0;
        for (var i = 1; i <= app.project.numItems; i++) {
            var item = app.project.item(i);
            if (item instanceof CompItem && item.name === "闪跳仿制合成 3d 动效实现") { target = item; matches++; }
        }
        if (matches !== 1) throw new Error("目标合成匹配数: " + matches);
        var preflight = read(root.fsName + "/ae/preflight_bundle.jsx");
        var guard = 'if (!app.project || !(app.project.activeItem instanceof CompItem))';
        if (preflight.indexOf(guard) < 0 || preflight.indexOf('var comp = app.project.activeItem;') < 0) throw new Error("预检脚本结构已变化");
        preflight = preflight.replace(guard, 'if (!target)').replace('var comp = app.project.activeItem;', 'var comp = target;');
        $.global.FeshXMotionBridgeOptions = { preflightPath: out.fsName + "/target-inventory.json" };
        $.global.FeshXMotionBridgeResult = null;
        eval(preflight);
        if (!$.global.FeshXMotionBridgeResult || !$.global.FeshXMotionBridgeResult.success) throw new Error("目标图层预检失败");
        var source = read(root.fsName + "/ae/export_static_layers_poc.jsx");
        var exportGuard = 'if (!app.project || !(app.project.activeItem instanceof CompItem))';
        if (source.indexOf(exportGuard) < 0 || source.indexOf('var comp = app.project.activeItem;') < 0 ||
            source.indexOf('var time = comp.time;') < 0 || source.indexOf('if (errors.length > 0) {') < 0) throw new Error("导出器结构已变化");
        source = source.replace(exportGuard, 'if (!target)').replace('var comp = app.project.activeItem;', 'var comp = target;');
        var times = [0, target.time, 7.5, target.duration - target.frameDuration];
        for (var j = 0; j < times.length; j++) {
            var reportPath = out.fsName + "/validation-" + j + ".json";
            var variant = source.replace('var time = comp.time;', 'var time = ' + times[j] + ';');
            variant = variant.replace('if (errors.length > 0) {', 'writeText(' + q(reportPath) + ', preflightJson); report("只读检查，错误数: " + errors.length, errors.length === 0); return;\n        if (errors.length > 0) {');
            $.global.FeshXMotionBridgeOptions = { outputFolder: out.fsName, layerIndices: null };
            $.global.FeshXMotionBridgeResult = null;
            eval(variant);
            if (!$.global.FeshXMotionBridgeResult) throw new Error("第 " + j + " 次检查无结果");
        }
        write("status.txt", "DONE\n" + target.name + "\ncurrentTime=" + target.time);
    } catch (e) { try { write("status.txt", "ERROR\n" + e.toString()); } catch (ignore) {} }
    finally { $.global.FeshXMotionBridgeOptions = null; $.global.FeshXMotionBridgeResult = null; }
})();
