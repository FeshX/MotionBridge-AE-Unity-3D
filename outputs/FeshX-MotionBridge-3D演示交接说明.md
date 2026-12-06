# FeshX MotionBridge Classic 3D 竖切交接

状态：实验性框架及合成数据示例，2026-11-10。最终目标仍是 AE 创作的 2D 与经典 3D UI 输出到 Unity，可编辑、可交互并可播放。现在的实验只重建一个倾斜平面的静态帧；**尚未完成真实 AE → Unity 的端到端验证、动画、2D/3D 混排或鼠标点击验收**。

## 包含内容

- `fixtures/sample-classic3d/`：人工构造的 JSON + PNG，代表一个带 25° 倾斜的按钮平面与静态相机；不是 AE 导出的数据。
- `unity/Packages/com.feshx.motionbridge/`：Unity 插件源码、测试和原型。3D 支持 `native_3d_plane`、默认朝向的显式相机、终态坐标映射；`transform3d.origin` 为 AE `toWorld(anchorPoint)`，basis 为 `toWorldVec` 的 X/Y/Z 单位轴，AE 本地 Y 向下。
- `ae/export_classic3d_poc.jsx`：对简单 AE 合成导出终态与参考帧的实验脚本，详情见 `ae/README-Classic3D-POC.md`。脚本尚未在 AE 成功运行验证：上次自动尝试没有得到状态文件，不应断言成功或根因。
- `ae/create_classic3d_fixture.jsx`：只允许空白未保存 AE 工程的 fixture 生成脚本。运行会向该工程添加临时素材和合成，不会保存工程；避免在用户工作工程运行。导出器创建后删除临时副本，仍可能使工程标记为已修改。
- `work/UnityDev/`：示例 Unity 工程骨架及已生成的 Classic3D Prefab，引用根目录 `unity/Packages`，用 Unity 6000.3.24f1 打开。Library 和构建物不包含，需要 Unity 首次重新导入依赖；兼容性取决于目标环境。
- `evidence/`：本次隔离工程测试 XML 和模拟数据导入报告，报告中是原机器路径。

## 试用 Unity 示例

1. 保持解压后的目录结构，使用 Unity Hub 打开 `work/UnityDev`，安装或选择 Unity 6000.3.24f1，等待包和素材导入。
2. 在 Project 中打开 `Assets/DemoClassic3D/Classic3D_Demo/20261110-085512/Classic3D_Demo.prefab`。该 Prefab 包含世界空间 Canvas、Camera、倾斜的 Image/Button；可检查其空间角度与层级。Prefab 并不自带完整交互场景，按钮无业务回调，也未验证真实输入命中。
3. 希望重新从模拟 bundle 生成时，可用现有 CLI 导入器 `FeshX.MotionBridge.Editor.CLI.ImportCommand.Run`，参数 `-mbBundle <解压根目录>/fixtures/sample-classic3d -mbOut Assets/DemoClassic3D`。仓库现有 `.cmd` 含原机器绝对路径，换机器需修改。图形化导入窗口尚未实现。
4. 尝试 AE 导出请遵循 `ae/README-Classic3D-POC.md`；它会拒绝复杂输入，只在副本或空项目内测试。该路径目前为实验脚本，尚不能承诺可用。

## 这次实际验证

- Unity 6000.3.24f1 在独立工程 EditMode 测试 **47/47 通过，0 跳过**，其中 3D 数学和导入投影相关测试 7/7 通过；这是代码生成的数学样例，不是 AE 原始参考帧。
- 模拟 bundle 经 Unity CLI 成功生成 Prefab，报告 1 图层、1 素材、0 动画轨道、0 错误、2 警告：现有终态/anchor 检查告警和空动画剪辑告警。按钮仅生成组件，真实点击、遮挡及自动播放尚未验证。
- 已新增世界空间透视相机的截图路径，并在 Unity 预览场景中隔离拍摄。独立测试验证透视相机能渲染 UI，不能据此认定与 AE 的画面一致；仍须对照真实 AE 参考帧。
- 两个 JSX 使用 `node --check` 做了语法检查，这不等于 ExtendScript/AE 实际运行验证。

## 给后续 Agent 的优先任务

1. 在不影响用户已有工程的隔离 AE 空项目，运行 fixture 与导出，确认 renderer ID、表达式 `toWorld`、资源/相机取样、参考帧、路径和异常清理；保留 `.aep`、manifest、AE 参考图和日志。不要覆盖源工程。
2. 在 Unity 使用真实 AE 输出重建，分别验证四角投影、图像参考帧及真实输入命中。继续验证新增的透视参考帧捕获，比较真实 AE 参考帧；禁止把缺失/失败的对照报告为成功。
3. 扩展到真实用户合成：二维背景 + 二维按钮 + 3D 按钮、深度排序和相机；之后增加动画曲线、交接与暂停/重播。复杂遮罩、灯光、投影、父级、预合成、3D 模型、剪切/镜像应逐项验证或明确拒绝。
4. AE 一键面板、Unity 一键窗口、稳定 ID、重复导入及许可证清单仍未完成；禁止把本原型标记为正式产品或 GitHub 商用发布成品。

## 用户工程的只读预检（2026-11-10）

已使用 AE 的保存副本保留测试副本，并对当前真实合成执行只读预检：1920×1080、经典 3D 内部渲染器，25 个图层，其中 5 个启用层具备 3D 属性。该工程包含多个 2D/3D 层、预合成、效果和父子关系，当前只支持单个 3D PNG 平面的实验导出器尚无法处理整合成。用户工程副本和预检原始记录仅留本地工作目录，不随交接包分发。
