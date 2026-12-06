using UnityEngine;
using UnityEngine.UI;

namespace FeshX.MotionBridge.Editor.Verify
{
    /// <summary>
    /// 把一个已经实例化的 UI 层级渲染成贴图。
    /// 生成的 Canvas 是 Overlay 模式，不经过相机，所以这里临时切到 ScreenSpaceCamera，
    /// 并用 1:1 的像素缩放保证输出与 Overlay 下的布局一致。
    /// </summary>
    public static class SceneCapture
    {
        public static Texture2D Render(GameObject instance, int width, int height)
        {
            if (instance == null || width <= 0 || height <= 0)
            {
                return null;
            }

            Canvas sourceCanvas = instance.GetComponent<Canvas>();
            if (sourceCanvas != null && sourceCanvas.renderMode == RenderMode.WorldSpace)
            {
                return RenderWorldSpace(sourceCanvas, width, height);
            }

            RenderTexture renderTexture = RenderTexture.GetTemporary(
                width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);

            GameObject cameraObject = null;

            try
            {
                cameraObject = new GameObject("MotionBridgeCaptureCamera");
                Camera camera = cameraObject.AddComponent<Camera>();
                camera.orthographic = true;
                camera.orthographicSize = height * 0.5f;
                camera.transform.position = new Vector3(width * 0.5f, height * 0.5f, -10f);
                camera.transform.rotation = Quaternion.identity;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = new Color(0f, 0f, 0f, 0f);
                camera.cullingMask = ~0;
                camera.nearClipPlane = 0.1f;
                camera.farClipPlane = 1000f;
                camera.allowHDR = false;
                camera.allowMSAA = false;
                camera.targetTexture = renderTexture;
                camera.enabled = false;

                Canvas canvas = instance.GetComponent<Canvas>();
                if (canvas == null)
                {
                    return null;
                }

                CanvasScaler scaler = instance.GetComponent<CanvasScaler>();
                if (scaler != null)
                {
                    scaler.enabled = false;
                }

                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = camera;
                canvas.planeDistance = 10f;
                canvas.scaleFactor = 1f;

                camera.Render();

                RenderTexture previous = RenderTexture.active;
                RenderTexture.active = renderTexture;
                Texture2D texture = new Texture2D(width, height, TextureFormat.RGBA32, false, false);
                texture.ReadPixels(new Rect(0f, 0f, width, height), 0, 0);
                texture.Apply(false, false);
                RenderTexture.active = previous;

                return texture;
            }
            finally
            {
                if (cameraObject != null)
                {
                    UnityEngine.Object.DestroyImmediate(cameraObject);
                }

                RenderTexture.ReleaseTemporary(renderTexture);
            }
        }

        // Use the generated perspective camera; replacing it with an orthographic
        // capture camera would silently invalidate the 3D comparison.
        private static Texture2D RenderWorldSpace(Canvas canvas, int width, int height)
        {
            Camera camera = canvas.worldCamera;
            if (camera == null || camera.orthographic) return null;
            RenderTexture target = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            RenderTexture previousActive = RenderTexture.active;
            RenderTexture previousTarget = camera.targetTexture;
            float previousAspect = camera.aspect;
            bool previousEnabled = camera.enabled;
            bool previousHdr = camera.allowHDR;
            bool previousMsaa = camera.allowMSAA;
            try
            {
                camera.enabled = false;
                camera.targetTexture = target;
                camera.aspect = (float)width / height;
                camera.allowHDR = false;
                camera.allowMSAA = false;
                Canvas.ForceUpdateCanvases();
                camera.Render();
                RenderTexture.active = target;
                Texture2D image = new Texture2D(width, height, TextureFormat.RGBA32, false, false);
                image.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                image.Apply(false, false);
                return image;
            }
            finally
            {
                RenderTexture.active = previousActive;
                camera.targetTexture = previousTarget;
                camera.aspect = previousAspect;
                camera.enabled = previousEnabled;
                camera.allowHDR = previousHdr;
                camera.allowMSAA = previousMsaa;
                RenderTexture.ReleaseTemporary(target);
            }
        }
    }
}
