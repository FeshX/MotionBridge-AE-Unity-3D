using UnityEngine;

namespace FeshX.MotionBridge
{
    /// <summary>
    /// 用户外壳。挂在用户自己的 Prefab 根节点上，记录来源 bundle 的身份
    /// 与当前挂载的生成子树版本。重复导入时只替换 GeneratedRoot 子树，
    /// 外壳根节点上的业务组件和回调保持不变。
    /// </summary>
    public sealed class MotionBridgeShell : MonoBehaviour
    {
        public string bundleFormatVersion;
        public string sourceProjectId;
        public string compositionId;
        public string generatedVersion;
        public GameObject subtreePrefab;
    }
}
