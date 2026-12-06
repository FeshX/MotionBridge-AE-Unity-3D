using System;
using System.Collections;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using FeshX.MotionBridge;

namespace FeshX.MotionBridge.Tests
{
    /// <summary>
    /// 运行时验证：实例化导入生成的 Prefab，真正播放到交接点，
    /// 核对起始帧、过程中确实在动、交接后停用 Animator 并回到终态。
    ///
    /// 依赖 EditMode 导入测试（或 tools/import-bundle.cmd）先生成 Assets/Generated*/…；
    /// 找不到生成物时跳过并说明原因，而不是伪造一条通过记录。
    /// </summary>
    public class PlaybackPlayModeTests
    {
        private const float HandoffTimeoutSeconds = 8f;

        [UnityTest]
        public IEnumerator GeneratedPrefabPlaysAndHandsOff()
        {
#if UNITY_EDITOR
            GameObject prefab = FindGeneratedPrefab("MainMenu.prefab");
            if (prefab == null)
            {
                Assert.Ignore("找不到生成的 Prefab：请先运行 EditMode 导入测试或 tools/import-bundle.cmd");
            }

            GameObject instance = UnityEngine.Object.Instantiate(prefab);
            try
            {
                MotionBridgePlayback playback = instance.GetComponent<MotionBridgePlayback>();
                Assert.IsNotNull(playback, "Prefab 根节点缺少 MotionBridgePlayback");
                Assert.Greater(playback.handoffSeconds, 0f, "交接时间应大于 0");

                MotionBridgeNode playNode = FindNode(instance, "layer-play");
                Assert.IsNotNull(playNode, "缺少 layer-play 节点");

                RectTransform playRect = (RectTransform)playNode.transform;
                CanvasGroup playGroup = playNode.GetComponent<CanvasGroup>();
                Button playButton = playNode.GetComponent<Button>();
                Animator animator = instance.GetComponent<Animator>();

                Assert.IsNotNull(playGroup);
                Assert.IsNotNull(playButton);
                Assert.IsNotNull(animator);
                Assert.AreEqual(AnimatorCullingMode.AlwaysAnimate, animator.cullingMode,
                    "UI 动画必须 AlwaysAnimate，否则 Canvas 被裁剪时会停播");

                MotionBridgeNode background = FindNode(instance, "layer-bg");
                Vector2 backgroundStart = background != null
                    ? ((RectTransform)background.transform).anchoredPosition
                    : Vector2.zero;

                playback.Play();
                yield return null;

                // 起始帧：AE 中从 y=980 起播，转换到 Unity 是 -980。
                Assert.Less(playRect.anchoredPosition.y, -900f,
                    "起播时应接近起始位置 -980，实际 " + playRect.anchoredPosition.y);
                Assert.Less(playGroup.alpha, 0.2f, "起播时应接近全透明");
                Assert.IsFalse(playButton.interactable, "播放期间按钮不应可交互");

                float minY = playRect.anchoredPosition.y;
                float maxY = minY;
                float deadline = Time.realtimeSinceStartup + HandoffTimeoutSeconds;

                while (!playback.HasHandedOff && Time.realtimeSinceStartup < deadline)
                {
                    float y = playRect.anchoredPosition.y;
                    if (y < minY)
                    {
                        minY = y;
                    }

                    if (y > maxY)
                    {
                        maxY = y;
                    }

                    yield return null;
                }

                Assert.IsTrue(playback.HasHandedOff,
                    "在 " + HandoffTimeoutSeconds + " 秒内没有完成交接");

                yield return null;

                Assert.Greater(maxY - minY, 100f,
                    "动画过程中位置变化过小（" + (maxY - minY) + " px），Animator 可能没有真正驱动属性");
                Assert.Less(maxY, -699f, "位置不应越过终态 -700");

                // 交接后：回到终态，动画驱动关闭，按钮可用。
                Assert.AreEqual(-700f, playRect.anchoredPosition.y, 1f, "交接后应停在终态位置");
                Assert.AreEqual(1f, playGroup.alpha, 0.01f, "交接后不透明度应回到 1");
                Assert.IsFalse(animator.enabled, "交接后应停用 Animator");
                Assert.IsTrue(playButton.interactable, "交接后按钮应可交互");

                if (background != null)
                {
                    Assert.AreEqual(backgroundStart, ((RectTransform)background.transform).anchoredPosition,
                        "静态背景层不应被动画影响");
                }

                // 交接后即使再等几帧，也不应被动画覆写回中间值。
                yield return new WaitForSeconds(0.2f);
                Assert.AreEqual(-700f, playRect.anchoredPosition.y, 1f, "交接后动画仍在覆写终态");
            }
            finally
            {
                UnityEngine.Object.Destroy(instance);
            }

            yield return null;
#else
            Assert.Ignore("PlayMode 测试仅在编辑器内运行");
            yield break;
#endif
        }

