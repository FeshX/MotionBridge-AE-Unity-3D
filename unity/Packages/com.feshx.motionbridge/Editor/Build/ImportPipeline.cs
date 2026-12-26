using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using FeshX.MotionBridge.Editor.Bundle;
using FeshX.MotionBridge.Editor.Verify;

namespace FeshX.MotionBridge.Editor.Build
{
    public sealed class ImportOptions
    {
        public string BundlePath;
        public string OutputRoot = "Assets/Generated";
        public string ShellRoot = "Assets/MotionBridge";
        public bool CreateShell = true;
    }

    public sealed class ImportResult
    {
        public bool Success;
        public string BundleDirectory;
        public string CompositionName;
        public string VersionTag;
        public string OutputDirectory;
        public string PrefabPath;
        public string ClipPath;
        public string ControllerPath;
        public string ShellPath;
        public string ReportPath;
        public CompareResult Comparison;
        public AccuracyComparison Accuracy;
        public readonly DiagnosticBag Diagnostics = new DiagnosticBag();
    }

    /// <summary>
    /// 导入编排：校验 → 复制资源 → 导入贴图 → 生成 Prefab/Clip/Controller → 首次生成外壳 → 写报告。
    /// 任何一步失败都不提交半成品到用户可见的位置。
    /// </summary>
    public static class ImportPipeline
    {
        public static ImportResult Run(ImportOptions options)
        {
            ImportResult result = new ImportResult();

            if (options == null || string.IsNullOrEmpty(options.BundlePath))
            {
                result.Diagnostics.Error(DiagnosticCodes.ImportFailed, string.Empty, MBText.T("未指定 bundle 路径"));
                return Finish(result, null);
            }

            BundleManifest manifest = BundleLoader.Load(options.BundlePath, result.Diagnostics);
            result.BundleDirectory = options.BundlePath;

            if (manifest == null)
            {
                return Finish(result, null);
            }

            result.BundleDirectory = manifest.RootDirectory;
            result.CompositionName = manifest.Composition.Name;

            if (result.Diagnostics.HasErrors)
            {
                return Finish(result, manifest);
            }

            string baseName = PrefabBuilder.SanitizeFileName(manifest.Composition.Name);
            string versionTag = DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
            string outputDirectory = options.OutputRoot.TrimEnd('/') + "/" + baseName + "/" + versionTag;

            result.VersionTag = versionTag;
            result.OutputDirectory = outputDirectory;

            string outputAbsolute = ToAbsolute(outputDirectory);
            Directory.CreateDirectory(outputAbsolute);
            Directory.CreateDirectory(Path.Combine(outputAbsolute, "assets"));

            Dictionary<string, string> spritePaths = CopyAndImportTextures(manifest, outputDirectory, result.Diagnostics);
            if (result.Diagnostics.HasErrors)
            {
                return Finish(result, manifest);
            }

            string handoffOverlayPath = null;
            if (HasRequiredFeature(manifest, "handoff-overlay"))
            {
                handoffOverlayPath = CopyAndImportHandoffOverlay(manifest, outputDirectory, result.Diagnostics);
                if (result.Diagnostics.HasErrors)
                {
                    return Finish(result, manifest);
                }
            }

            List<string> sequenceFramePaths = CopyAndImportSequence(manifest, outputDirectory, result.Diagnostics);
            if (result.Diagnostics.HasErrors)
            {
                return Finish(result, manifest);
            }

            BuiltPrefab built = PrefabBuilder.Build(manifest, outputDirectory, spritePaths, sequenceFramePaths,
                handoffOverlayPath,
                result.Diagnostics);
            if (built == null)
            {
                if (!result.Diagnostics.HasErrors)
                {
                    result.Diagnostics.Error(DiagnosticCodes.ImportFailed, outputDirectory, MBText.T("Prefab 生成失败"));
                }

                return Finish(result, manifest);
            }

            result.PrefabPath = built.PrefabPath;
            result.ClipPath = built.ClipPath;
            result.ControllerPath = built.ControllerPath;

            if (options.CreateShell)
            {
                result.ShellPath = CreateShellIfNeeded(manifest, built, baseName, versionTag, options, result.Diagnostics);
            }

            if (manifest.Reference != null)
            {
                RunReferenceComparison(manifest, built, result);
            }

            if (HasAccuracyGroundTruth(manifest))
            {
                RunAccuracyComparison(manifest, built, result);
            }

            AssetDatabase.SaveAssets();
            result.Success = !result.Diagnostics.HasErrors;

            return Finish(result, manifest);
        }

