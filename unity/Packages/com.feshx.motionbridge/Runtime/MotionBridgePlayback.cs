using System;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace FeshX.MotionBridge
{
    /// <summary>
    /// 原生或烘焙路径的运行时：播放、交接、以及重播/跳过/中途禁用这些分支。
    ///
    /// 交接语义（全部走同一条 Handoff 路径，幂等）：
    /// - 自然结束：播放时间到达 handoffSeconds。
    /// - Skip()：立即交接。
    /// - 播放中被禁用：OnDisable 立即交接，避免 UI 停在“按钮不可点、序列停住”的半途状态。
    /// - 重播：再次调用 Play()，从第 0 帧重新开始。
    /// </summary>
    [RequireComponent(typeof(Animator))]
    public sealed class MotionBridgePlayback : MonoBehaviour
    {
        [Tooltip("交接时间（秒）。到达后停用 Animator 并启用交互。")]
        public float handoffSeconds;

        [Tooltip("播放期间禁用、交接后启用的按钮。")]
        public Button[] interactableButtons;

        [Tooltip("烘焙转场的帧序列；为空时走原生动画路径。")]
        public MotionBridgeSequencePlayer sequence;

        [Tooltip("被序列覆盖的终态节点：播放期间隐藏，交接后显示。")]
        public MotionBridgeNode[] coveredNodes;

        public UnityEvent onHandoff;

        private Animator _animator;
        private MotionBridgeNode[] _nodes;
        private bool _handedOff;
        private bool _playing;
        private float _startTime;

        /// <summary>是否已经完成交接（动画停止、按钮可用）。</summary>
        public bool HasHandedOff
        {
            get { return _handedOff; }
        }

        /// <summary>是否正在播放且尚未交接。</summary>
        public bool IsPlaying
        {
            get { return _playing && !_handedOff; }
        }

        private void Awake()
        {
            EnsureInitialized();
            SetInteractive(false);
        }

        /// <summary>对象在播放中途被禁用时立即交接，避免停留在半途状态。</summary>
        private void OnDisable()
        {
            if (_playing && !_handedOff)
            {
                Handoff();
            }
        }

        private void OnDestroy()
        {
            _playing = false;
            onHandoff = null;
        }

        /// <summary>从剪辑起点重新播放，并重新进入不可交互状态。</summary>
        public void Play()
        {
            if (!gameObject.activeSelf)
            {
                gameObject.SetActive(true);
            }

            EnsureInitialized();

            _handedOff = false;
            _playing = true;
            _startTime = Time.unscaledTime;

            _animator.enabled = true;
            _animator.Rebind();
            _animator.Update(0f);

            // 烘焙路径：播放期间隐藏终态层，避免与序列双重 alpha 叠加。
            SetCoveredActive(false);
            if (sequence != null)
            {
                sequence.Show();
            }

            SetInteractive(false);
        }

        /// <summary>跳过剩余动画，立即进入终态并启用交互。未在播放时调用也安全。</summary>
        public void Skip()
        {
            Handoff();
        }

        private void Update()
        {
            if (!_playing || _handedOff)
            {
                return;
            }

            float elapsed = Time.unscaledTime - _startTime;

            if (sequence != null)
            {
                sequence.ApplyElapsed(elapsed);
            }

            if (elapsed >= handoffSeconds)
            {
                Handoff();
            }
        }

        /// <summary>立即交接：还原终态、停用 Animator、启用按钮。幂等。</summary>
        public void Handoff()
        {
            if (_handedOff)
            {
                return;
            }

            EnsureInitialized();

            _handedOff = true;
            _playing = false;

            if (_animator != null)
            {
                _animator.enabled = false;
            }

            if (_nodes != null)
            {
                foreach (MotionBridgeNode node in _nodes)
                {
                    node.RestoreTerminal();
                }
            }

            if (sequence != null)
            {
                sequence.Hide();
            }

            SetCoveredActive(true);
            SetInteractive(true);
            if (onHandoff != null)
            {
                onHandoff.Invoke();
            }
        }

        /// <summary>
        /// 组件可能挂在一个初始为 inactive 的对象上，Awake 不会先跑；
        /// 所以 Play/Skip/Handoff 入口都先确保引用就绪。
        /// </summary>
        private void EnsureInitialized()
        {
            if (_animator == null)
            {
                _animator = GetComponent<Animator>();
            }

            if (_nodes == null)
            {
                _nodes = GetComponentsInChildren<MotionBridgeNode>(true);
                foreach (MotionBridgeNode node in _nodes)
                {
                    node.Capture();
                }
            }
        }

        private void SetInteractive(bool value)
        {
            if (interactableButtons == null)
            {
                return;
            }

            foreach (Button button in interactableButtons)
            {
                if (button != null)
                {
                    button.interactable = value;
                }
            }
        }

        private void SetCoveredActive(bool value)
        {
            if (coveredNodes == null)
            {
                return;
            }

            for (int i = 0; i < coveredNodes.Length; i++)
            {
                if (coveredNodes[i] != null)
                {
                    coveredNodes[i].gameObject.SetActive(value);
                }
            }
        }
    }
}
