using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace FeshX.MotionBridge.Editor.Menu
{
    /// <summary>Imports an AE work-area sample as an editable transform hierarchy.</summary>
    public static class SampledMotionImport
    {
        [MenuItem("Tools/FeshX MotionBridge/从选中的运动 JSON 创建变换层级", false, 2)]
        private static void ImportSelected()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || !(Selection.activeObject is TextAsset json))
            {
                EditorUtility.DisplayDialog("MotionBridge", "请在编辑模式下，在 Project 窗口选中 AE 导出的运动 JSON。", "确定");
                return;
            }

            try
            {
                var root = CreateHierarchy(json);
                Undo.RegisterCreatedObjectUndo(root, "Import MotionBridge transforms");
                Selection.activeGameObject = root;
                Debug.Log("运动层级已创建。按图层绑定素材。相机默认关闭，各合成的嵌套关系需要单独连接。", root);
            }
            catch (Exception ex)
            {
                EditorUtility.DisplayDialog("MotionBridge", "无法导入运动数据。\n" + ex.Message, "确定");
            }
        }

        public static GameObject CreateHierarchy(TextAsset source)
        {
            if (!source) throw new ArgumentNullException(nameof(source));
            var clip = MotionBridgeMotionClip.Parse(source.text);
            var root = new GameObject("MotionBridge " + source.name);
            try
            {
                var player = root.AddComponent<MotionBridgeSamplePlayer>();
                player.source = source;
                var targets = new List<MotionBridgeSamplePlayer.Target>();
                foreach (var pass in clip.passes)
                {
                    var comp = new GameObject(pass.name, typeof(RectTransform), typeof(Canvas));
                    comp.transform.SetParent(root.transform, false);
                    var canvas = comp.GetComponent<Canvas>();
                    canvas.renderMode = RenderMode.WorldSpace;
                    var rect = (RectTransform)comp.transform;
                    rect.sizeDelta = new Vector2(pass.width, pass.height);
                    rect.localPosition = Vector3.zero;
                    rect.localScale = Vector3.one;

                    var layers = (MotionBridgeMotionClip.Node[])pass.nodes.Clone();
                    Array.Sort(layers, (a, b) => b.index.CompareTo(a.index));
                    foreach (var node in layers)
                    {
                        var binding = new MotionBridgeSamplePlayer.Target { passId = pass.id, index = node.index };
                        targets.Add(binding);
                        string name = node.index + " " + node.name;
                        if (node.kind == MotionBridgeMotionClip.Node.Camera)
                        {
                            var camera = new GameObject(name, typeof(Camera)).GetComponent<Camera>();
                            camera.transform.SetParent(root.transform, false);
                            camera.enabled = false;
                            camera.nearClipPlane = .1f;
                            camera.farClipPlane = 100000;
                            canvas.worldCamera = binding.camera = camera;
                        }
                        else
                        {
                            var obj = new GameObject(name, typeof(RectTransform), typeof(CanvasGroup));
                            obj.transform.SetParent(comp.transform, false);
                            binding.plane = (RectTransform)obj.transform;
                            binding.opacity = obj.GetComponent<CanvasGroup>();
                        }
                    }
                }
                player.targets = targets.ToArray();
                player.Seek(0);
                return root;
            }
            catch
            {
                UnityEngine.Object.DestroyImmediate(root);
                throw;
            }
        }
    }
}
