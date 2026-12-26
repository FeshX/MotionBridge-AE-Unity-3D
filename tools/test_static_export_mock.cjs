// Exercise the JSX control flow with a small fake AE API. This does not test AE's renderer.
const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const vm = require('node:vm');

const script = fs.readFileSync(path.join(__dirname, '../ae/export_static_layers_poc.jsx'), 'utf8');

function run(options = {}) {
    const files = new Map([['/source/plane.png', 'png'], ['/source/plane.mp4', 'video']]);
    const folders = new Set(['/', '/out', '/source']);
    const renders = [];
    const parentOf = value => value.slice(0, value.lastIndexOf('/')) || '/';
    class Folder {
        constructor(name) { this.fsName = String(name).replace(/\\/g, '/'); }
        get exists() { return folders.has(this.fsName); }
        create() { folders.add(this.fsName); return true; }
    }
    class File {
        constructor(name) { this.fsName = String(name).replace(/\\/g, '/'); this.name = this.fsName.split('/').pop(); }
        get exists() { return files.has(this.fsName); }
        get length() { return (files.get(this.fsName) || '').length; }
        get parent() { return new Folder(parentOf(this.fsName)); }
        open() { return true; }
        write(value) { files.set(this.fsName, String(value)); }
        read(count) { return (files.get(this.fsName) || '').slice(0, count); }
        close() {}
        copy(destination) { files.set(destination, files.get(this.fsName)); return true; }
    }
    const prop = value => ({ valueAtTime: () => value, numKeys: 0, canSetExpression: true,
        setValue(next) { value = next; }, removeKey() { this.numKeys--; } });
    class FootageItem {
        constructor() {
            this.file = new File('/source/plane.png');
            this.width = 200; this.height = 100; this.pixelAspect = 1; this.useProxy = false; this.duration = 2; this.hasVideo = true;
            this.mainSource = { isStill: true, alphaMode: 1, hasAlpha: false, fieldSeparationType: 0,
                removePulldown: 0, loop: 1, conformFrameRate: 0, nativeFrameRate: 30, displayFrameRate: 30 };
        }
    }
    class AVLayer {}
    class CameraLayer {}
    class LightLayer {}
    const makePlane = () => Object.assign(new AVLayer(), {
        name: '[button] Play', enabled: true, guideLayer: false, hasVideo: true,
        threeDLayer: true, parent: null, adjustmentLayer: false, blendingMode: 1,
        trackMatteType: 0, motionBlur: false, inPoint: 0, outPoint: 2, solo: false,
        source: new FootageItem(),
        transform: { anchorPoint: prop([100, 50, 0]), position: prop([400, 250, 0]),
            scale: prop([100, 100, 100]), zRotation: prop(0), opacity: prop(100) },
        timeRemapEnabled: false, remap: prop(0), stretch: 100, startTime: 0,
        property(name) {
            if (name === 'ADBE Time Remapping') return this.remap;
            if (name === 'ADBE Effect Parade') return {
                numProperties: options.effects ? 1 : 0,
                property() { return {
                    name: '填充 2', matchName: 'ADBE Fill',
                    property(key) { return key === 'ADBE Fill-0002' ? prop([0.2, 0.8, 0.1]) : null; }
                }; }
            };
            if (name === 'ADBE Mask Parade') return {
                numProperties: options.masks ? 1 : 0,
                property() { return { name: 'Mask 1', matchName: 'ADBE Mask Parade' }; }
            };
            return null;
        }
    });
    const camera = Object.assign(new CameraLayer(), {
        name: 'Camera', enabled: true, guideLayer: false, inPoint: 0, outPoint: 2,
        parent: { name: 'Camera Null' }, solo: false,
        property(name) {
            if (name !== 'ADBE Camera Options Group') return null;
            return { property(key) {
                if (key === 'ADBE Camera Zoom') return prop(800);
                if (key === 'ADBE Camera Depth of Field') return prop(options.depthOfField ? 1 : 0);
                return null;
            } };
        }
    });
    const plane = makePlane();
    if (options.video || options.missingVideo) {
        plane.source.file = new File(options.missingVideo ? '/source/missing.mp4' : '/source/plane.mp4');
        plane.source.mainSource.isStill = false;
    }
    if (options.alphaVideo) plane.source.mainSource.hasAlpha = true;
    if (options.interlacedVideo) plane.source.mainSource.fieldSeparationType = 1;
    if (options.pulldownVideo) plane.source.mainSource.removePulldown = 1;
    if (options.loopVideo) plane.source.mainSource.loop = 2;
    if (options.conformVideo) plane.source.mainSource.conformFrameRate = 24;
    if (options.videoFpsMismatch) plane.source.mainSource.nativeFrameRate = 24;
    if (options.proxyVideo) plane.source.useProxy = true;
    if (options.timeRemapVideo) plane.timeRemapEnabled = true;
    if (options.stretchVideo) plane.stretch = 50;
    if (options.offsetVideo) plane.startTime = 1;
    if (options.shortVideo) plane.source.duration = 0.5;
    if (options.audioOnlyVideo) plane.source.hasVideo = false;
    if (options.plane2d) plane.threeDLayer = false;
    const usePrecomp = !!options.precomp;
    if (usePrecomp) plane.name = 'Precomp Layer';
    if (options.solo) plane.solo = true;
    if (options.ignoreAlpha) plane.source.mainSource.alphaMode = 2;
    if (options.cameraInactive) camera.outPoint = 0.5;
    const input = [camera, plane];
    if (options.mixed) {
        const overlay = makePlane(); overlay.name = '2D overlay'; overlay.threeDLayer = false;
        input.unshift(overlay);
    }
    if (options.multiple3d) input.unshift(makePlane());
    class CompItem {
        constructor(layers) {
            this.items = layers; this.name = 'TestComp'; this.width = 800; this.height = 500;
            this.bgColor = [0.6, 0.6, 0.6];
            this.pixelAspect = 1; this.frameRate = 30; this.duration = 2; this.time = options.subframeVideo ? 1.005 : 1;
            this.renderer = options.unknownRenderer ? 'unverified-renderer' : 'ADBE Advanced 3d'; this.motionBlur = false;
            const self = this;
            this.layers = { addNull() {
                const point = { expression: '', expressionError: '', valueAtTime() {
                    if (/\.sourceTime\(time\)/.test(this.expression)) return [(options.displayStart || 0) + 0.7, 0, 0];
                    const m = this.expression.match(/layer\((\d+)\)\.(toWorldVec|toWorld|toComp)\(\[([^\]]+)\]\)/);
                    assert.ok(m, this.expression);
                    const target = self.items[Number(m[1]) - 1];
                    const vector = m[3].split(',').map(Number);
                    if (m[2] === 'toComp') return [vector[0] + 12, vector[1] + 7, 0];
                    if (target instanceof CameraLayer) {
                        if (m[2] === 'toWorld') return [-400, 250, 0];
                        if (vector[0]) return [0, 0, -1];
                        if (vector[1]) return [0, 1, 0];
                        return [1, 0, 0];
                    }
                    if (m[2] === 'toWorld') {
                        const scale = options.layerScale || 1;
                        return [400 + (vector[0] - 100) * scale, 250 + (vector[1] - 50) * scale, vector[2] * scale];
                    }
                    return vector;
                } };
                return { enabled: false, moveToEnd() {}, remove() {}, property() {
                    return { addProperty() { return { property() { return point; } }; } };
                } };
            } };
        }
        get numLayers() { return this.items.length; }
        layer(index) { return this.items[index - 1]; }
        duplicate() { return new CompItem(this.items.map(item => {
            const clone = Object.assign(Object.create(Object.getPrototypeOf(item)), item);
            if (item.transform) {
                clone.transform = {};
                for (const key of Object.keys(item.transform)) clone.transform[key] = prop(item.transform[key].valueAtTime());
                clone.transform.rotation = clone.transform.zRotation;
                clone.remap = prop(0);
            }
            return clone;
        })); }
        saveFrameToPng(time, file) {
            const enabled = this.items.filter(item => item.enabled);
            const item = enabled.find(item => item.transform);
            renders.push({ time, width: this.width, height: this.height, resolution: this.resolutionFactor, matte: [...this.bgColor],
                remap: item && item.timeRemapEnabled ? item.remap.valueAtTime() : null });
            const width = options.badRender ? this.width / 2 : this.width, height = this.height;
            const header = [137,80,78,71,13,10,26,10,0,0,0,13,73,72,68,82,
                width >>> 24, width >>> 16 & 255, width >>> 8 & 255, width & 255,
                height >>> 24, height >>> 16 & 255, height >>> 8 & 255, height & 255];
            files.set(file.fsName, String.fromCharCode(...header));
        }
        remove() {}
    }
    const comp = new CompItem(input);
    camera.index = input.indexOf(camera) + 1;
    comp.activeCamera = camera;
    if (usePrecomp) {
        plane.source = new CompItem([]);
        plane.source.displayStartTime = options.displayStart || 0;
    }
    const env = { FESHX_MB_AUTO: '1', FESHX_MB_STATIC_OUT: '/out', FESHX_MB_STATUS_PATH: '/out/status.txt' };
    const context = {
        app: { project: { activeItem: comp, workingSpace: options.managedColor ? 'sRGB IEC61966-2.1' : 'None',
            linearBlending: !!options.linearVideo, linearizeWorkingSpace: false, bitsPerChannel: options.bits16Video ? 16 : 8 } }, CompItem, FootageItem, AVLayer, CameraLayer, LightLayer,
        File, Folder, BlendingMode: { NORMAL: 1 }, TrackMatteType: { NO_TRACK_MATTE: 0 },
        AlphaMode: { STRAIGHT: 1 }, FieldSeparationType: { OFF: 0 }, PulldownPhase: { OFF: 0 }, AutoOrientType: { NO_AUTO_ORIENT: 0 },
        $: { getenv: name => env[name] || '', sleep() {}, global: options.panelOptions ? { FeshXMotionBridgeOptions: options.panelOptions } : undefined }, alert() { throw new Error('Unexpected alert'); },
        Math, Date, String, Error, isFinite, isNaN
    };
    vm.runInNewContext(script, context, { timeout: 5000 });
    const status = files.get('/out/status.txt') || '';
    const entry = [...files.entries()].find(([name]) => name.endsWith('/manifest.json'));
    const reports = [...files.entries()].filter(([name]) => name.includes('/static-preflight-'));
    return { status, manifest: entry ? JSON.parse(entry[1]) : null, reports: reports.map(([, value]) => JSON.parse(value)), panelResult: context.$.global && context.$.global.FeshXMotionBridgeResult, renders };
}