        [UnityTest]
        public IEnumerator BakedSequencePlaysAndSwapsToTerminal()
        {
#if UNITY_EDITOR
            GameObject prefab = FindGeneratedPrefab("BakedMenu.prefab");
            if (prefab == null)
            {
                Assert.Ignore("找不到 BakedMenu.prefab：请先运行 EditMode 导入测试或 tools/import-bundle.cmd");
            }

            GameObject instance = UnityEngine.Object.Instantiate(prefab);
            try
            {
                MotionBridgePlayback playback = instance.GetComponent<MotionBridgePlayback>();
                Assert.IsNotNull(playback);

                MotionBridgeNode playNode = FindNode(instance, "layer-play");
                Assert.IsNotNull(playNode, "缺少 layer-play 节点");

                MotionBridgeSequencePlayer sequence = playback.sequence;
                Assert.IsNotNull(sequence, "烘焙 bundle 应生成序列播放器");
                Assert.AreEqual(30, sequence.frames.Length, "应加载全部 30 帧");
                Assert.IsFalse(sequence.gameObject.activeSelf, "静止时序列应隐藏，避免盖住终态");

                playback.Play();
                yield return null;

                Assert.IsTrue(sequence.gameObject.activeSelf, "播放期间序列应显示");
                Assert.IsFalse(playNode.gameObject.activeSelf, "播放期间被覆盖的终态层应隐藏");

                int firstFrame = sequence.LastFrameIndex;
                yield return new WaitForSeconds(0.3f);
                Assert.Greater(sequence.LastFrameIndex, firstFrame, "序列帧应随时间推进");
                Assert.Less(sequence.LastFrameIndex, sequence.frames.Length, "帧序号不应越界");

                float deadline = Time.realtimeSinceStartup + 6f;
                while (!playback.HasHandedOff && Time.realtimeSinceStartup < deadline)
                {
                    yield return null;
                }

                Assert.IsTrue(playback.HasHandedOff, "未在超时内完成交接");
                yield return null;

                Assert.IsFalse(sequence.gameObject.activeSelf, "交接后序列应隐藏，否则会与终态双重叠加");
                Assert.IsTrue(playNode.gameObject.activeSelf, "交接后终态层应显示");
                Assert.AreEqual(-150f, ((RectTransform)playNode.transform).anchoredPosition.y, 1f,
                    "交接后应回到终态位置");
                Assert.IsTrue(playNode.GetComponent<Button>().interactable, "交接后按钮应可交互");
            }
            finally
            {
                UnityEngine.Object.Destroy(instance);
            }

            yield return null;
#else
            Assert.Ignore("PlayMode 测试仅在编辑器内运行");
            yield break;
#endif
        }

