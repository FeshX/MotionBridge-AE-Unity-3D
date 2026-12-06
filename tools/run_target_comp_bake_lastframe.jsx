(function () {
    var root = new File('F:/codex项目/2026-11-07/feshx-motionbridge-ae-unity-ae-motionbridge');
    var srcFile = new File(root.fsName + '/ae/export_static_layers_poc.jsx');
    var out = 'C:/MotionBridgeTargetOuter20261206';
    var status = new File(out + '/status.txt');
    var targetName = '闪跳仿制合成 3d 动效实现';
    function read(file) { file.encoding='UTF-8'; if(!file.open('r')) throw new Error('read failed'); var s=file.read(); file.close(); return s; }
    function write(file, text) { file.encoding='UTF-8'; if(!file.open('w')) throw new Error('write failed'); file.write(text); file.close(); }
    function findTarget() {
        if (!app.project) { throw new Error('project unavailable'); }
        for (var i = 1; i <= app.project.numItems; i++) {
            var item = app.project.item(i);
            if (item instanceof CompItem && String(item.name) === targetName) {
                if (item.openInViewer) { item.openInViewer(); }
                return item;
            }
        }
        throw new Error('target composition not found: ' + targetName);
    }
    try {
        var folder = new Folder(out); if(!folder.exists) folder.create();
        findTarget();
        var source = read(srcFile);
        $.global.FeshXMotionBridgeOptions={outputFolder:out,layerIndices:null,experimentalLayerBake:true};
        $.global.FeshXMotionBridgeResult=null;
        eval(source);
        write(status, JSON.stringify($.global.FeshXMotionBridgeResult || {success:false,message:'no result'}));
    } catch(e) { write(status, JSON.stringify({success:false,message:e.toString()})); }
})();
