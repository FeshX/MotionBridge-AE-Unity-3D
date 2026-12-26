using FeshX.MotionBridge.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace FeshX.MotionBridge.Tests
{
    public class LocalizationTests
    {
        [TestCase(SystemLanguage.ChineseSimplified, true)]
        [TestCase(SystemLanguage.ChineseTraditional, true)]
        [TestCase(SystemLanguage.Japanese, false)]
        [TestCase(SystemLanguage.Korean, false)]
        [TestCase(SystemLanguage.English, false)]
        [TestCase(SystemLanguage.Unknown, false)]
        public void AutomaticLanguageAndOverride(SystemLanguage system, bool chinese)
        {
            Assert.AreEqual(chinese, MBText.Chinese(MBText.Language.Auto, system));
            Assert.IsTrue(MBText.Chinese(MBText.Language.Chinese, system));
            Assert.IsFalse(MBText.Chinese(MBText.Language.English, system));
        }

        [Test]
        public void PreferencesAndErrorsKeepUserDataIntact()
        {
            const string key = MBText.PreferenceKey;
            bool existed = EditorPrefs.HasKey(key);
            int previous = EditorPrefs.GetInt(key);
            try
            {
                EditorPrefs.SetInt(key, 99);
                Assert.AreEqual(MBText.Language.Auto, MBText.Mode);
                MBText.Mode = MBText.Language.English;
                Assert.AreEqual(2, EditorPrefs.GetInt(key));
                Assert.AreEqual("Import", MBText.T("导入"));
                Assert.AreEqual("Error", MBText.Severity(DiagnosticSeverity.Error));
                Assert.AreEqual("Invalid node in 任务.", MBText.MotionError("Invalid node in 任务."));
                Assert.AreEqual("任务", MBText.T("任务"));
                MBText.Mode = MBText.Language.Chinese;
                Assert.AreEqual("导入", MBText.T("导入"));
                Assert.AreEqual("错误", MBText.Severity(DiagnosticSeverity.Error));
                StringAssert.Contains("任务", MBText.MotionError("Invalid node in 任务."));
                Assert.AreEqual("运动文件为空。", MBText.MotionError("Empty motion file."));
            }
            finally
            {
                if (existed) EditorPrefs.SetInt(key, previous);
                else EditorPrefs.DeleteKey(key);
            }
        }
    }
}
