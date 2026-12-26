using System.IO;
using UnityEditor;
using UnityEngine;
using FeshX.MotionBridge.Editor.Build;
using FeshX.MotionBridge.Editor.Demo;
using FeshX.MotionBridge.Editor.Verify;

namespace FeshX.MotionBridge.Editor.Menu
{
    /// <summary>
    /// 日常使用者的唯一入口：选一个 bundle 目录，点“导入”。
    /// 其余能力（逐帧预览、生成 Demo 场景、打开报告）都在同一窗口里，
    /// 不需要记命令行、也不需要改脚本。
    /// </summary>
    public sealed class MotionBridgeWindow : EditorWindow
    {
        private const string BundleKey = "FeshX.MotionBridge.Window.Bundle";
        private const string OutputKey = "FeshX.MotionBridge.Window.Output";

        private string _bundlePath;
        private string _outputRoot = "Assets/Generated";
        private Vector2 _scroll;
        private Vector2 _windowScroll;
        private ImportResult _lastResult;
        private bool _reportInChinese;
        private TextAsset _motion;

        [MenuItem("Tools/FeshX MotionBridge/Open Window · 打开窗口 %#m", false, 0)]
        public static void Open()
        {
            MotionBridgeWindow window = GetWindow<MotionBridgeWindow>("MotionBridge");
            window.minSize = new Vector2(460f, 420f);
            window.Show();
        }

        [MenuItem("Tools/FeshX MotionBridge/Import Bundle · 导入 Bundle…", false, 1)]
        public static void ImportQuick()
        {
            Open();
        }

        private void OnEnable()
        {
            _bundlePath = EditorPrefs.GetString(BundleKey, "");
            _outputRoot = EditorPrefs.GetString(OutputKey, "Assets/Generated");
        }

