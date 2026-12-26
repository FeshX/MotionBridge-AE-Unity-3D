using System;
using UnityEditor;
using UnityEngine;
using FeshX.MotionBridge.Editor.Build;

namespace FeshX.MotionBridge.Editor.CLI
{
    /// <summary>
    /// 批处理入口：
    /// Unity.exe -batchmode -quit -projectPath &lt;proj&gt;
    ///   -executeMethod FeshX.MotionBridge.Editor.CLI.ImportCommand.Run
    ///   -mbBundle &lt;bundle 目录&gt; [-mbOut Assets/Generated] [-mbNoShell]
    /// 退出码：0 成功，1 校验或生成失败，2 参数错误，3 未捕获异常。
    /// </summary>
    public static class ImportCommand
    {
        public static void Run()
        {
            try
            {
                string[] args = Environment.GetCommandLineArgs();
                string bundle = GetValue(args, "-mbBundle");
                string output = GetValue(args, "-mbOut");
                bool createShell = GetValue(args, "-mbNoShell") == null;

                if (string.IsNullOrEmpty(bundle))
                {
                    Debug.LogError(MBText.T("[MotionBridge] 缺少 -mbBundle 参数"));
                    EditorApplication.Exit(2);
                    return;
                }

                ImportOptions options = new ImportOptions
                {
                    BundlePath = bundle,
                    CreateShell = createShell
                };

                if (!string.IsNullOrEmpty(output))
                {
                    options.OutputRoot = output;
                }

                ImportResult result = ImportPipeline.Run(options);

                for (int i = 0; i < result.Diagnostics.Count; i++)
                {
                    Diagnostic diagnostic = result.Diagnostics[i];
                    string line = diagnostic.ToString();
                    if (diagnostic.Severity == DiagnosticSeverity.Error)
                    {
                        Debug.LogError("[MotionBridge] " + line);
                    }
                    else if (diagnostic.Severity == DiagnosticSeverity.Warning)
                    {
                        Debug.LogWarning("[MotionBridge] " + line);
                    }
                    else
                    {
                        Debug.Log("[MotionBridge] " + line);
                    }
                }

                Debug.Log("[MotionBridge] success=" + result.Success
                          + " prefab=" + result.PrefabPath
                          + " shell=" + result.ShellPath
                          + " report=" + result.ReportPath);

                EditorApplication.Exit(result.Success ? 0 : 1);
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
