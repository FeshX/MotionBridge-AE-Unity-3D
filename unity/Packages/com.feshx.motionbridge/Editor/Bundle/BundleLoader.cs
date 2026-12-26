using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using FeshX.MotionBridge.Editor.Json;

namespace FeshX.MotionBridge.Editor.Bundle
{
    /// <summary>
    /// 读取并校验 bundle。任何一处不合法都不进入生成阶段：
    /// 宁可报错让设计师改工程，也不静默近似。
    /// </summary>
    public static class BundleLoader
    {
        public const string FormatName = "feshx.motionbridge";
        public const int SupportedMajor = 1;
        internal const string BlackPremultipliedAlpha = "premultiplied-black";

        private const double Tolerance = 1e-3;

        private static readonly string[] SupportedTrackProperties = { "position", "scale", "rotation", "opacity" };
        private static readonly string[] SupportedInterpolations = { "linear", "hold", "sampled_linear", "sampled_hold" };

        private static readonly string[] SupportedFeatures =
        {
            "ui-image", "canvas-group", "button",
            "position-track", "scale-track", "rotation-track", "opacity-track",
            "native-animation", "baked-sequence", "partial-baked-sequence", "handoff-reference",
            "native-3d-plane", "classic-3d-camera", "world-camera-basis", "handoff-overlay", "premultiplied-black-png", "layered-handoff"
        };

        /// <summary>整段序列在播放时必须常驻内存，这里按未压缩 RGBA 估算并设硬上限。</summary>
        private const long SequenceErrorBytes = 512L * 1024L * 1024L;
        private const long SequenceWarnBytes = 256L * 1024L * 1024L;

        public static BundleManifest Load(string bundleDirectory, DiagnosticBag diagnostics)
        {
            if (diagnostics == null)
            {
                throw new ArgumentNullException("diagnostics");
            }

            if (string.IsNullOrEmpty(bundleDirectory))
            {
                diagnostics.Error(DiagnosticCodes.MissingAsset, string.Empty, MBText.T("未指定 bundle 目录"));
                return null;
            }

            string rootDirectory;
            try
            {
                rootDirectory = Path.GetFullPath(bundleDirectory);
            }
            catch (Exception exception)
            {
                diagnostics.Error(DiagnosticCodes.MissingAsset, string.Empty, MBText.T("bundle 路径非法：") + exception.Message);
                return null;
            }

            if (!Directory.Exists(rootDirectory))
            {
                diagnostics.Error(DiagnosticCodes.MissingAsset, string.Empty, MBText.T("bundle 目录不存在：") + rootDirectory);
                return null;
            }

            string manifestPath = Path.Combine(rootDirectory, "manifest.json");
            if (!File.Exists(manifestPath))
            {
                diagnostics.Error(DiagnosticCodes.MissingAsset, string.Empty, MBText.T("bundle 根目录缺少 manifest.json"));
                return null;
            }

            string text;
            try
            {
                using (StreamReader reader = new StreamReader(manifestPath, new UTF8Encoding(false, true), true))
                {
                    text = reader.ReadToEnd();
                }
            }
            catch (Exception exception)
            {
                diagnostics.Error(DiagnosticCodes.BadJson, string.Empty, MBText.T("读取 manifest.json 失败：") + exception.Message);
                return null;
            }

            text = text.TrimStart('﻿');

            JsonValue root;
            try
            {
                root = JsonParser.Parse(text);
            }
            catch (JsonParseException exception)
            {
                diagnostics.Error(DiagnosticCodes.BadJson, string.Empty, exception.Message);
                return null;
            }

            if (!root.IsObject)
            {
                diagnostics.Error(DiagnosticCodes.BadJson, "$", MBText.T("manifest 根节点必须是对象"));
                return null;
            }

            BundleManifest manifest = new BundleManifest
            {
                RootDirectory = rootDirectory,
                ManifestPath = manifestPath
            };

            string format;
            if (!TryGetString(root, "format", "$", diagnostics, true, out format))
            {
                return null;
            }

            if (format != FormatName)
            {
                diagnostics.Error(DiagnosticCodes.BadFormat, "$.format",
                    MBText.T("未知的格式标识 \"") + format + MBText.T("\"，期望 \"") + FormatName + "\"");
                return null;
            }

            manifest.Format = format;

            if (!ReadVersion(root, manifest, diagnostics))
            {
                return null;
            }

            TryGetString(root, "sourceProjectId", "$", diagnostics, false, out manifest.SourceProjectId);

            string sampling;
            if (TryGetString(root, "samplingInterpolation", "$", diagnostics, false, out sampling))
            {
                if (sampling != "linear" && sampling != "hold")
                {
                    diagnostics.Error(DiagnosticCodes.WrongType, "$.samplingInterpolation",
                        MBText.T("采样插值只允许 \"linear\" 或 \"hold\"，实际为 \"") + sampling + "\"");
                }
                else
                {
                    manifest.SamplingInterpolation = sampling;
                }
            }

            JsonValue compositionNode;
            if (!TryGetObject(root, "composition", "$", diagnostics, true, out compositionNode))
            {
                return null;
            }

            manifest.Composition = ReadComposition(compositionNode, diagnostics);
            if (manifest.Composition == null)
            {
                return null;
            }

            ReadAssets(root, manifest, diagnostics);
            ReadLayers(root, manifest, diagnostics);
            ReadTransition(root, manifest, diagnostics);
            ReadRequiredFeatures(root, manifest, diagnostics);
            ReadReference(root, manifest, diagnostics);
            ReadCamera(root, manifest, diagnostics);
            TryGetString(root, "handoffPlateAssetId", "$", diagnostics, false, out manifest.HandoffPlateAssetId);

            CrossValidate(manifest, diagnostics);

            return manifest;
        }

        private static bool ReadVersion(JsonValue root, BundleManifest manifest, DiagnosticBag diagnostics)
        {
            string version;
            if (!TryGetString(root, "version", "$", diagnostics, true, out version))
            {
                return false;
            }

            manifest.VersionText = version;

            string[] parts = version.Split('.');
            int major;
            int minor;
            if (parts.Length != 2 ||
                !int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out major) ||
                !int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out minor) ||
                major < 0 || minor < 0)
            {
                diagnostics.Error(DiagnosticCodes.WrongType, "$.version",
                    MBText.T("版本必须形如 \"major.minor\"，实际为 \"") + version + "\"");
                return false;
            }

            manifest.VersionMajor = major;
            manifest.VersionMinor = minor;

            if (major != SupportedMajor)
            {
                diagnostics.Error(DiagnosticCodes.UnsupportedMajor, "$.version",
                    MBText.T("不支持的主版本 ") + major + MBText.T("，当前实现只支持 ") + SupportedMajor + ".*");
                return false;
            }

            if (minor > 0)
            {
                diagnostics.Warn(DiagnosticCodes.NewerMinor, "$.version",
                    MBText.T("bundle 的次版本 ") + minor + MBText.T(" 高于当前实现的 0；未知的可选字段会被忽略，未知的必需能力会导致导入失败"));
            }