        private void OnGUI()
        {
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                GUILayout.Label("MotionBridge    |    AE → Unity 3D", EditorStyles.boldLabel);
                GUILayout.FlexibleSpace();
                GUILayout.Label(MBText.T("语言"), EditorStyles.miniLabel);
                var current = MBText.Mode;
                var next = (MBText.Language)EditorGUILayout.Popup((int)current, MBText.Labels,
                    EditorStyles.toolbarPopup, GUILayout.Width(105f));
                if (current != next)
                {
                    MBText.Mode = next;
                    Repaint();
                }
            }
            using (var scroll = new EditorGUILayout.ScrollViewScope(_windowScroll))
            {
                _windowScroll = scroll.scrollPosition;
                EditorGUILayout.Space(8f);
                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox)) DrawMotion();
                EditorGUILayout.Space(6f);
                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox)) DrawBundle();
            }
        }

        private void DrawMotion()
        {
            EditorGUILayout.LabelField("01    " + MBText.T("工作区运动"), EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(MBText.T("选中 AE 导出的 JSON，生成图层和相机。请再绑定素材并启用相机。"), MessageType.None);
            _motion = (TextAsset)EditorGUILayout.ObjectField(MBText.T("运动 JSON"), _motion, typeof(TextAsset), false);
            using (new EditorGUI.DisabledScope(!_motion || EditorApplication.isPlayingOrWillChangePlaymode))
            {
                if (GUILayout.Button(MBText.T("创建变换层级"), GUILayout.Height(30f)))
                    SampledMotionImport.Import(_motion);
            }
        }

        private void DrawBundle()
        {
            EditorGUILayout.LabelField("02    " + MBText.T("分层交接与动画"), EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                MBText.T("选择一个 MotionBridge bundle 目录（包含 manifest.json），点导入即可生成 Prefab、动画与外壳。"),
                MessageType.None);

            EditorGUILayout.Space(6f);
            EditorGUILayout.LabelField(MBText.T("Bundle 目录"), EditorStyles.boldLabel);
            using (new EditorGUILayout.HorizontalScope())
            {
                _bundlePath = EditorGUILayout.TextField(_bundlePath);
                if (GUILayout.Button(MBText.T("浏览…"), GUILayout.Width(70f)))
                {
                    string picked = EditorUtility.OpenFolderPanel(MBText.T("选择 bundle 目录"), _bundlePath, "");
                    if (!string.IsNullOrEmpty(picked))
                    {
                        _bundlePath = picked;
                        EditorPrefs.SetString(BundleKey, picked);
                    }
                }
            }

            if (!string.IsNullOrEmpty(_bundlePath))
            {
                string manifest = Path.Combine(_bundlePath, "manifest.json");
                if (!File.Exists(manifest))
                {
                    EditorGUILayout.HelpBox(MBText.T("这个目录里没有 manifest.json。"), MessageType.Warning);
                }
            }

            EditorGUILayout.Space(4f);
            _outputRoot = EditorGUILayout.TextField(MBText.T("输出到"), _outputRoot);

            EditorGUILayout.Space(8f);
            using (new EditorGUI.DisabledScope(string.IsNullOrEmpty(_bundlePath)))
            {
                if (GUILayout.Button(MBText.T("导入"), GUILayout.Height(36f)))
                {
                    RunImport();
                }
            }

            if (_lastResult != null)
            {
                DrawResult();
            }

            if (!string.IsNullOrEmpty(_bundlePath))
            {
                EditorGUILayout.Space(4f);
                DrawActions();
            }
        }

        private void DrawResult()
        {
            EditorGUILayout.Space(8f);
            EditorGUILayout.LabelField(_lastResult.Success ? MBText.T("导入成功") : MBText.T("导入失败"), EditorStyles.boldLabel);

            EditorGUILayout.LabelField(MBText.T("版本"), string.IsNullOrEmpty(_lastResult.VersionTag) ? "—" : _lastResult.VersionTag);
            if (!string.IsNullOrEmpty(_lastResult.PrefabPath))
            {
                EditorGUILayout.LabelField("Prefab", _lastResult.PrefabPath);
            }

            if (!string.IsNullOrEmpty(_lastResult.ShellPath))
            {
                EditorGUILayout.LabelField(MBText.T("外壳"), _lastResult.ShellPath);
            }

            CompareMetrics();

            if (_reportInChinese != MBText.UseChinese)
                EditorGUILayout.HelpBox(MBText.T("重新导入可更新报告和诊断消息的语言。"), MessageType.Info);

            EditorGUILayout.Space(4f);
            _scroll = EditorGUILayout.BeginScrollView(_scroll, GUILayout.MaxHeight(180f));
            for (int i = 0; i < _lastResult.Diagnostics.Count; i++)
            {
                Diagnostic diagnostic = _lastResult.Diagnostics[i];
                Color previous = GUI.color;
                GUI.color = diagnostic.Severity == DiagnosticSeverity.Error
                    ? new Color(1f, 0.55f, 0.55f)
                    : (diagnostic.Severity == DiagnosticSeverity.Warning ? new Color(1f, 0.85f, 0.45f) : previous);
                EditorGUILayout.LabelField("[" + MBText.Severity(diagnostic.Severity) + "] " +
                    diagnostic.Code + "   " + diagnostic.Path, EditorStyles.boldLabel);
                EditorGUILayout.LabelField(diagnostic.Message, EditorStyles.wordWrappedLabel);
                GUI.color = previous;
            }

            EditorGUILayout.EndScrollView();
        }

        private void CompareMetrics()
        {
            if (_lastResult.Comparison != null && _lastResult.Comparison.Rendered)
            {
                CompareResult comparison = _lastResult.Comparison;
                string text = string.Format(
                    MBText.T("参考帧比对：平均通道误差 {0:0.00}/255，99% 分位 {1:0}/255，超阈值像素 {2:0.000}%"),
                    comparison.MeanChannelError, comparison.P99ChannelError, comparison.PixelMismatchRatio * 100d);

                EditorGUILayout.HelpBox(text, comparison.WithinThreshold ? MessageType.Info : MessageType.Warning);
            }

            if (_lastResult.Accuracy != null && _lastResult.Accuracy.Available)
            {
                AccuracyComparison accuracy = _lastResult.Accuracy;
                string accuracyText = string.Format(
                    MBText.T("AE/Unity 角点误差：平均 {0:0.######}px，RMS {1:0.######}px，P99 {2:0.######}px，最大 {3:0.######}px"),
                    accuracy.MeanPixelError,
                    accuracy.RmsPixelError,
                    accuracy.P99PixelError,
                    accuracy.MaxPixelError);
                EditorGUILayout.HelpBox(accuracyText,
                    accuracy.WithinThreshold ? MessageType.Info : MessageType.Warning);
            }
        }

        private void DrawActions()
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUI.DisabledScope(_lastResult == null || !_lastResult.Success))
                {
                    if (GUILayout.Button(MBText.T("选中生成的 Prefab")))
                    {
                        Object prefab = AssetDatabase.LoadAssetAtPath<GameObject>(_lastResult.PrefabPath);
                        if (prefab != null)
                        {
                            Selection.activeObject = prefab;
                            EditorGUIUtility.PingObject(prefab);
                        }
                    }

                    if (GUILayout.Button(MBText.T("渲染逐帧图…")))
                    {
                        RenderStoryboard();
                    }

                    if (GUILayout.Button(MBText.T("生成 Demo 场景")))
                    {
                        BuildDemoScene();
                    }
                }
            }

            using (new EditorGUI.DisabledScope(_lastResult == null || string.IsNullOrEmpty(_lastResult.ReportPath)))
            {
                if (GUILayout.Button(MBText.T("打开导入报告")))
                {
                    EditorUtility.OpenWithDefaultApp(_lastResult.ReportPath);
                }
            }
        }

        private void RunImport()
        {
            EditorPrefs.SetString(BundleKey, _bundlePath);
            EditorPrefs.SetString(OutputKey, _outputRoot);

            _reportInChinese = MBText.UseChinese;
            _lastResult = ImportPipeline.Run(new ImportOptions
            {
                BundlePath = _bundlePath,
                OutputRoot = string.IsNullOrEmpty(_outputRoot) ? "Assets/Generated" : _outputRoot
            });

            if (_lastResult.Success)
            {
                Object prefab = AssetDatabase.LoadAssetAtPath<GameObject>(_lastResult.PrefabPath);
                if (prefab != null)
                {
                    Selection.activeObject = prefab;
                    EditorGUIUtility.PingObject(prefab);
                }
            }

            Repaint();
        }

        private void RenderStoryboard()
        {
            string output = EditorUtility.OpenFolderPanel(MBText.T("选择逐帧图输出目录"), "", "");
            if (string.IsNullOrEmpty(output))
            {
                return;
            }

            int code = StoryboardRenderer.Render(_lastResult.PrefabPath, output, 16);
            if (code == 0)
            {
                EditorUtility.RevealInFinder(output);
            }
            else
            {
                EditorUtility.DisplayDialog(MBText.T("渲染失败"), MBText.T("逐帧渲染返回错误码 ") + code + MBText.T("，详见 Console。"), MBText.T("好"));
            }
        }

        private void BuildDemoScene()
        {
            if (string.IsNullOrEmpty(_lastResult.ShellPath) ||
                AssetDatabase.LoadAssetAtPath<GameObject>(_lastResult.ShellPath) == null)
            {
                EditorUtility.DisplayDialog(MBText.T("缺少外壳"), MBText.T("这次导入没有生成外壳 Prefab，无法生成 Demo 场景。"), MBText.T("好"));
                return;
            }

            const string scenePath = "Assets/Demo/Showcase.unity";
            DemoSceneBuilder.Build(_lastResult.ShellPath, scenePath);
            EditorUtility.DisplayDialog(MBText.T("完成"), MBText.T("Demo 场景已生成：") + scenePath + MBText.T("\n直接按 Play 即可预览。"), MBText.T("好"));
        }
    }
}
