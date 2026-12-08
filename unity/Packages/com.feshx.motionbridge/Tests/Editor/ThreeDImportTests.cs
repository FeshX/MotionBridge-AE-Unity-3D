using System;
using System.IO;
using System.Text;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using FeshX.MotionBridge.Editor.Build;
using FeshX.MotionBridge.Editor.Verify;

namespace FeshX.MotionBridge.Tests
{
    /// <summary>
    /// 3D P0 的核心验证：把一个带透视旋转的平面导入成 Prefab，
    /// 取出它的四个角，在 Unity 相机里投影，再与 AE 的针孔公式独立算出的
    /// 屏幕坐标逐角比较。比较的是四个角，而不是只比中心。
    /// </summary>
    public class ThreeDImportTests
    {
        private const int CompWidth = 960;
        private const int CompHeight = 540;
        private const float Zoom = 1080f;
        private const int PanelWidth = 200;
        private const int PanelHeight = 100;
        private const int AnchorX = 32;
        private const int AnchorY = 27;
        private const float YawDegrees = 25f;

        [Test]
        public void ThreeDPlaneCornersMatchAeProjection()
        {
            string bundle = CreateBundle();

            try
            {
                ImportResult result = ImportPipeline.Run(new ImportOptions
                {
                    BundlePath = bundle,
                    OutputRoot = "Assets/GeneratedTests3D",
                    ShellRoot = "Assets/MotionBridgeTests3D",
                    CreateShell = false
                });

                Assert.IsTrue(result.Success, Describe(result));

                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(result.PrefabPath);
                Assert.IsNotNull(prefab);

                GameObject instance = UnityEngine.Object.Instantiate(prefab);
                try
                {
                    Camera camera = instance.GetComponentInChildren<Camera>();
                    Assert.IsNotNull(camera, "3D bundle 应生成相机");
                    camera.aspect = CompWidth / (float)CompHeight;

                    Assert.AreEqual(
                        ThreeDMath.ZoomToVerticalFov(Zoom, CompHeight), camera.fieldOfView, 0.01f,
                        "相机视场角应由 zoom 换算得出");

                    MotionBridgeNode node = FindNode(instance, "layer-3d");
                    Assert.IsNotNull(node, "缺少 3D 图层节点");

                    RectTransform rect = (RectTransform)node.transform;

                    Vector3 aeCamera = new Vector3(CompWidth * 0.5f, CompHeight * 0.5f, -Zoom);
                    Vector3 aeOrigin = new Vector3(CompWidth * 0.5f, CompHeight * 0.5f, 0f);

                    float yaw = YawDegrees * Mathf.Deg2Rad;
                    Vector3 aeBasisX = new Vector3(Mathf.Cos(yaw), 0f, Mathf.Sin(yaw));
                    Vector3 aeBasisY = new Vector3(0f, 1f, 0f);

                    Vector2[] corners = { new Vector2(0, 0), new Vector2(PanelWidth, 0),
                        new Vector2(0, PanelHeight), new Vector2(PanelWidth, PanelHeight) };

                    for (int i = 0; i < corners.Length; i++)
                    {
                        // origin 是锚点世界位置；图像像素相对该锚点的局部偏移。
                        Vector3 aeCorner = aeOrigin
                                           + aeBasisX * (corners[i].x - AnchorX)
                                           + aeBasisY * (corners[i].y - AnchorY);

                        Vector2 expected = ThreeDMath.ProjectAe(aeCorner, aeCamera, Zoom, CompWidth, CompHeight);

                        // Unity 侧的角点：RectTransform 局部空间里的四个角
                        Vector3 localCorner = new Vector3(
                            corners[i].x - AnchorX,
                            -(corners[i].y - AnchorY),
                            0f);
                        Vector3 worldCorner = rect.TransformPoint(localCorner);
                        Vector3 viewport = camera.WorldToViewportPoint(worldCorner);

                        float actualX = viewport.x * CompWidth;
                        float actualY = (1f - viewport.y) * CompHeight;

                        Assert.AreEqual(expected.x, actualX, 1f, "第 " + i + " 个角的 X 投影不一致");
                        Assert.AreEqual(expected.y, actualY, 1f, "第 " + i + " 个角的 Y 投影不一致");
                        Assert.Greater(viewport.z, 0f, "角点应位于相机前方");
                    }

                    AccuracyComparison accuracy = result.Accuracy;
                    Assert.IsNotNull(accuracy);
                    Assert.IsTrue(accuracy.Available, accuracy.Error);
                    Assert.AreEqual(1, accuracy.ComparedLayers);
                    Assert.AreEqual(4, accuracy.ComparedCorners);
                    Assert.LessOrEqual(accuracy.MeanPixelError, 0.5d);
                    Assert.LessOrEqual(accuracy.P99PixelError, 1d);
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(instance);
                }
            }
            finally
            {
                if (Directory.Exists(bundle))
                {
                    Directory.Delete(bundle, true);
                }
            }
        }

