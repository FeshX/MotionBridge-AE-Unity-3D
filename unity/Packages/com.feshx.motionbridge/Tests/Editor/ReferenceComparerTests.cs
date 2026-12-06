using System;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;
using FeshX.MotionBridge.Editor.Verify;

namespace FeshX.MotionBridge.Tests
{
    /// <summary>阈值判定的纯 CPU 逻辑；真正的渲染比对在导入测试里端到端验证。</summary>
    public class ReferenceComparerTests
    {
        [Test]
        public void WorldSpaceCanvasDoesNotReportAFalseReferenceMatch()
        {
            GameObject root = new GameObject("3D", typeof(RectTransform), typeof(Canvas));
            try
            {
                root.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
                CompareResult result = ReferenceComparer.Compare(root, "unused.png", 64, 64, CompareThresholds.CreateDefault());
                Assert.IsFalse(result.Rendered);
                StringAssert.Contains("3D", result.Error);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void WorldSpaceCaptureUsesPerspectiveCameraAndRendersUi()
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) Assert.Ignore("需要图形设备");
            string reference = Path.Combine(Path.GetTempPath(), "mb-3d-reference-" + Guid.NewGuid().ToString("N") + ".png");
            GameObject root = new GameObject("3D", typeof(RectTransform), typeof(Canvas));
            Texture2D empty = new Texture2D(64, 64, TextureFormat.RGBA32, false);
            try
            {
                empty.SetPixels(new Color[64 * 64]);
                empty.Apply();
                File.WriteAllBytes(reference, empty.EncodeToPNG());
                Canvas canvas = root.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.WorldSpace;
                ((RectTransform)root.transform).sizeDelta = new Vector2(2, 2);
                GameObject cameraObject = new GameObject("camera", typeof(Camera));
                cameraObject.transform.SetParent(root.transform, false);
                cameraObject.transform.localPosition = new Vector3(0, 0, -5);
                Camera camera = cameraObject.GetComponent<Camera>();
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = Color.clear;
                camera.fieldOfView = 60;
                canvas.worldCamera = camera;
                GameObject panel = new GameObject("panel", typeof(RectTransform), typeof(Image));
                panel.transform.SetParent(root.transform, false);
                ((RectTransform)panel.transform).sizeDelta = Vector2.one;
                panel.GetComponent<Image>().color = Color.red;
                CompareResult result = ReferenceComparer.Compare(root, reference, 64, 64, CompareThresholds.CreateDefault());
                Assert.IsTrue(result.Rendered, result.Error);
                Assert.Greater(result.MeanChannelError, 1d, "画面应包含红色 UI，而不是空透明图");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
                UnityEngine.Object.DestroyImmediate(empty);
                if (File.Exists(reference)) File.Delete(reference);
            }
        }

        [Test]
        public void IdenticalTexturesPass()
        {
            Texture2D a = Make(32, 32, (x, y) => new Color32(100, 120, 140, 255));
            Texture2D b = Make(32, 32, (x, y) => new Color32(100, 120, 140, 255));

            try
            {
                CompareResult result = ReferenceComparer.CompareTextures(a, b, CompareThresholds.CreateDefault());

                Assert.IsTrue(result.Rendered);
                Assert.AreEqual(0d, result.MeanChannelError, 1e-6);
                Assert.AreEqual(0d, result.P99ChannelError, 1e-6);
                Assert.IsTrue(result.WithinThreshold);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(a);
                UnityEngine.Object.DestroyImmediate(b);
            }
        }

        [Test]
        public void SmallUniformDifferenceStaysWithinThreshold()
        {
            Texture2D a = Make(32, 32, (x, y) => new Color32(100, 100, 100, 255));
            Texture2D b = Make(32, 32, (x, y) => new Color32(101, 101, 101, 255));

            try
            {
                CompareResult result = ReferenceComparer.CompareTextures(a, b, CompareThresholds.CreateDefault());

                // 均值按 RGBA 四个通道平均：RGB 各差 1、alpha 相同 → (1+1+1+0)/4 = 0.75。
                Assert.AreEqual(0.75d, result.MeanChannelError, 1e-6);
                Assert.AreEqual(1d, result.P99ChannelError, 1e-6);
                Assert.IsTrue(result.WithinThreshold);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(a);
                UnityEngine.Object.DestroyImmediate(b);
            }
        }

        [Test]
        public void LocalizedLargeDifferenceFails()
        {
            // 100x100 中 20x20（4%）偏色 100，超过 1% 尾部，99 分位应被拉高。
            Texture2D a = Make(100, 100, (x, y) =>
                x < 20 && y < 20 ? new Color32(200, 200, 200, 255) : new Color32(100, 100, 100, 255));
            Texture2D b = Make(100, 100, (x, y) => new Color32(100, 100, 100, 255));

            try
            {
                CompareResult result = ReferenceComparer.CompareTextures(a, b, CompareThresholds.CreateDefault());

                Assert.Greater(result.P99ChannelError, 8d, "4% 的像素偏 100 应把 99 分位拉高");
                Assert.Greater(result.MeanChannelError, 2d);
                Assert.IsFalse(result.WithinThreshold);
                Assert.AreEqual(0.04d, result.PixelMismatchRatio, 1e-6);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(a);
                UnityEngine.Object.DestroyImmediate(b);
            }
        }

        [Test]
        public void DimensionMismatchIsReported()
        {
            Texture2D a = Make(16, 16, (x, y) => new Color32(0, 0, 0, 255));
            Texture2D b = Make(8, 8, (x, y) => new Color32(0, 0, 0, 255));

            try
            {
                CompareResult result = ReferenceComparer.CompareTextures(a, b, CompareThresholds.CreateDefault());

                Assert.IsFalse(result.Rendered);
                Assert.IsNotNull(result.Error);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(a);
                UnityEngine.Object.DestroyImmediate(b);
            }
        }

        private static Texture2D Make(int width, int height, Func<int, int, Color32> pixel)
        {
            Texture2D texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
            Color32[] colors = new Color32[width * height];
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    colors[y * width + x] = pixel(x, y);
                }
            }

            texture.SetPixels32(colors);
            texture.Apply();
            return texture;
        }
    }
}
