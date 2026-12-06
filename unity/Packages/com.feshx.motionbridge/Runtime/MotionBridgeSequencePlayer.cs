using UnityEngine;
using UnityEngine.UI;

namespace FeshX.MotionBridge
{
    /// <summary>
    /// 烘焙转场的逐帧播放器。按“已经过的时间”选帧，而不是每帧自增，
    /// 这样掉帧时只会跳帧，不会越走越慢、也不会与交接点错位。
    /// </summary>
    [RequireComponent(typeof(Image))]
    public sealed class MotionBridgeSequencePlayer : MonoBehaviour
    {
        [Tooltip("按顺序排列的每一帧。")]
        public Sprite[] frames;

        public float framesPerSecond = 30f;

        [Tooltip("序列相对于播放起点的开始时间（秒）。")]
        public float startSeconds;

        [Tooltip("显示帧的 Image；为空时取自身。")]
        public Image target;

        /// <summary>最近一次实际显示的帧序号，-1 表示尚未显示。</summary>
        public int LastFrameIndex { get; private set; }

        private void Awake()
        {
            LastFrameIndex = -1;
            if (target == null)
            {
                target = GetComponent<Image>();
            }
        }

        public void Show()
        {
            gameObject.SetActive(true);
            LastFrameIndex = -1;
            ApplyElapsed(0f);
        }

        public void Hide()
        {
            gameObject.SetActive(false);
        }

        public void ApplyElapsed(float elapsedSeconds)
        {
            if (target == null || frames == null || frames.Length == 0 || framesPerSecond <= 0f)
            {
                return;
            }

            float time = elapsedSeconds - startSeconds;
            if (time < 0f)
            {
                time = 0f;
            }

            int index = Mathf.FloorToInt(time * framesPerSecond);
            if (index < 0)
            {
                index = 0;
            }

            if (index >= frames.Length)
            {
                index = frames.Length - 1;
            }

            if (index == LastFrameIndex)
            {
                return;
            }

            LastFrameIndex = index;
            target.sprite = frames[index];
        }
    }
}
