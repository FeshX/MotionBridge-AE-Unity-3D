using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace FeshX.MotionBridge
{
    /// <summary>AE frame samples, grouped by composition. Times and coordinates are in frames and pixels.</summary>
    [Serializable]
    public sealed class MotionBridgeMotionClip
    {
        public const int Stride = 25;
        public string format;
        public float fps;
        public int first, count;
        public Pass[] passes;

        [Serializable]
        public sealed class Node
        {
            public const int Flat = 0, Plane = 1, Camera = 2;
            public int index, kind, w, h;
            public string name;
        }

        [Serializable]
        public sealed class Frame
        {
            public float[] v;
        }

        [Serializable]
        public sealed class Pass
        {
            public int id, width, height;
            public string name;
            public Node[] nodes;
            public Frame[] frames;

            public int Slot(int layerIndex)
            {
                for (int i = 0; i < nodes.Length; i++)
                    if (nodes[i].index == layerIndex) return i;
                throw new ArgumentException($"Layer {layerIndex} missing from {name}.");
            }
        }

        public Pass GetPass(int id)
        {
            foreach (var pass in passes)
                if (pass.id == id) return pass;
            throw new ArgumentException($"Missing motion pass {id}.");
        }

        public static MotionBridgeMotionClip Parse(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) throw new InvalidDataException("Empty motion file.");
            var data = JsonUtility.FromJson<MotionBridgeMotionClip>(json.TrimStart('\uFEFF'));
            if (data == null || data.format != "motionbridge-motion-1" || data.count < 1 ||
                data.first < 0 || !(data.fps > 0) || float.IsInfinity(data.fps) ||
                data.passes == null || data.passes.Length == 0)
                throw new InvalidDataException("Invalid MotionBridge motion header.");
            var ids = new HashSet<int>();
            foreach (var pass in data.passes)
            {
                if (pass == null || !ids.Add(pass.id) || pass.width < 1 || pass.height < 1 ||
                    pass.nodes == null || pass.nodes.Length == 0 ||
                    pass.frames == null || pass.frames.Length != data.count)
                    throw new InvalidDataException("Invalid or duplicate motion pass.");
                var indices = new HashSet<int>();
                int camera = -1;
                for (int i = 0; i < pass.nodes.Length; i++)
                {
                    var node = pass.nodes[i];
                    if (node == null || node.index < 1 || !indices.Add(node.index) ||
                        node.kind < Node.Flat || node.kind > Node.Camera ||
                        (node.kind != Node.Camera && (node.w < 1 || node.h < 1)))
                        throw new InvalidDataException($"Invalid node in {pass.name}.");
                    if (node.kind != Node.Camera) continue;
                    if (camera >= 0) throw new InvalidDataException($"Multiple cameras in {pass.name}.");
                    camera = i;
                }

                foreach (var frame in pass.frames)
                {
                    var values = frame?.v;
                    if (values == null || values.Length != Stride * pass.nodes.Length ||
                        (camera >= 0 && !(values[camera * Stride + 16] > 0)))
                        throw new InvalidDataException($"Invalid sample in {pass.name}.");
                    foreach (float value in values)
                        if (float.IsNaN(value) || float.IsInfinity(value))
                            throw new InvalidDataException($"Non-finite value in {pass.name}.");
                }
            }
            return data;
        }
    }
}