        [UnityTest]
        public IEnumerator PartialBakeKeepsUncoveredLayersVisible()
        {
#if UNITY_EDITOR
            GameObject prefab = FindGeneratedPrefab("PartialMenu.prefab");
            if (prefab == null)
            {
                Assert.Ignore("找不到 PartialMenu.prefab：请先运行 EditMode 导入测试或 tools/import-bundle.cmd");
            }

            GameObject instance = UnityEngine.Object.Instantiate(prefab);
            try
            {
                MotionBridgePlayback playback = instance.GetComponent<MotionBridgePlayback>();
                MotionBridgeSequencePlayer sequence = playback.sequence;

                MotionBridgeNode backdrop = FindNode(instance, "layer-backdrop");
                MotionBridgeNode card = FindNode(instance, "layer-card");
                MotionBridgeNode play = FindNode(instance, "layer-play");
                MotionBridgeNode hud = FindNode(instance, "layer-hud");

                Assert.IsNotNull(sequence);
                Assert.IsNotNull(backdrop);
                Assert.IsNotNull(card);
                Assert.IsNotNull(play);
                Assert.IsNotNull(hud);
                Assert.AreEqual(2, playback.coveredNodes.Length, "只覆盖 card 与 play");

                playback.Play();
                yield return null;

                Assert.IsTrue(sequence.gameObject.activeSelf, "播放期间序列应显示");
                Assert.IsFalse(card.gameObject.activeSelf, "被覆盖的卡片层应隐藏");
                Assert.IsFalse(play.gameObject.activeSelf, "被覆盖的按钮层应隐藏");
                Assert.IsTrue(backdrop.gameObject.activeSelf, "未覆盖的背景层应保持显示");
                Assert.IsTrue(hud.gameObject.activeSelf, "未覆盖的 HUD 应保持显示，且位于覆盖层之上");

                yield return new WaitForSeconds(0.3f);
                Assert.Greater(sequence.LastFrameIndex, 0, "序列帧应随时间推进");

                float deadline = Time.realtimeSinceStartup + 6f;
                while (!playback.HasHandedOff && Time.realtimeSinceStartup < deadline)
                {
                    yield return null;
                }

                Assert.IsTrue(playback.HasHandedOff, "未在超时内完成交接");
                yield return null;

                Assert.IsFalse(sequence.gameObject.activeSelf, "交接后序列应隐藏");
                Assert.IsTrue(card.gameObject.activeSelf, "交接后卡片层应恢复");
                Assert.IsTrue(play.gameObject.activeSelf, "交接后按钮层应恢复");
                Assert.AreEqual(-170f, ((RectTransform)play.transform).anchoredPosition.y, 1f,
                    "交接后应回到终态位置");
                Assert.IsTrue(play.GetComponent<Button>().interactable, "交接后按钮应可交互");

                CanvasGroup hudGroup = hud.GetComponent<CanvasGroup>();
                Assert.IsNotNull(hudGroup);
                Assert.AreEqual(1f, hudGroup.alpha, 0.01f, "交接后 HUD 不透明度应回到终态");
            }
            finally
            {
                UnityEngine.Object.Destroy(instance);
            }

            yield return null;
#else
            Assert.Ignore("PlayMode 测试仅在编辑器内运行");
            yield break;
#endif
        }

        [UnityTest]
        public IEnumerator ReplayRestartsFromBeginning()
        {
#if UNITY_EDITOR
            GameObject prefab = FindGeneratedPrefab("MainMenu.prefab");
            if (prefab == null)
            {
                Assert.Ignore("找不到 MainMenu.prefab：请先运行 EditMode 导入测试或 tools/import-bundle.cmd");
            }

            GameObject instance = UnityEngine.Object.Instantiate(prefab);
            try
            {
                MotionBridgePlayback playback = instance.GetComponent<MotionBridgePlayback>();
                MotionBridgeNode playNode = FindNode(instance, "layer-play");
                RectTransform rect = (RectTransform)playNode.transform;
                Button button = playNode.GetComponent<Button>();
                Animator animator = instance.GetComponent<Animator>();

                playback.Play();
                yield return null;

                float deadline = Time.realtimeSinceStartup + 6f;
                while (!playback.HasHandedOff && Time.realtimeSinceStartup < deadline)
                {
                    yield return null;
                }

                Assert.IsTrue(playback.HasHandedOff, "第一次播放应完成交接");
                Assert.AreEqual(-700f, rect.anchoredPosition.y, 1f);
                Assert.IsTrue(button.interactable);

                // 重播：必须回到起点，并重新进入不可交互状态。
                playback.Play();
                yield return null;

                Assert.IsFalse(playback.HasHandedOff, "重播后应重新处于播放状态");
                Assert.IsTrue(playback.IsPlaying);
                Assert.IsTrue(animator.enabled, "重播应重新启用 Animator");
                Assert.Less(rect.anchoredPosition.y, -900f, "重播应从起始位置开始");
                Assert.IsFalse(button.interactable, "重播期间按钮应再次禁用");

                deadline = Time.realtimeSinceStartup + 6f;
                while (!playback.HasHandedOff && Time.realtimeSinceStartup < deadline)
                {
                    yield return null;
                }

                Assert.IsTrue(playback.HasHandedOff, "重播后应再次完成交接");
                Assert.AreEqual(-700f, rect.anchoredPosition.y, 1f);
                Assert.IsTrue(button.interactable);
            }
            finally
            {
                UnityEngine.Object.Destroy(instance);
            }

            yield return null;
#else
            Assert.Ignore("PlayMode 测试仅在编辑器内运行");
            yield break;
#endif
        }

