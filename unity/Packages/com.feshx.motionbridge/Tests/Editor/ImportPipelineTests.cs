using System.IO;
using System.Text;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using FeshX.MotionBridge;
using FeshX.MotionBridge.Editor.Build;

namespace FeshX.MotionBridge.Tests
{
    /// <summary>
    /// 端到端竖切：用 fixtures/sample-native 真实走一遍导入，
    /// 并核对坐标约定（AE 左上原点、Y 向下 → uGUI anchoredPosition 取负）。
    /// </summary>
    public class ImportPipelineTests
    {
        private const string OutputRoot = "Assets/GeneratedTests";
        private const string ShellRoot = "Assets/MotionBridgeTests";

        private static string FixturePath
        {
            get
            {
                string projectRoot = Directory.GetParent(Application.dataPath).FullName;
                return Path.GetFullPath(Path.Combine(projectRoot, "..", "..", "fixtures", "sample-native"));
            }
        }

        [Test]
        public void ConvertsOnlyExplicitBlackPremultipliedPngs()
        {
            string folder = Path.Combine(Path.GetTempPath(), "mb-alpha-" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                var sourcePixels = new[]
                {
                    new Color32(96, 48, 0, 96), new Color32(0, 0, 0, 0),
                    new Color32(80, 110, 140, 255), new Color32(0, 10, 20, 40)
                };
                texture.SetPixels32(sourcePixels);
                texture.Apply();
                byte[] source = texture.EncodeToPNG();
                File.WriteAllBytes(Path.Combine(folder, "premultiplied.png"), source);
                File.WriteAllBytes(Path.Combine(folder, "straight.png"), source);
                string name = Path.GetFileName(folder);
                string composition = "{\"id\":\"comp\",\"name\":\"" + name + "\",\"width\":2,\"height\":2," +
                    "\"fps\":{\"numerator\":30,\"denominator\":1},\"rangeSeconds\":[0,1],\"handoffSeconds\":0}";
                string assets = "[{\"id\":\"p\",\"path\":\"premultiplied.png\",\"kind\":\"png\",\"width\":2,\"height\":2,\"alpha\":\"premultiplied-black\"}," +
                    "{\"id\":\"s\",\"path\":\"straight.png\",\"kind\":\"png\",\"width\":2,\"height\":2,\"alpha\":\"straight\"}]";
                string layer = "{\"id\":\"layer\",\"orderTopFirst\":1,\"assetId\":\"p\",\"localImageRect\":[0,0,2,2]," +
                    "\"anchor\":[1,1],\"snapshot\":{\"position\":[1,1],\"scalePercent\":[100,100],\"rotationDegrees\":0,\"opacityPercent\":100}}";
                File.WriteAllText(Path.Combine(folder, "manifest.json"),
                    "{\"format\":\"feshx.motionbridge\",\"version\":\"1.0\",\"composition\":" + composition +
                    ",\"assets\":" + assets + ",\"layers\":[" + layer + "],\"transition\":{\"mode\":\"native\"}}");

                ImportResult result = ImportPipeline.Run(new ImportOptions
                {
                    BundlePath = folder,
                    OutputRoot = OutputRoot,
                    CreateShell = false
                });
                Assert.IsTrue(result.Success, Describe(result));
                string output = Path.Combine(Directory.GetParent(Application.dataPath).FullName, result.OutputDirectory, "assets");
                Assert.IsTrue(texture.LoadImage(File.ReadAllBytes(Path.Combine(output, "premultiplied.png"))));
                CollectionAssert.AreEqual(new[]
                {
                    new Color32(255, 128, 0, 96), new Color32(0, 0, 0, 0),
                    new Color32(80, 110, 140, 255), new Color32(0, 64, 128, 40)
                }, texture.GetPixels32());
                CollectionAssert.AreEqual(source, File.ReadAllBytes(Path.Combine(output, "straight.png")));
                CollectionAssert.AreEqual(source, File.ReadAllBytes(Path.Combine(folder, "premultiplied.png")));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(texture);
                Directory.Delete(folder, true);
            }
        }

