/* FeshX MotionBridge Classic 3D static proof of concept.
   Run from AE with a comp active. Creates/removes a temporary duplicate in the
   current project: source layers are not edited, but AE may mark project dirty.
   Supported: exactly one enabled PNG 3D plane and one enabled camera, no
   parents/masks/effects/lights, square pixels, single default-facing camera.
   Captures CURRENT time only; does not export animation. */
(function () {
    function err(s) { throw new Error(s); }
    function num(x) { if (typeof x !== 'number' || !isFinite(x)) err('Non-finite number'); return String(x); }
    function vec(a) { return '[' + num(a[0]) + ',' + num(a[1]) + ',' + num(a[2]) + ']'; }
    function q(s) { return '"' + String(s).replace(/\\/g, '\\\\').replace(/"/g, '\\"').replace(/\r/g,'\\r').replace(/\n/g,'\\n').replace(/\t/g,'\\t') + '"'; }
    function get3(p,t) { var v=p.valueAtTime(t,false); return [v[0],v[1],v[2]]; }
    function clean3(v) { if (!v || v.length < 3) err('Expression did not return a 3D vector'); return [v[0],v[1],v[2]]; }
    function near(v, target) { return Math.abs(v[0]-target[0])<0.0001 && Math.abs(v[1]-target[1])<0.0001 && Math.abs(v[2]-target[2])<0.0001; }
    var dup=null, started=false, finalMessage='', finalSuccess=false;
    var autoMode = $.getenv('FESHX_MB3D_AUTO') === '1';
    function report(msg, ok) {
        if (!autoMode) { alert(msg); return; }
        var statusPath=$.getenv('FESHX_MB3D_STATUS_PATH');
        if (statusPath) {
            var sf=new File(statusPath); sf.encoding='UTF-8';
            if (sf.open('w')) { sf.write((ok ? 'DONE\n' : 'ERROR\n')+msg); sf.close(); }
        }
    }
    function dot(a,b) { return a[0]*b[0]+a[1]*b[1]+a[2]*b[2]; }
    function length(a) { return Math.sqrt(dot(a,a)); }
    function det(a,b,c) { return a[0]*(b[1]*c[2]-b[2]*c[1])-a[1]*(b[0]*c[2]-b[2]*c[0])+a[2]*(b[0]*c[1]-b[1]*c[0]); }

    try {
        if (!app.project || !(app.project.activeItem instanceof CompItem)) err('Select/open a composition first.');
        var comp=app.project.activeItem;
        if (comp.renderer !== 'ADBE Advanced 3d' && comp.renderer !== 'Classic 3D' && comp.renderer !== '经典 3D') err('Only Classic 3D supported. Renderer: ' + comp.renderer);
        if (Math.abs(comp.pixelAspect-1)>0.00001) err('Only square pixels supported.');
        var t=comp.time;
        if (t<0 || t>=comp.duration) err('Current time must be inside [0,duration).');
        var plane=null, camera=null, pi=0, ci=0;
        for (var i=1;i<=comp.numLayers;i++) {
            var l=comp.layer(i);
            if (!l.enabled || l.guideLayer) continue;
            if (l.parent) err('Parents are not supported: '+l.name);
            if (l instanceof CameraLayer) { if (camera) err('Only one enabled camera supported.'); camera=l; ci=i; continue; }
            if (l instanceof LightLayer) err('Lights are not supported.');
            if (!(l instanceof AVLayer) || !l.threeDLayer || !l.source || !(l.source instanceof FootageItem) || !l.source.file) err('Only one 3D still PNG footage layer is supported: '+l.name);
            if (plane) err('Only one enabled visual layer supported.');
            if (!/\.png$/i.test(l.source.file.name)) err('Source must be PNG: '+l.name);
            if (!l.source.file.exists) err('Missing source PNG: '+l.source.file.fsName);
            if (l.source.mainSource.isStill !== true) err('Only static PNG footage is supported.');
            if (Math.abs(l.source.pixelAspect-1)>0.00001) err('Only square-pixel footage is supported.');
            if (l.adjustmentLayer || l.blendingMode !== BlendingMode.NORMAL || l.trackMatteType !== TrackMatteType.NO_TRACK_MATTE) err('Adjustment, blend or track matte is unsupported.');
            if ((l.property('ADBE Effect Parade') && l.property('ADBE Effect Parade').numProperties>0) || (l.property('ADBE Mask Parade') && l.property('ADBE Mask Parade').numProperties>0)) err('Effects and masks are unsupported.');
            if (comp.motionBlur && l.motionBlur) err('Motion blur is unsupported.');
            if (t<l.inPoint || t>=l.outPoint) err('Plane not visible at current frame.');
            plane=l; pi=i;
        }
        if (!plane || !camera) err('Require exactly one 3D PNG layer and one explicit enabled camera.');
        if (t<camera.inPoint || t>=camera.outPoint) err('Camera not active at current frame.');
        var copt=camera.property('ADBE Camera Options Group');
        var depth=copt.property('ADBE Camera Depth of Field');
        if (depth && depth.valueAtTime(t,false)) err('Camera depth of field unsupported.');
        var zoom=copt.property('ADBE Camera Zoom').valueAtTime(t,false);
        if (!(zoom>0)) err('Invalid camera zoom');
        var anchor=get3(plane.property('ADBE Transform Group').property('ADBE Anchor Point'),t);
        var op=plane.property('ADBE Transform Group').property('ADBE Opacity').valueAtTime(t,false);
        var width=plane.source.width,height=plane.source.height;
        var base=autoMode ? new Folder($.getenv('FESHX_MB3D_OUTPUT_PARENT')) : Folder.selectDialog('Select export parent folder for Classic 3D proof of concept');
        if (autoMode && (!base || !base.exists)) err('FESHX_MB3D_OUTPUT_PARENT must be an existing folder.');
        if (!base) return;
        var out=new Folder(base.fsName+'/MotionBridge3D_'+(new Date().getTime()));
        if (out.exists || !out.create()) err('Could not create unique export folder.');
        var assets=new Folder(out.fsName+'/assets'), ref=new Folder(out.fsName+'/reference');
        if (!assets.create() || !ref.create()) err('Could not create assets/reference folders.');
        app.beginUndoGroup('MotionBridge 3D temporary duplicate'); started=true;
        dup=comp.duplicate();
        var sample=dup.layers.addNull(); sample.moveToEnd(); sample.enabled=false;
        var prop=sample.property('ADBE Effect Parade').addProperty('ADBE Point3D Control').property('ADBE Point3D Control-0001');
        function evalExpr(expr) {
            prop.expression=expr;
            if (prop.expressionError) err('AE expression: '+prop.expressionError);
            var v=clean3(prop.valueAtTime(t,false));
            if (prop.expressionError) err('AE expression: '+prop.expressionError);
            return v;
        }
        function call(index, method, arg) { return evalExpr('thisComp.layer('+index+').'+method+'('+vec(arg)+')'); }
        var camPos=call(ci,'toWorld',[0,0,0]);
        var cx=call(ci,'toWorldVec',[1,0,0]),cy=call(ci,'toWorldVec',[0,1,0]),cz=call(ci,'toWorldVec',[0,0,1]);
        if (!near(cx,[1,0,0]) || !near(cy,[0,1,0]) || !near(cz,[0,0,1])) err('Camera is rotated or auto-oriented; only the default camera orientation is supported.');
        var origin=call(pi,'toWorld',anchor);
        var bx=call(pi,'toWorldVec',[1,0,0]),by=call(pi,'toWorldVec',[0,1,0]),bz=call(pi,'toWorldVec',[0,0,1]);
        var lx=length(bx),ly=length(by),lz=length(bz);
        if (lx<0.000001 || ly<0.000001 || lz<0.000001 || det(bx,by,bz)<=0 ||
            Math.abs(dot(bx,by)/(lx*ly))>0.0001 || Math.abs(dot(bx,bz)/(lx*lz))>0.0001 || Math.abs(dot(by,bz)/(ly*lz))>0.0001)
            err('Degenerate, mirrored, or sheared 3D basis is unsupported.');
        var dest=new File(assets.fsName+'/plane.png');
        if (!plane.source.file.copy(dest.fsName)) err('PNG copy failed.');
        var refFile=new File(ref.fsName+'/handoff.png');
        dup.saveFrameToPng(t,refFile);
        if (!refFile.exists) err('Reference image export failed.');
        var role=/^\[button\]/i.test(plane.name)?'button':'layer';
        var fps=comp.frameRate;
        var denominator=1000, numerator=Math.round(fps*denominator);
        var manifest='{' +
          '"format":"feshx.motionbridge","version":"1.0",' +
          '"composition":{"id":"classic3d-demo","name":'+q(comp.name)+',"width":'+comp.width+',"height":'+comp.height+',"fps":{"numerator":'+numerator+',"denominator":'+denominator+'},"rangeSeconds":[0,'+num(comp.duration)+'],"handoffSeconds":'+num(t)+'},'+
          '"camera":{"type":"single-node","position":'+vec(camPos)+',"zoom":'+num(zoom)+'},'+
          '"assets":[{"id":"png-1","path":"assets/plane.png","kind":"png","width":'+width+',"height":'+height+',"alpha":"straight"}],'+
          '"layers":[{"id":"plane-1","name":'+q(plane.name)+',"parentId":null,"orderTopFirst":1,"role":'+q(role)+',"assetId":"png-1",'+
          '"inSeconds":0,"outSeconds":'+num(comp.duration)+',"localImageRect":[0,0,'+width+','+height+'],"anchor":['+num(anchor[0])+','+num(anchor[1])+'],'+
          '"snapshot":{"position":['+num(origin[0])+','+num(origin[1])+'],"scalePercent":[100,100],"rotationDegrees":0,"opacityPercent":'+num(op)+'},'+
          '"outputMode":"native_3d_plane","transform3d":{"origin":'+vec(origin)+',"basisX":'+vec(bx)+',"basisY":'+vec(by)+',"basisZ":'+vec(bz)+'}}],'+
          '"transition":{"mode":"native"},"reference":{"handoffImage":"reference/handoff.png"},"requiredFeatures":["native-3d-plane","classic-3d-camera"]}';
        var mf=new File(out.fsName+'/manifest.json'); mf.encoding='UTF-8';
        if (!mf.open('w')) err('Cannot write manifest'); mf.write(manifest); mf.close();
        finalSuccess=true;
        finalMessage='Static Classic 3D POC exported:\n'+out.fsName+'\nOnly current frame is exported; animation and other layers are not supported.';
    } catch(e) { finalMessage='MotionBridge 3D export failed: '+e.toString()+'\nAn incomplete output folder may remain.'; }
    finally { if (dup) { try { dup.remove(); } catch(ignore) {} } if (started) app.endUndoGroup(); }
    if (finalMessage) report(finalMessage, finalSuccess);
})();


