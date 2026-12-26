using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using FeshX.MotionBridge.Editor.Build;

namespace FeshX.MotionBridge.Editor.Demo
{
    /// <summary>
    /// 演示入口：导入一个 bundle，然后把整段转场渲染成逐帧 PNG。
    /// Unity.exe -batchmode -quit -projectPath &lt;proj&gt;
    ///   -executeMethod FeshX.MotionBridge.Editor.Demo.StoryboardCommand.Run
    ///   -mbBundle &lt;bundle&gt; -mbOutput &lt;输出目录&gt; [-mbFrames 16]
    /// </summary>
    public static class StoryboardCommand
    {
        public static void Run()
        {
            try
            {
                string[] args = Environment.GetCommandLineArgs();
                string bundle = GetValue(args, "-mbBundle");
                string output = GetValue(args, "-mbOutput");
                string framesText = GetValue(args, "-mbFrames");

                if (string.IsNullOrEmpty(bundle) || string.IsNullOrEmpty(output))
                {
                    Debug.LogError(MBText.T("[MotionBridge] 需要 -mbBundle 与 -mbOutput"));
                    EditorApplication.Exit(2);
                    return;
                }

                int frames = 16;
                if (!string.IsNullOrEmpty(framesText))
                {
                    int.TryParse(framesText, out frames);
                }

                ImportResult import = ImportPipeline.Run(new ImportOptions
                {
                    BundlePath = bundle,
                    OutputRoot = "Assets/GeneratedDemo",
                    ShellRoot = "Assets/MotionBridgeDemo",
                    CreateShell = false
                });

                if (!import.Success)
                {
                    for (int i = 0; i < import.Diagnostics.Count; i++)
                    {
                        Debug.LogError("[MotionBridge] " + import.Diagnostics[i]);
                    }

                    EditorApplication.Exit(1);
                    return;
                }

                int code = StoryboardRenderer.Render(import.PrefabPath, Path.GetFullPath(output), frames);
                EditorApplication.Exit(code);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                EditorApplication.Exit(3);
            }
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
