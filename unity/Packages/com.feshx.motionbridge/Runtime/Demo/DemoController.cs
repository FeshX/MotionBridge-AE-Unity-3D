using UnityEngine;
using UnityEngine.UI;

namespace FeshX.MotionBridge.Demo
{
    /// <summary>
    /// Demo 场景的驱动：播放一次入场，提供重播与跳过。
    /// 这只是演示用，不属于包本体。
    /// </summary>
    public sealed class DemoController : MonoBehaviour
    {
        public MotionBridgePlayback playback;
        public Button replayButton;
        public Button skipButton;
        public Text status;

        private void Start()
        {
            if (replayButton != null)
            {
                replayButton.onClick.AddListener(Replay);
            }

            if (skipButton != null)
            {
                skipButton.onClick.AddListener(Skip);
            }

            if (playback != null)
            {
                playback.onHandoff.AddListener(OnHandoff);
            }

            Replay();
        }

        public void Replay()
        {
            if (playback == null)
            {
                return;
            }

            if (status != null)
            {
                status.text = "Playing…  (buttons are locked until the handoff)";
            }

            playback.Play();
        }

        public void Skip()
        {
            if (playback != null)
            {
                playback.Skip();
            }
        }

        private void OnHandoff()
        {
            if (status != null)
            {
                status.text = "Handoff complete — UI is live. Press Replay to run again.";
            }
        }
    }
}