            return true;
        }

        private static CompositionDef ReadComposition(JsonValue node, DiagnosticBag diagnostics)
        {
            CompositionDef composition = new CompositionDef();
            string path = node.Path;

            if (!TryGetString(node, "id", path, diagnostics, true, out composition.Id))
            {
                return null;
            }

            if (!TryGetString(node, "name", path, diagnostics, false, out composition.Name) || string.IsNullOrEmpty(composition.Name))
            {
                composition.Name = composition.Id;
            }

            composition.Width = ReadRequiredNumber(node, "width", path, diagnostics);
            composition.Height = ReadRequiredNumber(node, "height", path, diagnostics);

            JsonValue fpsNode;
            if (TryGetObject(node, "fps", path, diagnostics, true, out fpsNode))
            {
                composition.FpsNumerator = (int)ReadRequiredNumber(fpsNode, "numerator", fpsNode.Path, diagnostics);
                composition.FpsDenominator = (int)ReadRequiredNumber(fpsNode, "denominator", fpsNode.Path, diagnostics);

                if (composition.FpsNumerator <= 0 || composition.FpsDenominator <= 0)
                {
                    diagnostics.Error(DiagnosticCodes.BadNumber, fpsNode.Path, MBText.T("帧率的分子与分母都必须大于 0"));
                }
            }

            TryGetNumber(node, "displayStartSeconds", path, diagnostics, 0d, out composition.DisplayStartSeconds);

            double[] range;
            if (TryGetNumberArray(node, "rangeSeconds", path, diagnostics, true, 2, out range))
            {
                composition.RangeStartSeconds = range[0];
                composition.RangeEndSeconds = range[1];

                if (!(composition.RangeStartSeconds < composition.RangeEndSeconds))
                {
                    diagnostics.Error(DiagnosticCodes.BadNumber, path + ".rangeSeconds",
                        MBText.T("导出区间必须满足 start < end"));
                }
            }

            if (!TryGetNumber(node, "handoffSeconds", path, diagnostics, 0d, out composition.HandoffSeconds))
            {
                composition.HandoffSeconds = composition.RangeEndSeconds;
            }

            if (composition.HandoffSeconds < composition.RangeStartSeconds ||
                composition.HandoffSeconds > composition.RangeEndSeconds)
            {
                diagnostics.Error(DiagnosticCodes.BadNumber, path + ".handoffSeconds",
                    MBText.T("交接时间必须落在导出区间内"));
            }

            if (composition.Width <= 0 || composition.Height <= 0)
            {
                diagnostics.Error(DiagnosticCodes.BadNumber, path, MBText.T("合成尺寸必须大于 0"));
            }

            return composition;
        }

        private static void ReadAssets(JsonValue root, BundleManifest manifest, DiagnosticBag diagnostics)
        {
            JsonValue array;
            if (!TryGetArray(root, "assets", "$", diagnostics, false, out array))
            {
                return;
            }

            HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);

            for (int i = 0; i < array.Elements.Count; i++)
            {
                JsonValue node = array.Elements[i];
                string path = node.Path;

                if (!node.IsObject)
                {
                    diagnostics.Error(DiagnosticCodes.WrongType, path, MBText.T("assets 的元素必须是对象"));
                    continue;
                }

                AssetDef asset = new AssetDef();
                if (!TryGetString(node, "id", path, diagnostics, true, out asset.Id))
                {
                    continue;
                }

                if (!seen.Add(asset.Id))
                {
                    diagnostics.Error(DiagnosticCodes.DuplicateId, path + ".id", MBText.T("重复的资源 ID \"") + asset.Id + "\"");
                    continue;
                }

                if (!TryGetString(node, "path", path, diagnostics, true, out asset.Path))
                {
                    continue;
                }

                TryGetString(node, "kind", path, diagnostics, false, out asset.Kind);
                if (string.IsNullOrEmpty(asset.Kind))
                {
                    asset.Kind = "png";
                }

                if (asset.Kind != "png")
                {
                    diagnostics.Error(DiagnosticCodes.UnsupportedFeature, path + ".kind",
                        MBText.T("本实现只支持 png 资源，实际为 \"") + asset.Kind + "\"");
                }

                asset.Width = ReadRequiredNumber(node, "width", path, diagnostics);
                asset.Height = ReadRequiredNumber(node, "height", path, diagnostics);
                asset.Alpha = ReadPngAlpha(node, diagnostics);
                TryGetString(node, "sha256", path, diagnostics, false, out asset.Sha256);

                ValidateAssetFile(asset, manifest.RootDirectory, path, diagnostics);
                manifest.Assets.Add(asset);
            }
        }

        private static string ReadPngAlpha(JsonValue node, DiagnosticBag diagnostics)
        {
            if (!TryGetString(node, "alpha", node.Path, diagnostics, false, out string alpha) ||
                string.IsNullOrEmpty(alpha))
            {
                return "straight";
            }

            if (alpha != "straight" && alpha != BlackPremultipliedAlpha)
            {
                diagnostics.Error(DiagnosticCodes.UnsupportedFeature, node.Path + ".alpha",
                    MBText.T("PNG 的 alpha 只支持 straight 或 premultiplied-black，实际为 ") + alpha);
            }

            return alpha;
        }

        private static void ValidateAssetFile(AssetDef asset, string rootDirectory, string path, DiagnosticBag diagnostics)
        {
            string normalized;
            string reason;
            if (!IsSafeRelativePath(asset.Path, out normalized, out reason))
            {
                diagnostics.Error(DiagnosticCodes.UnsafePath, path + ".path", MBText.T("资源路径非法：") + reason);
                return;
            }

            string absolute = Path.GetFullPath(Path.Combine(rootDirectory, normalized.Replace('/', Path.DirectorySeparatorChar)));
            string rootWithSeparator = rootDirectory.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            if (!absolute.StartsWith(rootWithSeparator, StringComparison.OrdinalIgnoreCase))
            {
                diagnostics.Error(DiagnosticCodes.UnsafePath, path + ".path", MBText.T("资源路径越出 bundle 根目录"));
                return;
            }

            asset.AbsolutePath = absolute;

            if (!File.Exists(absolute))
            {
                diagnostics.Error(DiagnosticCodes.MissingAsset, path + ".path", MBText.T("资源文件不存在：") + normalized);
                return;
            }

            int width;
            int height;
            int colorType;
            string error;
            if (!PngHeader.TryRead(absolute, out width, out height, out colorType, out error))
            {
                diagnostics.Error(DiagnosticCodes.AssetMismatch, path, MBText.T("无法读取 PNG：") + error);
                return;
            }

            if (Math.Abs(width - asset.Width) > Tolerance || Math.Abs(height - asset.Height) > Tolerance)
            {
                diagnostics.Error(DiagnosticCodes.AssetMismatch, path,
                    string.Format(CultureInfo.InvariantCulture,
                        MBText.T("资源声明尺寸 {0}x{1} 与 PNG 实际尺寸 {2}x{3} 不一致"),
                        asset.Width, asset.Height, width, height));
            }

            if (colorType != 6 && colorType != 4)
            {
                diagnostics.Warn(DiagnosticCodes.AssetMismatch, path,
                    MBText.T("PNG 色彩类型为 ") + colorType + MBText.T("（不含 alpha 通道），仅在不透明层上使用"));
            }

            if (!string.IsNullOrEmpty(asset.Sha256))
            {
                string actual = ComputeSha256(absolute);
                if (!string.Equals(actual, asset.Sha256, StringComparison.OrdinalIgnoreCase))
                {
                    diagnostics.Error(DiagnosticCodes.AssetMismatch, path + ".sha256",
                        MBText.T("资源哈希不匹配：声明 ") + asset.Sha256 + MBText.T("，实际 ") + actual);
                }
            }
        }

        private static void ReadLayers(JsonValue root, BundleManifest manifest, DiagnosticBag diagnostics)
        {
            JsonValue array;
            if (!TryGetArray(root, "layers", "$", diagnostics, true, out array))
            {
                return;
            }

            if (array.Elements.Count == 0)
            {
                diagnostics.Error(DiagnosticCodes.MissingField, array.Path, MBText.T("layers 不能为空"));
                return;
            }

            HashSet<string> seenIds = new HashSet<string>(StringComparer.Ordinal);
            HashSet<int> seenOrders = new HashSet<int>();

            for (int i = 0; i < array.Elements.Count; i++)
            {
                JsonValue node = array.Elements[i];
                string path = node.Path;

                if (!node.IsObject)
                {
                    diagnostics.Error(DiagnosticCodes.WrongType, path, MBText.T("layers 的元素必须是对象"));
                    continue;
                }

                LayerDef layer = new LayerDef();

                if (!TryGetString(node, "id", path, diagnostics, true, out layer.Id))
                {
                    continue;
                }

                if (!seenIds.Add(layer.Id))
                {
                    diagnostics.Error(DiagnosticCodes.DuplicateId, path + ".id", MBText.T("重复的图层 ID \"") + layer.Id + "\"");
                    continue;
                }

                if (!TryGetString(node, "name", path, diagnostics, false, out layer.Name) || string.IsNullOrEmpty(layer.Name))
                {
                    layer.Name = layer.Id;
                }

                if (TryGetString(node, "parentId", path, diagnostics, false, out layer.ParentId))
                {
                    diagnostics.Error(DiagnosticCodes.ParentUnsupported, path + ".parentId",
                        MBText.T("V1 只支持根级图层，parentId 必须为 null（实际为 \"") + layer.ParentId + "\"）");
                }

                double order;
                if (TryGetNumber(node, "orderTopFirst", path, diagnostics, 0d, out order))
                {
                    layer.OrderTopFirst = (int)Math.Round(order);
                    if (order < 1 || Math.Abs(order - layer.OrderTopFirst) > Tolerance)
                    {
                        diagnostics.Error(DiagnosticCodes.BadNumber, path + ".orderTopFirst",
                            MBText.T("层序必须是从 1 开始的整数"));
                    }
                    else if (!seenOrders.Add(layer.OrderTopFirst))
                    {
                        diagnostics.Error(DiagnosticCodes.DuplicateOrder, path + ".orderTopFirst",
                            MBText.T("层序 ") + layer.OrderTopFirst + MBText.T(" 重复"));
                    }
                }

                string role;
                if (TryGetString(node, "role", path, diagnostics, false, out role) && !string.IsNullOrEmpty(role))
                {
                    layer.Role = role;
                    if (role != "button" && role != "layer" && role != "group")
                    {
                        diagnostics.Warn(DiagnosticCodes.WrongType, path + ".role",
                            MBText.T("未知的 role \"") + role + MBText.T("\"，按普通图层处理"));
                        layer.Role = "layer";
                    }
                }

                TryGetString(node, "assetId", path, diagnostics, false, out layer.AssetId);

                AssetDef asset = null;
                if (!string.IsNullOrEmpty(layer.AssetId))
                {
                    asset = manifest.FindAsset(layer.AssetId);
                    if (asset == null)
                    {
                        diagnostics.Error(DiagnosticCodes.MissingReference, path + ".assetId",
                            MBText.T("引用的资源 \"") + layer.AssetId + MBText.T("\" 不存在"));
                    }
                }
                else if (layer.Role != "group")
                {
                    diagnostics.Error(DiagnosticCodes.MissingField, path + ".assetId",
                        MBText.T("非分组图层必须引用资源"));
                }

                layer.InSeconds = manifest.Composition != null ? manifest.Composition.RangeStartSeconds : 0d;
                layer.OutSeconds = manifest.Composition != null ? manifest.Composition.RangeEndSeconds : 0d;
                TryGetNumber(node, "inSeconds", path, diagnostics, layer.InSeconds, out layer.InSeconds);
                TryGetNumber(node, "outSeconds", path, diagnostics, layer.OutSeconds, out layer.OutSeconds);

                if (!(layer.InSeconds < layer.OutSeconds))
                {
                    diagnostics.Error(DiagnosticCodes.BadNumber, path, MBText.T("图层的 in/out 必须满足 in < out"));
                }

                double[] rect;
                if (TryGetNumberArray(node, "localImageRect", path, diagnostics, true, 4, out rect))
                {
                    layer.LocalImageRect = rect;
                    if (rect[2] <= 0 || rect[3] <= 0)
                    {
                        diagnostics.Error(DiagnosticCodes.BadNumber, path + ".localImageRect",
                            MBText.T("裁切矩形的宽高必须大于 0"));
                    }
                    else if (asset != null &&
                             (Math.Abs(rect[2] - asset.Width) > Tolerance || Math.Abs(rect[3] - asset.Height) > Tolerance))
                    {
                        diagnostics.Error(DiagnosticCodes.AssetMismatch, path + ".localImageRect",
                            string.Format(CultureInfo.InvariantCulture,
                                MBText.T("裁切矩形 {0}x{1} 必须与资源尺寸 {2}x{3} 一致；安全边距应计入裁切矩形本身"),
                                rect[2], rect[3], asset.Width, asset.Height));
                    }
                }

                double[] anchor;
                if (TryGetNumberArray(node, "anchor", path, diagnostics, true, 2, out anchor))
                {
                    layer.Anchor = anchor;

                    if (layer.LocalImageRect != null && layer.LocalImageRect[2] > 0 && layer.LocalImageRect[3] > 0)
                    {
                        double left = layer.LocalImageRect[0];
                        double top = layer.LocalImageRect[1];
                        double w = layer.LocalImageRect[2];
                        double h = layer.LocalImageRect[3];
                        if (anchor[0] < left - Tolerance || anchor[0] > left + w + Tolerance ||
                            anchor[1] < top - Tolerance || anchor[1] > top + h + Tolerance)
                        {
                            diagnostics.Warn(DiagnosticCodes.BadNumber, path + ".anchor",
                                MBText.T("锚点落在裁切矩形之外，pivot 会超出 0..1（允许，但请确认是设计意图）"));
                        }
                    }
                }

                layer.Snapshot = ReadSnapshot(node, path, diagnostics);
                ReadTracks(node, layer, path, diagnostics);
                ReadOutputMode(node, layer, path, diagnostics);
                ReadEffectHints(node, layer, path, diagnostics);
                ReadLayerAccuracy(node, layer, path, diagnostics);

                manifest.Layers.Add(layer);
            }

            for (int i = 0; i < manifest.Layers.Count; i++)
            {
                if (manifest.Layers[i].OrderTopFirst < 1 || manifest.Layers[i].OrderTopFirst > manifest.Layers.Count)
                {
                    diagnostics.Error(DiagnosticCodes.BadNumber, "$.layers[" + i + "].orderTopFirst",
                        MBText.T("层序必须落在 1..") + manifest.Layers.Count + MBText.T(" 之间"));
                }
            }
        }

        private static TransformSnapshot ReadSnapshot(JsonValue layerNode, string path, DiagnosticBag diagnostics)
        {
            JsonValue snapshotNode;
            if (!TryGetObject(layerNode, "snapshot", path, diagnostics, true, out snapshotNode))
            {
                return null;
            }

            TransformSnapshot snapshot = new TransformSnapshot();
            string snapshotPath = snapshotNode.Path;

            TryGetNumberArray(snapshotNode, "position", snapshotPath, diagnostics, true, 2, out snapshot.Position);
            TryGetNumberArray(snapshotNode, "scalePercent", snapshotPath, diagnostics, true, 2, out snapshot.ScalePercent);
            snapshot.RotationDegrees = ReadRequiredNumber(snapshotNode, "rotationDegrees", snapshotPath, diagnostics);
            snapshot.OpacityPercent = ReadRequiredNumber(snapshotNode, "opacityPercent", snapshotPath, diagnostics);

            if (snapshot.ScalePercent != null &&
                (Math.Abs(snapshot.ScalePercent[0]) < Tolerance || Math.Abs(snapshot.ScalePercent[1]) < Tolerance))
            {
                diagnostics.Error(DiagnosticCodes.BadNumber, snapshotPath + ".scalePercent", MBText.T("缩放不能为 0"));
            }

            if (snapshot.OpacityPercent < 0d || snapshot.OpacityPercent > 100d)
            {
                diagnostics.Error(DiagnosticCodes.BadNumber, snapshotPath + ".opacityPercent",
                    MBText.T("不透明度必须在 0..100 之间"));
            }

            return snapshot;
        }

        private static void ReadOutputMode(JsonValue layerNode, LayerDef layer, string path, DiagnosticBag diagnostics)
        {
            string mode;
            if (!TryGetString(layerNode, "outputMode", path, diagnostics, false, out mode) || string.IsNullOrEmpty(mode))
            {
                layer.OutputMode = "native_2d";
                return;
            }

            if (mode == "native_2d" || mode == "native_3d_plane")
            {
                layer.OutputMode = mode;
            }
            else if (mode == "baked_visual")
            {
                // The pixels already contain the AE layer's transform and
                // effects.  Treat the asset as a screen-space 2D image and
                // do not require transform3d or a camera.
                layer.OutputMode = mode;
            }
            else
            {
                diagnostics.Error(DiagnosticCodes.UnsupportedFeature, path + ".outputMode",
                    MBText.T("未知的输出策略 \"") + mode + "\"");
            }

            if (layer.OutputMode == "native_3d_plane")
            {
                ReadTransform3D(layerNode, layer, path, diagnostics);
            }

            TryGetString(layerNode, "fallbackMode", path, diagnostics, false, out layer.FallbackMode);
            if (string.IsNullOrEmpty(layer.FallbackMode))
            {
                layer.FallbackMode = "none";
            }
        }

        private static void ReadEffectHints(JsonValue layerNode, LayerDef layer, string path, DiagnosticBag diagnostics)
        {
            JsonValue array;
            if (!TryGetArray(layerNode, "effectHints", path, diagnostics, false, out array))
            {
                return;
            }

            for (int i = 0; i < array.Elements.Count; i++)
            {
                JsonValue node = array.Elements[i];
                if (!node.IsObject)
                {
                    diagnostics.Error(DiagnosticCodes.WrongType, node.Path, MBText.T("effectHints 的元素必须是对象"));
                    continue;
                }

                EffectHintDef hint = new EffectHintDef();
                TryGetString(node, "kind", node.Path, diagnostics, false, out hint.Kind);
                TryGetString(node, "name", node.Path, diagnostics, false, out hint.Name);
                TryGetString(node, "matchName", node.Path, diagnostics, false, out hint.MatchName);
                TryGetString(node, "strategy", node.Path, diagnostics, false, out hint.Strategy);
                TryGetNumberArray(node, "color", node.Path, diagnostics, false, 3, out hint.Color);

                if (string.IsNullOrEmpty(hint.Kind) && string.IsNullOrEmpty(hint.Name) &&
                    string.IsNullOrEmpty(hint.MatchName))
                {
                    diagnostics.Warn(DiagnosticCodes.WrongType, node.Path,
                        MBText.T("空的 effectHints 项已忽略"));
                    continue;
                }

                if (string.IsNullOrEmpty(hint.Strategy))
                {
                    hint.Strategy = "baked_visual";
                }

                layer.EffectHints.Add(hint);
            }
        }

        private static void ReadLayerAccuracy(JsonValue layerNode, LayerDef layer, string path,
            DiagnosticBag diagnostics)
        {
            double[] corners;
            if (!TryGetNumberArray(layerNode, "aeScreenCorners", path, diagnostics, false, 8, out corners))
            {
                return;
            }

            for (int i = 0; i < corners.Length; i++)
            {
                if (double.IsNaN(corners[i]) || double.IsInfinity(corners[i]))
                {
                    diagnostics.Error(DiagnosticCodes.BadNumber, path + ".aeScreenCorners",
                        MBText.T("AE 屏幕角点必须是有限数值"));
                    return;
                }
            }

            layer.AeScreenCorners = corners;
        }

        private static void ReadTransform3D(JsonValue layerNode, LayerDef layer, string path, DiagnosticBag diagnostics)
        {
            JsonValue node;
            if (!TryGetObject(layerNode, "transform3d", path, diagnostics, true, out node))
            {
                return;
            }

            string transformPath = node.Path;
            Transform3DDef transform = new Transform3DDef();

            bool ok = TryGetNumberArray(node, "origin", transformPath, diagnostics, true, 3, out transform.Origin);
            ok &= TryGetNumberArray(node, "basisX", transformPath, diagnostics, true, 3, out transform.BasisX);
            ok &= TryGetNumberArray(node, "basisY", transformPath, diagnostics, true, 3, out transform.BasisY);
            ok &= TryGetNumberArray(node, "basisZ", transformPath, diagnostics, true, 3, out transform.BasisZ);

            if (!ok)
            {
                return;
            }

            if (!IsSupported3DBasis(transform.BasisX, transform.BasisY, transform.BasisZ))
            {
                diagnostics.Error(DiagnosticCodes.UnsupportedFeature, transformPath,
                    MBText.T("3D 仿射基包含零缩放、剪切或镜像，当前无法安全还原为 Unity TRS"));
                return;
            }

            layer.Transform3D = transform;

            JsonValue samples;
            if (!TryGetArray(layerNode, "samples3d", path, diagnostics, false, out samples))
            {
                return;
            }

            double previous = double.NegativeInfinity;
            bool ordered = true;

            for (int i = 0; i < samples.Elements.Count; i++)
            {
                JsonValue sampleNode = samples.Elements[i];
                if (!sampleNode.IsObject)
                {
                    diagnostics.Error(DiagnosticCodes.WrongType, sampleNode.Path, MBText.T("3D 采样必须是对象"));
                    continue;
                }

                Transform3DSample sample = new Transform3DSample();
                if (!TryGetNumber(sampleNode, "time", sampleNode.Path, diagnostics, 0d, out sample.Time))
                {
                    continue;
                }

                if (!TryGetNumberArray(sampleNode, "origin", sampleNode.Path, diagnostics, true, 3, out sample.Origin) ||
                    !TryGetNumberArray(sampleNode, "basisX", sampleNode.Path, diagnostics, true, 3, out sample.BasisX) ||
                    !TryGetNumberArray(sampleNode, "basisY", sampleNode.Path, diagnostics, true, 3, out sample.BasisY) ||
                    !TryGetNumberArray(sampleNode, "basisZ", sampleNode.Path, diagnostics, true, 3, out sample.BasisZ))
                {
                    continue;
                }

                if (!IsSupported3DBasis(sample.BasisX, sample.BasisY, sample.BasisZ))
                {
                    diagnostics.Error(DiagnosticCodes.UnsupportedFeature, sampleNode.Path,
                        MBText.T("3D 采样包含零缩放、剪切或镜像，当前无法安全还原"));
                    continue;
                }

                if (sample.Time <= previous)
                {
                    ordered = false;
                }

                previous = sample.Time;
                layer.Samples3D.Add(sample);
            }

            if (!ordered)
            {
                diagnostics.Error(DiagnosticCodes.BadSamples, samples.Path, MBText.T("3D 采样时间必须严格递增"));
            }
        }

        private static bool IsSupported3DBasis(double[] x, double[] y, double[] z)
        {
            double lx = Math.Sqrt(Dot3(x, x));
            double ly = Math.Sqrt(Dot3(y, y));
            double lz = Math.Sqrt(Dot3(z, z));
            if (lx < 1e-8 || ly < 1e-8 || lz < 1e-8) return false;
            if (Math.Abs(Dot3(x, y) / (lx * ly)) > 1e-4 ||
                Math.Abs(Dot3(x, z) / (lx * lz)) > 1e-4 ||
                Math.Abs(Dot3(y, z) / (ly * lz)) > 1e-4) return false;
            double determinant = x[0] * (y[1] * z[2] - y[2] * z[1])
                               - y[0] * (x[1] * z[2] - x[2] * z[1])
                               + z[0] * (x[1] * y[2] - x[2] * y[1]);
            return determinant > 0;
        }

        private static double Dot3(double[] x, double[] y)
        {
            return x[0] * y[0] + x[1] * y[1] + x[2] * y[2];
        }

        private static void ReadCamera(JsonValue root, BundleManifest manifest, DiagnosticBag diagnostics)
        {
            JsonValue node;
            if (!TryGetObject(root, "camera", "$", diagnostics, false, out node))
            {
                return;
            }

            CameraDef camera = new CameraDef();
            string path = node.Path;

            if (!TryGetString(node, "type", path, diagnostics, false, out camera.Type) || string.IsNullOrEmpty(camera.Type))
            {
                camera.Type = "single-node";
            }

            if (camera.Type != "single-node" && camera.Type != "two-node")
            {
                diagnostics.Error(DiagnosticCodes.UnsupportedFeature, path + ".type",
                    MBText.T("未知的相机类型 \"") + camera.Type + "\"");
            }

            if (!TryGetNumberArray(node, "position", path, diagnostics, true, 3, out camera.Position))
            {
                return;
            }

            camera.Zoom = ReadRequiredNumber(node, "zoom", path, diagnostics);
            if (camera.Zoom <= 0d)
            {
                diagnostics.Error(DiagnosticCodes.BadNumber, path + ".zoom", MBText.T("相机 zoom 必须大于 0"));
            }

            double[] target;
            if (TryGetNumberArray(node, "targetPoint", path, diagnostics, false, 3, out target))
            {
                camera.TargetPoint = target;
            }

            double[] orientation;
            if (TryGetNumberArray(node, "orientation", path, diagnostics, false, 3, out orientation))
            {
                camera.Orientation = orientation;
            }

            double[] rotation;
            if (TryGetNumberArray(node, "rotation", path, diagnostics, false, 3, out rotation))
            {
                camera.Rotation = rotation;
            }

            JsonValue basisNode;
            bool hasBasis = node.TryGet("basisX", out basisNode) ||
                            node.TryGet("basisY", out basisNode) ||
                            node.TryGet("basisZ", out basisNode);
            if (hasBasis)
            {
                bool ok = TryGetNumberArray(node, "basisX", path, diagnostics, true, 3, out camera.BasisX);
                ok &= TryGetNumberArray(node, "basisY", path, diagnostics, true, 3, out camera.BasisY);
                ok &= TryGetNumberArray(node, "basisZ", path, diagnostics, true, 3, out camera.BasisZ);
                if (ok && (!IsSupported3DBasis(camera.BasisX, camera.BasisY, camera.BasisZ) ||
                    Math.Abs(Dot3(camera.BasisX, camera.BasisX) - 1d) > 1e-4 ||
                    Math.Abs(Dot3(camera.BasisY, camera.BasisY) - 1d) > 1e-4 ||
                    Math.Abs(Dot3(camera.BasisZ, camera.BasisZ) - 1d) > 1e-4))
                {
                    diagnostics.Error(DiagnosticCodes.UnsupportedFeature, path,
                        MBText.T("相机世界基必须是单位正交基；缩放、镜像、剪切或退化的相机尚不支持"));
                }
            }

            TryGetNumber(node, "nearClip", path, diagnostics, 1d, out camera.NearClip);
            TryGetNumber(node, "farClip", path, diagnostics, 20000d, out camera.FarClip);

            if (!hasBasis && (camera.HasRotation || camera.Type == "two-node" || camera.TargetPoint != null))
            {
                diagnostics.Error(DiagnosticCodes.UnsupportedFeature, path,
                    MBText.T("缺少世界基向量时只支持默认朝向的单节点相机"));
            }

            manifest.Camera = camera;
        }

        private static void ReadTracks(JsonValue layerNode, LayerDef layer, string path, DiagnosticBag diagnostics)
        {
            JsonValue array;
            if (!TryGetArray(layerNode, "tracks", path, diagnostics, false, out array))
            {
                return;
            }

            HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);

            for (int i = 0; i < array.Elements.Count; i++)
            {
                JsonValue node = array.Elements[i];
                string trackPath = node.Path;

                if (!node.IsObject)
                {
                    diagnostics.Error(DiagnosticCodes.WrongType, trackPath, MBText.T("tracks 的元素必须是对象"));
                    continue;
                }

                TrackDef track = new TrackDef();
                if (!TryGetString(node, "property", trackPath, diagnostics, true, out track.Property))
                {
                    continue;
                }

                if (!IsSupported(SupportedTrackProperties, track.Property))
                {
                    diagnostics.Error(DiagnosticCodes.UnknownTrack, trackPath + ".property",
                        MBText.T("不支持的动画属性 \"") + track.Property + "\"");
                    continue;
                }

                if (!seen.Add(track.Property))
                {
                    diagnostics.Error(DiagnosticCodes.DuplicateId, trackPath + ".property",
                        MBText.T("同一图层上重复的动画属性 \"") + track.Property + "\"");
                    continue;
                }

                if (!TryGetString(node, "interpolation", trackPath, diagnostics, false, out track.Interpolation) ||
                    string.IsNullOrEmpty(track.Interpolation))
                {
                    track.Interpolation = "linear";
                }

                if (!IsSupported(SupportedInterpolations, track.Interpolation))
                {
                    diagnostics.Error(DiagnosticCodes.UnknownTrack, trackPath + ".interpolation",
                        MBText.T("不支持的插值方式 \"") + track.Interpolation + "\"");
                }

                JsonValue samples;
                if (!TryGetArray(node, "samples", trackPath, diagnostics, true, out samples))
                {
                    continue;
                }

                if (samples.Elements.Count == 0)
                {
                    diagnostics.Error(DiagnosticCodes.BadSamples, samples.Path, MBText.T("采样数组不能为空"));
                    continue;
                }

                double previous = double.NegativeInfinity;
                bool ordered = true;

                for (int k = 0; k < samples.Elements.Count; k++)
                {
                    JsonValue sampleNode = samples.Elements[k];
                    if (!sampleNode.IsObject)
                    {
                        diagnostics.Error(DiagnosticCodes.WrongType, sampleNode.Path, MBText.T("采样必须是对象"));
                        continue;
                    }

                    SampleDef sample = new SampleDef();
                    if (!TryGetNumber(sampleNode, "time", sampleNode.Path, diagnostics, 0d, out sample.Time))
                    {
                        continue;
                    }

                    double[] values;
                    if (!TryGetNumberArray(sampleNode, "value", sampleNode.Path, diagnostics, true, track.Arity, out values))
                    {
                        continue;
                    }

                    sample.Values = values;
                    track.Samples.Add(sample);

                    if (sample.Time <= previous)
                    {
                        ordered = false;
                    }

                    previous = sample.Time;

                    if (sample.Time < layer.InSeconds - Tolerance || sample.Time > layer.OutSeconds + Tolerance)
                    {
                        diagnostics.Warn(DiagnosticCodes.BadSamples, sampleNode.Path,
                            string.Format(CultureInfo.InvariantCulture,
                                MBText.T("采样时间 {0} 超出图层的可见区间 [{1}, {2}]"),
                                sample.Time, layer.InSeconds, layer.OutSeconds));
                    }
                }

                if (!ordered)
                {
                    diagnostics.Error(DiagnosticCodes.BadSamples, samples.Path, MBText.T("采样时间必须严格递增"));
                }

                ValidateTerminalSample(layer, track, diagnostics);
                layer.Tracks.Add(track);
            }
        }

        private static void ValidateTerminalSample(LayerDef layer, TrackDef track, DiagnosticBag diagnostics)
        {
            if (layer.Snapshot == null || track.Samples.Count == 0)
            {
                return;
            }

            SampleDef last = track.Samples[track.Samples.Count - 1];
            double[] expected;

            switch (track.Property)
            {
                case "position":
                    expected = layer.Snapshot.Position;
                    break;
                case "scale":
                    expected = layer.Snapshot.ScalePercent;
                    break;
                case "rotation":
                    expected = new[] { layer.Snapshot.RotationDegrees };
                    break;
                case "opacity":
                    expected = new[] { layer.Snapshot.OpacityPercent };
                    break;
                default:
                    return;
            }

            if (expected == null || expected.Length != last.Values.Length)
            {
                return;
            }

            for (int i = 0; i < expected.Length; i++)
            {
                if (Math.Abs(expected[i] - last.Values[i]) > Tolerance)
                {
                    diagnostics.Warn(DiagnosticCodes.SnapshotMismatch, "$.layers",
                        string.Format(CultureInfo.InvariantCulture,
                            MBText.T("图层 \"{0}\" 的 {1} 末帧与终态快照不一致（{2} vs {3}），交接会出现跳变"),
                            layer.Id, track.Property, last.Values[i], expected[i]));
                    return;
                }
            }
        }

        private static void ReadTransition(JsonValue root, BundleManifest manifest, DiagnosticBag diagnostics)
        {
            JsonValue node;
            if (!TryGetObject(root, "transition", "$", diagnostics, false, out node))
            {
                manifest.TransitionMode = "native";
                return;
            }

            string mode;
            if (TryGetString(node, "mode", node.Path, diagnostics, false, out mode) && !string.IsNullOrEmpty(mode))
            {
                manifest.TransitionMode = mode;
            }
            else
            {
                manifest.TransitionMode = "native";
            }

            if (manifest.TransitionMode == "native")
            {
                return;
            }

            if (manifest.TransitionMode != "baked")
            {
                diagnostics.Error(DiagnosticCodes.UnsupportedFeature, node.Path + ".mode",
                    MBText.T("只支持 native 与 baked 两种转场模式，实际为 \"") + manifest.TransitionMode + "\"");
                return;
            }

            JsonValue sequenceNode;
            if (!TryGetObject(node, "sequence", node.Path, diagnostics, true, out sequenceNode))
            {
                return;
            }

            manifest.Sequence = ReadSequence(sequenceNode, manifest, diagnostics);
        }

        private static SequenceDef ReadSequence(JsonValue node, BundleManifest manifest, DiagnosticBag diagnostics)
        {
            SequenceDef sequence = new SequenceDef();
            string path = node.Path;

            if (!TryGetString(node, "pathPattern", path, diagnostics, true, out sequence.PathPattern))
            {
                return null;
            }

            if (sequence.PathPattern.IndexOf("{index}", StringComparison.Ordinal) < 0)
            {
                diagnostics.Error(DiagnosticCodes.WrongType, path + ".pathPattern",
                    MBText.T("路径模板必须包含 {index} 占位符"));
                return null;
            }

            double digits;
            if (!TryGetNumber(node, "indexDigits", path, diagnostics, 6d, out digits))
            {
                digits = 6d;
            }

            sequence.IndexDigits = (int)Math.Round(digits);
            if (sequence.IndexDigits < 1 || sequence.IndexDigits > 10)
            {
                diagnostics.Error(DiagnosticCodes.BadNumber, path + ".indexDigits", MBText.T("序号位数必须在 1..10 之间"));
                sequence.IndexDigits = 6;
            }

            double indexStart;
            sequence.IndexStart = TryGetNumber(node, "indexStart", path, diagnostics, 0d, out indexStart)
                ? (int)Math.Round(indexStart)
                : 0;

            double frameCount;
            if (!TryGetNumber(node, "frameCount", path, diagnostics, 0d, out frameCount))
            {
                return null;
            }

            sequence.FrameCount = (int)Math.Round(frameCount);
            if (sequence.FrameCount <= 0)
            {
                diagnostics.Error(DiagnosticCodes.BadNumber, path + ".frameCount", MBText.T("帧数必须大于 0"));
                return null;
            }

            JsonValue fpsNode;
            if (TryGetObject(node, "fps", path, diagnostics, true, out fpsNode))
            {
                double numerator = ReadRequiredNumber(fpsNode, "numerator", fpsNode.Path, diagnostics);
                double denominator = ReadRequiredNumber(fpsNode, "denominator", fpsNode.Path, diagnostics);
                if (numerator <= 0d || denominator <= 0d)
                {
                    diagnostics.Error(DiagnosticCodes.BadNumber, fpsNode.Path, MBText.T("序列帧率的分子与分母都必须大于 0"));
                }
                else
                {
                    sequence.Fps = numerator / denominator;
                }
            }

            TryGetNumber(node, "startSeconds", path, diagnostics, 0d, out sequence.StartSeconds);

            // 烘焙区域：未声明时等于整幅合成。
            double[] bakedRect;
            if (TryGetNumberArray(node, "bakedRect", path, diagnostics, false, 4, out bakedRect))
            {
                if (bakedRect[2] <= 0d || bakedRect[3] <= 0d)
                {
                    diagnostics.Error(DiagnosticCodes.BadNumber, path + ".bakedRect", MBText.T("烘焙矩形的宽高必须大于 0"));
                }
                else
                {
                    sequence.BakedRect = bakedRect;

                    if (manifest.Composition != null &&
                        (bakedRect[0] < -Tolerance || bakedRect[1] < -Tolerance ||
                         bakedRect[0] + bakedRect[2] > manifest.Composition.Width + Tolerance ||
                         bakedRect[1] + bakedRect[3] > manifest.Composition.Height + Tolerance))
                    {
                        diagnostics.Error(DiagnosticCodes.BadNumber, path + ".bakedRect",
                            MBText.T("烘焙矩形超出合成范围"));
                    }
                }
            }

            double expectedWidth = sequence.BakedRect != null
                ? sequence.BakedRect[2]
                : (manifest.Composition != null ? manifest.Composition.Width : 0d);
            double expectedHeight = sequence.BakedRect != null
                ? sequence.BakedRect[3]
                : (manifest.Composition != null ? manifest.Composition.Height : 0d);

            sequence.Width = expectedWidth;
            sequence.Height = expectedHeight;
            TryGetNumber(node, "width", path, diagnostics, sequence.Width, out sequence.Width);
            TryGetNumber(node, "height", path, diagnostics, sequence.Height, out sequence.Height);

            if (Math.Abs(sequence.Width - expectedWidth) > Tolerance ||
                Math.Abs(sequence.Height - expectedHeight) > Tolerance)
            {
                diagnostics.Error(DiagnosticCodes.AssetMismatch, path,
                    string.Format(CultureInfo.InvariantCulture,
                        MBText.T("序列尺寸必须等于烘焙区域 {0}x{1}，实际声明 {2}x{3}"),
                        expectedWidth, expectedHeight, sequence.Width, sequence.Height));
            }

            string alpha;
            if (TryGetString(node, "alpha", path, diagnostics, false, out alpha) &&
                !string.IsNullOrEmpty(alpha) && alpha != "straight")
            {
                diagnostics.Error(DiagnosticCodes.UnsupportedFeature, path + ".alpha", MBText.T("序列只支持 straight alpha"));
            }

            JsonValue covered;
            if (TryGetArray(node, "coveredLayerIds", path, diagnostics, false, out covered))
            {
                for (int i = 0; i < covered.Elements.Count; i++)
                {
                    JsonValue element = covered.Elements[i];
                    if (!element.IsString)
                    {
                        diagnostics.Error(DiagnosticCodes.WrongType, element.Path, MBText.T("coveredLayerIds 的元素必须是字符串"));
                        continue;
                    }

                    if (manifest.FindLayer(element.StringValue) == null)
                    {
                        diagnostics.Error(DiagnosticCodes.MissingReference, element.Path,
                            MBText.T("序列覆盖的图层 \"") + element.StringValue + MBText.T("\" 不存在"));
                        continue;
                    }

                    sequence.CoveredLayerIds.Add(element.StringValue);
                }
            }

            if (sequence.HasBakedRect && sequence.CoveredLayerIds.Count == 0)
            {
                diagnostics.Error(DiagnosticCodes.MissingField, path + ".coveredLayerIds",
                    MBText.T("局部区域烘焙必须声明 coveredLayerIds，否则播放期间会隐藏全部终态层"));
            }

            ValidateCoveredContiguity(sequence, manifest, path, diagnostics);

            ReadSequenceFrames(sequence, manifest, path, diagnostics);
            return sequence;
        }

        /// <summary>
        /// 覆盖层会被插到“最上面那个被覆盖层”的位置。若被覆盖层在层序上不连续，
        /// 中间的未覆盖层也会被盖住，所以这里必须提醒。
        /// </summary>
        private static void ValidateCoveredContiguity(SequenceDef sequence, BundleManifest manifest, string path,
            DiagnosticBag diagnostics)
        {
            if (sequence.CoveredLayerIds.Count < 2)
            {
                return;
            }

            int min = int.MaxValue;
            int max = int.MinValue;

            for (int i = 0; i < sequence.CoveredLayerIds.Count; i++)
            {
                LayerDef layer = manifest.FindLayer(sequence.CoveredLayerIds[i]);
                if (layer == null)
                {
                    return;
                }

                if (layer.OrderTopFirst < min)
                {
                    min = layer.OrderTopFirst;
                }

                if (layer.OrderTopFirst > max)
                {
                    max = layer.OrderTopFirst;
                }
            }

            if (max - min + 1 != sequence.CoveredLayerIds.Count)
            {
                diagnostics.Warn(DiagnosticCodes.DuplicateOrder, path + ".coveredLayerIds",
                    MBText.T("被覆盖的图层在层序上不连续；覆盖层会画在最上面那个被覆盖层的位置，请确认中间的层没有被误盖"));
            }
        }

        private static void ReadSequenceFrames(SequenceDef sequence, BundleManifest manifest, string path,
            DiagnosticBag diagnostics)
        {
            double width = sequence.Width;
            double height = sequence.Height;

            for (int i = 0; i < sequence.FrameCount; i++)
            {
                int index = sequence.IndexStart + i;
                string relative = sequence.PathPattern.Replace("{index}",
                    index.ToString("D" + sequence.IndexDigits, CultureInfo.InvariantCulture));

                sequence.Frames.Add(relative);

                string normalized;
                string reason;
                if (!IsSafeRelativePath(relative, out normalized, out reason))
                {
                    diagnostics.Error(DiagnosticCodes.UnsafePath, path + ".pathPattern",
                        MBText.T("第 ") + i + MBText.T(" 帧路径非法：") + reason);
                    sequence.AbsoluteFrames.Add(null);
                    continue;
                }

                string absolute = Path.GetFullPath(Path.Combine(manifest.RootDirectory,
                    normalized.Replace('/', Path.DirectorySeparatorChar)));
                sequence.AbsoluteFrames.Add(absolute);

                if (!File.Exists(absolute))
                {
                    diagnostics.Error(DiagnosticCodes.MissingAsset, path + ".pathPattern",
                        MBText.T("序列第 ") + i + MBText.T(" 帧不存在：") + relative);
                    continue;
                }

                sequence.TotalBytes += new FileInfo(absolute).Length;

                int pngWidth;
                int pngHeight;
                int colorType;
                string error;
                if (!PngHeader.TryRead(absolute, out pngWidth, out pngHeight, out colorType, out error))
                {
                    diagnostics.Error(DiagnosticCodes.AssetMismatch, path,
                        MBText.T("序列第 ") + i + MBText.T(" 帧无法读取：") + error);
                    continue;
                }

                if (Math.Abs(pngWidth - width) > Tolerance || Math.Abs(pngHeight - height) > Tolerance)
                {
                    diagnostics.Error(DiagnosticCodes.AssetMismatch, path,
                        string.Format(CultureInfo.InvariantCulture,
                            MBText.T("序列第 {0} 帧尺寸 {1}x{2} 与声明 {3}x{4} 不一致"),
                            i, pngWidth, pngHeight, width, height));
                }

                if (colorType != 6 && colorType != 4)
                {
                    diagnostics.Warn(DiagnosticCodes.AssetMismatch, path,
                        MBText.T("序列第 ") + i + MBText.T(" 帧不含 alpha 通道"));
                }
            }

            long uncompressed = (long)sequence.FrameCount * (long)Math.Round(width) * (long)Math.Round(height) * 4L;
            string sizes = string.Format(CultureInfo.InvariantCulture,
                MBText.T("序列 {0} 帧，PNG 共 {1:0.0} MB，播放时常驻内存约 {2:0.0} MB（未压缩 RGBA）"),
                sequence.FrameCount, sequence.TotalBytes / 1048576d, uncompressed / 1048576d);

            if (uncompressed > SequenceErrorBytes)
            {
                diagnostics.Error(DiagnosticCodes.SequenceBudget, path,
                    sizes + MBText.T("；超过 512 MB 上限，请降低分辨率、帧率或改用局部区域烘焙"));
            }
            else if (uncompressed > SequenceWarnBytes)
            {
                diagnostics.Warn(DiagnosticCodes.SequenceBudget, path, sizes + MBText.T("；接近内存上限"));
            }
            else
            {
                diagnostics.Info(DiagnosticCodes.SequenceBudget, path, sizes);
            }

            if (manifest.Composition != null)
            {
                double range = manifest.Composition.RangeEndSeconds - manifest.Composition.RangeStartSeconds;
                if (sequence.DurationSeconds + Tolerance < range)
                {
                    diagnostics.Warn(DiagnosticCodes.BadSamples, path,
                        string.Format(CultureInfo.InvariantCulture,
                            MBText.T("序列时长 {0:0.###}s 短于导出区间 {1:0.###}s，交接点之后将停留在最后一帧"),
                            sequence.DurationSeconds, range));
                }

                if (sequence.Fps > 0d && Math.Abs(sequence.Fps - manifest.Composition.Fps) > 0.001d)
                {
                    diagnostics.Warn(DiagnosticCodes.BadSamples, path,
                        string.Format(CultureInfo.InvariantCulture,
                            MBText.T("序列帧率 {0:0.###} 与合成帧率 {1:0.###} 不一致"),
                            sequence.Fps, manifest.Composition.Fps));
                }
            }
        }

        private static void ReadReference(JsonValue root, BundleManifest manifest, DiagnosticBag diagnostics)
        {
            JsonValue node;
            if (!TryGetObject(root, "reference", "$", diagnostics, false, out node))
            {
                return;
            }

            ReferenceDef reference = new ReferenceDef();
            if (!TryGetString(node, "handoffImage", node.Path, diagnostics, false, out reference.HandoffImage) ||
                string.IsNullOrEmpty(reference.HandoffImage))
            {
                return;
            }

            string normalized;
            string reason;
            if (!IsSafeRelativePath(reference.HandoffImage, out normalized, out reason))
            {
                diagnostics.Error(DiagnosticCodes.UnsafePath, node.Path + ".handoffImage",
                    MBText.T("参考帧路径非法：") + reason);
                return;
            }

            string absolute = Path.GetFullPath(Path.Combine(manifest.RootDirectory,
                normalized.Replace('/', Path.DirectorySeparatorChar)));

            if (!File.Exists(absolute))
            {
                diagnostics.Error(DiagnosticCodes.MissingAsset, node.Path + ".handoffImage",
                    MBText.T("参考帧不存在：") + reference.HandoffImage);
                return;
            }

            int width;
            int height;
            int colorType;
            string error;
            if (!PngHeader.TryRead(absolute, out width, out height, out colorType, out error))
            {
                diagnostics.Error(DiagnosticCodes.AssetMismatch, node.Path + ".handoffImage",
                    MBText.T("无法读取参考帧：") + error);
                return;
            }

            if (manifest.Composition != null &&
                (Math.Abs(width - manifest.Composition.Width) > Tolerance ||
                 Math.Abs(height - manifest.Composition.Height) > Tolerance))
            {
                diagnostics.Error(DiagnosticCodes.AssetMismatch, node.Path + ".handoffImage",
                    string.Format(CultureInfo.InvariantCulture,
                        MBText.T("参考帧尺寸 {0}x{1} 必须等于合成尺寸 {2}x{3}"),
                        width, height, manifest.Composition.Width, manifest.Composition.Height));
                return;
            }

            reference.Alpha = ReadPngAlpha(node, diagnostics);
            reference.AbsolutePath = absolute;
            manifest.Reference = reference;
        }

        private static void ReadRequiredFeatures(JsonValue root, BundleManifest manifest, DiagnosticBag diagnostics)
        {
            JsonValue array;
            if (!TryGetArray(root, "requiredFeatures", "$", diagnostics, false, out array))
            {
                return;
            }

            for (int i = 0; i < array.Elements.Count; i++)
            {
                JsonValue node = array.Elements[i];
                if (!node.IsString)
                {
                    diagnostics.Error(DiagnosticCodes.WrongType, node.Path, MBText.T("requiredFeatures 的元素必须是字符串"));
                    continue;
                }

                string feature = node.StringValue;
                manifest.RequiredFeatures.Add(feature);

                if (!IsSupported(SupportedFeatures, feature))
                {
                    diagnostics.Error(DiagnosticCodes.UnsupportedFeature, node.Path,
                        MBText.T("bundle 声明了导入器不支持的能力 \"") + feature + "\"");
                }
            }
        }

        private static void CrossValidate(BundleManifest manifest, DiagnosticBag diagnostics)
        {
            if (manifest.Composition == null)
            {
                return;
            }

            for (int i = 0; i < manifest.Layers.Count; i++)
            {
                LayerDef layer = manifest.Layers[i];
                string path = "$.layers[" + i + "]";

                if (!layer.Is3D && layer.Snapshot != null && layer.Snapshot.Position != null && layer.LocalImageRect != null &&
                    layer.Anchor != null)
                {
                    // AE 中 position 就是锚点在合成空间的位置；两者不一致通常意味着导出器算法有误。
                    double dx = Math.Abs(layer.Snapshot.Position[0] - layer.Anchor[0]);
                    double dy = Math.Abs(layer.Snapshot.Position[1] - layer.Anchor[1]);
                    if (dx > Tolerance || dy > Tolerance)
                    {
                        diagnostics.Warn(DiagnosticCodes.SnapshotMismatch, path,
                            MBText.T("终态 position 与 anchor 不一致；仅在 AE 中存在父级或表达式时才应出现"));
                    }
                }
            }

            bool has3DLayer = false;
            int threeDLayerCount = 0;
            for (int i = 0; i < manifest.Layers.Count; i++)
            {
                if (manifest.Layers[i].Is3D)
                {
                    has3DLayer = true;
                    threeDLayerCount++;
                }
            }

            bool layeredHandoff = manifest.RequiredFeatures.Contains("layered-handoff");
            if (layeredHandoff || !string.IsNullOrEmpty(manifest.HandoffPlateAssetId))
            {
                ValidateLayeredHandoff(manifest, threeDLayerCount, layeredHandoff, diagnostics);
            }

            if (threeDLayerCount > 1 && !layeredHandoff)
            {
                diagnostics.Error(DiagnosticCodes.UnsupportedFeature, "$.layers",
                    MBText.T("多个 3D 平面的遮挡和层序尚未验证"));
            }

            if (has3DLayer && manifest.Camera == null)
            {
                diagnostics.Error(DiagnosticCodes.MissingField, "$.camera",
                    MBText.T("存在 native_3d_plane 图层，但缺少 camera 定义；没有相机无法验证透视"));
            }
            else if (!has3DLayer && manifest.Camera != null)
            {
                diagnostics.Warn(DiagnosticCodes.UnsupportedFeature, "$.camera",
                    MBText.T("声明了相机但没有 3D 图层；导入会按 3D 场景构建，但只有 2D 层"));
            }

            if (manifest.Camera != null)
            {
                for (int i = 0; i < manifest.Layers.Count; i++)
                {
                    if (!manifest.Layers[i].Is3D)
                    {
                        diagnostics.Error(DiagnosticCodes.UnsupportedFeature, "$.layers[" + i + "]",
                            MBText.T("当前透视画布不能正确还原与 3D 图层混合的 AE 2D 图层"));
                    }
                }
            }

            if (manifest.Camera != null && manifest.Camera.HasWorldBasis &&
                !manifest.RequiredFeatures.Contains("world-camera-basis"))
            {
                diagnostics.Error(DiagnosticCodes.MissingField, "$.requiredFeatures",
                    MBText.T("相机世界基必须声明 world-camera-basis，避免旧导入器忽略相机方向"));
            }
            if (manifest.RequiredFeatures.Contains("world-camera-basis") &&
                (manifest.Camera == null || !manifest.Camera.HasWorldBasis))
            {
                diagnostics.Error(DiagnosticCodes.MissingField, "$.camera",
                    MBText.T("声明 world-camera-basis 时必须提供完整的相机世界基"));
            }
        }

        private static void ValidateLayeredHandoff(BundleManifest manifest, int planeCount, bool declared,
            DiagnosticBag diagnostics)
        {
            const string path = "$.handoffPlateAssetId";
            AssetDef plate = manifest.FindAsset(manifest.HandoffPlateAssetId);
            if (!declared || plate == null || planeCount == 0 || manifest.Camera == null || manifest.Reference == null)
            {
                diagnostics.Error(DiagnosticCodes.MissingField, path,
                    MBText.T("分层交接帧需要 layered-handoff、底图、3D 按钮、相机和参考图"));
                return;
            }

            if (plate.Width != manifest.Composition.Width || plate.Height != manifest.Composition.Height ||
                manifest.Camera.Zoom <= manifest.Camera.NearClip || manifest.Camera.Zoom >= manifest.Camera.FarClip ||
                manifest.TransitionMode != "native" || manifest.Sequence != null ||
                manifest.RequiredFeatures.Contains("handoff-overlay"))
            {
                diagnostics.Error(DiagnosticCodes.UnsupportedFeature, path,
                    MBText.T("底图须与合成同尺寸并位于相机裁剪范围内；分层交接帧使用静态终态"));
            }

            foreach (LayerDef layer in manifest.Layers)
            {
                if (!layer.Is3D || !layer.IsButton || layer.AssetId == plate.Id ||
                    layer.AeScreenCorners == null || layer.Tracks.Count != 0 || layer.Samples3D.Count != 0)
                {
                    diagnostics.Error(DiagnosticCodes.UnsupportedFeature, "$.layers",
                        MBText.T("分层交接帧图层须为使用独立纹理、带 AE 角点的静态 3D 按钮：") + layer.Id);
                }
            }
        }

        public static bool IsSafeRelativePath(string raw, out string normalized, out string reason)
        {
            normalized = null;
            reason = null;

            if (string.IsNullOrEmpty(raw))
            {
                reason = MBText.T("路径为空");
                return false;
            }

            if (raw.IndexOf('\0') >= 0)
            {
                reason = MBText.T("路径包含空字符");
                return false;
            }

            string text = raw.Replace('\\', '/');

            if (text.StartsWith("/", StringComparison.Ordinal))
            {
                reason = MBText.T("不允许绝对路径");
                return false;
            }

            if (text.StartsWith("//", StringComparison.Ordinal))
            {
                reason = MBText.T("不允许 UNC 路径");
                return false;
            }

            if (text.Length >= 2 && char.IsLetter(text[0]) && text[1] == ':')
            {
                reason = MBText.T("不允许盘符路径");
                return false;
            }

            foreach (string segment in text.Split('/'))
            {
                if (segment.Length == 0)
                {
                    reason = MBText.T("路径包含空段");
                    return false;
                }

                if (segment == "." || segment == "..")
                {
                    reason = MBText.T("路径包含 . 或 .. 段");
                    return false;
                }
            }

            normalized = text;
            return true;
        }

        public static string ComputeSha256(string path)
        {
            using (FileStream stream = File.OpenRead(path))
            using (SHA256 sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(stream);
                StringBuilder builder = new StringBuilder(hash.Length * 2);
                for (int i = 0; i < hash.Length; i++)
                {
                    builder.Append(hash[i].ToString("x2", CultureInfo.InvariantCulture));
                }

                return builder.ToString();
            }
        }

        private static bool IsSupported(string[] set, string value)
        {
            for (int i = 0; i < set.Length; i++)
            {
                if (set[i] == value)
                {
                    return true;
                }
            }

            return false;
        }

        private static double ReadRequiredNumber(JsonValue parent, string key, string path, DiagnosticBag diagnostics)
        {
            double value;
            TryGetNumber(parent, key, path, diagnostics, 0d, out value);
            return value;
        }

        private static bool TryGetString(JsonValue parent, string key, string path, DiagnosticBag diagnostics,
            bool required, out string value)
        {
            value = null;
            JsonValue node;
            if (parent == null || !parent.TryGet(key, out node) || node.IsNull)
            {
                if (required)
                {
                    diagnostics.Error(DiagnosticCodes.MissingField, path + "." + key, MBText.T("缺少必需字段 \"") + key + "\"");
                }

                return false;
            }

            if (!node.IsString)
            {
                diagnostics.Error(DiagnosticCodes.WrongType, node.Path, MBText.T("期望字符串"));
                return false;
            }

            value = node.StringValue;
            return true;
        }

        private static bool TryGetObject(JsonValue parent, string key, string path, DiagnosticBag diagnostics,
            bool required, out JsonValue value)
        {
            value = null;
            JsonValue node;
            if (parent == null || !parent.TryGet(key, out node) || node.IsNull)
            {
                if (required)
                {
                    diagnostics.Error(DiagnosticCodes.MissingField, path + "." + key, MBText.T("缺少必需字段 \"") + key + "\"");
                }

                return false;
            }

            if (!node.IsObject)
            {
                diagnostics.Error(DiagnosticCodes.WrongType, node.Path, MBText.T("期望对象"));
                return false;
            }

            value = node;
            return true;
        }

        private static bool TryGetArray(JsonValue parent, string key, string path, DiagnosticBag diagnostics,
            bool required, out JsonValue value)
        {
            value = null;
            JsonValue node;
            if (parent == null || !parent.TryGet(key, out node) || node.IsNull)
            {
                if (required)
                {
                    diagnostics.Error(DiagnosticCodes.MissingField, path + "." + key, MBText.T("缺少必需字段 \"") + key + "\"");
                }

                return false;
            }

            if (!node.IsArray)
            {
                diagnostics.Error(DiagnosticCodes.WrongType, node.Path, MBText.T("期望数组"));
                return false;
            }

            value = node;
            return true;
        }

        private static bool TryGetNumber(JsonValue parent, string key, string path, DiagnosticBag diagnostics,
            double fallback, out double value)
        {
            value = fallback;
            JsonValue node;
            if (parent == null || !parent.TryGet(key, out node) || node.IsNull)
            {
                return false;
            }

            if (!node.IsNumber)
            {
                diagnostics.Error(DiagnosticCodes.WrongType, node.Path, MBText.T("期望数字"));
                return false;
            }

            value = node.NumberValue;
            return true;
        }

        private static bool TryGetNumberArray(JsonValue parent, string key, string path, DiagnosticBag diagnostics,
            bool required, int expectedLength, out double[] values)
        {
            values = null;
            JsonValue node;
            if (parent == null || !parent.TryGet(key, out node) || node.IsNull)
            {
                if (required)
                {
                    diagnostics.Error(DiagnosticCodes.MissingField, path + "." + key, MBText.T("缺少必需字段 \"") + key + "\"");
                }

                return false;
            }

            if (!node.IsArray)
            {
                diagnostics.Error(DiagnosticCodes.WrongType, node.Path, MBText.T("期望数字数组"));
                return false;
            }

            if (node.Elements.Count != expectedLength)
            {
                diagnostics.Error(DiagnosticCodes.WrongType, node.Path,
                    MBText.T("数组长度应为 ") + expectedLength + MBText.T("，实际为 ") + node.Elements.Count);
                return false;
            }

            double[] result = new double[expectedLength];
            for (int i = 0; i < expectedLength; i++)
            {
                if (!node.Elements[i].IsNumber)
                {
                    diagnostics.Error(DiagnosticCodes.WrongType, node.Elements[i].Path, MBText.T("数组元素必须是数字"));
                    return false;
                }

                result[i] = node.Elements[i].NumberValue;
            }

            values = result;
            return true;
        }
    }
}