        private static Dictionary<string, string> CopyAndImportTextures(
            BundleManifest manifest,
            string outputDirectory,
            DiagnosticBag diagnostics)
        {
            Dictionary<string, string> map = new Dictionary<string, string>(StringComparer.Ordinal);
            HashSet<string> usedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < manifest.Assets.Count; i++)
            {
                AssetDef asset = manifest.Assets[i];
                if (string.IsNullOrEmpty(asset.AbsolutePath) || !File.Exists(asset.AbsolutePath))
                {
                    diagnostics.Error(DiagnosticCodes.MissingAsset, "$.assets[" + i + "]",
                        MBText.T("资源文件不存在，无法复制：") + asset.Path);
                    continue;
                }

                string fileName = MakeUniqueFileName(Path.GetFileName(asset.Path), usedNames);
                string assetPath = outputDirectory + "/assets/" + fileName;
                string absolute = ToAbsolute(assetPath);

                try
                {
                    CopySpritePng(asset.AbsolutePath, absolute, asset.Alpha);
                }
                catch (Exception exception)
                {
                    diagnostics.Error(DiagnosticCodes.ImportFailed, assetPath, MBText.T("复制资源失败：") + exception.Message);
                    continue;
                }

                map[asset.Id] = assetPath;
            }

            AssetDatabase.Refresh();

            HashSet<string> readableAssets = new HashSet<string>(StringComparer.Ordinal);
            if (!string.IsNullOrEmpty(manifest.HandoffPlateAssetId))
            {
                foreach (LayerDef layer in manifest.Layers)
                {
                    readableAssets.Add(layer.AssetId);
                }
            }

            foreach (KeyValuePair<string, string> pair in map)
            {
                ApplySpriteImportSettings(pair.Value, diagnostics, readableAssets.Contains(pair.Key));
            }

            return map;
        }

        private static bool HasRequiredFeature(BundleManifest manifest, string feature)
        {
            for (int i = 0; i < manifest.RequiredFeatures.Count; i++)
            {
                if (string.Equals(manifest.RequiredFeatures[i], feature, StringComparison.Ordinal))
                {
                    return true;
                }
            }

            return false;
        }

        private static string CopyAndImportHandoffOverlay(
            BundleManifest manifest,
            string outputDirectory,
            DiagnosticBag diagnostics)
        {
            if (manifest.Reference == null || string.IsNullOrEmpty(manifest.Reference.AbsolutePath) ||
                !File.Exists(manifest.Reference.AbsolutePath))
            {
                diagnostics.Error(DiagnosticCodes.MissingAsset, "$.reference.handoffImage",
                    MBText.T("handoff-overlay 要求存在可复制的参考帧"));
                return null;
            }

            string assetPath = outputDirectory + "/assets/handoff_overlay.png";
            try
            {
                CopySpritePng(manifest.Reference.AbsolutePath, ToAbsolute(assetPath), manifest.Reference.Alpha);
            }
            catch (Exception exception)
            {
                diagnostics.Error(DiagnosticCodes.ImportFailed, assetPath,
                    MBText.T("复制参考帧合成层失败：") + exception.Message);
                return null;
            }

            AssetDatabase.Refresh();
            ApplySpriteImportSettings(assetPath, diagnostics);
            return assetPath;
        }

