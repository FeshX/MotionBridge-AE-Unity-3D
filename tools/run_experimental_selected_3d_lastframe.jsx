(function () {
    var root = new File('F:/codex项目/2026-11-07/feshx-motionbridge-ae-unity-ae-motionbridge');
    var srcFile = new File(root.fsName + '/ae/export_static_layers_poc.jsx');
    var out = 'C:/MotionBridgeExperimental3D20261202';
    var status = new File(out + '/status.txt');
    function read(file) { file.encoding='UTF-8'; if(!file.open('r')) throw new Error('read failed'); var s=file.read(); file.close(); return s; }
    function write(file, text) { file.encoding='UTF-8'; file.open('w'); file.write(text); file.close(); }
    try {
        var folder = new Folder(out); if(!folder.exists) folder.create();
        var source = read(srcFile);
        source = source.replace('var EXPERIMENTAL_VIDEO = !!(options && options.experimentalVideo === true);', 'var EXPERIMENTAL_VIDEO = !!(options && options.experimentalVideo === true);\n    var EXPERIMENTAL_LAYER_BAKE = !!(options && options.experimentalLayerBake === true);');
        source = source.replace('var time = comp.time;', 'var time = comp.duration - comp.frameDuration;');
        source = source.replace('var comp = app.project.activeItem;', 'var comp = null; for (var targetIndex = 1; targetIndex <= app.project.numItems; targetIndex++) { var targetItem = app.project.item(targetIndex); if (targetItem instanceof CompItem && targetItem.name === "闪跳仿制合成 3d 动效实现") { comp = targetItem; break; } } if (!comp) { fail("找不到目标合成"); }');
        source = source.replace('if (l.parent) {', 'if (!EXPERIMENTAL_LAYER_BAKE && l.parent) {');
        source = source.replace('if (l.adjustmentLayer) {', 'if (!EXPERIMENTAL_LAYER_BAKE && l.adjustmentLayer) {');
        source = source.replace('if (l.blendingMode !== BlendingMode.NORMAL) {', 'if (!EXPERIMENTAL_LAYER_BAKE && l.blendingMode !== BlendingMode.NORMAL) {');
        source = source.replace('if (l.trackMatteType !== TrackMatteType.NO_TRACK_MATTE) {', 'if (!EXPERIMENTAL_LAYER_BAKE && l.trackMatteType !== TrackMatteType.NO_TRACK_MATTE) {');
        source = source.replace('if (safeBool(function () { return l.collapseTransformation; })) {', 'if (!EXPERIMENTAL_LAYER_BAKE && safeBool(function () { return l.collapseTransformation; })) {');
        source = source.replace('if (effects && effects.numProperties > 0) {', 'if (!EXPERIMENTAL_LAYER_BAKE && effects && effects.numProperties > 0) {');
        source = source.replace('if (masks && masks.numProperties > 0) {', 'if (!EXPERIMENTAL_LAYER_BAKE && masks && masks.numProperties > 0) {');
        source = source.replace('if (l.threeDLayer && (!file || !/\\.png$/i.test(file.name)) && !videoFootage) {', 'if (!EXPERIMENTAL_LAYER_BAKE && l.threeDLayer && (!file || !/\\.png$/i.test(file.name)) && !videoFootage) {');
        source = source.replace('if (activeAt(layer, time) && (safeBool(function () { return layer.adjustmentLayer; }) ||', 'if (!EXPERIMENTAL_LAYER_BAKE && activeAt(layer, time) && (safeBool(function () { return layer.adjustmentLayer; }) ||');
        source = source.replace('if (has2d && has3d) { issue(issues, "error", "mixed-2d-3d", null, "混合 2D/3D 的屏幕空间及层序尚未验证"); }', 'if (!EXPERIMENTAL_LAYER_BAKE && has2d && has3d) { issue(issues, "error", "mixed-2d-3d", null, "混合 2D/3D 的屏幕空间及层序尚未验证"); }');
        source = source.replace('if (planeCount > 1) { issue(issues, "error", "multiple-3d-planes", null, "多个 3D 平面的遮挡和层序尚未验证"); }', 'if (!EXPERIMENTAL_LAYER_BAKE && planeCount > 1) { issue(issues, "error", "multiple-3d-planes", null, "多个 3D 平面的遮挡和层序尚未验证"); }');
        source = source.replace('if (!has3d) { camera = null; }', 'if (!has3d || EXPERIMENTAL_LAYER_BAKE) { camera = null; }');
        source = source.replace('if (layer.threeDLayer && !item.rasterize) { fail("3D 图层无法安全保留为 Unity 平面: " + layer.name); }', 'if (layer.threeDLayer && !item.rasterize && !EXPERIMENTAL_LAYER_BAKE) { fail("3D 图层无法安全保留为 Unity 平面: " + layer.name); }');
        source = source.replace('var nativePixels = !!(!item.rasterize && file && file.exists && /\\.png$/i.test(file.name) && !videoPixels);', 'var nativePixels = !!(!EXPERIMENTAL_LAYER_BAKE && !item.rasterize && file && file.exists && /\\.png$/i.test(file.name) && !videoPixels);');
        source = source.replace('var outputMode = item.rasterize ? "baked_visual" : (layer.threeDLayer ? "native_3d_plane" : "native_2d");', 'var outputMode = (item.rasterize || EXPERIMENTAL_LAYER_BAKE) ? "baked_visual" : (layer.threeDLayer ? "native_3d_plane" : "native_2d");');
        source = source.replace('if (layer.threeDLayer && !item.rasterize) {\n                var origin = sampleWorld', 'if (layer.threeDLayer && !item.rasterize && !EXPERIMENTAL_LAYER_BAKE) {\n                var origin = sampleWorld');
        source = source.replace('if (has3d) { required.push("native-3d-plane"); }', 'if (has3d && !EXPERIMENTAL_LAYER_BAKE) { required.push("native-3d-plane"); }');
        $.global.FeshXMotionBridgeOptions={outputFolder:out,layerIndices:[6,7],experimentalLayerBake:true};
        $.global.FeshXMotionBridgeResult=null;
        eval(source);
        write(status, JSON.stringify($.global.FeshXMotionBridgeResult || {success:false,message:'no result'}));
    } catch(e) { write(status, JSON.stringify({success:false,message:e.toString()})); }
})();
