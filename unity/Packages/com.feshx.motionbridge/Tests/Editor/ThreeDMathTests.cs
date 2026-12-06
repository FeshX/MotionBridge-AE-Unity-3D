using NUnit.Framework;
using UnityEngine;
using FeshX.MotionBridge.Editor.Build;

namespace FeshX.MotionBridge.Tests
{
    /// <summary>
    /// 3D 坐标与投影的数值对照：
    /// 用 AE 的针孔公式独立算一遍，再和 Unity 相机的 WorldToViewportPoint 比较。
    /// 这一层不涉及 AE 实拍，只证明"给定同一组参数，两边投影一致"。
    /// </summary>
    public class ThreeDMathTests
    {
        private const float Width = 1920f;
        private const float Height = 1080f;
        private const float Zoom = 1600f;

        [Test]
        public void CenterPointMapsToCompCenter()
        {
            Vector3 aeCamera = new Vector3(Width * 0.5f, Height * 0.5f, -Zoom);
            Vector2 projected = ThreeDMath.ProjectAe(new Vector3(Width * 0.5f, Height * 0.5f, 0f), aeCamera, Zoom, Width, Height);

            Assert.AreEqual(Width * 0.5f, projected.x, 0.01f);
            Assert.AreEqual(Height * 0.5f, projected.y, 0.01f);
        }

        [Test]
        public void PointAtZoomDistanceProjectsOneToOne()
        {
            // 相机前方 zoom 距离处的平面，1 个单位 = 1 像素。
            Vector3 aeCamera = new Vector3(Width * 0.5f, Height * 0.5f, -Zoom);
            Vector3 point = new Vector3(Width * 0.5f + 123f, Height * 0.5f - 45f, 0f);

            Vector2 projected = ThreeDMath.ProjectAe(point, aeCamera, Zoom, Width, Height);

            Assert.AreEqual(Width * 0.5f + 123f, projected.x, 0.01f);
            Assert.AreEqual(Height * 0.5f - 45f, projected.y, 0.01f);
        }

        [Test]
        public void DoublingDepthHalvesTheOffset()
        {
            Vector3 aeCamera = new Vector3(Width * 0.5f, Height * 0.5f, -Zoom);
            Vector3 near = new Vector3(Width * 0.5f + 100f, Height * 0.5f, 0f);
            Vector3 far = new Vector3(Width * 0.5f + 100f, Height * 0.5f, Zoom);

            Vector2 nearProjected = ThreeDMath.ProjectAe(near, aeCamera, Zoom, Width, Height);
            Vector2 farProjected = ThreeDMath.ProjectAe(far, aeCamera, Zoom, Width, Height);

            float nearOffset = nearProjected.x - Width * 0.5f;
            float farOffset = farProjected.x - Width * 0.5f;

            Assert.AreEqual(nearOffset * 0.5f, farOffset, 0.01f, "深度翻倍时屏幕偏移应减半");
        }

        [Test]
        public void UnityCameraMatchesAeProjection()
        {
            Vector3 aeCamera = new Vector3(Width * 0.5f, Height * 0.5f, -Zoom);

            GameObject cameraObject = new GameObject("ThreeDMathTestCamera");
            try
            {
                Camera camera = cameraObject.AddComponent<Camera>();
                camera.orthographic = false;
                camera.fieldOfView = ThreeDMath.ZoomToVerticalFov(Zoom, Height);
                camera.aspect = Width / Height;
                camera.nearClipPlane = 1f;
                camera.farClipPlane = 10000f;
                camera.transform.position = ThreeDMath.PointToUnity(aeCamera, Width, Height);
                camera.transform.rotation = Quaternion.identity; // AE 相机默认朝 +Z，Unity 相机局部 +Z 也是前方

                Vector3[] aePoints =
                {
                    new Vector3(Width * 0.5f, Height * 0.5f, 0f),
                    new Vector3(Width * 0.5f + 300f, Height * 0.5f - 200f, 0f),
                    new Vector3(Width * 0.5f + 300f, Height * 0.5f - 200f, 400f),
                    new Vector3(Width * 0.5f - 640f, Height * 0.5f + 360f, -300f)
                };

                for (int i = 0; i < aePoints.Length; i++)
                {
                    Vector3 unityPoint = ThreeDMath.PointToUnity(aePoints[i], Width, Height);
                    Vector3 viewport = camera.WorldToViewportPoint(unityPoint);

                    Vector2 expected = ThreeDMath.ProjectAe(aePoints[i], aeCamera, Zoom, Width, Height);
                    float actualX = viewport.x * Width;
                    float actualY = (1f - viewport.y) * Height;

                    Assert.AreEqual(expected.x, actualX, 0.5f, "第 " + i + " 个点的 X 投影不一致");
                    Assert.AreEqual(expected.y, actualY, 0.5f, "第 " + i + " 个点的 Y 投影不一致");
                }
            }
            finally
            {
                Object.DestroyImmediate(cameraObject);
            }
        }

        [Test]
        public void BasisConversionRecoversRotationAndScale()
        {
            // 让一层绕 Y 轴转 30°、绕 X 轴转 15°，各轴缩放 2 / 1.5 / 1。
            Quaternion rotation = Quaternion.Euler(15f, 30f, 0f);
            Vector3 scale = new Vector3(2f, 1.5f, 1f);

            Vector3 basisX = rotation * new Vector3(scale.x, 0f, 0f);
            Vector3 basisY = rotation * new Vector3(0f, scale.y, 0f);
            Vector3 basisZ = rotation * new Vector3(0f, 0f, scale.z);

            // Unity 侧先转回 AE 空间的表示（Y 取反），再交给 BasisToTrs。
            Vector3 aeOrigin = new Vector3(Width * 0.5f + 50f, Height * 0.5f - 20f, 100f);
            Vector3 aeBasisX = Mirror(basisX);
            Vector3 aeBasisY = -Mirror(basisY); // AE 图层局部 Y 向下
            Vector3 aeBasisZ = Mirror(basisZ);

            Vector3 position;
            Quaternion recoveredRotation;
            Vector3 recoveredScale;
            ThreeDMath.BasisToTrs(aeOrigin, aeBasisX, aeBasisY, aeBasisZ, Width, Height,
                out position, out recoveredRotation, out recoveredScale);

            Assert.AreEqual(50f, position.x, 0.01f);
            Assert.AreEqual(20f, position.y, 0.01f);
            Assert.AreEqual(100f, position.z, 0.01f);

            Assert.AreEqual(scale.x, recoveredScale.x, 0.001f);
            Assert.AreEqual(scale.y, recoveredScale.y, 0.001f);
            Assert.AreEqual(scale.z, recoveredScale.z, 0.001f);

            float angle = Quaternion.Angle(rotation, recoveredRotation);
            Assert.Less(angle, 0.1f, "旋转恢复误差过大：" + angle);
        }

        [Test]
        public void AeIdentityBasisMapsToUnityIdentity()
        {
            Vector3 position, scale;
            Quaternion rotation;
            ThreeDMath.BasisToTrs(new Vector3(960, 540, 0), Vector3.right, Vector3.up,
                Vector3.forward, Width, Height, out position, out rotation, out scale);
            Assert.Less(Quaternion.Angle(Quaternion.identity, rotation), 0.01f);
            Assert.Less(Vector3.Distance(Vector3.one, scale), 0.001f);
        }

        /// <summary>把 Unity 方向转换到 AE 方向（Y 取反的逆变换）。</summary>
        private static Vector3 Mirror(Vector3 unityDirection)
        {
            return new Vector3(unityDirection.x, -unityDirection.y, unityDirection.z);
        }
    }
}