        [Test]
        public void WorldCameraBasisControlsImportedProjection()
        {
            string bundle = CreateBundle();
            try
            {
                string path = Path.Combine(bundle, "manifest.json");
                string json = File.ReadAllText(path, Encoding.UTF8)
                    .Replace("\"zoom\":1080}", "\"zoom\":1080,\"basisX\":[0.8,0,-0.6]," +
                        "\"basisY\":[0,1,0],\"basisZ\":[0.6,0,0.8]}")
                    .Replace("\"classic-3d-camera\"]", "\"classic-3d-camera\",\"world-camera-basis\"]");
                File.WriteAllText(path, json, new UTF8Encoding(false));
                ImportResult result = ImportPipeline.Run(new ImportOptions
                {
                    BundlePath = bundle,
                    OutputRoot = "Assets/GeneratedTests3D",
                    ShellRoot = "Assets/MotionBridgeTests3D",
                    CreateShell = false
                });
                Assert.IsTrue(result.Success, Describe(result));
                // The reference corners still describe the original camera.
                Assert.IsFalse(result.Accuracy.WithinThreshold);
                Assert.Greater(result.Accuracy.MaxPixelError, 1d);
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(result.PrefabPath);
                Assert.IsNotNull(prefab);
                GameObject instance = UnityEngine.Object.Instantiate(prefab);
                try
                {
                    Camera camera = instance.GetComponentInChildren<Camera>();
                    camera.aspect = CompWidth / (float)CompHeight;
                    Vector3 aeCamera = new Vector3(480f, 270f, -1080f);
                    Vector3 aePoint = new Vector3(700f, 100f, 80f);
                    Vector3 delta = aePoint - aeCamera;
                    Vector3 x = new Vector3(0.8f, 0f, -0.6f);
                    Vector3 y = Vector3.up;
                    Vector3 z = new Vector3(0.6f, 0f, 0.8f);
                    float depth = Vector3.Dot(delta, z);
                    float expectedX = CompWidth * 0.5f + Zoom * Vector3.Dot(delta, x) / depth;
                    float expectedY = CompHeight * 0.5f + Zoom * Vector3.Dot(delta, y) / depth;
                    Vector3 viewport = camera.WorldToViewportPoint(ThreeDMath.PointToUnity(aePoint, CompWidth, CompHeight));
                    Assert.AreEqual(expectedX, viewport.x * CompWidth, 0.5f);
                    Assert.AreEqual(expectedY, (1f - viewport.y) * CompHeight, 0.5f);
                    Assert.Greater(viewport.z, 0f);
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(instance);
                }
            }
            finally
            {
                if (Directory.Exists(bundle)) Directory.Delete(bundle, true);
            }
        }

        private static MotionBridgeNode FindNode(GameObject root, string layerId)
        {
            MotionBridgeNode[] nodes = root.GetComponentsInChildren<MotionBridgeNode>(true);
            for (int i = 0; i < nodes.Length; i++)
            {
                if (nodes[i].layerId == layerId)
                {
                    return nodes[i];
                }
            }

            return null;
        }

