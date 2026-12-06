using UnityEngine;

namespace FeshX.MotionBridge.Editor.Build
{
    /// <summary>
    /// AE 经典 3D 与 Unity 之间的坐标换算。
    ///
    /// AE 合成空间（Adobe 官方定义）：原点在左上角，X 向右，Y 向下，
    /// Z 由近及远（正值远离观察者）。相机默认位于 z = -zoom，朝 +Z 看。
    /// Unity：X 向右，Y 向上，Z 向前（同样"越远越大"）。
    ///
    /// 两者只差 Y 轴方向与原点位置，因此换算为：
    ///   点：    Unity = (x - W/2, H/2 - y, z)
    ///   方向：  Unity = (x, -y, z)
    /// 不能把 Z 取反——那会把"更远"变成"更近"，同时翻转手性。
    /// </summary>
    public static class ThreeDMath
    {
        /// <summary>AE 合成空间的点 → Unity 世界坐标（合成中心在原点、z=0 平面）。</summary>
        public static Vector3 PointToUnity(Vector3 aePoint, float width, float height)
        {
            return new Vector3(aePoint.x - width * 0.5f, height * 0.5f - aePoint.y, aePoint.z);
        }

        /// <summary>AE 方向/基向量 → Unity 方向（不平移）。</summary>
        public static Vector3 DirectionToUnity(Vector3 aeDirection)
        {
            return new Vector3(aeDirection.x, -aeDirection.y, aeDirection.z);
        }

        /// <summary>把相机的 AE 世界基转换成 Unity 相机朝向；输入须先通过单位正交基校验。</summary>
        public static Quaternion CameraBasisToUnity(Vector3 basisY, Vector3 basisZ)
        {
            return Quaternion.LookRotation(DirectionToUnity(basisZ), -DirectionToUnity(basisY));
        }

        /// <summary>
        /// AE 相机的 zoom 是"像素焦距"：在相机前方 zoom 距离处，1 像素对应合成 1 像素。
        /// 换算成 Unity 透视相机的垂直视场角。
        /// </summary>
        public static float ZoomToVerticalFov(float zoomPixels, float compHeight)
        {
            if (zoomPixels <= 0.001f || compHeight <= 0.001f)
            {
                return 60f;
            }

            return 2f * Mathf.Atan(compHeight / (2f * zoomPixels)) * Mathf.Rad2Deg;
        }

        /// <summary>
        /// AE 的针孔投影，返回合成像素坐标（左上角原点、Y 向下）。
        /// 只用于与 Unity 相机投影做数值对照，不参与生成。
        /// </summary>
        public static Vector2 ProjectAe(Vector3 aePoint, Vector3 aeCamera, float zoomPixels, float width, float height)
        {
            float depth = aePoint.z - aeCamera.z;
            if (Mathf.Abs(depth) < 1e-6f)
            {
                depth = depth < 0f ? -1e-6f : 1e-6f;
            }

            float u = width * 0.5f + zoomPixels * (aePoint.x - aeCamera.x) / depth;
            float v = height * 0.5f + zoomPixels * (aePoint.y - aeCamera.y) / depth;
            return new Vector2(u, v);
        }

        /// <summary>
        /// 由 AE 采样出的仿射基（origin + 三个基向量）构造 Unity 的局部 TRS。
        /// AE 侧用 layer.toWorld 采样，能绕开 orientation/rotation 的欧拉次序问题。
        /// </summary>
        public static void BasisToTrs(
            Vector3 aeOrigin,
            Vector3 aeBasisX,
            Vector3 aeBasisY,
            Vector3 aeBasisZ,
            float width,
            float height,
            out Vector3 position,
            out Quaternion rotation,
            out Vector3 scale)
        {
            position = PointToUnity(aeOrigin, width, height);

            Vector3 x = DirectionToUnity(aeBasisX);
            // AE 图层局部 Y 向下，而 RectTransform 的局部 Y 向上。
            // 左乘世界轴映射之外，还需右乘一次局部 Y 映射；否则产生反射矩阵，四元数无法表示。
            Vector3 y = -DirectionToUnity(aeBasisY);
            Vector3 z = DirectionToUnity(aeBasisZ);

            scale = new Vector3(x.magnitude, y.magnitude, z.magnitude);

            Vector3 nx = x.sqrMagnitude > 1e-12f ? x.normalized : Vector3.right;
            Vector3 ny = y.sqrMagnitude > 1e-12f ? y.normalized : Vector3.up;
            Vector3 nz = z.sqrMagnitude > 1e-12f ? z.normalized : Vector3.forward;

            // Unity 的局部轴是 (right, up, forward)；用三个轴直接构造旋转矩阵。
            Matrix4x4 matrix = Matrix4x4.identity;
            matrix.SetColumn(0, nx);
            matrix.SetColumn(1, ny);
            matrix.SetColumn(2, nz);
            rotation = matrix.rotation;
        }
    }
}
