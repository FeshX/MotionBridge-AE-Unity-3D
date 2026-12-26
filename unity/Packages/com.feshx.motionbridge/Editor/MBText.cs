using UnityEditor;
using UnityEngine;

[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("FeshX.MotionBridge.Tests.Editor")]

namespace FeshX.MotionBridge.Editor
{
    internal static partial class MBText
    {
        internal enum Language { Auto, Chinese, English }
        internal const string PreferenceKey = "FeshX.MotionBridge.Editor.Language";
        internal static readonly string[] Labels = { "Auto / 自动", "简体中文", "English" };

        internal static Language Mode
        {
            get
            {
                int value = EditorPrefs.GetInt(PreferenceKey, 0);
                return value >= 0 && value < Labels.Length ? (Language)value : Language.Auto;
            }
            set => EditorPrefs.SetInt(PreferenceKey, (int)value);
        }

        internal static bool Chinese(Language mode, SystemLanguage system)
        {
            if (mode != Language.Auto) return mode == Language.Chinese;
            return system == SystemLanguage.Chinese || system == SystemLanguage.ChineseSimplified ||
                   system == SystemLanguage.ChineseTraditional;
        }

        internal static bool UseChinese => Chinese(Mode, Application.systemLanguage);

        // Only translate plugin-owned strings. User content is appended after lookup.
        internal static string T(string source) =>
            !UseChinese && English.TryGetValue(source, out string text) ? text : source;

        internal static string Severity(DiagnosticSeverity value) =>
            value == DiagnosticSeverity.Error ? T("错误") :
            value == DiagnosticSeverity.Warning ? T("警告") : T("信息");

        internal static string MotionError(string error)
        {
            if (!UseChinese) return error;
            switch (error)
            {
                case "Empty motion file.": return T("运动文件为空。");
                case "Invalid MotionBridge motion header.": return T("运动文件头无效。");
                case "Invalid or duplicate motion pass.": return T("合成记录无效或重复。");
            }
            foreach (var key in new[] { "图层记录无效，合成名为 ", "相机数量超过一台，合成名为 ",
                                        "运动采样无效，合成名为 ", "采样数值非有限，合成名为 " })
            {
                var prefix = English[key];
                if (error.StartsWith(prefix, System.StringComparison.Ordinal))
                    return key + error.Substring(prefix.Length);
            }
            return error;
        }
    }
}