const success = run();
assert.match(success.status, /^DONE\n/, success.status + '\n' + JSON.stringify(success.reports));
assert.ok(success.manifest);
assert.ok(success.manifest.requiredFeatures.includes('world-camera-basis'));
assert.deepEqual(success.manifest.camera.basisX, [0, 0, -1]);
assert.deepEqual(success.manifest.camera.basisY, [0, 1, 0]);
assert.deepEqual(success.manifest.camera.basisZ, [1, 0, 0]);
assert.notEqual(success.manifest.samplingInterpolation, 'static');
assert.equal(success.manifest.layers[0].orderTopFirst, 1);

const offsetMenu = run({
    precomp: true, displayStart: 12.5, layerScale: 0.268,
    panelOptions: { outputFolder: '/out', layerIndices: [2], layeredHandoff: true }
});
assert.equal(offsetMenu.panelResult.success, true, offsetMenu.panelResult.message);
assert.ok(Math.abs(offsetMenu.renders[1].time - 0.7) < 1e-6);
assert.deepEqual(offsetMenu.renders[1].matte, [0, 0, 0]);
assert.deepEqual(offsetMenu.manifest.layers[0].transform3d.basisY, [0, 0.268, 0]);

for (const [options, expectedCode] of [
    [{ mixed: true }, 'mixed-2d-3d'], [{ multiple3d: true }, 'multiple-3d-planes'],
    [{ depthOfField: true }, 'camera-depth-of-field'], [{ cameraInactive: true }, 'camera-count'],
    [{ solo: true }, 'solo'], [{ ignoreAlpha: true }, 'alpha-mode'],
    [{ unknownRenderer: true }, 'renderer-unverified'], [{ managedColor: true }, 'color-management'],
    [{ missingVideo: true }, 'missing-source']
]) {
    const result = run(options);
    assert.match(result.status, /^ERROR\n/, JSON.stringify(options) + ': ' + result.status);
    assert.equal(result.manifest, null, JSON.stringify(options));
    assert.ok(result.reports.some(report => report.issues.some(issue => issue.code === expectedCode)),
        JSON.stringify(options) + ': ' + JSON.stringify(result.reports));
}
const panelFiltered = run({ mixed: true, panelOptions: { outputFolder: '/out', layerIndices: [3] } });
assert.equal(panelFiltered.panelResult.success, true, JSON.stringify(panelFiltered));
assert.equal(panelFiltered.manifest.layers.length, 1);
assert.equal(panelFiltered.manifest.layers[0].id, 'layer-3');
assert.match(panelFiltered.panelResult.path, /^\/out\/MotionBridgeStatic_/);
const panelRejected = run({ mixed: true, panelOptions: { outputFolder: '/out', layerIndices: null } });
assert.equal(panelRejected.panelResult.success, false);
assert.match(panelRejected.panelResult.reportPath, /static-preflight-/);
assert.ok(panelRejected.reports.some(report => report.issues.some(issue => issue.code === 'mixed-2d-3d')));
const panelEmpty = run({ panelOptions: { outputFolder: '/out', layerIndices: [] } });
assert.equal(panelEmpty.panelResult.success, false);
assert.ok(panelEmpty.reports.some(report => report.issues.some(issue => issue.code === 'no-visual-layers')));
const defaultVideo = run({ video: true });
assert.match(defaultVideo.status, /^ERROR\n/, defaultVideo.status);
assert.ok(defaultVideo.reports.some(report => report.issues.some(issue => issue.code === 'animated-source')));
const experiment = { outputFolder: '/out', layerIndices: null, experimentalVideo: true };
const video = run({ video: true, panelOptions: experiment });
assert.equal(video.panelResult.success, true, video.panelResult.message);
assert.equal(video.manifest.layers[0].outputMode, 'native_3d_plane');
assert.equal(video.manifest.assets[0].width, 200);
assert.equal(video.manifest.assets[0].alpha, 'straight');
assert.equal(video.manifest.assets[0].height, 100);
assert.deepEqual(video.manifest.layers[0].aeScreenCorners, [12,7,212,7,12,107,212,107]);
assert.deepEqual(video.manifest.layers[0].transform3d.origin, [400, 250, 0]);
assert.equal(video.renders[0].width, 200);
assert.equal(video.renders[0].height, 100);
assert.equal(video.renders[0].remap, 0.7);
assert.deepEqual(Array.from(video.renders[0].resolution), [1, 1]);
assert.equal(video.renders[1].width, 800);
assert.equal(video.renders[1].height, 500);
const video2d = run({ video: true, plane2d: true, panelOptions: experiment });
assert.equal(video2d.panelResult.success, true, video2d.panelResult.message);
assert.equal(video2d.manifest.layers[0].outputMode, 'native_2d');
assert.equal(video2d.renders[0].remap, 0.7);
const effectBaked = run({ effects: true, panelOptions: experiment });
assert.equal(effectBaked.panelResult.success, true, effectBaked.panelResult && effectBaked.panelResult.message);
assert.equal(effectBaked.manifest.layers[0].outputMode, 'baked_visual');
assert.equal(effectBaked.manifest.assets[0].width, 800);
assert.equal(effectBaked.renders[0].width, 800);
assert.equal(effectBaked.manifest.layers[0].fallbackMode, 'ae_baked_frame');
assert.equal(effectBaked.manifest.layers[0].effectHints[0].kind, 'fill');
assert.equal(effectBaked.manifest.layers[0].effectHints[0].strategy, 'shader_candidate');
assert.deepEqual(effectBaked.manifest.layers[0].effectHints[0].color, [0.2, 0.8, 0.1]);
const precompBaked = run({ precomp: true, plane2d: true, panelOptions: experiment });
assert.equal(precompBaked.panelResult.success, true, precompBaked.panelResult && precompBaked.panelResult.message);
assert.equal(precompBaked.manifest.layers[0].outputMode, 'baked_visual');
assert.equal(precompBaked.renders[0].width, 800);
assert.equal(precompBaked.manifest.layers[0].effectHints[0].kind, 'precomp');
const shaderCandidate = run({ effects: true, panelOptions: { outputFolder: '/out', layerIndices: null, experimentalShaderEffects: true } });
assert.equal(shaderCandidate.panelResult.success, true, shaderCandidate.panelResult && shaderCandidate.panelResult.message);
assert.equal(shaderCandidate.manifest.layers[0].outputMode, 'native_3d_plane');
assert.equal(shaderCandidate.manifest.layers[0].fallbackMode, 'none');
assert.equal(shaderCandidate.manifest.assets[0].alpha, 'straight');
assert.equal(shaderCandidate.manifest.reference.alpha, 'premultiplied-black');
assert.ok(shaderCandidate.manifest.exportReport.issues.some(issue => issue.code === 'shader-effect-candidate'));
const experimentalLayerBake = run({ mixed: true, multiple3d: true, solo: true,
    panelOptions: { outputFolder: '/out', layerIndices: null, experimentalLayerBake: true } });
