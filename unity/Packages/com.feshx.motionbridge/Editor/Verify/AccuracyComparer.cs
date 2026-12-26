using System;
using System.Collections.Generic;
using UnityEngine;
using FeshX.MotionBridge;
using FeshX.MotionBridge.Editor.Bundle;

namespace FeshX.MotionBridge.Editor.Verify
{
    /// <summary>几何角点校验的研发目标。它们是基准线，不代表所有 AE 效果都能达到的承诺。</summary>
    public sealed class AccuracyThresholds
    {
        public double MeanCornerErrorPixels = 0.5d;
        public double P99CornerErrorPixels = 1.0d;

        public static AccuracyThresholds CreateDefault()
        {
            return new AccuracyThresholds();
        }
    }

    public sealed class LayerAccuracyResult
    {
        public string LayerId;
        public string LayerName;
        public int ComparedCorners;
        public double MeanPixelError;
        public double RmsPixelError;
        public double MaxPixelError;
        public double[] CornerErrors;
        public string Error;
    }

    public sealed class AccuracyComparison
    {
        public bool Available;
        public string Error;
        public int ComparedLayers;
        public int ComparedCorners;
        public double MeanPixelError;
        public double RmsPixelError;
        public double P99PixelError;
        public double MaxPixelError;
        public bool WithinThreshold;
        public readonly List<LayerAccuracyResult> Layers = new List<LayerAccuracyResult>();
    }

