using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.UI;
using FeshX.MotionBridge.Editor.Bundle;

namespace FeshX.MotionBridge.Editor.Build
{
    public sealed class LayerNode
    {
        public LayerDef Layer;
        public GameObject GameObject;
        public string Path;
    }

    public sealed class BuiltPrefab
    {
        public string PrefabPath;
        public string ClipPath;
        public string ControllerPath;
        public readonly List<string> NodeIds = new List<string>();
    }

    /// <summary>
    /// 把 bundle 的图层列表转换成 uGUI 层级与 AnimationClip。
    /// 坐标约定见方案第 6 节：AE 左上角原点、Y 向下；锚点即 AE position 的落点。
    /// </summary>
    public static class PrefabBuilder
    {
        public static BuiltPrefab Build(
            BundleManifest manifest,
            string generatedDirectory,
            Dictionary<string, string> spriteAssetPaths,
            List<string> sequenceFramePaths,
            string handoffOverlayPath,
            DiagnosticBag diagnostics)
        {
            CompositionDef composition = manifest.Composition;

            bool layeredHandoff = !string.IsNullOrEmpty(manifest.HandoffPlateAssetId);
            List<LayerDef> ordered = new List<LayerDef>(manifest.Layers);
            // AE 中 orderTopFirst = 1 是最上层；uGUI 中同级后加入的绘制在上面。
            Vector3 normal = Vector3.zero;
            Vector3 eye = Vector3.zero;
            bool sortByDepth = layeredHandoff && ordered.Count > 1 && manifest.Camera != null;
            if (sortByDepth)
            {
                eye = ToVector3(manifest.Camera.Position);
                var first = ordered[0].Transform3D;
                normal = Vector3.Cross(ToVector3(first.BasisX).normalized,
                    ToVector3(first.BasisY).normalized).normalized;
                sortByDepth = ordered.TrueForAll(layer =>
                    Mathf.Abs(Vector3.Dot(ToVector3(layer.Transform3D.BasisX).normalized, normal)) < 0.00001f &&
                    Mathf.Abs(Vector3.Dot(ToVector3(layer.Transform3D.BasisY).normalized, normal)) < 0.00001f);
            }
            if (layeredHandoff && ordered.Count > 1 && !sortByDepth)
            {
                diagnostics.Warn(DiagnosticCodes.UnsupportedFeature, "$.layers",
                    MBText.T("按钮平面不平行，当前使用 AE 图层列表排序。请核对重叠区域的遮挡和点击。"));
            }
            ordered.Sort((a, b) =>
            {
                if (sortByDepth)
                {
                    // Along a shared viewing ray, parallel planes are encountered in order of distance from the eye.
                    float aDepth = Mathf.Abs(Vector3.Dot(ToVector3(a.Transform3D.Origin) - eye, normal));
                    float bDepth = Mathf.Abs(Vector3.Dot(ToVector3(b.Transform3D.Origin) - eye, normal));
                    int depthOrder = bDepth.CompareTo(aDepth);
                    if (depthOrder != 0) return depthOrder;
                }
                return b.OrderTopFirst.CompareTo(a.OrderTopFirst);
            });

            GameObject root = new GameObject(composition.Name, typeof(RectTransform));
            try
            {
                bool is3D = manifest.Camera != null;
                Canvas canvas = root.AddComponent<Canvas>();

                if (is3D)
                {
                    // 3D 路径：世界空间画布 + 透视相机。1 世界单位 = 1 合成像素，
                    // 相机放在 AE 相机的位置、用 zoom 换算出的视场角。
                    canvas.renderMode = RenderMode.WorldSpace;

                    RectTransform rootRect = (RectTransform)root.transform;
                    rootRect.sizeDelta = new Vector2((float)composition.Width, (float)composition.Height);
                    rootRect.pivot = new Vector2(0.5f, 0.5f);
                    rootRect.localPosition = Vector3.zero;

                    GameObject cameraObject = new GameObject("MotionBridgeCamera");
                    cameraObject.transform.SetParent(root.transform, false);
                    Camera camera = cameraObject.AddComponent<Camera>();
                    camera.orthographic = false;
                    camera.fieldOfView = ThreeDMath.ZoomToVerticalFov(
                        (float)manifest.Camera.Zoom, (float)composition.Height);
                    camera.nearClipPlane = (float)manifest.Camera.NearClip;
                    camera.farClipPlane = (float)manifest.Camera.FarClip;
                    camera.clearFlags = CameraClearFlags.SolidColor;
                    camera.backgroundColor = new Color(0f, 0f, 0f, 0f);
                    camera.transform.localPosition = ThreeDMath.PointToUnity(
                        ToVector3(manifest.Camera.Position),
                        (float)composition.Width,
                        (float)composition.Height);
                    camera.transform.localRotation = manifest.Camera.HasWorldBasis
                        ? ThreeDMath.CameraBasisToUnity(ToVector3(manifest.Camera.BasisY), ToVector3(manifest.Camera.BasisZ))
                        : Quaternion.identity;

                    canvas.worldCamera = camera;
                    if (layeredHandoff)
                    {
                        AddHandoffPlate(camera, composition, (float)manifest.Camera.Zoom,
                            spriteAssetPaths[manifest.HandoffPlateAssetId]);
                    }
                    root.AddComponent<GraphicRaycaster>();
                }
                else
                {
                    canvas.renderMode = RenderMode.ScreenSpaceOverlay;

                    CanvasScaler scaler = root.AddComponent<CanvasScaler>();
                    scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                    scaler.referenceResolution = new Vector2((float)composition.Width, (float)composition.Height);
                    scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
                    scaler.matchWidthOrHeight = 0f;

                    root.AddComponent<GraphicRaycaster>();
                }

                HashSet<string> usedNames = new HashSet<string>(StringComparer.Ordinal);
                List<LayerNode> nodes = new List<LayerNode>();
                List<Button> buttons = new List<Button>();

                for (int i = 0; i < ordered.Count; i++)
                {
                    LayerDef layer = ordered[i];
                    LayerNode node = CreateLayerNode(root, layer, usedNames, spriteAssetPaths, generatedDirectory, diagnostics, is3D, layeredHandoff);
                    if (node == null)
                    {
                        diagnostics.Error(DiagnosticCodes.ImportFailed, "$.layers",
                            MBText.T("图层 \"") + layer.Id + MBText.T("\" 生成失败"));
                        return null;
                    }

                    nodes.Add(node);
                    if (layer.IsButton)
                    {
                        Button button = node.GameObject.GetComponent<Button>();
                        if (button != null)
                        {
                            buttons.Add(button);
                        }
                    }
                }

                if (!string.IsNullOrEmpty(handoffOverlayPath))
                {
                    CreateHandoffOverlay(root, composition, handoffOverlayPath, diagnostics);
                }

                MotionBridgeSequencePlayer sequencePlayer = null;
                if (manifest.Sequence != null)
                {
                    sequencePlayer = CreateSequenceOverlay(root, manifest, sequenceFramePaths, diagnostics);
                    if (sequencePlayer == null)
                    {
                        return null;
                    }

                    PlaceSequenceOverlay(sequencePlayer, manifest, nodes);
                }

                string baseName = SanitizeFileName(composition.Name);
                string prefabPath = generatedDirectory + "/" + baseName + ".prefab";
                string clipPath = generatedDirectory + "/" + baseName + ".anim";
                string controllerPath = generatedDirectory + "/" + baseName + ".controller";

                AnimationClip clip = BuildClip(manifest, nodes, clipPath, diagnostics);
                if (clip == null)
                {
                    return null;
                }

                AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
                controller.AddMotion(clip);

                Animator animator = root.AddComponent<Animator>();
                animator.runtimeAnimatorController = controller;
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                animator.updateMode = AnimatorUpdateMode.Normal;

                MotionBridgePlayback playback = root.AddComponent<MotionBridgePlayback>();
                playback.handoffSeconds = (float)(composition.HandoffSeconds - composition.RangeStartSeconds);
                playback.interactableButtons = buttons.ToArray();
                playback.sequence = sequencePlayer;
                playback.coveredNodes = ResolveCoveredNodes(manifest, nodes);

                GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, prefabPath);

                BuiltPrefab built = new BuiltPrefab
                {
                    PrefabPath = prefabPath,
                    ClipPath = clipPath,
                    ControllerPath = controllerPath
                };

                for (int i = 0; i < nodes.Count; i++)
                {
                    built.NodeIds.Add(nodes[i].Layer.Id);
                }

                if (saved == null)
                {
                    diagnostics.Error(DiagnosticCodes.ImportFailed, prefabPath, MBText.T("保存 Prefab 失败"));
                    return null;
                }

                return built;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void AddHandoffPlate(Camera camera, CompositionDef composition, float distance, string spritePath)
        {
            GameObject plate = new GameObject("MotionBridge Handoff Plate", typeof(RectTransform), typeof(Image));
            RectTransform rect = (RectTransform)plate.transform;
            rect.SetParent(camera.transform, false);
            rect.sizeDelta = new Vector2((float)composition.Width, (float)composition.Height);
            rect.localPosition = Vector3.forward * distance;

            Image image = plate.GetComponent<Image>();
            image.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(spritePath);
            image.raycastTarget = false;
        }

        private static void CreateHandoffOverlay(
            GameObject root,
            CompositionDef composition,
            string assetPath,
            DiagnosticBag diagnostics)
        {
            Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
            if (sprite == null)
            {
                diagnostics.Error(DiagnosticCodes.ImportFailed, assetPath,
                    MBText.T("无法加载 handoff-overlay 参考帧 Sprite"));
                return;
            }

            GameObject overlay = new GameObject("HandoffComposite", typeof(RectTransform));
            overlay.transform.SetParent(root.transform, false);

            RectTransform rect = (RectTransform)overlay.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            rect.pivot = new Vector2(0.5f, 0.5f);

            Image image = overlay.AddComponent<Image>();
            image.sprite = sprite;
            image.type = Image.Type.Simple;
            image.preserveAspect = false;
            image.raycastTarget = false;
        }

        private static MotionBridgeSequencePlayer CreateSequenceOverlay(
            GameObject root,
            BundleManifest manifest,
            List<string> framePaths,
            DiagnosticBag diagnostics)
        {
            SequenceDef sequence = manifest.Sequence;

            if (framePaths == null || framePaths.Count != sequence.FrameCount)
            {
                diagnostics.Error(DiagnosticCodes.ImportFailed, "$.transition.sequence",
                    MBText.T("复制后的序列帧数量与声明不一致"));
                return null;
            }

            Sprite[] sprites = new Sprite[framePaths.Count];
            for (int i = 0; i < framePaths.Count; i++)
            {
                if (string.IsNullOrEmpty(framePaths[i]))
                {
                    diagnostics.Error(DiagnosticCodes.MissingAsset, "$.transition.sequence",
                        MBText.T("第 ") + i + MBText.T(" 帧没有可用的导入结果"));
                    return null;
                }

                sprites[i] = AssetDatabase.LoadAssetAtPath<Sprite>(framePaths[i]);
                if (sprites[i] == null)
                {
                    diagnostics.Error(DiagnosticCodes.ImportFailed, framePaths[i],
                        MBText.T("无法取得序列帧 Sprite"));
                    return null;
                }
            }

            GameObject overlay = new GameObject("TransitionSequence", typeof(RectTransform));
            overlay.transform.SetParent(root.transform, false);

            RectTransform rect = (RectTransform)overlay.transform;

            if (sequence.HasBakedRect)
            {
                // 局部烘焙：覆盖层正好落在合成坐标里的烘焙矩形上（AE 左上原点、Y 向下）。
                rect.anchorMin = new Vector2(0f, 1f);
                rect.anchorMax = new Vector2(0f, 1f);
                rect.pivot = new Vector2(0f, 1f);
                rect.anchoredPosition = new Vector2(
                    (float)sequence.BakedRect[0],
                    -(float)sequence.BakedRect[1]);
                rect.sizeDelta = new Vector2(
                    (float)sequence.BakedRect[2],
                    (float)sequence.BakedRect[3]);
            }
            else
            {
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.one;
                rect.offsetMin = Vector2.zero;
                rect.offsetMax = Vector2.zero;
                rect.pivot = new Vector2(0.5f, 0.5f);
            }

            Image image = overlay.AddComponent<Image>();
            image.sprite = sprites[0];
            image.type = Image.Type.Simple;
            image.preserveAspect = false;
            image.raycastTarget = false;

            MotionBridgeSequencePlayer player = overlay.AddComponent<MotionBridgeSequencePlayer>();
            player.frames = sprites;
            player.framesPerSecond = (float)sequence.Fps;
            player.startSeconds = (float)(sequence.StartSeconds - manifest.Composition.RangeStartSeconds);
            player.target = image;

            // 静止时序列隐藏：否则实例化后第一帧会盖在终态 UI 上。
            overlay.SetActive(false);

            return player;
        }

        /// <summary>
        /// 局部烘焙时把覆盖层插到“最上面那个被覆盖层”的位置，
        /// 让未被覆盖、且位于烘焙组之上的层继续画在覆盖层之上。
        /// </summary>
        private static void PlaceSequenceOverlay(
            MotionBridgeSequencePlayer player,
            BundleManifest manifest,
            List<LayerNode> nodes)
        {
            SequenceDef sequence = manifest.Sequence;
            if (sequence == null || sequence.CoveredLayerIds.Count == 0)
            {
                return;
            }

            int highest = -1;
            for (int i = 0; i < sequence.CoveredLayerIds.Count; i++)
            {
                string id = sequence.CoveredLayerIds[i];
                for (int k = 0; k < nodes.Count; k++)
                {
                    if (nodes[k].Layer.Id != id)
                    {
                        continue;
                    }

                    int index = nodes[k].GameObject.transform.GetSiblingIndex();
                    if (index > highest)
                    {
                        highest = index;
                    }

                    break;
                }
            }

            if (highest >= 0)
            {
                player.transform.SetSiblingIndex(highest + 1);
            }
        }

        /// <summary>
        /// 未声明 coveredLayerIds 时视为序列覆盖整幅画面，播放期间隐藏全部终态层；
        /// 声明了则只隐藏被覆盖的那些层。
        /// </summary>
        private static MotionBridgeNode[] ResolveCoveredNodes(BundleManifest manifest, List<LayerNode> nodes)
        {
            if (manifest.Sequence == null)
            {
                return new MotionBridgeNode[0];
            }

            if (manifest.Sequence.CoveredLayerIds.Count == 0)
            {
                MotionBridgeNode[] all = new MotionBridgeNode[nodes.Count];
                for (int i = 0; i < nodes.Count; i++)
                {
                    all[i] = nodes[i].GameObject.GetComponent<MotionBridgeNode>();
                }

                return all;
            }

            List<MotionBridgeNode> covered = new List<MotionBridgeNode>();
            for (int i = 0; i < manifest.Sequence.CoveredLayerIds.Count; i++)
            {
                string id = manifest.Sequence.CoveredLayerIds[i];
                for (int k = 0; k < nodes.Count; k++)
                {
                    if (nodes[k].Layer.Id == id)
                    {
                        covered.Add(nodes[k].GameObject.GetComponent<MotionBridgeNode>());
                        break;
                    }
                }
            }

            return covered.ToArray();
        }

        /// <summary>用 AE 采样出的仿射基还原 3D 平面的位置、旋转与缩放。</summary>
        private static void ApplyTransform3D(RectTransform rect, LayerDef layer)
        {
            RectTransform parent = (RectTransform)rect.parent;
            float width = parent.sizeDelta.x;
            float height = parent.sizeDelta.y;

            Vector3 position;
            Quaternion rotation;
            Vector3 scale;
            ThreeDMath.BasisToTrs(
                ToVector3(layer.Transform3D.Origin),
                ToVector3(layer.Transform3D.BasisX),
                ToVector3(layer.Transform3D.BasisY),
                ToVector3(layer.Transform3D.BasisZ),
                width,
                height,
                out position,
                out rotation,
                out scale);

            rect.localPosition = position;
            rect.localRotation = rotation;
            rect.localScale = scale;
        }

        private static Vector3 ToVector3(double[] values)
        {
            return new Vector3((float)values[0], (float)values[1], (float)values[2]);
        }

        private static LayerNode CreateLayerNode(
            GameObject root,
            LayerDef layer,
            HashSet<string> usedNames,
            Dictionary<string, string> spriteAssetPaths,
            string generatedDirectory,
            DiagnosticBag diagnostics,
            bool is3D,
            bool alphaHitTest)
        {
            if (layer.LocalImageRect == null || layer.Anchor == null || layer.Snapshot == null)
            {
                return null;
            }

            string nodeName = MakeUniqueName(layer.Name, layer.Id, usedNames);
            GameObject gameObject = new GameObject(nodeName, typeof(RectTransform));
            gameObject.transform.SetParent(root.transform, false);

            RectTransform rect = (RectTransform)gameObject.transform;

            double left = layer.LocalImageRect[0];
            double top = layer.LocalImageRect[1];
            double width = layer.LocalImageRect[2];
            double height = layer.LocalImageRect[3];

            // pivot = ((ax-left)/w, 1-(ay-top)/h)，见方案第 6 节第 3 条。
            float pivotX = (float)((layer.Anchor[0] - left) / width);
            float pivotY = (float)(1d - (layer.Anchor[1] - top) / height);
            rect.pivot = new Vector2(pivotX, pivotY);
            rect.sizeDelta = new Vector2((float)width, (float)height);

            if (is3D)
            {
                // 世界空间画布以中心为锚；2D 层贴在 z=0 平面，3D 层用仿射基还原。
                rect.anchorMin = new Vector2(0.5f, 0.5f);
                rect.anchorMax = new Vector2(0.5f, 0.5f);

                if (layer.Is3D && layer.Transform3D != null)
                {
                    ApplyTransform3D(rect, layer);
                }
                else
                {
                    float widthUnits = ((RectTransform)root.transform).sizeDelta.x;
                    float heightUnits = ((RectTransform)root.transform).sizeDelta.y;

                    rect.anchoredPosition3D = new Vector3(
                        (float)layer.Snapshot.Position[0] - widthUnits * 0.5f,
                        heightUnits * 0.5f - (float)layer.Snapshot.Position[1],
                        0f);
                    rect.localScale = new Vector3(
                        (float)(layer.Snapshot.ScalePercent[0] / 100d),
                        (float)(layer.Snapshot.ScalePercent[1] / 100d),
                        1f);
                    rect.localRotation = Quaternion.Euler(0f, 0f, (float)(-layer.Snapshot.RotationDegrees));
                }
            }
            else
            {
                rect.anchorMin = new Vector2(0f, 1f);
                rect.anchorMax = new Vector2(0f, 1f);

                Vector2 position = new Vector2(
                    (float)layer.Snapshot.Position[0],
                    (float)(-layer.Snapshot.Position[1]));
                rect.anchoredPosition = position;
                rect.localScale = new Vector3(
                    (float)(layer.Snapshot.ScalePercent[0] / 100d),
                    (float)(layer.Snapshot.ScalePercent[1] / 100d),
                    1f);
                rect.localEulerAngles = new Vector3(0f, 0f, (float)(-layer.Snapshot.RotationDegrees));
            }

            if (!string.IsNullOrEmpty(layer.AssetId))
            {
                string spritePath;
                if (!spriteAssetPaths.TryGetValue(layer.AssetId, out spritePath))
                {
                    diagnostics.Error(DiagnosticCodes.MissingAsset, "$.layers", MBText.T("找不到资源 \"") + layer.AssetId + "\"");
                    UnityEngine.Object.DestroyImmediate(gameObject);
                    return null;
                }

                Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(spritePath);
                if (sprite == null)
                {
                    diagnostics.Error(DiagnosticCodes.ImportFailed, spritePath,
                        MBText.T("无法从导入结果中取得 Sprite；请确认导入设置为 Sprite (Single)"));
                    UnityEngine.Object.DestroyImmediate(gameObject);
                    return null;
                }

                Image image = gameObject.AddComponent<Image>();
                image.sprite = sprite;
                image.type = Image.Type.Simple;
                image.preserveAspect = false;
                image.raycastTarget = layer.IsButton;
                ApplyShaderEffects(image, layer, generatedDirectory, diagnostics);

                if (layer.IsButton)
                {
                    Button button = gameObject.AddComponent<Button>();
                    button.targetGraphic = image;
                    button.navigation = new Navigation { mode = Navigation.Mode.None };
                }
            }

            CanvasGroup group = gameObject.AddComponent<CanvasGroup>();
            group.alpha = (float)(layer.Snapshot.OpacityPercent / 100d);
            group.blocksRaycasts = layer.IsButton;
            group.interactable = layer.IsButton;

            MotionBridgeNode node = gameObject.AddComponent<MotionBridgeNode>();
            node.layerId = layer.Id;
            node.sourceName = layer.Name;
            node.UseAlphaHitTest = alphaHitTest && layer.IsButton;

            return new LayerNode
            {
                Layer = layer,
                GameObject = gameObject,
                Path = nodeName
            };
        }

        private static void ApplyShaderEffects(
            Image image,
            LayerDef layer,
            string generatedDirectory,
            DiagnosticBag diagnostics)
        {
            if (image == null || layer == null || layer.OutputMode == "baked_visual")
            {
                return;
            }

            for (int i = 0; i < layer.EffectHints.Count; i++)
            {
                EffectHintDef hint = layer.EffectHints[i];
                if (hint == null || hint.Kind != "fill" || hint.Strategy != "shader_candidate" ||
                    hint.Color == null || hint.Color.Length < 3)
                {
                    continue;
                }

                Shader shader = Shader.Find("FeshX/MotionBridge/Fill");
                if (shader == null)
                {
                    diagnostics.Warn(DiagnosticCodes.UnsupportedFeature, "$.layers[" + layer.Id + "].effectHints",
                        MBText.T("找不到 Fill Shader，图层将保留原始素材并使用 Unity 默认材质"));
                    return;
                }

                Material material = new Material(shader);
                material.name = SanitizeFileName(layer.Id) + "_Fill";
                material.SetColor("_FillColor", new Color(
                    Mathf.Clamp01((float)hint.Color[0]),
                    Mathf.Clamp01((float)hint.Color[1]),
                    Mathf.Clamp01((float)hint.Color[2]), 1f));
                material.SetFloat("_FillWeight", 1f);

                string materialPath = AssetDatabase.GenerateUniqueAssetPath(
                    generatedDirectory.TrimEnd('/') + "/" + material.name + ".mat");
                AssetDatabase.CreateAsset(material, materialPath);
                image.material = material;
                return;
            }
        }

        private static AnimationClip BuildClip(
            BundleManifest manifest,
            List<LayerNode> nodes,
            string clipPath,
            DiagnosticBag diagnostics)
        {
            float fps = (float)manifest.Composition.Fps;

            List<EditorCurveBinding> bindings = new List<EditorCurveBinding>();
            List<AnimationCurve> curves = new List<AnimationCurve>();
            List<AnimationUtility.TangentMode> modes = new List<AnimationUtility.TangentMode>();
            List<string> properties = new List<string>();

            for (int i = 0; i < nodes.Count; i++)
            {
                LayerNode node = nodes[i];
                LayerDef layer = node.Layer;

                if (layer.Is3D)
                {
                    if (layer.Tracks.Count > 0)
                    {
                        diagnostics.Warn(DiagnosticCodes.UnsupportedFeature, "$.layers",
                            MBText.T("3D 图层 \"") + layer.Id + MBText.T("\" 的动画轨道尚未实现；本次只重建终态"));
                    }

                    continue;
                }

                for (int t = 0; t < layer.Tracks.Count; t++)
                {
                    TrackDef track = layer.Tracks[t];
                    AnimationUtility.TangentMode mode = IsHold(track.Interpolation)
                        ? AnimationUtility.TangentMode.Constant
                        : AnimationUtility.TangentMode.Linear;

                    switch (track.Property)
                    {
                        case "position":
                            AddCurve(bindings, curves, modes, properties,
                                EditorCurveBinding.FloatCurve(node.Path, typeof(RectTransform), "m_AnchoredPosition.x"),
                                BuildCurve(track, 0, 1d), mode, "position.x");
                            AddCurve(bindings, curves, modes, properties,
                                EditorCurveBinding.FloatCurve(node.Path, typeof(RectTransform), "m_AnchoredPosition.y"),
                                BuildCurve(track, 1, -1d), mode, "position.y");
                            break;

                        case "scale":
                            AddCurve(bindings, curves, modes, properties,
                                EditorCurveBinding.FloatCurve(node.Path, typeof(RectTransform), "m_LocalScale.x"),
                                BuildCurve(track, 0, 0.01d), mode, "scale.x");
                            AddCurve(bindings, curves, modes, properties,
                                EditorCurveBinding.FloatCurve(node.Path, typeof(RectTransform), "m_LocalScale.y"),
                                BuildCurve(track, 1, 0.01d), mode, "scale.y");
                            break;

                        case "rotation":
                            AddCurve(bindings, curves, modes, properties,
                                EditorCurveBinding.FloatCurve(node.Path, typeof(RectTransform), "localEulerAnglesRaw.z"),
                                BuildCurve(track, 0, -1d), mode, "rotation.z");
                            break;

                        case "opacity":
                            AddCurve(bindings, curves, modes, properties,
                                EditorCurveBinding.FloatCurve(node.Path, typeof(CanvasGroup), "m_Alpha"),
                                BuildCurve(track, 0, 0.01d), mode, "opacity");
                            break;
                    }
                }
            }

            AnimationClip clip = new AnimationClip();
            clip.name = manifest.Composition.Name;
            clip.frameRate = fps > 0f ? fps : 30f;

            if (bindings.Count == 0)
            {
                diagnostics.Warn(DiagnosticCodes.BadSamples, "$.layers",
                    MBText.T("bundle 中没有任何动画轨道，生成的剪辑为空"));
            }
            else
            {
                AnimationUtility.SetEditorCurves(clip, bindings.ToArray(), curves.ToArray());

                // 切线模式必须在写入后重新读取曲线再设置，否则会被 SetEditorCurves 覆盖。
                for (int i = 0; i < bindings.Count; i++)
                {
                    AnimationCurve curve = AnimationUtility.GetEditorCurve(clip, bindings[i]);
                    if (curve == null)
                    {
                        continue;
                    }

                    for (int k = 0; k < curve.length; k++)
                    {
                        AnimationUtility.SetKeyLeftTangentMode(curve, k, modes[i]);
                        AnimationUtility.SetKeyRightTangentMode(curve, k, modes[i]);
                    }

                    AnimationUtility.SetEditorCurve(clip, bindings[i], curve);
                }
            }

            AssetDatabase.CreateAsset(clip, clipPath);
            return clip;
        }

        private static void AddCurve(
            List<EditorCurveBinding> bindings,
            List<AnimationCurve> curves,
            List<AnimationUtility.TangentMode> modes,
            List<string> properties,
            EditorCurveBinding binding,
            AnimationCurve curve,
            AnimationUtility.TangentMode mode,
            string property)
        {
            bindings.Add(binding);
            curves.Add(curve);
            modes.Add(mode);
            properties.Add(property);
        }

        private static AnimationCurve BuildCurve(TrackDef track, int valueIndex, double scale)
        {
            Keyframe[] keys = new Keyframe[track.Samples.Count];
            for (int i = 0; i < track.Samples.Count; i++)
            {
                SampleDef sample = track.Samples[i];
                keys[i] = new Keyframe((float)sample.Time, (float)(sample.Values[valueIndex] * scale));
            }

            return new AnimationCurve(keys);
        }

        private static bool IsHold(string interpolation)
        {
            return interpolation == "hold" || interpolation == "sampled_hold";
        }

        private static string MakeUniqueName(string displayName, string id, HashSet<string> used)
        {
            string baseName = string.IsNullOrEmpty(displayName) ? id : displayName;
            baseName = baseName.Replace('/', '_').Replace('\\', '_').Trim();

            if (baseName.Length == 0)
            {
                baseName = "layer";
            }

            string name = baseName;
            int suffix = 2;
            while (!used.Add(name))
            {
                name = baseName + "_" + suffix.ToString(CultureInfo.InvariantCulture);
                suffix++;
            }

            return name;
        }

        public static string SanitizeFileName(string raw)
        {
            if (string.IsNullOrEmpty(raw))
            {
                return "Composition";
            }

            char[] invalid = Path.GetInvalidFileNameChars();
            System.Text.StringBuilder builder = new System.Text.StringBuilder(raw.Length);
            for (int i = 0; i < raw.Length; i++)
            {
                char c = raw[i];
                bool bad = false;
                for (int k = 0; k < invalid.Length; k++)
                {
                    if (invalid[k] == c)
                    {
                        bad = true;
                        break;
                    }
                }

                builder.Append(bad ? '_' : c);
            }

            string result = builder.ToString().Trim();
            return result.Length == 0 ? "Composition" : result;
        }
    }
}
