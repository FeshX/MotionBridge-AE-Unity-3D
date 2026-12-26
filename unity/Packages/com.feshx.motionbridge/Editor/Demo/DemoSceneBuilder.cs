using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using FeshX.MotionBridge.Demo;

namespace FeshX.MotionBridge.Editor.Demo
{
    /// <summary>
    /// 生成并构建 Demo：一个包含导入结果、重播/跳过按钮的可运行场景。
    /// Unity.exe -batchmode -projectPath &lt;proj&gt;
    ///   -executeMethod FeshX.MotionBridge.Editor.Demo.DemoSceneBuilder.BuildFromCommandLine
    ///   -mbShell &lt;shell prefab 资产路径&gt; [-mbScene Assets/Demo/Showcase.unity]
    /// </summary>
    public static class DemoSceneBuilder
    {
        private const string DefaultScenePath = "Assets/Demo/Showcase.unity";

        public static void BuildFromCommandLine()
        {
            try
            {
                string[] args = Environment.GetCommandLineArgs();
                string shell = GetValue(args, "-mbShell");
                string scenePath = GetValue(args, "-mbScene");

                if (string.IsNullOrEmpty(shell))
                {
                    Debug.LogError(MBText.T("[Demo] 需要 -mbShell 参数"));
                    EditorApplication.Exit(2);
                    return;
                }

                if (string.IsNullOrEmpty(scenePath))
                {
                    scenePath = DefaultScenePath;
                }

                Build(shell, scenePath);
                EditorApplication.Exit(0);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                EditorApplication.Exit(3);
            }
        }

        public static void Build(string shellPrefabPath, string scenePath)
        {
            GameObject shellPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(shellPrefabPath);
            if (shellPrefab == null)
            {
                throw new InvalidOperationException(MBText.T("找不到外壳 Prefab：") + shellPrefabPath);
            }

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // 背景相机：Overlay 画布不需要它，但可以避免"没有相机"的黑底提示。
            GameObject cameraObject = new GameObject("Main Camera", typeof(Camera));
            Camera camera = cameraObject.GetComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.04f, 0.05f, 0.08f, 1f);
            camera.orthographic = true;
            cameraObject.tag = "MainCamera";

            GameObject shellInstance = (GameObject)PrefabUtility.InstantiatePrefab(shellPrefab);
            shellInstance.name = "MotionBridgeShell";

            MotionBridgePlayback playback = shellInstance.GetComponentInChildren<MotionBridgePlayback>(true);
            if (playback == null)
            {
                throw new InvalidOperationException(MBText.T("外壳 Prefab 中找不到 MotionBridgePlayback"));
            }

            Canvas controls = CreateControls(out Button replay, out Button skip, out Text status);

            GameObject controllerObject = new GameObject("DemoController", typeof(DemoController));
            DemoController controller = controllerObject.GetComponent<DemoController>();
            controller.playback = playback;
            controller.replayButton = replay;
            controller.skipButton = skip;
            controller.status = status;

            EnsureFolder(scenePath);
            EditorSceneManager.SaveScene(scene, scenePath);

            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(scenePath, true)
            };

            Debug.Log(MBText.T("[Demo] 场景已生成：") + scenePath
                      + "（controls canvas sortingOrder=" + controls.sortingOrder + "）");
        }

        private static Canvas CreateControls(out Button replay, out Button skip, out Text status)
        {
            GameObject canvasObject = new GameObject("DemoControls", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            Canvas canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;

            CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            if (UnityEngine.Object.FindAnyObjectByType<EventSystem>() == null)
            {
                GameObject eventSystem = new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
                eventSystem.transform.SetParent(canvasObject.transform, false);
            }

            status = CreateStatus(canvasObject.transform);
            replay = CreateButton(canvasObject.transform, "ReplayButton", "Replay", new Vector2(-130f, 40f));
            skip = CreateButton(canvasObject.transform, "SkipButton", "Skip", new Vector2(130f, 40f));

            return canvas;
        }

        private static Text CreateStatus(Transform parent)
        {
            GameObject textObject = new GameObject("Status", typeof(RectTransform), typeof(Text));
            textObject.transform.SetParent(parent, false);

            RectTransform rect = (RectTransform)textObject.transform;
            rect.anchorMin = new Vector2(0.5f, 1f);
            rect.anchorMax = new Vector2(0.5f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.sizeDelta = new Vector2(1400f, 60f);
            rect.anchoredPosition = new Vector2(0f, -40f);

            Text text = textObject.GetComponent<Text>();
            text.font = LoadFont();
            text.fontSize = 28;
            text.alignment = TextAnchor.MiddleCenter;
            text.color = new Color(0.85f, 0.9f, 1f, 1f);
            text.text = "FeshX MotionBridge demo";
            return text;
        }

        private static Button CreateButton(Transform parent, string name, string label, Vector2 position)
        {
            GameObject buttonObject = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            buttonObject.transform.SetParent(parent, false);

            RectTransform rect = (RectTransform)buttonObject.transform;
            rect.anchorMin = new Vector2(0.5f, 0f);
            rect.anchorMax = new Vector2(0.5f, 0f);
            rect.pivot = new Vector2(0.5f, 0f);
            rect.sizeDelta = new Vector2(220f, 64f);
            rect.anchoredPosition = position;

            Image image = buttonObject.GetComponent<Image>();
            image.color = new Color(0.16f, 0.24f, 0.36f, 0.96f);

            Button button = buttonObject.GetComponent<Button>();
            button.targetGraphic = image;

            GameObject labelObject = new GameObject("Label", typeof(RectTransform), typeof(Text));
            labelObject.transform.SetParent(buttonObject.transform, false);

            RectTransform labelRect = (RectTransform)labelObject.transform;
            labelRect.anchorMin = Vector2.zero;
            labelRect.anchorMax = Vector2.one;
            labelRect.offsetMin = Vector2.zero;
            labelRect.offsetMax = Vector2.zero;

            Text text = labelObject.GetComponent<Text>();
            text.font = LoadFont();
            text.fontSize = 26;
            text.alignment = TextAnchor.MiddleCenter;
            text.color = Color.white;
            text.text = label;

            return button;
        }

        private static Font LoadFont()
        {
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (font == null)
            {
                font = Font.CreateDynamicFontFromOSFont("Segoe UI", 24);
            }

            return font;
        }

        private static void EnsureFolder(string assetPath)
        {
            string directory = Path.GetDirectoryName(assetPath);
            if (string.IsNullOrEmpty(directory) || AssetDatabase.IsValidFolder(directory))
            {
                return;
            }

            EnsureFolder(directory);
            string parent = Path.GetDirectoryName(directory);
            string name = Path.GetFileName(directory);
            AssetDatabase.CreateFolder(parent, name);
        }

        private static string GetValue(string[] args, string name)
        {
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase))
                {
                    return args[i + 1];
                }
            }

            return null;
        }
    }
}
