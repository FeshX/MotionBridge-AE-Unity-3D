// Mock AE: exercises the bake protocol, resolution/alpha checks and failure cleanup.
const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const vm = require('node:vm');
const script = fs.readFileSync(path.join(__dirname, '../ae/export_baked_frame.jsx'), 'utf8');
function run(config = {}) {
    const files = new Map();
    const dirs = new Set(['/out']);
    let cleanupCount = 0;
    let renderedTime = null;
    let duplicateResolution = null;
    class Folder {
        constructor(p) { this.fsName = String(p); }
        get exists() { return dirs.has(this.fsName); }
        create() { if (this.exists) return false; dirs.add(this.fsName); return true; }
    }
    class File {
        constructor(p) { this.fsName = String(p); this.encoding = ''; }
        get exists() { return files.has(this.fsName); }
        get length() { return (files.get(this.fsName) || '').length; }
        open(mode) { this.mode = mode; return mode === 'w' || this.exists; }
        read(n) { return files.get(this.fsName).slice(0, n); }
        write(s) { files.set(this.fsName, String(s)); }
        close() {}
        copy(dest) { files.set(String(dest), files.get(this.fsName)); return true; }
    }
    class CompItem {
        constructor() { this.name = 'complex 3D'; this.width = 1920; this.height = 1080; this.duration = 8; this.frameRate = 60; this.pixelAspect = 1; this.time = 2.25; this.resolutionFactor = [4, 4]; }
        duplicate() {
            const clone = { resolutionFactor: [4, 4], saveFrameToPng(time, file) {
                renderedTime = time; duplicateResolution = clone.resolutionFactor.slice();
                const b = Buffer.alloc(33);
                Buffer.from([137, 80, 78, 71, 13, 10, 26, 10]).copy(b, 0);
                b.write('IHDR', 12); b.writeUInt32BE(config.badDimensions ? 480 : 1920, 16); b.writeUInt32BE(1080, 20);
                b[24] = 8; b[25] = config.noAlpha ? 2 : 6;
                files.set(file.fsName, b.toString('latin1'));
            }, remove() { cleanupCount++; } };
            return clone;
        }
    }
    const comp = new CompItem();
    if (config.badTime) comp.time = comp.duration;
    if (config.nonSquare) comp.pixelAspect = 1.5;
    const globals = { FeshXMotionBridgeOptions: { outputFolder: '/out' } };
    const context = { app: { project: { activeItem: comp } }, CompItem, File, Folder,
        $: { global: globals, sleep() {} }, Date, Math, String, Error, isFinite, alert() { throw Error('Unexpected alert'); } };
    vm.runInNewContext(script, context, { timeout: 5000 });
    const entry = [...files.entries()].find(([p]) => p.endsWith('/manifest.json'));
    return { result: globals.FeshXMotionBridgeResult, manifest: entry ? JSON.parse(entry[1]) : null,
        files, comp, cleanupCount, renderedTime, duplicateResolution };
}
const ok = run();
assert.equal(ok.result.success, true);
assert.equal(ok.manifest.exportMode, 'baked-frame-visual-only');
assert.equal(ok.manifest.exportReport.native3D, false);
assert.equal(ok.manifest.exportReport.independentLayers, false);
assert.equal(ok.manifest.exportReport.sourceTimeSeconds, 2.25);
assert.equal(ok.manifest.assets[0].alpha, 'premultiplied-black');
assert.equal(ok.manifest.reference.alpha, 'premultiplied-black');
assert.equal(ok.manifest.layers.length, 1);
assert.equal(ok.manifest.layers[0].outputMode, 'native_2d');
assert.equal(ok.manifest.layers[0].role, 'layer');
assert.deepEqual(Array.from(ok.duplicateResolution), [1, 1]);
assert.deepEqual(ok.comp.resolutionFactor, [4, 4]);
assert.equal(ok.renderedTime, 2.25);
assert.equal(ok.cleanupCount, 1);
const [asset] = [...ok.files.entries()].filter(([p]) => p.endsWith('/assets/frame.png'));
const [reference] = [...ok.files.entries()].filter(([p]) => p.endsWith('/reference/handoff.png'));
assert.equal(asset[1], reference[1]);
for (const option of [{ badDimensions: true }, { noAlpha: true }]) {
    const result = run(option);
    assert.equal(result.result.success, false);
    assert.equal(result.manifest, null);
    assert.equal(result.cleanupCount, 1);
}
for (const option of [{ badTime: true }, { nonSquare: true }]) {
    const result = run(option);
    assert.equal(result.result.success, false);
    assert.equal(result.manifest, null);
    assert.equal(result.cleanupCount, 0);
}
console.log('Baked frame mock: full-resolution capture, explicit 2D metadata, alpha/dimensions and cleanup checks passed.');
if (process.argv[2] === '--emit-fixture') {
    const target = process.argv[3];
    if (!target) throw Error('Missing fixture output directory');
    fs.mkdirSync(path.join(target, 'assets'), { recursive: true });
    fs.mkdirSync(path.join(target, 'reference'), { recursive: true });
    const source = path.join(__dirname, '../fixtures/sample-ae-parented-camera/reference/handoff.png');
    fs.copyFileSync(source, path.join(target, 'assets/frame.png'));
    fs.copyFileSync(source, path.join(target, 'reference/handoff.png'));
    fs.writeFileSync(path.join(target, 'manifest.json'), JSON.stringify(ok.manifest));
}
