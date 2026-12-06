// ScriptUI and backend contract test; this does not replace testing in AE.
const assert = require('node:assert/strict');
const fs = require('node:fs');
const vm = require('node:vm');
const path = require('node:path');
const script = fs.readFileSync(path.join(__dirname, '../ae/FeshX_MotionBridge.jsx'), 'utf8');
const widgets = [];
class Widget {
    constructor(type, text) {
        this.type = type; this.text = typeof text === 'string' ? text : '';
        this.children = []; this.layout = { layout() {}, resize() {} };
        this.preferredSize = {}; widgets.push(this);
    }
    add(type, bounds, text) {
        const widget = new Widget(type, text);
        if (type === 'dropdownlist') {
            let current = null;
            Object.defineProperty(widget, 'selection', { get() { return current; }, set(value) { current = { index: value }; } });
        }
        this.children.push(widget); return widget;
    }
    update() {} center() {} show() {}
}
class Panel extends Widget {}
class Window extends Widget { constructor(type, text) { super(type, text); } }
class Folder {
    constructor(name) { this.fsName = String(name); this.exists = this.fsName === '/out' || this.fsName === '/ae'; }
    execute() { return true; }
    static selectDialog() { return null; }
}
Folder.myDocuments = new Folder('/out');
class File {
    constructor(name) { this.fsName = String(name); this.exists = true; this.parent = new Folder('/ae'); }
    open() { return true; }
    read() { return '$.runBackend(' + JSON.stringify(this.fsName) + ')'; }
    close() {}
}
class CompItem {
    constructor() { this.name = 'Example'; this.width = 1920; this.height = 1080; this.frameRate = 30; this.time = 1; this.numLayers = 4; this.selectedLayers = []; }
}
const comp = new CompItem();
const calls = [];
let accept = true;
const globals = {};
const context = {
    Panel, Window, Folder, File, CompItem,
    app: { project: { activeItem: comp } },
    confirm: () => accept,
    $: { fileName: '/ae/FeshX_MotionBridge.jsx', global: globals, runBackend(file) {
        const options = globals.FeshXMotionBridgeOptions;
        calls.push({ file, options });
        globals.FeshXMotionBridgeResult = { success: true, message: 'ok', path: '/out/result' };
    } },
    Date, Error
};
vm.runInNewContext(script, context);
const button = text => widgets.find(widget => widget.type === 'button' && widget.text === text);
const mode = widgets.find(widget => widget.type === 'dropdownlist');
const status = widgets.find(widget => widget.type === 'edittext' && widget.text.startsWith('就绪'));
button('只读预检').onClick();
assert.match(calls[0].file, /preflight_bundle\.jsx$/);
assert.match(calls[0].options.preflightPath, /^\/out\/MotionBridge-preflight-\d+\.json$/);
assert.equal(globals.FeshXMotionBridgeOptions, null);
mode.selection = 1;
button('导出当前帧').onClick();
assert.equal(calls.length, 1);
assert.match(status.text, /请选择至少一个/);
comp.selectedLayers = [{ index: 3, name: 'same,name' }, { index: 4, name: 'same,name' }];
accept = false;
button('导出当前帧').onClick();
assert.equal(calls.length, 1);
accept = true;
button('导出当前帧').onClick();
assert.match(calls[1].file, /export_static_layers_poc\.jsx$/);
assert.deepEqual(Array.from(calls[1].options.layerIndices), [3, 4]);
assert.equal(calls[1].options.outputFolder, '/out');
assert.equal(globals.FeshXMotionBridgeOptions, null);
mode.selection = 0;
button('导出当前帧').onClick();
assert.equal(calls[2].options.layerIndices, null);
mode.selection = 1;
comp.selectedLayers = [];
button('整帧烘焙（仅视觉）').onClick();
assert.match(calls[3].file, /export_baked_frame\.jsx$/);
assert.equal(calls[3].options.outputFolder, '/out');
assert.equal(calls[3].options.layerIndices, undefined);
button('逐层视觉烘焙').onClick();
assert.match(calls[4].file, /export_static_layers_poc\.jsx$/);
assert.equal(calls[4].options.outputFolder, '/out');
assert.equal(calls[4].options.layerIndices, null);
assert.equal(calls[4].options.experimentalLayerBake, true);
button('Fill Shader 候选').onClick();
assert.match(calls[5].file, /export_static_layers_poc\.jsx$/);
assert.equal(calls[5].options.outputFolder, '/out');
assert.equal(calls[5].options.layerIndices, null);
assert.equal(calls[5].options.experimentalShaderEffects, true);
context.app.project.activeItem = null;
button('只读预检').onClick();
assert.match(status.text, /请先在 AE 中打开或选中合成/);
assert.equal(calls.length, 6);
console.log('AE panel mock: preflight, selection, cancel, native export, whole-frame bake, layer bake, Fill Shader candidate, and missing-composition checks passed.');