assert.equal(experimentalLayerBake.panelResult.success, true, experimentalLayerBake.panelResult && experimentalLayerBake.panelResult.message);
assert.equal(experimentalLayerBake.manifest.layers.length, 3);
assert.ok(experimentalLayerBake.manifest.layers.every(layer => layer.outputMode === 'baked_visual'));
assert.equal(experimentalLayerBake.manifest.camera, undefined);
assert.deepEqual(experimentalLayerBake.manifest.requiredFeatures, ['premultiplied-black-png']);
assert.ok(experimentalLayerBake.manifest.assets.every(asset => asset.alpha === 'premultiplied-black'));
assert.ok(experimentalLayerBake.manifest.exportReport.issues.some(issue => issue.code === 'experimental-layer-bake'));
const badResolution = run({ video: true, badRender: true, panelOptions: experiment });
assert.match(badResolution.panelResult.message, /PNG 分辨率错误/);
assert.equal(badResolution.manifest, null);
for (const [condition, code] of [
    ['alphaVideo', 'video-alpha-unverified'], ['interlacedVideo', 'video-fields-unverified'],
    ['pulldownVideo', 'video-fields-unverified'], ['loopVideo', 'video-loop-unverified'],
    ['conformVideo', 'video-conform-unverified'], ['videoFpsMismatch', 'video-fps-unverified'],
    ['proxyVideo', 'video-proxy'], ['timeRemapVideo', 'video-time-unverified'],
    ['stretchVideo', 'video-time-unverified'], ['offsetVideo', 'video-time-unverified'],
    ['subframeVideo', 'video-subframe-unverified'], ['audioOnlyVideo', 'video-stream-unknown'],
    ['linearVideo', 'video-color-unverified'], ['bits16Video', 'video-color-unverified']
]) {
    const rejected = run({ video: true, [condition]: true, panelOptions: experiment });
    assert.equal(rejected.panelResult.success, false, condition);
    assert.ok(rejected.reports.some(report => report.issues.some(issue => issue.code === code)), condition);
}
const shortVideo = run({ video: true, shortVideo: true, panelOptions: experiment });
assert.equal(shortVideo.panelResult.success, false);
assert.match(shortVideo.panelResult.message, /视频源时间超出素材范围/);
assert.equal(shortVideo.manifest, null);
console.log('Static exporter mock: default video rejection, gated experiment, interpretation restrictions, camera and PNG size passed.');
