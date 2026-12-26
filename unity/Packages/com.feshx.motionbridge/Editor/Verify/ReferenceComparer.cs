using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FeshX.MotionBridge.Editor.Verify
{
    public sealed class CompareThresholds
    {
        /// <summary>全部通道的平均绝对误差上限（0..255）。</summary>
        public double MeanChannelError = 2.0;

        /// <summary>像素级最大通道误差的 99 分位上限（0..255）。</summary>
        public double P99ChannelError = 8.0;

        public static CompareThresholds CreateDefault()
        {
            return new CompareThresholds();
        }
    }

    public sealed class CompareResult
    {
        public bool Rendered;
        public string Error;
        public int Width;
        public int Height;
        public double MeanChannelError;
        public double P99ChannelError;
        public double MaxChannelError;
        public double PixelMismatchRatio;
        public bool WithinThreshold;
    }

    /// <summary>
    /// 把生成的 Prefab 渲染成图像，与 bundle 里的 AE 交接参考帧比对。
    /// 纯 CPU 读取像素，不写文件；批处理环境没有图形设备时返回 Rendered=false 由调用方降级。
    /// </summary>
    public static class ReferenceComparer
    {
        public static CompareResult Compare(
            GameObject prefab,
            string referencePath,
            int width,
            int height,
            CompareThresholds thresholds)
        {
            CompareResult result = new CompareResult { Width = width, Height = height };

            if (prefab == null)
            {
                result.Error = MBText.T("Prefab 为空");
                return result;
            }

            if (width <= 0 || height <= 0)
            {
                result.Error = MBText.T("合成尺寸非法");
                return result;
            }

            Texture2D actual = null;
            Texture2D reference = null;

            try
            {
                actual = Render(prefab, width, height, out string renderError);
                if (actual == null)
                {
                    result.Error = renderError;
                    return result;
                }

                reference = LoadPng(referencePath);
                if (reference == null)
                {
                    result.Error = MBText.T("无法解码参考帧");
                    return result;
                }

                if (reference.width != width || reference.height != height)
                {
                    result.Error = string.Format(MBText.T("参考帧尺寸 {0}x{1} 与合成 {2}x{3} 不一致"),
                        reference.width, reference.height, width, height);
                    return result;
                }

                CompareResult textureResult = CompareTextures(actual, reference, thresholds);
                textureResult.Width = width;
                textureResult.Height = height;
                return textureResult;
            }
            catch (Exception exception)
            {
                result.Error = exception.Message;
                return result;
            }
            finally
            {
                if (actual != null)
                {
                    UnityEngine.Object.DestroyImmediate(actual);
                }

                if (reference != null)
                {
                    UnityEngine.Object.DestroyImmediate(reference);
                }
            }
        }

        private static Texture2D Render(GameObject prefab, int width, int height, out string error)
        {
            error = null;

            GameObject instance = null;
            Scene previewScene = default;
            try
            {
                instance = UnityEngine.Object.Instantiate(prefab);
                Canvas canvas = instance.GetComponent<Canvas>();
                if (canvas == null)
                {
                    error = MBText.T("Prefab 根节点没有 Canvas");
                    return null;
                }

                if (canvas.renderMode == RenderMode.WorldSpace)
                {
                    if (canvas.worldCamera == null)
                    {
                        error = MBText.T("3D Canvas 缺少透视相机，无法比对");
                        return null;
                    }
                    previewScene = EditorSceneManager.NewPreviewScene();
                    SceneManager.MoveGameObjectToScene(instance, previewScene);
                    canvas.worldCamera.overrideSceneCullingMask = EditorSceneManager.GetSceneCullingMask(previewScene);
                }

                Texture2D capture = SceneCapture.Render(instance, width, height);
                if (capture == null) error = MBText.T("参考帧捕获失败");
                return capture;
            }
            finally
            {
                if (instance != null)
                {
                    UnityEngine.Object.DestroyImmediate(instance);
                }
                if (previewScene.IsValid()) EditorSceneManager.ClosePreviewScene(previewScene);
            }
        }

        private static Texture2D LoadPng(string path)
        {
            if (string.IsNullOrEmpty(path) || !File.Exists(path))
            {
                return null;
            }

            byte[] bytes = File.ReadAllBytes(path);
            Texture2D texture = new Texture2D(2, 2, TextureFormat.RGBA32, false, false);
            if (!texture.LoadImage(bytes))
            {
                UnityEngine.Object.DestroyImmediate(texture);
                return null;
            }

            return texture;
        }

        /// <summary>对两张同尺寸贴图求误差指标并判定是否在阈值内（纯 CPU，可单测）。</summary>
        public static CompareResult CompareTextures(Texture2D actual, Texture2D reference, CompareThresholds thresholds)
        {
            CompareResult result = new CompareResult
            {
                Width = reference != null ? reference.width : 0,
                Height = reference != null ? reference.height : 0
            };

            if (actual == null || reference == null)
            {
                result.Error = MBText.T("贴图为空");
                return result;
            }

            if (actual.width != reference.width || actual.height != reference.height)
            {
                result.Error = string.Format(MBText.T("尺寸不一致：{0}x{1} vs {2}x{3}"),
                    actual.width, actual.height, reference.width, reference.height);
                return result;
            }

            ComputeMetrics(actual, reference, thresholds, result);
            result.Rendered = true;
            result.WithinThreshold =
                result.MeanChannelError <= thresholds.MeanChannelError &&
                result.P99ChannelError <= thresholds.P99ChannelError;
            return result;
        }

        private static void ComputeMetrics(Texture2D actual, Texture2D reference, CompareThresholds thresholds,
            CompareResult result)
        {
            Color32[] a = actual.GetPixels32();
            Color32[] b = reference.GetPixels32();
            int count = Math.Min(a.Length, b.Length);

            byte[] pixelError = new byte[count];
            double sum = 0d;
            int max = 0;
            int mismatched = 0;
            int mismatchThreshold = (int)Math.Round(thresholds.P99ChannelError);

            for (int i = 0; i < count; i++)
            {
                int dr = Math.Abs(a[i].r - b[i].r);
                int dg = Math.Abs(a[i].g - b[i].g);
                int db = Math.Abs(a[i].b - b[i].b);
                int da = Math.Abs(a[i].a - b[i].a);

                int pixelMax = Math.Max(Math.Max(dr, dg), Math.Max(db, da));
                pixelError[i] = (byte)Math.Min(pixelMax, 255);

                sum += dr + dg + db + da;
                if (pixelMax > max)
                {
                    max = pixelMax;
                }

                if (pixelMax > mismatchThreshold)
                {
                    mismatched++;
                }
            }

            Array.Sort(pixelError);
            int p99Index = Math.Min(count - 1, (int)Math.Floor(0.99 * count));

            result.MeanChannelError = count > 0 ? sum / (count * 4d) : 0d;
            result.P99ChannelError = count > 0 ? pixelError[p99Index] : 0d;
            result.MaxChannelError = max;
            result.PixelMismatchRatio = count > 0 ? mismatched / (double)count : 0d;
        }
    }
}
