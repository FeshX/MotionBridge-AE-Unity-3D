/* Read-only inventory of the running AE project; never saves or changes it. */
(function () {
    var root = new File($.fileName).parent.parent;
    var folder = new Folder(root.fsName + "/work/poc3d/target-3d-inspection");
    if (!folder.exists && !folder.create()) { alert("无法创建检查目录"); return; }
    var file = new File(folder.fsName + "/compositions.json");
    function q(s) { return '"' + String(s).replace(/\\/g,"\\\\").replace(/"/g,'\\"').replace(/\r/g,"\\r").replace(/\n/g,"\\n") + '"'; }
    try {
        if (!app.project) { throw new Error("没有打开的 AE 工程"); }
        var items = [];
        for (var i = 1; i <= app.project.numItems; i++) {
            var item = app.project.item(i);
            if (!(item instanceof CompItem)) { continue; }
            items.push('{"id":' + item.id + ',"name":' + q(item.name) + ',"width":' + item.width + ',"height":' + item.height +
                ',"duration":' + item.duration + ',"frameRate":' + item.frameRate + ',"currentTime":' + item.time +
                ',"workAreaStart":' + item.workAreaStart + ',"workAreaDuration":' + item.workAreaDuration +
                ',"renderer":' + q(item.renderer) + ',"layerCount":' + item.numLayers + '}');
        }
        file.encoding = "UTF-8";
        if (!file.open("w")) { throw new Error("无法写入报告"); }
        file.write('{"projectFile":' + q(app.project.file ? app.project.file.fsName : "") + ',"compositions":[' + items.join(",") + ']}');
        file.close();
    } catch (e) { file = new File(folder.fsName + "/error.txt"); if (file.open("w")) { file.write(e.toString()); file.close(); } }
})();