        private static string CreateBundle()
        {
            string directory = Path.Combine(Path.GetTempPath(), "mb-3d-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path.Combine(directory, "assets"));

            File.WriteAllBytes(Path.Combine(directory, "assets", "panel.png"), CreatePanelPng());

            float yaw = YawDegrees * Mathf.Deg2Rad;
            float bx = Mathf.Cos(yaw);
            float bz = Mathf.Sin(yaw);

            Vector3 aeCamera = new Vector3(CompWidth * 0.5f, CompHeight * 0.5f, -Zoom);
            Vector3 aeOrigin = new Vector3(CompWidth * 0.5f, CompHeight * 0.5f, 0f);
            Vector2[] screenCornerInputs = { new Vector2(0, 0), new Vector2(PanelWidth, 0),
                new Vector2(0, PanelHeight), new Vector2(PanelWidth, PanelHeight) };
            StringBuilder screenCorners = new StringBuilder("[");
            for (int i = 0; i < screenCornerInputs.Length; i++)
            {
                Vector2 local = screenCornerInputs[i];
                Vector3 point = aeOrigin + new Vector3(bx, 0f, bz) * (local.x - AnchorX) +
                                Vector3.up * (local.y - AnchorY);
                Vector2 projected = ThreeDMath.ProjectAe(point, aeCamera, Zoom, CompWidth, CompHeight);
                if (i > 0) screenCorners.Append(',');
                screenCorners.Append(projected.x.ToString("0.######", System.Globalization.CultureInfo.InvariantCulture));
                screenCorners.Append(',');
                screenCorners.Append(projected.y.ToString("0.######", System.Globalization.CultureInfo.InvariantCulture));
            }
            screenCorners.Append(']');

            string manifest = "{" +
                "\"format\":\"feshx.motionbridge\",\"version\":\"1.0\"," +
                "\"composition\":{\"id\":\"c3\",\"name\":\"ThreeDComp\"," +
                "\"width\":" + CompWidth + ",\"height\":" + CompHeight + "," +
                "\"fps\":{\"numerator\":30,\"denominator\":1}," +
                "\"rangeSeconds\":[0,1],\"handoffSeconds\":0.96}," +
                "\"camera\":{\"type\":\"single-node\"," +
                "\"position\":[" + CompWidth * 0.5f + "," + CompHeight * 0.5f + "," + (-Zoom) + "]," +
                "\"zoom\":" + Zoom + "}," +
                "\"assets\":[{\"id\":\"a1\",\"path\":\"assets/panel.png\",\"kind\":\"png\"," +
                "\"width\":" + PanelWidth + ",\"height\":" + PanelHeight + ",\"alpha\":\"straight\"}]," +
                "\"layers\":[{\"id\":\"layer-3d\",\"name\":\"Panel\",\"parentId\":null,\"orderTopFirst\":1," +
                "\"role\":\"layer\",\"assetId\":\"a1\",\"inSeconds\":0,\"outSeconds\":1," +
                "\"localImageRect\":[0,0," + PanelWidth + "," + PanelHeight + "]," +
                "\"anchor\":[" + AnchorX + "," + AnchorY + "]," +
                "\"snapshot\":{\"position\":[" + CompWidth * 0.5f + "," + CompHeight * 0.5f + "]," +
                "\"scalePercent\":[100,100],\"rotationDegrees\":0,\"opacityPercent\":100}," +
                "\"outputMode\":\"native_3d_plane\"," +
                "\"transform3d\":{\"origin\":[" + CompWidth * 0.5f + "," + CompHeight * 0.5f + ",0]," +
                "\"basisX\":[" + bx.ToString("0.######", System.Globalization.CultureInfo.InvariantCulture) + ",0," +
                bz.ToString("0.######", System.Globalization.CultureInfo.InvariantCulture) + "]," +
                "\"basisY\":[0,1,0],\"basisZ\":[" +
                (-bz).ToString("0.######", System.Globalization.CultureInfo.InvariantCulture) + ",0," +
                bx.ToString("0.######", System.Globalization.CultureInfo.InvariantCulture) + "]},\"aeScreenCorners\":" + screenCorners + "}]," +
                "\"transition\":{\"mode\":\"native\"}," +
                "\"requiredFeatures\":[\"native-3d-plane\",\"classic-3d-camera\"]}";

            File.WriteAllText(Path.Combine(directory, "manifest.json"), manifest, new UTF8Encoding(false));
            return directory;
        }

        private static byte[] CreatePanelPng()
        {
            Texture2D texture = new Texture2D(PanelWidth, PanelHeight, TextureFormat.RGBA32, false);
            Color32[] pixels = new Color32[PanelWidth * PanelHeight];
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = new Color32(90, 150, 240, 255);
            }

            texture.SetPixels32(pixels);
            texture.Apply();
            try
            {
                return texture.EncodeToPNG();
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(texture);
            }
        }

        private static string Describe(ImportResult result)
        {
            StringBuilder builder = new StringBuilder();
            for (int i = 0; i < result.Diagnostics.Count; i++)
            {
                builder.AppendLine(result.Diagnostics[i].ToString());
            }

            return builder.ToString();
        }
    }
}
