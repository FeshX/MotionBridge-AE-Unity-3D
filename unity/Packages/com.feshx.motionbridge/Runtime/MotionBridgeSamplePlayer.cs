using System;
using System.Collections.Generic;
using UnityEngine;
using Node = FeshX.MotionBridge.MotionBridgeMotionClip.Node;
using Pass = FeshX.MotionBridge.MotionBridgeMotionClip.Pass;

namespace FeshX.MotionBridge
{
    /// <summary>
    /// Drives an explicit set of perspective cameras and centered RectTransforms.
    /// Camera and layer parents share a pixel-space origin at the comp center.
    /// Nested flat passes are parented to their precomp's RectTransform.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MotionBridgeSamplePlayer : MonoBehaviour
    {
        [Serializable]
        public sealed class Target
        {
            public int passId, index;
            public RectTransform plane;
            public Camera camera;
            public CanvasGroup opacity;
            [Tooltip("Use AE's projected 2D affine basis for an already flattened plane.")]
            public bool projected;
            [NonSerialized] internal Pass pass;
            [NonSerialized] internal int slot;
            [NonSerialized] internal Target view;
            [NonSerialized] internal float zoom;
        }

        public TextAsset source;
        public Target[] targets;
        public bool playOnStart = true;
        /// <summary>Optional external clock in seconds, for example AudioSettings.dspTime.</summary>
        public Func<double> PlaybackClock { get; set; }
        public event Action<int> FrameApplied;
        public event Action Completed;
        public int Frame { get; private set; }
        public bool IsPlaying { get; private set; }
        public MotionBridgeMotionClip Clip { get; private set; }

        private double _epoch;
        private double Now => PlaybackClock?.Invoke() ?? Time.unscaledTimeAsDouble;

        public void Initialize()
        {
            if (!source || targets == null || targets.Length == 0)
                throw new InvalidOperationException("Motion source or targets missing.");
            Pause();
            var clip = MotionBridgeMotionClip.Parse(source.text);
            var cameras = new Dictionary<int, Target>();
            foreach (var t in targets)
            {
                if (t == null) throw new ArgumentException("Missing motion binding.");
                t.pass = clip.GetPass(t.passId);
                t.slot = t.pass.Slot(t.index);
                t.view = null;
                var n = t.pass.nodes[t.slot];
                if (n.kind == Node.Camera)
                {
                    if (!t.camera || t.plane) throw new ArgumentException($"Expected camera for {n.name}.");
                    cameras.Add(t.passId, t);
                    t.camera.orthographic = false;
                    t.camera.aspect = (float)t.pass.width / t.pass.height;
                }
                else
                {
                    if (!t.plane || t.camera) throw new ArgumentException($"Expected plane for {n.name}.");
                    t.plane.anchorMin = t.plane.anchorMax = t.plane.pivot = new Vector2(.5f, .5f);
                    t.plane.sizeDelta = new Vector2(n.w, n.h);
                }
            }
            foreach (var t in targets)
                if (t.pass.nodes[t.slot].kind == Node.Flat)
                    cameras.TryGetValue(t.passId, out t.view);
            Clip = clip;
        }

        private void Start()
        {
            if (playOnStart) Play();
        }

        public void Play(int startFrame = 0)
        {
            ApplyFrame(startFrame);
            _epoch = Now - Frame / (double)Clip.fps;
            IsPlaying = true;
        }

        public void Pause() => IsPlaying = false;

        public void Seek(int frame)
        {
            Pause();
            ApplyFrame(frame);
        }

        private void Update()
        {
            if (!IsPlaying) return;
            int next = (int)Math.Max(0, (Now - _epoch) * Clip.fps);
            if (next >= Clip.count)
            {
                if (Frame != Clip.count - 1) ApplyFrame(Clip.count - 1);
                Pause();
                Completed?.Invoke();
            }
            else if (next != Frame) ApplyFrame(next);
        }

        private void ApplyFrame(int frame)
        {
            if (Clip == null) Initialize();
            Frame = Mathf.Clamp(frame, 0, Clip.count - 1);
            // Screen-aligned layers use the current camera, regardless of binding order.
            foreach (var t in targets) if (t.camera) Apply(t);
            foreach (var t in targets) if (t.plane) Apply(t);
            FrameApplied?.Invoke(Frame);
        }

        private void Apply(Target t)
        {
            var n = t.pass.nodes[t.slot];
            var v = t.pass.frames[Frame].v;
            int k = t.slot * MotionBridgeMotionClip.Stride;
            float cx = t.pass.width * .5f, cy = t.pass.height * .5f;
            Vector3 origin = new Vector3(v[k] - cx, cy - v[k+1], v[k+2]);
            Vector3 x = new Vector3(v[k+3], -v[k+4], v[k+5]);
            Vector3 y = new Vector3(-v[k+6], v[k+7], -v[k+8]);
            Vector3 z = new Vector3(v[k+9], -v[k+10], v[k+11]);

            if (t.camera)
            {
                t.zoom = v[k+16];
                t.camera.fieldOfView = 2 * Mathf.Atan(cy / t.zoom) * Mathf.Rad2Deg;
                t.camera.transform.SetLocalPositionAndRotation(origin, Quaternion.LookRotation(z, y));
                return;
            }

            if (t.opacity) t.opacity.alpha = Mathf.Clamp01(v[k+15] * .01f);
            Vector3 center;
            if (t.projected)
            {
                // Nested camera result expressed in the local pixels of the parent plane.
                var tl = new Vector3(v[k+17] - cx, cy - v[k+18], 0);
                var tr = new Vector3(v[k+19] - cx, cy - v[k+20], 0);
                var bl = new Vector3(v[k+21] - cx, cy - v[k+22], 0);
                x = (tr - tl) / n.w;
                y = (tl - bl) / n.h;
                z = Vector3.forward;
                center = (tr + bl) * .5f;
            }
            else
            {
                center = origin + x * (n.w * .5f - v[k+12]) +
                         y * (v[k+13] - n.h * .5f) - z * v[k+14];
            }

            // Signed scale preserves mirrored artwork. A zero axis is a valid wipe.
            float sx = x.magnitude, sy = y.magnitude;
            if (Vector3.Dot(Vector3.Cross(x, y), z) < 0) sx = -sx;
            Quaternion rotation = sy > 1e-7f ? Quaternion.LookRotation(z, y) :
                sx != 0 ? Quaternion.LookRotation(z, Vector3.Cross(z, x)) : Quaternion.identity;
            if (t.view != null)
            {
                Transform view = t.view.camera.transform;
                center = view.localPosition + view.localRotation * (center + Vector3.forward * t.view.zoom);
                rotation = view.localRotation * rotation;
            }
            t.plane.SetLocalPositionAndRotation(center, rotation);
            t.plane.localScale = new Vector3(sx, sy, 1);
        }
    }
}
