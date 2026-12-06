/* Render selected frames from the named composition without changing AE project state.
 * AE's current composition resolution factor is retained and recorded. */
(function () {
    var root = new File($.fileName).parent.parent;
    var out = new Folder(root.fsName + "/work/poc3d/target-3d-inspection");
    function write(name, text) { var f = new File(out.fsName + "/" + name); f.encoding = "UTF-8"; if (!f.open("w")) throw new Error("write " + name); try { f.write(text); } finally { f.close(); } }
    try {
        var comp = null, count = 0;
        for (var i = 1; i <= app.project.numItems; i++) {
            var candidate = app.project.item(i);
            if (candidate instanceof CompItem && candidate.name === "闪跳仿制合成 3d 动效实现") { comp = candidate; count++; }
        }
        if (count !== 1) throw new Error("目标合成匹配数 " + count);
        var atVideo = 8 / comp.frameRate;
        var atCurrent = comp.time;
        var factor = comp.resolutionFactor;
        write("preview-metadata.json", '{"videoTime":' + atVideo + ',"currentTime":' + atCurrent + ',"resolutionFactor":[' + factor[0] + ',' + factor[1] + ']}');
        comp.saveFrameToPng(atVideo, new File(out.fsName + "/preview-video-frame.png"));
        comp.saveFrameToPng(atCurrent, new File(out.fsName + "/preview-current-frame.png"));
        write("preview-status.txt", "DONE");
    } catch (e) { try { write("preview-status.txt", "ERROR\n" + e.toString()); } catch (ignore) {} }
})();
