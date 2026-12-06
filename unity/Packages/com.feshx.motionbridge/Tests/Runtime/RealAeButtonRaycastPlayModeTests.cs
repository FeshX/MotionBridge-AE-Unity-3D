using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace FeshX.MotionBridge.Tests
{
    public class RealAeButtonRaycastPlayModeTests
    {
        // This is the prefab recorded by the real AE parented-camera import report.
        private const string PrefabPath = "Assets/GeneratedAeValidation/MotionBridge3D_Fixture/20261110-115142/MotionBridge3D_Fixture.prefab";

        [UnityTest]
        public IEnumerator RealAePlaneReceivesRaycastsAndClicksOnlyAfterHandoff()
        {
#if UNITY_EDITOR
            GameObject prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (prefab == null)
                Assert.Ignore("真实 AE 样例的导入 Prefab 不存在；请先导入 sample-ae-parented-camera 并更新测试路径。");

            GameObject eventObject = new GameObject("MotionBridgeTestEventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
            GameObject instance = Object.Instantiate(prefab);
            try
            {
                EventSystem events = eventObject.GetComponent<EventSystem>();
                Canvas canvas = instance.GetComponent<Canvas>();
                GraphicRaycaster raycaster = instance.GetComponent<GraphicRaycaster>();
                MotionBridgePlayback playback = instance.GetComponent<MotionBridgePlayback>();
                Button button = instance.GetComponentInChildren<Button>();
                Assert.IsNotNull(canvas);
                Assert.AreEqual(RenderMode.WorldSpace, canvas.renderMode);
                Assert.IsNotNull(canvas.worldCamera);
                Assert.IsFalse(canvas.worldCamera.orthographic);
                Assert.IsNotNull(raycaster);
                Assert.IsNotNull(playback);
                Assert.IsNotNull(button);
                Assert.IsTrue(button.targetGraphic.raycastTarget);

                int clicks = 0;
                button.onClick.AddListener(() => clicks++);
                playback.Play();
                yield return null;
                Canvas.ForceUpdateCanvases();

                RectTransform rect = (RectTransform)button.transform;
                PointerEventData pointer = new PointerEventData(events);
                GameObject hit = Hit(raycaster, canvas.worldCamera, rect, new Vector2(0.5f, 0.5f), pointer);
                Assert.AreEqual(button.gameObject, hit, "播放期间射线仍可命中按钮图形");
                SendClick(hit, pointer);
                Assert.AreEqual(0, clicks, "交接前不得触发点击");

                playback.Skip();
                yield return null;
                Assert.IsTrue(playback.HasHandedOff);
                Assert.IsTrue(button.interactable);

                foreach (float scale in new[] { 1f, 0.5f })
                {
                    instance.transform.localScale = Vector3.one * scale;
                    yield return null;
                    Canvas.ForceUpdateCanvases();

                    hit = Hit(raycaster, canvas.worldCamera, rect, new Vector2(0.5f, 0.5f), pointer);
                    Assert.AreEqual(button.gameObject, hit, "按钮中心应命中，scale=" + scale);
                    SendClick(hit, pointer);
                    Assert.AreEqual(scale == 1f ? 1 : 2, clicks);
                    Assert.AreEqual(button.gameObject, Hit(raycaster, canvas.worldCamera, rect, new Vector2(0.99f, 0.5f), pointer), "边缘内侧应命中");
                    Assert.IsNull(Hit(raycaster, canvas.worldCamera, rect, new Vector2(1.02f, 0.5f), pointer), "边缘外侧不应命中");
                    // The real PNG has almost transparent corners. Default Image hit testing is rectangular.
                    Assert.AreEqual(button.gameObject, Hit(raycaster, canvas.worldCamera, rect, new Vector2(0.01f, 0.01f), pointer), "当前低透明度角落仍会命中");
                }
                Debug.Log("MotionBridge raycast test screen: " + Screen.width + "x" + Screen.height);
            }
            finally
            {
                Object.Destroy(instance);
                Object.Destroy(eventObject);
            }
            yield return null;
#else
            Assert.Ignore("测试需要编辑器内已导入的真实 AE 样例。");
            yield break;
#endif
        }

        private static GameObject Hit(GraphicRaycaster raycaster, Camera camera, RectTransform rect, Vector2 uv, PointerEventData pointer)
        {
            Rect bounds = rect.rect;
            Vector3 local = new Vector3(Mathf.LerpUnclamped(bounds.xMin, bounds.xMax, uv.x), Mathf.LerpUnclamped(bounds.yMin, bounds.yMax, uv.y), 0f);
            pointer.position = camera.WorldToScreenPoint(rect.TransformPoint(local));
            var results = new List<RaycastResult>();
            raycaster.Raycast(pointer, results);
            return results.Count == 0 ? null : results[0].gameObject;
        }

        private static void SendClick(GameObject target, PointerEventData pointer)
        {
            Assert.IsNotNull(target);
            ExecuteEvents.Execute(target, pointer, ExecuteEvents.pointerDownHandler);
            ExecuteEvents.Execute(target, pointer, ExecuteEvents.pointerUpHandler);
            ExecuteEvents.Execute(target, pointer, ExecuteEvents.pointerClickHandler);
        }
    }
}
