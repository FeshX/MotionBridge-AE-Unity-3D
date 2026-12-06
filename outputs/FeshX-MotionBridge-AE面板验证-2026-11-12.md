# AE 面板验证记录

2026-11-12，AE 2024 和 Unity 6000.3.24f1，本机验证。

- AE 使用新建、未保存的临时工程和 `create_classic3d_fixture.jsx` 创建单个倾斜 3D PNG 按钮及相机。未打开、修改或保存用户原始工程。
- 以运行脚本方式启动面板，确认浮动界面显示，刷新后显示合成尺寸、时间和选中图层。通过面板成功执行整个合成的只读预检和全部可见图层的当前帧导出。
- 预检与 bundle 的副本保存在 `work/poc3d/ae-panel-20261112/`。面板测试的原输出位于用户 Documents 目录，预检文件为 `MotionBridge-preflight-1794459627538.json`，两次导出分别为 `MotionBridgeStatic_1794459633928` 和 `MotionBridgeStatic_1794459661169`。
- 第二次导出的 bundle 导入 Unity 成功；报告 `work/poc3d/UnityDev/Logs/MotionBridge/import-20261112-130130.json`，错误 0、警告 1（静态样例无动画轨道），参考帧 `withinThreshold=true`，平均通道误差 0.005/255、P99 0/255、最大 8/255。此结果只覆盖该样例和当前帧。
- `node tools/test_ae_panel_mock.cjs` 覆盖面板预检调用、按索引选择、取消、导出和无合成分支；`node tools/test_static_export_mock.cjs` 覆盖原有导出拒绝分支以及面板索引筛选、空选择和错误报告。模拟测试不替代 AE 实机验证。
- 实机测试覆盖了浮动窗口和全部可见图层路径；安装后的停靠加载、选中图层模式和“打开结果位置”完整流程尚未实机验收。点击打开结果位置时 AE 显示安全提示，测试中取消了该提示。