    /// <summary>
    /// 用 AE 导出的 toComp() 四角真值，校验 Unity Prefab 中每个 3D 平面的屏幕投影。
    /// 计算使用像素坐标，AE 和 Unity 的左上角原点约定在这里统一。
    /// </summary>
    public static class AccuracyComparer
    {
        public static AccuracyComparison Compare(
            GameObject prefab,
            BundleManifest manifest,
            AccuracyThresholds thresholds)
        {
            AccuracyComparison result = new AccuracyComparison();
            if (prefab == null || manifest == null || manifest.Composition == null)
            {
                result.Error = MBText.T("Prefab 或 bundle 为空");
                return result;
            }

            if (thresholds == null)
            {
                thresholds = AccuracyThresholds.CreateDefault();
            }

            List<LayerDef> expectedLayers = new List<LayerDef>();
            for (int i = 0; i < manifest.Layers.Count; i++)
            {
                LayerDef layer = manifest.Layers[i];
                if (layer.AeScreenCorners != null)
                {
                    expectedLayers.Add(layer);
                }
            }

            if (expectedLayers.Count == 0)
            {
                result.Error = MBText.T("bundle 没有 AE 屏幕角点真值");
                return result;
            }

            if (manifest.Camera == null)
            {
                result.Error = MBText.T("角点真值需要透视相机");
                return result;
            }

            GameObject instance = UnityEngine.Object.Instantiate(prefab);
            List<double> errors = new List<double>();
            try
            {
                Camera camera = instance.GetComponentInChildren<Camera>(true);
                if (camera == null)
                {
                    result.Error = MBText.T("Prefab 没有可用相机");
                    return result;
                }

                camera.aspect = (float)manifest.Composition.Width /
                                (float)manifest.Composition.Height;

                MotionBridgeNode[] nodes = instance.GetComponentsInChildren<MotionBridgeNode>(true);
                for (int i = 0; i < expectedLayers.Count; i++)
                {
                    LayerDef layer = expectedLayers[i];
                    LayerAccuracyResult layerResult = CompareLayer(layer, nodes, camera,
                        (float)manifest.Composition.Width, (float)manifest.Composition.Height);
                    result.Layers.Add(layerResult);

                    if (layerResult.ComparedCorners == 0)
                    {
                        continue;
                    }

                    result.ComparedLayers++;
                    result.ComparedCorners += layerResult.ComparedCorners;
                    for (int c = 0; c < layerResult.CornerErrors.Length; c++)
                    {
                        if (layerResult.CornerErrors[c] >= 0d)
                        {
                            errors.Add(layerResult.CornerErrors[c]);
                        }
                    }
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(instance);
            }

            if (errors.Count == 0)
            {
                result.Error = MBText.T("没有成功比较的角点");
                return result;
            }

            errors.Sort();
            double sum = 0d;
            double squared = 0d;
            for (int i = 0; i < errors.Count; i++)
            {
                sum += errors[i];
                squared += errors[i] * errors[i];
            }

            result.Available = true;
            result.MeanPixelError = sum / errors.Count;
            result.RmsPixelError = Math.Sqrt(squared / errors.Count);
            result.P99PixelError = Percentile(errors, 0.99d);
            result.MaxPixelError = errors[errors.Count - 1];
            result.WithinThreshold = errors.Count == expectedLayers.Count * 4 && result.MeanPixelError <= thresholds.MeanCornerErrorPixels &&
                                     result.P99PixelError <= thresholds.P99CornerErrorPixels;
            return result;
        }

        private static LayerAccuracyResult CompareLayer(
            LayerDef layer,
            MotionBridgeNode[] nodes,
            Camera camera,
            float width,
            float height)
        {
            LayerAccuracyResult result = new LayerAccuracyResult
            {
                LayerId = layer.Id,
                LayerName = layer.Name,
                CornerErrors = new double[4]
            };
            for (int i = 0; i < result.CornerErrors.Length; i++)
            {
                result.CornerErrors[i] = -1d;
            }

            MotionBridgeNode node = FindNode(nodes, layer.Id);
            if (node == null || !(node.transform is RectTransform))
            {
                result.Error = MBText.T("找不到 Unity 图层节点");
                return result;
            }

            RectTransform rect = (RectTransform)node.transform;
            if (layer.LocalImageRect == null || layer.LocalImageRect.Length != 4 ||
                layer.Anchor == null || layer.Anchor.Length != 2 ||
                layer.AeScreenCorners == null || layer.AeScreenCorners.Length != 8)
            {
                result.Error = MBText.T("角点真值或图层矩形字段不完整");
                return result;
            }

            var worldCorners = new Vector3[4];
            rect.GetWorldCorners(worldCorners);
            int[] cornerOrder = { 1, 2, 0, 3 };
            double sum = 0d;
            double squared = 0d;
            double max = 0d;

            for (int i = 0; i < 4; i++)
            {
                Vector3 viewport = camera.WorldToViewportPoint(worldCorners[cornerOrder[i]]);
                if (!(viewport.z >= camera.nearClipPlane && viewport.z <= camera.farClipPlane))
                {
                    result.Error = MBText.T("图层角点超出相机裁剪范围");
                    continue;
                }

                Vector2 actual = new Vector2(viewport.x * width, (1f - viewport.y) * height);
                Vector2 expected = new Vector2(
                    (float)layer.AeScreenCorners[i * 2],
                    (float)layer.AeScreenCorners[i * 2 + 1]);
                double error = Vector2.Distance(actual, expected);
                result.CornerErrors[i] = error;
                result.ComparedCorners++;
                sum += error;
                squared += error * error;
                if (error > max)
                {
                    max = error;
                }
            }

            if (result.ComparedCorners > 0)
            {
                result.MeanPixelError = sum / result.ComparedCorners;
                result.RmsPixelError = Math.Sqrt(squared / result.ComparedCorners);
                result.MaxPixelError = max;
            }

            return result;
        }

        private static MotionBridgeNode FindNode(MotionBridgeNode[] nodes, string layerId)
        {
            for (int i = 0; i < nodes.Length; i++)
            {
                if (nodes[i].layerId == layerId)
                {
                    return nodes[i];
                }
            }

            return null;
        }

        private static double Percentile(List<double> sorted, double fraction)
        {
            if (sorted.Count == 0)
            {
                return 0d;
            }

            // Nearest-rank keeps a small four-corner sample conservative. A
            // single bad corner must remain visible in the P99 metric.
            int index = (int)Math.Ceiling(sorted.Count * fraction) - 1;
            return sorted[Math.Max(0, Math.Min(sorted.Count - 1, index))];
        }
    }
}
