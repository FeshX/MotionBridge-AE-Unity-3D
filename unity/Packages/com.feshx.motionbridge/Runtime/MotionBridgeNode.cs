using UnityEngine;
using UnityEngine.UI;

namespace FeshX.MotionBridge
{
    /// <summary>
    /// 单个 AE 图层对应的节点。记录该节点的稳定 ID，
    /// 并在运行时保存“终态”变换，供动画交接后显式还原。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MotionBridgeNode : MonoBehaviour
    {
        public string layerId;
        public string sourceName;

        [SerializeField] private bool _useAlphaHitTest;

        public bool UseAlphaHitTest
        {
            get => _useAlphaHitTest;
            set => _useAlphaHitTest = value;
        }

        private RectTransform _rect;
        private CanvasGroup _group;
        private Vector2 _terminalPosition;
        private Vector3 _terminalScale;
        private float _terminalRotationZ;
        private float _terminalAlpha;
        private bool _captured;

        private void Awake()
        {
            Capture();
            if (_useAlphaHitTest && TryGetComponent(out Image image))
            {
                Sprite sprite = image.overrideSprite;
                if (sprite == null || sprite.packed || !sprite.texture.isReadable)
                {
                    image.raycastTarget = false;
                    Debug.LogWarning("分层交接帧按钮需要可读、未打包的 Sprite 才能启用透明区域命中。", this);
                    return;
                }

                image.alphaHitTestMinimumThreshold = 0.1f;
            }
        }

        /// <summary>把当前（预制体上作者编辑的）状态记录为终态。</summary>
        public void Capture()
        {
            _rect = transform as RectTransform;
            if (_rect == null)
            {
                return;
            }

            _group = GetComponent<CanvasGroup>();
            _terminalPosition = _rect.anchoredPosition;
            _terminalScale = _rect.localScale;
            _terminalRotationZ = _rect.localEulerAngles.z;
            _terminalAlpha = _group != null ? _group.alpha : 1f;
            _captured = true;
        }

        /// <summary>动画交接时调用：把节点恢复到终态，抵消 Animator 留下的中间值。</summary>
        public void RestoreTerminal()
        {
            if (!_captured)
            {
                Capture();
            }

            if (_rect == null || !_captured)
            {
                return;
            }

            _rect.anchoredPosition = _terminalPosition;
            _rect.localScale = _terminalScale;

            Vector3 euler = _rect.localEulerAngles;
            euler.z = _terminalRotationZ;
            _rect.localEulerAngles = euler;

            if (_group != null)
            {
                _group.alpha = _terminalAlpha;
            }
        }
    }
}
