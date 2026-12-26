using System;
using System.Globalization;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace FeshX.MotionBridge.Editor.Demo
{
    /// <summary>
    /// 把导入生成的 Prefab 在若干时间点渲染成 PNG，用来肉眼检查整段转场，
    /// 不需要进入 Play 模式，也不需要人工截图。
    /// </summary>
    public static class StoryboardRenderer
    {
        public static int Render(string prefabPath, string outputDirectory, int frameCount)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (prefab == null)
            {
                Debug.LogError(MBText.T("[MotionBridge] 找不到 Prefab：") + prefabPath);
                return 1;
            }

            GameObject instance = UnityEngine.Object.Instantiate(prefab);
            try
            {
                Canvas canvas = instance.GetComponent<Canvas>();
                if (canvas == null)
                {
                    Debug.LogError(MBText.T("[MotionBridge] Prefab 根节点没有 Canvas"));
                    return 1;
                }

                int width;
                int height;
                MotionBridgePlayback playback = instance.GetComponent<MotionBridgePlayback>();
                CanvasScalerInfo(instance, out width, out height);

                double duration = playback != null && playback.handoffSeconds > 0f
                    ? playback.handoffSeconds
                    : 1.0;

                Directory.CreateDirectory(outputDirectory);

                AnimationClip clip = FindClip(instance);

                for (int i = 0; i < frameCount; i++)
                {
                    float time = frameCount > 1 ? (float)(duration * i / (frameCount - 1)) : 0f;
                    ApplyFrame(instance, playback, clip, time);

                    Texture2D texture = Verify.SceneCapture.Render(instance, width, height);
                    if (texture == null)
                    {
                        Debug.LogError(MBText.T("[MotionBridge] 第 ") + i + MBText.T(" 帧渲染失败"));
                        return 1;
                    }

                    try
                    {
                        string file = Path.Combine(outputDirectory,
                            string.Format(CultureInfo.InvariantCulture, "frame_{0:000}.png", i));
                        File.WriteAllBytes(file, texture.EncodeToPNG());
                    }
                    finally
                    {
                        UnityEngine.Object.DestroyImmediate(texture);
                    }
                }

                Debug.Log("[MotionBridge] storyboard written to " + outputDirectory);
                return 0;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(instance);
            }
        }

        private static void CanvasScalerInfo(GameObject instance, out int width, out int height)
        {
            // 画布尺寸在 Overlay 模式下由屏幕决定，这里以 CanvasScaler 的参考分辨率为准。
            UnityEngine.UI.CanvasScaler scaler = instance.GetComponent<UnityEngine.UI.CanvasScaler>();
            if (scaler != null)
            {
                width = Mathf.RoundToInt(scaler.referenceResolution.x);
                height = Mathf.RoundToInt(scaler.referenceResolution.y);
                return;
            }

            RectTransform rect = (RectTransform)instance.transform;
            width = Mathf.RoundToInt(rect.sizeDelta.x);
            height = Mathf.RoundToInt(rect.sizeDelta.y);
        }

        private static AnimationClip FindClip(GameObject instance)
        {
            Animator animator = instance.GetComponent<Animator>();
            if (animator == null || animator.runtimeAnimatorController == null)
            {
                return null;
            }

            AnimationClip[] clips = animator.runtimeAnimatorController.animationClips;
            return clips != null && clips.Length > 0 ? clips[0] : null;
        }

        private static void ApplyFrame(GameObject instance, MotionBridgePlayback playback, AnimationClip clip, float time)
        {
            if (clip != null)
            {
                clip.SampleAnimation(instance, time);
            }

            if (playback != null && playback.sequence != null)
            {
                playback.sequence.gameObject.SetActive(true);
                playback.sequence.ApplyElapsed(time);

                if (playback.coveredNodes != null)
                {
                    for (int i = 0; i < playback.coveredNodes.Length; i++)
                    {
                        if (playback.coveredNodes[i] != null)
                        {
                            playback.coveredNodes[i].gameObject.SetActive(false);
                        }
                    }
                }
            }
        }
    }
}
