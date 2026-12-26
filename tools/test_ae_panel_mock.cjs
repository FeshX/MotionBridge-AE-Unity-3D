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
            widget.items = text.map(label => ({text:label}));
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
const saved = {};
const settings = {
    haveSetting: (section,key) => (section + key) in saved,
    getSetting: (section,key) => saved[section+key],
    saveSetting: (section,key,value) => { saved[section+key] = value; }
};
const context = {
    Panel, Window, Folder, File, CompItem,
    app: { project: { activeItem: comp }, settings },
    confirm: () => accept,
    $: { locale:'zh_CN',fileName: '/ae/FeshX_MotionBridge.jsx', global: globals, runBackend(file) {
        const options = globals.FeshXMotionBridgeOptions;
        calls.push({ file, options });
        globals.FeshXMotionBridgeResult = { success: true, message: 'ok', path: '/out/result' };
    } },
    Date, Error
};
vm.runInNewContext(script, context);
const button = text => widgets.find(widget => widget.type === 'button' && widget.text === text);
const [language, mode] = widgets.filter(widget => widget.type === 'dropdownlist');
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
button('导出分层交接帧（所选预合成为按钮）').onClick();
assert.equal(calls.length, 6);
comp.selectedLayers = [{ index: 3 }, { index: 4 }];
button('导出分层交接帧（所选预合成为按钮）').onClick();
assert.match(calls[6].file, /export_static_layers_poc\.jsx$/);
assert.equal(calls[6].options.layeredHandoff, true);
assert.deepEqual(Array.from(calls[6].options.layerIndices), [3, 4]);
const motion = button('导出工作区运动采样（实验）');
accept = false;
motion.onClick();
assert.equal(calls.length, 7);
accept = true;
motion.onClick();
assert.match(calls[7].file, /export_sampled_motion\.jsx$/);
assert.equal(calls[7].options.motionWorkArea, true);
assert.equal(calls[7].options.selectedOnly, true);
assert.equal(calls[7].options.outputFolder, '/out');
comp.selectedLayers = [];
motion.onClick();
assert.equal(calls.length, 8);
assert.match(status.text, /至少选择/);
mode.selection = 0;
motion.onClick();
assert.equal(calls[8].options.selectedOnly, false);
assert.equal(globals.FeshXMotionBridgeOptions, null);
context.app.project.activeItem = null;
button('只读预检').onClick();
assert.match(status.text, /请先在 AE 中打开或选中合成/);
assert.equal(calls.length, 9);
context.app.project.activeItem = comp;
comp.selectedLayers = [{index:2, name:'右侧 UI'}];
mode.selection = 1;
language.selection = 2;
language.onChange();
assert.equal(mode.selection.index,1);
assert.equal(mode.items[1].text,'Selected layers in AE');
assert.ok(widgets.find(widget => widget.text.includes('右侧 UI')));
button('Sample work area motion (experimental)').onClick();
assert.equal(calls.at(-1).options.selectedOnly,true);
assert.match(calls.at(-1).options.localize('分层交接帧需要经典 3D 渲染器'), /Classic 3D/);
assert.match(status.text,/Location: \/out\/result/);
function reopen(locale) {
    widgets.length = 0;
    context.$.locale=locale;
    vm.runInNewContext(script,context);
    return widgets.find(w=>w.type==='dropdownlist');
}
const remembered = reopen('zh_TW');
assert.equal(remembered.selection.index,2);
assert.ok(button('Preflight'));
remembered.selection=0;
remembered.onChange();
assert.ok(button('只读预检'));
for (const locale of ['ja_JP','ko_KR','en-US','']) {
    reopen(locale);
    assert.ok(button('Preflight'),locale);
}
const auto = reopen('en_US');
auto.selection=1;
auto.onChange();
assert.ok(button('导出当前帧'));
assert.equal(reopen('en_US').selection.index,1);
console.log('AE panel mock passed including motion, locale fallback, switching and persistence.');
