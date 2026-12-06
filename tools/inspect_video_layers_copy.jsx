(function () {
    var out = new File('C:/MotionBridgeBake20261127d/video-layers.json');
    var rows = [];
    try {
        var comp = null;
        for (var itemIndex = 1; itemIndex <= app.project.numItems; itemIndex++) {
            var candidate = app.project.item(itemIndex);
            if (candidate instanceof CompItem && candidate.name === '闪跳仿制合成 3d 动效实现') { comp = candidate; break; }
        }
        if (!comp) throw new Error('target comp not found');
        for (var i = 1; i <= comp.numLayers; i++) {
            var layer = comp.layer(i), src = layer.source;
            if (src && src.mainSource && (src.file || /\.mov$|\.mp4$|\.avi$/i.test(src.name))) {
                rows.push({index:i,name:layer.name,source:src.name,inPoint:layer.inPoint,outPoint:layer.outPoint,startTime:layer.startTime,duration:src.duration,hasVideo:src.hasVideo});
            }
        }
        out.encoding='UTF-8'; out.open('w'); out.write(JSON.stringify({composition:comp.name,time:comp.time,layers:rows})); out.close();
    } catch(e) { out.encoding='UTF-8'; out.open('w'); out.write(JSON.stringify({error:e.toString(),layers:rows})); out.close(); }
})();
