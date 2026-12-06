(function () {
    var root = new File('F:/codex项目/2026-11-07/feshx-motionbridge-ae-unity-ae-motionbridge');
    var sourceFile = new File(root.fsName + '/ae/export_baked_frame.jsx');
    var outputRoot = 'C:/MotionBridgeBake20261127e';
    var summaryFile = new File(outputRoot + '/summary.json');
    var results = [];
    function read(file) {
        file.encoding = 'UTF-8';
        if (!file.open('r')) { throw new Error('cannot read ' + file.fsName); }
        var text = file.read(); file.close(); return text;
    }
    function json(value) { return JSON.stringify(value); }
    try {
        var rootFolder = new Folder(outputRoot); if (!rootFolder.exists && !rootFolder.create()) throw new Error('cannot create output');
        if (!app.project) throw new Error('project is not open');
        var comp = null;
        for (var itemIndex = 1; itemIndex <= app.project.numItems; itemIndex++) {
            var candidate = app.project.item(itemIndex);
            if (candidate instanceof CompItem && candidate.name === '闪跳仿制合成 3d 动效实现') { comp = candidate; break; }
        }
        if (!comp) throw new Error('target comp not found');
        app.project.activeItem = comp;
        var times = [0, comp.duration / 2, comp.duration - (1 / comp.frameRate)];
        var source = read(sourceFile);
        for (var i = 0; i < times.length; i++) {
            comp.time = times[i];
            var folder = outputRoot + '/point-' + i;
            var f = new Folder(folder); if (!f.exists && !f.create()) throw new Error('cannot create ' + folder);
            $.global.FeshXMotionBridgeOptions = { outputFolder: folder, compName: '闪跳仿制合成 3d 动效实现' };
            $.global.FeshXMotionBridgeResult = null;
            eval(source);
            var result = $.global.FeshXMotionBridgeResult;
            results.push({ index: i, time: comp.time, success: !!(result && result.success), path: result ? result.path : '', message: result ? result.message : 'no result' });
            $.global.FeshXMotionBridgeOptions = null;
            $.global.FeshXMotionBridgeResult = null;
        }
        summaryFile.encoding = 'UTF-8'; summaryFile.open('w'); summaryFile.write(json({ composition: comp.name, duration: comp.duration, frameRate: comp.frameRate, results: results })); summaryFile.close();
    } catch (e) {
        summaryFile.encoding = 'UTF-8'; summaryFile.open('w'); summaryFile.write(json({ error: e.toString(), results: results })); summaryFile.close();
    }
})();