        [UnityTest]
        public IEnumerator SkipHandsOffImmediately()
        {
#if UNITY_EDITOR
            GameObject prefab = FindGeneratedPrefab("BakedMenu.prefab");
            if (prefab == null)
            {
                Assert.Ignore("找不到 BakedMenu.prefab：请先运行 EditMode 导入测试或 tools/import-bundle.cmd");
            }

            GameObject instance = UnityEngine.Object.Instantiate(prefab);
            try
            {
                MotionBridgePlayback playback = instance.GetComponent<MotionBridgePlayback>();
                MotionBridgeNode playNode = FindNode(instance, "layer-play");
                MotionBridgeSequencePlayer sequence = playback.sequence;

                playback.Play();
                yield return null;

                Assert.IsTrue(sequence.gameObject.activeSelf, "播放中序列应在显示");
                Assert.IsFalse(playNode.gameObject.activeSelf);

                playback.Skip();
                yield return null;

                Assert.IsTrue(playback.HasHandedOff, "Skip 应立即完成交接");
                Assert.IsFalse(playback.IsPlaying);
                Assert.IsFalse(sequence.gameObject.activeSelf, "跳过后序列应隐藏");
                Assert.IsTrue(playNode.gameObject.activeSelf, "跳过后终态层应显示");
                Assert.AreEqual(-150f, ((RectTransform)playNode.transform).anchoredPosition.y, 1f);
                Assert.IsTrue(playNode.GetComponent<Button>().interactable);

                // 幂等：重复跳过不改变状态。
                playback.Skip();
                Assert.IsTrue(playback.HasHandedOff);
                Assert.AreEqual(-150f, ((RectTransform)playNode.transform).anchoredPosition.y, 1f);
            }
            finally
            {
                UnityEngine.Object.Destroy(instance);
            }

            yield return null;
#else
            Assert.Ignore("PlayMode 测试仅在编辑器内运行");
            yield break;
#endif
        }

        [UnityTest]
        public IEnumerator DisabledDuringPlaybackHandsOff()
        {
#if UNITY_EDITOR
            GameObject prefab = FindGeneratedPrefab("MainMenu.prefab");
            if (prefab == null)
            {
                Assert.Ignore("找不到 MainMenu.prefab：请先运行 EditMode 导入测试或 tools/import-bundle.cmd");
            }

            GameObject instance = UnityEngine.Object.Instantiate(prefab);
            try
            {
                MotionBridgePlayback playback = instance.GetComponent<MotionBridgePlayback>();
                MotionBridgeNode playNode = FindNode(instance, "layer-play");
                RectTransform rect = (RectTransform)playNode.transform;
                Button button = playNode.GetComponent<Button>();

                playback.Play();
                yield return null;

                Assert.IsTrue(playback.IsPlaying);

                instance.SetActive(false);

                Assert.IsTrue(playback.HasHandedOff, "播放中被禁用应立即交接，避免停在半途状态");
                Assert.IsFalse(playback.IsPlaying);

                instance.SetActive(true);
                yield return null;

                Assert.AreEqual(-700f, rect.anchoredPosition.y, 1f, "重新启用后应停在终态");
                Assert.IsTrue(button.interactable, "重新启用后按钮应可用");
                Assert.IsFalse(instance.GetComponent<Animator>().enabled, "重新启用后 Animator 应保持停用");
            }
            finally
            {
                UnityEngine.Object.Destroy(instance);
            }

            yield return null;
#else
            Assert.Ignore("PlayMode 测试仅在编辑器内运行");
            yield break;
#endif
        }

        private static MotionBridgeNode FindNode(GameObject root, string layerId)
        {
            MotionBridgeNode[] nodes = root.GetComponentsInChildren<MotionBridgeNode>(true);
            for (int i = 0; i < nodes.Length; i++)
            {
                if (nodes[i].layerId == layerId)
                {
                    return nodes[i];
                }
            }

            return null;
        }

        private static GameObject FindGeneratedPrefab(string fileName)
        {
            string assets = Application.dataPath;
            string best = null;
            DateTime bestWrite = DateTime.MinValue;

            string[] roots = Directory.GetDirectories(assets, "Generated*", SearchOption.TopDirectoryOnly);
            for (int i = 0; i < roots.Length; i++)
            {
                string[] files = Directory.GetFiles(roots[i], fileName, SearchOption.AllDirectories);
                for (int k = 0; k < files.Length; k++)
                {
                    DateTime write = File.GetLastWriteTimeUtc(files[k]);
                    if (write > bestWrite)
                    {
                        bestWrite = write;
                        best = files[k];
                    }
                }
            }

            if (best == null)
            {
                return null;
            }

            string assetPath = "Assets" + best.Substring(assets.Length).Replace('\\', '/');
            return UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
        }
    }
}
