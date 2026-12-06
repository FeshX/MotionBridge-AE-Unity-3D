# MotionBridge 相机父级 POC 交接

## 已完成

- AE 静态导出器采样相机的世界位置及 `basisX`、`basisY`、`basisZ`，允许相机由 Null 等父级控制。导出的 manifest 必须声明 `world-camera-basis`，旧导入器会拒绝不认识的能力。
- Unity 将 AE 世界基转换为透视相机旋转；只接受完整的单位正交、非镜像基。旧格式的默认朝向单节点相机仍可使用；没有世界基的两节点相机、目标点或旋转被明确拒绝。
- 修复 AE 脚本曾输出 Unity 不支持的 `samplingInterpolation: static` 的问题。
- 因为 Unity 世界画布中的 2D 层会受到透视相机影响，导入器明确拒绝带相机的 2D 层。AE 导出器也拒绝混合 2D/3D、多个 3D 平面、景深、独奏、非直通 alpha、灯光和其他尚未验证的情况。

## 验证

- Unity 6000.3.24f1：54/54 EditMode 测试通过，包含旋转相机投影、非法相机基及格式兼容测试。工作区中的结果为 `work/poc3d/camera-basis-final.xml`。
- `node tools/test_static_export_mock.cjs`：模拟执行 AE JSX，验证有父级的旋转相机生成预期字段，并检查七类明确拒绝。模拟不验证 AE 的表达式、渲染、颜色或实际工程文件。
- 本轮没有启动 AE，也没有修改或保存用户工程。此前 AE 自动启动曾报 CEP 套件加载失败并退出，因此真实 AE→Unity 链路和参考帧比较尚未通过。

## 实际工程障碍

之前只读预检记录合成 `仿制总和成` 的渲染器字符串为 `ADBE Advanced 3d`。该内部字符串与当前 AE 界面名称的映射未核实；现有 3D 导出器只放行 `Classic 3D` / `经典 3D`，因此会拒绝该工程。请在 AE 正常启动后通过 `ae/preflight_bundle.jsx` 读取合成信息，并与 AE 合成设置中的实际渲染器名称比对，不要直接放宽白名单。

该工程还包含效果、预合成、调整层和相机父级。只选择单个符合条件的 3D PNG 平面和相机进行首次实测；用户工程原件保持不变，先保存单独副本。确认 AE 的世界基与 Unity 投影及参考帧一致后，再规划混合 2D/3D 排序、按钮点击和 3D 动画采样。

## 当前格式

```json
"camera": {
  "type": "single-node",
  "position": [480, 270, -1080],
  "zoom": 1080,
  "basisX": [1, 0, 0],
  "basisY": [0, 1, 0],
  "basisZ": [0, 0, 1]
},
"requiredFeatures": ["native-3d-plane", "classic-3d-camera", "world-camera-basis"]
```

三个基向量使用 AE `toWorldVec` 的世界空间值。此格式记录的是当前帧最终姿态，并不保存相机父级层次，也不包含相机动画。
