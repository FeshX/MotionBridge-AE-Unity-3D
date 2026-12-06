# FeshX MotionBridge 3D 按钮射线验证

日期：2026-11-12

## 验证对象与结果

使用真实 AE 2024 导出的 `fixtures/sample-ae-parented-camera/`，测试之前已导入的 `Assets/GeneratedAeValidation/MotionBridge3D_Fixture/20261110-115142/MotionBridge3D_Fixture.prefab`。对应原导入报告为 `work/poc3d/UnityDev/Logs/MotionBridge/import-20261110-115143.json`：成功，参考帧 `withinThreshold=true`，最大通道误差 7/255；它只证明此前的静态参考帧比较，不证明交互。

Unity 6000.3.24f1 编辑器 PlayMode 自动测试 `RealAePlaneReceivesRaycastsAndClicksOnlyAfterHandoff`：**1 通过、0 失败、0 跳过**。结果为 `work/poc3d/real-ae-button-raycast-20261112.xml`；测试屏幕为 640×480（4:3）。

测试实例化该 prefab，确认世界空间 Canvas、透视 Camera、GraphicRaycaster、EventSystem 及按钮存在，以相机投影得到屏幕坐标并调用 GraphicRaycaster。测试覆盖播放时按钮中心的射线命中及禁用点击、调用 `Skip()` 交接后的点击、整体变换缩放 1 和 0.5 时的中心与一侧边缘内外命中。点击通过 `ExecuteEvents` 合成 pointer down/up/click，交接前未触发回调，交接后触发回调。

## 已发现的限制

- 样例 PNG 的角落透明度很低，射线仍命中角落。当前 `Image` 使用默认矩形命中，不能把可点击区域当成精确的可见轮廓。后续可评估 `Image.alphaHitTestMinimumThreshold`、纹理可读性、额外内存、图集兼容及阈值；实际方案须另行验证。
- 该测试使用合成事件直接派发给射线命中对象，不覆盖真实鼠标或触控输入、输入模块的完整事件序列，亦未验证场景中多个 Raycaster 的竞争和遮挡。
- 测试通过 `Skip()` 验证交接前后，没有在本测试中等待自然交接。缩放指 prefab 根变换，不等同于覆盖所有 CanvasScaler/UI 缩放配置；目前仅记录 4:3 屏幕，其他比例及窗口尺寸待验收。
- 本测试依赖上述本机生成的指定 prefab；缺失时会明确跳过。测试没有重新导出 AE 或重新导入 bundle，不能据此声称通用 AE 3D 按钮已经验收通过。

测试源码：`unity/Packages/com.feshx.motionbridge/Tests/Runtime/RealAeButtonRaycastPlayModeTests.cs`。
