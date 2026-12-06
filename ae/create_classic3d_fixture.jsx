/* Safe fixture generator: refuses any project that already contains items or has a saved path.
   This does not save or close the project. Run only in a fresh/empty AE project. */
(function () {
    var autoMode=$.getenv('FESHX_MB3D_AUTO') === '1';
    function reportFailure(msg) {
        if (!autoMode) { alert(msg); return; }
        var statusPath=$.getenv('FESHX_MB3D_STATUS_PATH');
        if (statusPath) { var sf=new File(statusPath); sf.encoding='UTF-8'; if (sf.open('w')) { sf.write('ERROR\n'+msg); sf.close(); } }
    }
    try {
        if (!app.project || app.project.file || app.project.numItems !== 0) {
            throw new Error('Fixture requires a new, empty, unsaved AE project. Open one explicitly and retry.');
        }
        var here = new File($.fileName).parent;
        var png = new File(here.parent.fsName + '/fixtures/sample-native/assets/play.png');
        if (!png.exists) throw new Error('Missing fixture image: ' + png.fsName);
        app.beginUndoGroup('Create MotionBridge Classic 3D POC fixture');
        try {
            var comp = app.project.items.addComp('MotionBridge3D_Fixture', 1920, 1080, 1, 2, 30);
            var footage = app.project.importFile(new ImportOptions(png));
            var plane = comp.layers.add(footage);
            plane.name = '[button] Play';
            plane.threeDLayer = true;
            var tr = plane.property('ADBE Transform Group');
            tr.property('ADBE Position').setValue([960, 540, 0]);
            tr.property('ADBE Rotate Y').setValue(25);
            var camera = comp.layers.addCamera('POC Camera', [960, 540]);
            comp.time = 1;
            comp.openInViewer();
        } finally { app.endUndoGroup(); }
        if (autoMode) {
            $.evalFile(new File(here.fsName+'/export_classic3d_poc.jsx'));
        } else {
            alert('Fixture created in the empty project. Run ae/export_classic3d_poc.jsx next; do not save this fixture over your existing project.');
        }
    } catch (e) { reportFailure('Cannot create fixture: ' + e.toString()); }
})();
