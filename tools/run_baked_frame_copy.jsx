(function () {
    var root = new File('F:/codex项目/2026-11-07/feshx-motionbridge-ae-unity-ae-motionbridge');
    var script = new File(root.fsName + '/ae/export_baked_frame.jsx');
    var output = 'C:/MotionBridgeBake20261127b';
    var f = new File(script.fsName); f.encoding = 'UTF-8';
    try {
        var outputFolder = new Folder(output); if (!outputFolder.exists) outputFolder.create();
        if (!f.open('r')) throw new Error('cannot read bake script');
        var source = f.read(); f.close();
        $.global.FeshXMotionBridgeOptions = { outputFolder: output };
        $.global.FeshXMotionBridgeResult = null;
        eval(source);
        var result = $.global.FeshXMotionBridgeResult;
        var status = new File(output + '/wrapper-status.txt');
        var folder = new Folder(output); if (!folder.exists) folder.create();
        status.open('w'); status.write(result ? ((result.success ? 'DONE\n' : 'ERROR\n') + result.message + '\n' + result.path) : 'NO_RESULT'); status.close();
    } catch (e) {
        var folder2 = new Folder(output); if (!folder2.exists) folder2.create();
        var error = new File(output + '/wrapper-status.txt'); error.open('w'); error.write('ERROR\n' + e.toString()); error.close();
    } finally {
        $.global.FeshXMotionBridgeOptions = null;
        $.global.FeshXMotionBridgeResult = null;
    }
})();
