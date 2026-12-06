(function () {
    var root = new File('F:/codex项目/2026-11-07/feshx-motionbridge-ae-unity-ae-motionbridge');
    var srcFile = new File(root.fsName + '/ae/export_static_layers_poc.jsx');
    var out = 'C:/MotionBridgeAllLayers20261202';
    var status = new File(out + '/status.txt');
    function read(file) { file.encoding='UTF-8'; if(!file.open('r')) throw new Error('read failed'); var s=file.read(); file.close(); return s; }
    function write(file, text) { file.encoding='UTF-8'; file.open('w'); file.write(text); file.close(); }
    try {
        var folder = new Folder(out); if(!folder.exists) folder.create();
        // The exporter now owns the experimental bake behavior.  Keeping this
        // wrapper as a thin launcher avoids stale string replacements and
        // always uses the active AE composition and current frame.
        var source = read(srcFile);
        $.global.FeshXMotionBridgeOptions={outputFolder:out,layerIndices:null,experimentalLayerBake:true};
        $.global.FeshXMotionBridgeResult=null;
        eval(source);
        write(status, JSON.stringify($.global.FeshXMotionBridgeResult || {success:false,message:'no result'}));
    } catch(e) { write(status, JSON.stringify({success:false,message:e.toString()})); }
})();