        [Test]
        public void ImportsFixtureAndProducesEditableLayers()
        {
            if (!Directory.Exists(FixturePath))
            {
                Assert.Ignore("找不到 fixtures/sample-native，跳过端到端测试");
            }

            ImportResult result = ImportPipeline.Run(new ImportOptions
            {
                BundlePath = FixturePath,
                OutputRoot = OutputRoot,
                ShellRoot = ShellRoot
            });

            Assert.IsTrue(result.Success, Describe(result));
            Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<GameObject>(result.PrefabPath), "Prefab 未生成");
            Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<AnimationClip>(result.ClipPath), "AnimationClip 未生成");
            Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<GameObject>(result.ShellPath), "外壳 Prefab 未生成");
            Assert.IsTrue(File.Exists(result.ReportPath), "导入报告未写出");

            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(result.PrefabPath);

            MotionBridgeNode[] nodes = prefab.GetComponentsInChildren<MotionBridgeNode>(true);
            Assert.AreEqual(3, nodes.Length, "应生成 3 个可编辑节点");

            MotionBridgeNode play = FindNode(prefab, "layer-play");
            Assert.IsNotNull(play, "缺少 layer-play 节点");

            RectTransform rect = (RectTransform)play.transform;
            Assert.AreEqual(760f, rect.anchoredPosition.x, 0.01f, "X 应保持 AE 值");
            Assert.AreEqual(-700f, rect.anchoredPosition.y, 0.01f, "Y 应取负（AE 向下 → uGUI 向上）");
            Assert.AreEqual(0.5f, rect.pivot.x, 0.001f, "anchor 位于矩形中心时 pivot 应为 0.5");
            Assert.AreEqual(0.5f, rect.pivot.y, 0.001f);
            Assert.AreEqual(440f, rect.sizeDelta.x, 0.01f, "尺寸应包含安全边距");

            Button button = play.GetComponent<Button>();
            Assert.IsNotNull(button, "button 角色应生成 Button 组件");
            Assert.IsNotNull(play.GetComponent<CanvasGroup>(), "应生成 CanvasGroup 控制透明度");

            MotionBridgeNode background = FindNode(prefab, "layer-bg");
            Assert.IsNotNull(background);
            Assert.IsFalse(background.GetComponent<Image>().raycastTarget, "背景层不应拦截射线");

            AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(result.ClipPath);
            Assert.Greater(clip.length, 1.9f, "剪辑长度应覆盖到交接点");
        }

        [Test]
        public void ReimportCreatesNewVersionAndKeepsShell()
        {
            if (!Directory.Exists(FixturePath))
            {
                Assert.Ignore("找不到 fixtures/sample-native，跳过端到端测试");
            }

            ImportOptions options = new ImportOptions
            {
                BundlePath = FixturePath,
                OutputRoot = "Assets/GeneratedTestsVersioned",
                ShellRoot = "Assets/MotionBridgeTestsVersioned"
            };

            ImportResult first = ImportPipeline.Run(options);
            Assert.IsTrue(first.Success, Describe(first));

            // 版本目录按秒生成，等一秒避免两次导入落到同一目录。
            System.Threading.Thread.Sleep(1100);

            ImportResult second = ImportPipeline.Run(options);
            Assert.IsTrue(second.Success, Describe(second));

            Assert.AreNotEqual(first.OutputDirectory, second.OutputDirectory, "再次导入应生成新的版本目录");
            Assert.AreEqual(first.ShellPath, second.ShellPath, "外壳路径应保持不变");

            // 第二次导入不得覆盖第一次生成的内容。
            Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<GameObject>(first.PrefabPath), "旧版本 Prefab 不应被删除");
        }

        [Test]
        public void ImportsBakedSequenceAndWiresPlayback()
        {
            string fixture = Path.GetFullPath(Path.Combine(
                Directory.GetParent(Application.dataPath).FullName, "..", "..", "fixtures", "sample-baked"));

            if (!Directory.Exists(fixture))
            {
                Assert.Ignore("找不到 fixtures/sample-baked，跳过烘焙路径测试");
            }

            ImportResult result = ImportPipeline.Run(new ImportOptions
            {
                BundlePath = fixture,
                OutputRoot = "Assets/GeneratedTestsBaked",
                ShellRoot = "Assets/MotionBridgeTestsBaked"
            });

            Assert.IsTrue(result.Success, Describe(result));

            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(result.PrefabPath);
            Assert.IsNotNull(prefab);

            MotionBridgePlayback playback = prefab.GetComponent<MotionBridgePlayback>();
            Assert.IsNotNull(playback, "Prefab 缺少 MotionBridgePlayback");
            Assert.IsNotNull(playback.sequence, "烘焙 bundle 应生成序列播放器");
            Assert.AreEqual(30, playback.sequence.frames.Length, "应加载全部序列帧");
            Assert.AreEqual(1, playback.coveredNodes.Length, "只声明覆盖按钮层");
            Assert.AreEqual("layer-play", playback.coveredNodes[0].layerId);
            Assert.AreEqual(prefab.transform.childCount - 1, playback.sequence.transform.GetSiblingIndex(),
                "序列节点必须是最后一个子节点，才能绘制在终态层之上");
            Assert.IsFalse(playback.sequence.gameObject.activeSelf, "静止时序列应隐藏");
        }

        [Test]
        public void ImportsPartialBakeAndPlacesOverlayInLayerOrder()
        {
            string fixture = Path.GetFullPath(Path.Combine(
                Directory.GetParent(Application.dataPath).FullName, "..", "..", "fixtures", "sample-partial"));

            if (!Directory.Exists(fixture))
            {
                Assert.Ignore("找不到 fixtures/sample-partial，跳过局部烘焙测试");
            }

            ImportResult result = ImportPipeline.Run(new ImportOptions
            {
                BundlePath = fixture,
                OutputRoot = "Assets/GeneratedTestsPartial",
                ShellRoot = "Assets/MotionBridgeTestsPartial"
            });

            Assert.IsTrue(result.Success, Describe(result));

            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(result.PrefabPath);
            Assert.IsNotNull(prefab);

            MotionBridgePlayback playback = prefab.GetComponent<MotionBridgePlayback>();
            Assert.IsNotNull(playback.sequence);
            Assert.AreEqual(30, playback.sequence.frames.Length);
            Assert.AreEqual(2, playback.coveredNodes.Length, "应覆盖 card 与 play 两层");

            RectTransform overlay = (RectTransform)playback.sequence.transform;
            Assert.AreEqual(40f, overlay.anchoredPosition.x, 0.01f, "烘焙矩形左边界");
            Assert.AreEqual(-100f, overlay.anchoredPosition.y, 0.01f, "烘焙矩形上边界（Y 取负）");
            Assert.AreEqual(400f, overlay.sizeDelta.x, 0.01f);
            Assert.AreEqual(140f, overlay.sizeDelta.y, 0.01f);
            Assert.AreEqual(new Vector2(0f, 1f), overlay.pivot, "局部覆盖层以左上角为轴心");

            // 层序：Backdrop(0) Card(1) Play(2) Hud(3) → 覆盖层插到 3，Hud 被推到 4。
            MotionBridgeNode hud = FindNode(prefab, "layer-hud");
            Assert.IsNotNull(hud);
            Assert.AreEqual(3, playback.sequence.transform.GetSiblingIndex(),
                "覆盖层应插在最上面那个被覆盖层之上");
            Assert.AreEqual(4, hud.transform.GetSiblingIndex(), "未被覆盖的上层应保持在覆盖层之上");
            Assert.AreEqual(prefab.transform.childCount - 1, hud.transform.GetSiblingIndex());
        }

        [Test]
        public void ReferenceMismatchIsReportedWhenTerminalMoves()
        {
            string source = FixturePath;
            if (!Directory.Exists(source))
            {
                Assert.Ignore("找不到 fixtures/sample-native，跳过参考帧比对测试");
            }

            string temp = Path.Combine(Path.GetTempPath(), "mb-mismatch-" + System.Guid.NewGuid().ToString("N"));
            CopyDirectory(source, temp);

            try
            {
                string manifestPath = Path.Combine(temp, "manifest.json");
                string text = File.ReadAllText(manifestPath);

                // 把播放按钮的终态上移 120px：参考帧仍按原位置渲染，比对应当判为超阈值。
                Assert.IsTrue(text.Contains("\"position\": [760, 700]"), "fixture 结构变了，更新本测试的选择器");
                text = text.Replace("\"position\": [760, 700]", "\"position\": [760, 580]");
                File.WriteAllText(manifestPath, text);

                ImportResult result = ImportPipeline.Run(new ImportOptions
                {
                    BundlePath = temp,
                    OutputRoot = "Assets/GeneratedTestsMismatch",
                    ShellRoot = "Assets/MotionBridgeTestsMismatch"
                });

                Assert.IsTrue(result.Success, "比对失败只应告警，不应阻断导入：" + Describe(result));
                Assert.IsNotNull(result.Comparison, "应执行参考帧比对");
                Assert.IsTrue(result.Comparison.Rendered, "应能渲染终态");
                Assert.IsFalse(result.Comparison.WithinThreshold, "终态位移 120px 应判为超阈值");
                Assert.Greater(result.Comparison.P99ChannelError, 8d);
            }
            finally
            {
                if (Directory.Exists(temp))
                {
                    Directory.Delete(temp, true);
                }
            }
        }

        private static void CopyDirectory(string source, string destination)
        {
            Directory.CreateDirectory(destination);

            foreach (string directory in Directory.GetDirectories(source, "*", SearchOption.AllDirectories))
            {
                Directory.CreateDirectory(directory.Replace(source, destination));
            }

            foreach (string file in Directory.GetFiles(source, "*", SearchOption.AllDirectories))
            {
                File.Copy(file, file.Replace(source, destination), true);
            }
        }

        private static MotionBridgeNode FindNode(GameObject prefab, string layerId)
        {
            MotionBridgeNode[] nodes = prefab.GetComponentsInChildren<MotionBridgeNode>(true);
            for (int i = 0; i < nodes.Length; i++)
            {
                if (nodes[i].layerId == layerId)
                {
                    return nodes[i];
                }
            }

            return null;
        }

        private static string Describe(ImportResult result)
        {
            StringBuilder builder = new StringBuilder();
            for (int i = 0; i < result.Diagnostics.Count; i++)
            {
                builder.AppendLine(result.Diagnostics[i].ToString());
            }

            return builder.ToString();
        }
    }
}