        private static void CopySpritePng(string source, string destination, string alpha)
        {
            if (alpha != BundleLoader.BlackPremultipliedAlpha)
            {
                File.Copy(source, destination, true);
                return;
            }

            Texture2D texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                if (!texture.LoadImage(File.ReadAllBytes(source)))
                {
                    throw new InvalidDataException(MBText.T("无法解码预乘 PNG：") + source);
                }

                Color32[] pixels = texture.GetPixels32();
                for (int i = 0; i < pixels.Length; i++)
                {
                    Color32 pixel = pixels[i];
                    if (pixel.a == 255)
                    {
                        continue;
                    }

                    pixels[i] = new Color32(Unpremultiply(pixel.r, pixel.a), Unpremultiply(pixel.g, pixel.a),
                        Unpremultiply(pixel.b, pixel.a), pixel.a);
                }

                texture.SetPixels32(pixels);
                texture.Apply(false);
                File.WriteAllBytes(destination, texture.EncodeToPNG());
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(texture);
            }
        }

        private static byte Unpremultiply(byte channel, byte alpha)
        {
            return alpha == 0 ? (byte)0 : (byte)Math.Min(255, (channel * 255 + alpha / 2) / alpha);
        }

        private static void ApplySpriteImportSettings(string assetPath, DiagnosticBag diagnostics, bool readable = false)
        {
            TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer == null)
            {
                diagnostics.Error(DiagnosticCodes.ImportFailed, assetPath, MBText.T("无法取得 TextureImporter"));
                return;
            }

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = true;
            importer.isReadable = readable;
            importer.mipmapEnabled = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Bilinear;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.maxTextureSize = 8192;
            importer.sRGBTexture = true;
            importer.SaveAndReimport();
        }

        private static List<string> CopyAndImportSequence(
            BundleManifest manifest,
            string outputDirectory,
            DiagnosticBag diagnostics)
        {
            List<string> paths = new List<string>();
            if (manifest.Sequence == null)
            {
                return paths;
            }

            string directory = outputDirectory + "/transition";
            Directory.CreateDirectory(ToAbsolute(directory));

            for (int i = 0; i < manifest.Sequence.AbsoluteFrames.Count; i++)
            {
                string source = manifest.Sequence.AbsoluteFrames[i];
                if (string.IsNullOrEmpty(source) || !File.Exists(source))
                {
                    diagnostics.Error(DiagnosticCodes.MissingAsset, "$.transition.sequence",
                        MBText.T("序列第 ") + i + MBText.T(" 帧不存在，无法复制"));
                    paths.Add(null);
                    continue;
                }

                string assetPath = directory + "/" + Path.GetFileName(source);
                try
                {
                    File.Copy(source, ToAbsolute(assetPath), true);
                }
                catch (Exception exception)
                {
                    diagnostics.Error(DiagnosticCodes.ImportFailed, assetPath, MBText.T("复制序列帧失败：") + exception.Message);
                    paths.Add(null);
                    continue;
                }

                paths.Add(assetPath);
            }

            AssetDatabase.Refresh();

            for (int i = 0; i < paths.Count; i++)
            {
                if (paths[i] != null)
                {
                    ApplySpriteImportSettings(paths[i], diagnostics);
                }
            }

            return paths;
        }

        private static string CreateShellIfNeeded(
            BundleManifest manifest,
            BuiltPrefab built,
            string baseName,
            string versionTag,
            ImportOptions options,
            DiagnosticBag diagnostics)
        {
            string shellPath = options.ShellRoot.TrimEnd('/') + "/" + baseName + "_Shell.prefab";

            if (AssetDatabase.LoadAssetAtPath<GameObject>(shellPath) != null)
            {
                return UpdateExistingShell(manifest, built, shellPath, versionTag, diagnostics);
            }

            Directory.CreateDirectory(ToAbsolute(options.ShellRoot));

            GameObject subtree = AssetDatabase.LoadAssetAtPath<GameObject>(built.PrefabPath);
            if (subtree == null)
            {
                diagnostics.Error(DiagnosticCodes.ImportFailed, built.PrefabPath, MBText.T("无法加载生成的子树 Prefab"));
                return null;
            }

            GameObject shell = new GameObject(baseName + "_Shell", typeof(RectTransform));
            try
            {
                MotionBridgeShell component = shell.AddComponent<MotionBridgeShell>();
                component.bundleFormatVersion = manifest.VersionText;
                component.sourceProjectId = manifest.SourceProjectId;
                component.compositionId = manifest.Composition.Id;
                component.generatedVersion = versionTag;
                component.subtreePrefab = subtree;

                GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(subtree);
                instance.name = "GeneratedRoot";
                instance.transform.SetParent(shell.transform, false);

                PrefabUtility.SaveAsPrefabAsset(shell, shellPath);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(shell);
            }

            return shellPath;
        }

        private static string UpdateExistingShell(
            BundleManifest manifest,
            BuiltPrefab built,
            string shellPath,
            string versionTag,
            DiagnosticBag diagnostics)
        {
            GameObject subtree = AssetDatabase.LoadAssetAtPath<GameObject>(built.PrefabPath);
            if (subtree == null)
            {
                diagnostics.Error(DiagnosticCodes.ImportFailed, built.PrefabPath, MBText.T("无法加载最新生成子树 Prefab"));
                return shellPath;
            }

            GameObject shell = null;
            try
            {
                shell = PrefabUtility.LoadPrefabContents(shellPath);
                MotionBridgeShell component = shell.GetComponent<MotionBridgeShell>();
                if (component == null)
                {
                    diagnostics.Error(DiagnosticCodes.ImportFailed, shellPath,
                        MBText.T("现有外壳缺少 MotionBridgeShell，无法自动挂载最新生成子树"));
                    return shellPath;
                }

                component.bundleFormatVersion = manifest.VersionText;
                component.sourceProjectId = manifest.SourceProjectId;
                component.compositionId = manifest.Composition.Id;
                component.generatedVersion = versionTag;
                component.subtreePrefab = subtree;

                Transform oldGenerated = shell.transform.Find("GeneratedRoot");
                if (oldGenerated != null)
                {
                    UnityEngine.Object.DestroyImmediate(oldGenerated.gameObject);
                }

                GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(subtree);
                instance.name = "GeneratedRoot";
                instance.transform.SetParent(shell.transform, false);
                PrefabUtility.SaveAsPrefabAsset(shell, shellPath);
                diagnostics.Info(DiagnosticCodes.ImportFailed, shellPath,
                    MBText.T("外壳已自动切换到本次最新生成子树，保留外壳根节点上的业务组件和回调"));
                return shellPath;
            }
            catch (Exception exception)
            {
                diagnostics.Error(DiagnosticCodes.ImportFailed, shellPath,
                    MBText.T("更新现有外壳失败：") + exception.Message);
                return shellPath;
            }
            finally
            {
                if (shell != null)
                {
                    PrefabUtility.UnloadPrefabContents(shell);
                }
            }
        }

        private static void RunReferenceComparison(BundleManifest manifest, BuiltPrefab built, ImportResult result)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(built.PrefabPath);
            if (prefab == null)
            {
                result.Diagnostics.Warn(DiagnosticCodes.ReferenceMismatch, built.PrefabPath,
                    MBText.T("无法加载生成的 Prefab，跳过参考帧比对"));
                return;
            }

            CompareResult comparison;
            try
            {
                comparison = ReferenceComparer.Compare(
                    prefab,
                    manifest.Reference.AbsolutePath,
                    (int)Math.Round(manifest.Composition.Width),
                    (int)Math.Round(manifest.Composition.Height),
                    CompareThresholds.CreateDefault());
            }
            catch (Exception exception)
            {
                result.Diagnostics.Warn(DiagnosticCodes.ReferenceMismatch, "$.reference",
                    MBText.T("参考帧比对抛出异常，已跳过：") + exception.Message);
                return;
            }

            result.Comparison = comparison;

            if (!comparison.Rendered)
            {
                // 没有图形设备（例如 -nographics）时降级为警告，不让导入失败。
                result.Diagnostics.Warn(DiagnosticCodes.ReferenceMismatch, "$.reference",
                    MBText.T("无法渲染终态画面，参考帧比对已跳过：") + comparison.Error);
                return;
            }

            string metrics = string.Format(CultureInfo.InvariantCulture,
                MBText.T("参考帧比对：平均通道误差 {0:0.00}/255，99% 分位 {1:0}/255，最大 {2}/255，超阈值像素 {3:0.000}%（阈值 平均≤{4:0.#}、99%≤{5:0.#}）"),
                comparison.MeanChannelError,
                comparison.P99ChannelError,
                comparison.MaxChannelError,
                comparison.PixelMismatchRatio * 100d,
                CompareThresholds.CreateDefault().MeanChannelError,
                CompareThresholds.CreateDefault().P99ChannelError);

            if (comparison.WithinThreshold)
            {
                result.Diagnostics.Info(DiagnosticCodes.ReferenceMismatch, "$.reference", metrics);
            }
            else
            {
                result.Diagnostics.Warn(DiagnosticCodes.ReferenceMismatch, "$.reference",
                    metrics + MBText.T("；超过阈值，交接处可能出现可见跳变，请检查坐标/色彩设置"));
            }
        }

        private static bool HasAccuracyGroundTruth(BundleManifest manifest)
        {
            if (manifest == null)
            {
                return false;
            }

            for (int i = 0; i < manifest.Layers.Count; i++)
            {
                if (manifest.Layers[i].AeScreenCorners != null)
                {
                    return true;
                }
            }

            return false;
        }

        private static void RunAccuracyComparison(BundleManifest manifest, BuiltPrefab built, ImportResult result)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(built.PrefabPath);
            if (prefab == null)
            {
                result.Diagnostics.Warn(DiagnosticCodes.AccuracyMismatch, built.PrefabPath,
                    MBText.T("无法加载生成的 Prefab，跳过 AE/Unity 角点校验"));
                return;
            }

            AccuracyComparison comparison;
            try
            {
                comparison = AccuracyComparer.Compare(prefab, manifest, AccuracyThresholds.CreateDefault());
            }
            catch (Exception exception)
            {
                result.Diagnostics.Warn(DiagnosticCodes.AccuracyMismatch, "$.accuracy",
                    MBText.T("AE/Unity 角点校验抛出异常，已跳过：") + exception.Message);
                return;
            }

            result.Accuracy = comparison;
            if (!comparison.Available)
            {
                result.Diagnostics.Warn(DiagnosticCodes.AccuracyMismatch, "$.accuracy",
                    MBText.T("AE/Unity 角点校验无法完成：") + comparison.Error);
                return;
            }

            string metrics = string.Format(CultureInfo.InvariantCulture,
                MBText.T("AE/Unity 角点误差：图层 {0}，角点 {1}，平均 {2:0.######}px，RMS {3:0.######}px，P99 {4:0.######}px，最大 {5:0.######}px（目标 平均≤{6:0.######}、P99≤{7:0.######}）"),
                comparison.ComparedLayers,
                comparison.ComparedCorners,
                comparison.MeanPixelError,
                comparison.RmsPixelError,
                comparison.P99PixelError,
                comparison.MaxPixelError,
                AccuracyThresholds.CreateDefault().MeanCornerErrorPixels,
                AccuracyThresholds.CreateDefault().P99CornerErrorPixels);

            if (comparison.WithinThreshold)
            {
                result.Diagnostics.Info(DiagnosticCodes.AccuracyMismatch, "$.accuracy", metrics);
            }
            else
            {
                result.Diagnostics.Warn(DiagnosticCodes.AccuracyMismatch, "$.accuracy", metrics);
            }
        }

        private static ImportResult Finish(ImportResult result, BundleManifest manifest)
        {
            result.Success = result.Success && !result.Diagnostics.HasErrors;
            result.ReportPath = WriteReport(result, manifest);
            return result;
        }

        private static string WriteReport(ImportResult result, BundleManifest manifest)
        {
            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            string directory = Path.Combine(projectRoot, "Logs", "MotionBridge");
            Directory.CreateDirectory(directory);

            string stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
            string path = Path.Combine(directory, "import-" + stamp + "-" + Guid.NewGuid().ToString("N") + ".json");

            StringBuilder json = new StringBuilder();
            json.Append("{\n");
            json.Append("  \"schema\": \"feshx.motionbridge.import-report\",\n");
            json.Append("  \"schemaVersion\": \"1.0\",\n");
            json.Append("  \"generatedAt\": ").Append(Quote(DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture))).Append(",\n");
            json.Append("  \"success\": ").Append(result.Success ? "true" : "false").Append(",\n");

            json.Append("  \"bundle\": {\n");
            json.Append("    \"path\": ").Append(Quote(result.BundleDirectory)).Append(",\n");
            json.Append("    \"formatVersion\": ").Append(Quote(manifest != null ? manifest.VersionText : string.Empty)).Append(",\n");
            json.Append("    \"sourceProjectId\": ").Append(Quote(manifest != null ? manifest.SourceProjectId : string.Empty)).Append(",\n");
            json.Append("    \"composition\": ").Append(Quote(result.CompositionName)).Append("\n");
            json.Append("  },\n");

            json.Append("  \"generated\": {\n");
            json.Append("    \"version\": ").Append(Quote(result.VersionTag)).Append(",\n");
            json.Append("    \"directory\": ").Append(Quote(result.OutputDirectory)).Append(",\n");
            json.Append("    \"prefab\": ").Append(Quote(result.PrefabPath)).Append(",\n");
            json.Append("    \"clip\": ").Append(Quote(result.ClipPath)).Append(",\n");
            json.Append("    \"controller\": ").Append(Quote(result.ControllerPath)).Append(",\n");
            json.Append("    \"shell\": ").Append(Quote(result.ShellPath)).Append("\n");
            json.Append("  },\n");

            int layers = manifest != null ? manifest.Layers.Count : 0;
            int assets = manifest != null ? manifest.Assets.Count : 0;
            int tracks = 0;
            int effectLayers = 0;
            int effectHints = 0;
            if (manifest != null)
            {
                for (int i = 0; i < manifest.Layers.Count; i++)
                {
                    tracks += manifest.Layers[i].Tracks.Count;
                    if (manifest.Layers[i].EffectHints.Count > 0)
                    {
                        effectLayers++;
                        effectHints += manifest.Layers[i].EffectHints.Count;
                    }
                }
            }

            json.Append("  \"counts\": {\n");
            json.Append("    \"layers\": ").Append(layers.ToString(CultureInfo.InvariantCulture)).Append(",\n");
            json.Append("    \"assets\": ").Append(assets.ToString(CultureInfo.InvariantCulture)).Append(",\n");
            json.Append("    \"tracks\": ").Append(tracks.ToString(CultureInfo.InvariantCulture)).Append(",\n");
            json.Append("    \"effectLayers\": ").Append(effectLayers.ToString(CultureInfo.InvariantCulture)).Append(",\n");
            json.Append("    \"effectHints\": ").Append(effectHints.ToString(CultureInfo.InvariantCulture)).Append(",\n");
            json.Append("    \"errors\": ").Append(result.Diagnostics.ErrorCount.ToString(CultureInfo.InvariantCulture)).Append(",\n");
            json.Append("    \"warnings\": ").Append(result.Diagnostics.WarningCount.ToString(CultureInfo.InvariantCulture)).Append("\n");
            json.Append("  },\n");

            if (manifest != null && manifest.Sequence != null)
            {
                long estimated = (long)manifest.Sequence.FrameCount *
                                 (long)Math.Round(manifest.Sequence.Width) *
                                 (long)Math.Round(manifest.Sequence.Height) * 4L;

                json.Append("  \"sequence\": {\n");
                json.Append("    \"frames\": ").Append(manifest.Sequence.FrameCount.ToString(CultureInfo.InvariantCulture)).Append(",\n");
                json.Append("    \"fps\": ").Append(manifest.Sequence.Fps.ToString("0.###", CultureInfo.InvariantCulture)).Append(",\n");
                json.Append("    \"pngBytes\": ").Append(manifest.Sequence.TotalBytes.ToString(CultureInfo.InvariantCulture)).Append(",\n");
                json.Append("    \"estimatedMemoryBytes\": ").Append(estimated.ToString(CultureInfo.InvariantCulture)).Append(",\n");
                json.Append("    \"coveredLayers\": ").Append(manifest.Sequence.CoveredLayerIds.Count.ToString(CultureInfo.InvariantCulture)).Append("\n");
                json.Append("  },\n");
            }

            if (manifest != null && manifest.Reference != null)
            {
                CompareResult comparison = result.Comparison;

                json.Append("  \"reference\": {\n");
                json.Append("    \"path\": ").Append(Quote(manifest.Reference.HandoffImage)).Append(",\n");

                if (comparison == null)
                {
                    json.Append("    \"rendered\": false,\n");
                    json.Append("    \"error\": ").Append(Quote(MBText.T("未执行比对"))).Append("\n");
                }
                else
                {
                    json.Append("    \"rendered\": ").Append(comparison.Rendered ? "true" : "false").Append(",\n");
                    json.Append("    \"error\": ").Append(Quote(comparison.Error)).Append(",\n");
                    json.Append("    \"meanChannelError\": ")
                        .Append(comparison.MeanChannelError.ToString("0.####", CultureInfo.InvariantCulture)).Append(",\n");
                    json.Append("    \"p99ChannelError\": ")
                        .Append(comparison.P99ChannelError.ToString("0.####", CultureInfo.InvariantCulture)).Append(",\n");
                    json.Append("    \"maxChannelError\": ")
                        .Append(comparison.MaxChannelError.ToString("0.####", CultureInfo.InvariantCulture)).Append(",\n");
                    json.Append("    \"mismatchRatio\": ")
                        .Append(comparison.PixelMismatchRatio.ToString("0.######", CultureInfo.InvariantCulture)).Append(",\n");
                    json.Append("    \"withinThreshold\": ").Append(comparison.WithinThreshold ? "true" : "false").Append("\n");
                }

                json.Append("  },\n");
            }

            if (result.Accuracy != null)
            {
                AccuracyComparison accuracy = result.Accuracy;
                json.Append("  \"accuracy\": {\n");
                json.Append("    \"sampleTimeSeconds\": ").Append(manifest.Composition.HandoffSeconds.ToString("R", CultureInfo.InvariantCulture)).Append(",\n");
                json.Append("    \"cornerOrder\": [\"TL\",\"TR\",\"BL\",\"BR\"],\n");
                json.Append("    \"available\": ").Append(accuracy.Available ? "true" : "false").Append(",\n");
                json.Append("    \"error\": ").Append(Quote(accuracy.Error)).Append(",\n");
                json.Append("    \"comparedLayers\": ").Append(accuracy.ComparedLayers.ToString(CultureInfo.InvariantCulture)).Append(",\n");
                json.Append("    \"comparedCorners\": ").Append(accuracy.ComparedCorners.ToString(CultureInfo.InvariantCulture)).Append(",\n");
                json.Append("    \"meanPixelError\": ").Append(accuracy.MeanPixelError.ToString("0.######", CultureInfo.InvariantCulture)).Append(",\n");
                json.Append("    \"rmsPixelError\": ").Append(accuracy.RmsPixelError.ToString("0.######", CultureInfo.InvariantCulture)).Append(",\n");
                json.Append("    \"p99PixelError\": ").Append(accuracy.P99PixelError.ToString("0.######", CultureInfo.InvariantCulture)).Append(",\n");
                json.Append("    \"maxPixelError\": ").Append(accuracy.MaxPixelError.ToString("0.######", CultureInfo.InvariantCulture)).Append(",\n");
                json.Append("    \"withinThreshold\": ").Append(accuracy.WithinThreshold ? "true" : "false").Append(",\n");
                json.Append("    \"layers\": [");
                for (int i = 0; i < accuracy.Layers.Count; i++)
                {
                    LayerAccuracyResult layer = accuracy.Layers[i];
                    if (i > 0)
                    {
                        json.Append(',');
                    }

                    json.Append("\n      { \"id\": ").Append(Quote(layer.LayerId))
                        .Append(", \"name\": ").Append(Quote(layer.LayerName))
                        .Append(", \"comparedCorners\": ").Append(layer.ComparedCorners.ToString(CultureInfo.InvariantCulture))
                        .Append(", \"meanPixelError\": ").Append(layer.MeanPixelError.ToString("0.######", CultureInfo.InvariantCulture))
                        .Append(", \"rmsPixelError\": ").Append(layer.RmsPixelError.ToString("0.######", CultureInfo.InvariantCulture))
                        .Append(", \"maxPixelError\": ").Append(layer.MaxPixelError.ToString("0.######", CultureInfo.InvariantCulture))
                        .Append(", \"cornerErrorPixels\": [")
                        .Append(string.Join(",", Array.ConvertAll(layer.CornerErrors, v => v < 0 ? "null" : v.ToString("0.######", CultureInfo.InvariantCulture))))
                        .Append("]")
                        .Append(", \"error\": ").Append(Quote(layer.Error)).Append(" }");
                }

                json.Append(accuracy.Layers.Count > 0 ? "\n    ]\n" : "]\n");
                json.Append("  },\n");
            }

            json.Append("  \"diagnostics\": [");
            for (int i = 0; i < result.Diagnostics.Count; i++)
            {
                Diagnostic diagnostic = result.Diagnostics[i];
                if (i > 0)
                {
                    json.Append(',');
                }

                json.Append("\n    { \"severity\": ").Append(Quote(diagnostic.Severity.ToString()))
                    .Append(", \"code\": ").Append(Quote(diagnostic.Code))
                    .Append(", \"path\": ").Append(Quote(diagnostic.Path))
                    .Append(", \"message\": ").Append(Quote(diagnostic.Message))
                    .Append(" }");
            }

            json.Append(result.Diagnostics.Count > 0 ? "\n  ]\n" : "]\n");
            json.Append("}\n");

            try
            {
                File.WriteAllText(path, json.ToString(), new UTF8Encoding(false));
            }
            catch (Exception exception)
            {
                Debug.LogError(MBText.T("写入导入报告失败：") + exception.Message);
                return null;
            }

            return path;
        }

        private static string Quote(string value)
        {
            if (value == null)
            {
                return "\"\"";
            }

            StringBuilder builder = new StringBuilder(value.Length + 2);
            builder.Append('"');
            for (int i = 0; i < value.Length; i++)
            {
                char c = value[i];
                switch (c)
                {
                    case '"':
                        builder.Append("\\\"");
                        break;
                    case '\\':
                        builder.Append("\\\\");
                        break;
                    case '\n':
                        builder.Append("\\n");
                        break;
                    case '\r':
                        builder.Append("\\r");
                        break;
                    case '\t':
                        builder.Append("\\t");
                        break;
                    default:
                        if (c < 0x20)
                        {
                            builder.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                        }
                        else
                        {
                            builder.Append(c);
                        }

                        break;
                }
            }

            builder.Append('"');
            return builder.ToString();
        }

        private static string MakeUniqueFileName(string fileName, HashSet<string> used)
        {
            string name = string.IsNullOrEmpty(fileName) ? "asset.png" : fileName;
            if (used.Add(name))
            {
                return name;
            }

            string stem = Path.GetFileNameWithoutExtension(name);
            string extension = Path.GetExtension(name);
            int suffix = 2;
            while (true)
            {
                string candidate = stem + "_" + suffix.ToString(CultureInfo.InvariantCulture) + extension;
                if (used.Add(candidate))
                {
                    return candidate;
                }

                suffix++;
            }
        }

        public static string ToAbsolute(string assetPath)
        {
            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            return Path.Combine(projectRoot, assetPath.Replace('/', Path.DirectorySeparatorChar));
        }
    }
}
