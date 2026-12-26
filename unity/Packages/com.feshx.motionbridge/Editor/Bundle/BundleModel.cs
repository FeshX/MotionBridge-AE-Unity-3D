using System.Collections.Generic;

namespace FeshX.MotionBridge.Editor.Bundle
{
    /// <summary>bundle 的语义模型。字段名与 manifest.json 保持一一对应。</summary>
    public sealed class BundleManifest
    {
        public string Format;
        public int VersionMajor;
        public int VersionMinor;
        public string VersionText;
        public string SourceProjectId;
        public string SamplingInterpolation = "linear";
        public string TransitionMode;

        public CompositionDef Composition;
        public readonly List<AssetDef> Assets = new List<AssetDef>();
        public readonly List<LayerDef> Layers = new List<LayerDef>();
        public readonly List<string> RequiredFeatures = new List<string>();
        public SequenceDef Sequence;

        /// <summary>可选的交接参考帧（AE 渲染的终态画面），用于导入后的像素比对。</summary>
        public ReferenceDef Reference;

        /// <summary>可选的 AE 相机；存在时表示这个合成走 3D 路径。</summary>
        public CameraDef Camera;
        public string HandoffPlateAssetId;

        public string RootDirectory;
        public string ManifestPath;

        public AssetDef FindAsset(string id)
        {
            for (int i = 0; i < Assets.Count; i++)
            {
                if (Assets[i].Id == id)
                {
                    return Assets[i];
                }
            }

            return null;
        }

        public LayerDef FindLayer(string id)
        {
            for (int i = 0; i < Layers.Count; i++)
            {
                if (Layers[i].Id == id)
                {
                    return Layers[i];
                }
            }

            return null;
        }
    }

    public sealed class CompositionDef
    {
        public string Id;
        public string Name;
        public double Width;
        public double Height;
        public int FpsNumerator;
        public int FpsDenominator;
        public double DisplayStartSeconds;
        public double RangeStartSeconds;
        public double RangeEndSeconds;
        public double HandoffSeconds;

        public double Fps
        {
            get { return FpsDenominator > 0 ? FpsNumerator / (double)FpsDenominator : 0d; }
        }
    }

    public sealed class AssetDef
    {
        public string Id;
        public string Path;
        public string Kind;
        public double Width;
        public double Height;
        public string Alpha;
        public string Sha256;
        public string AbsolutePath;
    }

    public sealed class LayerDef
    {
        public string Id;
        public string Name;
        public string ParentId;
        public int OrderTopFirst;
        public string Role = "layer";
        public string AssetId;
        public double InSeconds;
        public double OutSeconds;
        public double[] LocalImageRect;
        public double[] Anchor;
        public TransformSnapshot Snapshot;
        public readonly List<TrackDef> Tracks = new List<TrackDef>();

        /// <summary>输出策略：native_2d / native_3d_plane / baked_visual。</summary>
        public string OutputMode = "native_2d";

        /// <summary>
        /// AE 效果和来源类型提示。当前 outputMode 仍是最终渲染策略，
        /// effectHints 只用于诊断和后续 Shader 重建，避免把未实现的效果误当成原生效果。
        /// </summary>
        public readonly List<EffectHintDef> EffectHints = new List<EffectHintDef>();

        /// <summary>复杂效果的明确回退策略，例如 ae_baked_frame。</summary>
        public string FallbackMode = "none";

        /// <summary>3D 图层的终态仿射基（由 AE 的 layer.toWorld 采样得到）。</summary>
        public Transform3DDef Transform3D;

        /// <summary>3D 逐帧采样（可选）。</summary>
        public readonly List<Transform3DSample> Samples3D = new List<Transform3DSample>();

        /// <summary>
        /// AE toComp() 返回的四个角点，按左上、右上、左下、右下排列，
        /// 数组格式为 [x0,y0,x1,y1,x2,y2,x3,y3]，单位是合成像素。
        /// </summary>
        public double[] AeScreenCorners;

        public bool Is3D
        {
            get { return OutputMode == "native_3d_plane"; }
        }

        public bool IsButton
        {
            get { return Role == "button"; }
        }

        public TrackDef GetTrack(string property)
        {
            for (int i = 0; i < Tracks.Count; i++)
            {
                if (Tracks[i].Property == property)
                {
                    return Tracks[i];
                }
            }

            return null;
        }
    }

    /// <summary>
    /// 3D 图层的一组仿射基：origin 是图层锚点在世界空间的位置（toWorld(anchorPoint)），
    /// basisX/Y/Z 是三个轴方向的向量（含缩放长度）。用 toWorld 采样可以直接
    /// 绕开 AE orientation/rotation 的欧拉次序，不需要假设分量如何组合。
    /// </summary>
    public sealed class Transform3DDef
    {
        public double[] Origin;
        public double[] BasisX;
        public double[] BasisY;
        public double[] BasisZ;
    }

    public sealed class EffectHintDef
    {
        public string Kind;
        public string Name;
        public string MatchName;
        public string Strategy;
        public double[] Color;
    }

    public sealed class Transform3DSample
    {
        public double Time;
        public double[] Origin;
        public double[] BasisX;
        public double[] BasisY;
        public double[] BasisZ;
    }

    /// <summary>AE 相机，基向量由相机的 toWorldVec 在交接帧采样得到。</summary>
    public sealed class CameraDef
    {
        public string Type = "single-node";
        public double[] Position;
        public double[] TargetPoint;
        public double[] Orientation;
        public double[] Rotation;
        public double[] BasisX;
        public double[] BasisY;
        public double[] BasisZ;
        public double Zoom;
        public double NearClip;
        public double FarClip;

        public bool HasWorldBasis
        {
            get { return BasisX != null && BasisY != null && BasisZ != null; }
        }

        public bool HasRotation
        {
            get
            {
                return IsNonZero(Orientation) || IsNonZero(Rotation);
            }
        }

        private static bool IsNonZero(double[] values)
        {
            if (values == null)
            {
                return false;
            }

            for (int i = 0; i < values.Length; i++)
            {
                if (System.Math.Abs(values[i]) > 1e-4d)
                {
                    return true;
                }
            }

            return false;
        }
    }

    public sealed class TransformSnapshot
    {
        public double[] Position;
        public double[] ScalePercent;
        public double RotationDegrees;
        public double OpacityPercent;
    }

    public sealed class TrackDef
    {
        public string Property;
        public string Interpolation;
        public readonly List<SampleDef> Samples = new List<SampleDef>();

        public int Arity
        {
            get
            {
                switch (Property)
                {
                    case "position":
                    case "scale":
                        return 2;
                    default:
                        return 1;
                }
            }
        }
    }

    public sealed class SampleDef
    {
        public double Time;
        public double[] Values;
    }

    /// <summary>交接参考帧：AE 侧渲染的终态画面，用来对照 Unity 重建结果。</summary>
    public sealed class ReferenceDef
    {
        public string HandoffImage;
        public string Alpha;
        public string AbsolutePath;
    }

    /// <summary>烘焙转场的帧序列。声明了 bakedRect 时只烘焙合成中的一块区域。</summary>
    public sealed class SequenceDef
    {
        public string PathPattern;
        public int IndexStart;
        public int IndexDigits = 6;
        public int FrameCount;
        public double Fps;
        public double StartSeconds;
        public double Width;
        public double Height;
        public long TotalBytes;

        /// <summary>烘焙区域 [left, top, width, height]，合成坐标系；仅显式声明时非空。</summary>
        public double[] BakedRect;

        public readonly List<string> Frames = new List<string>();
        public readonly List<string> AbsoluteFrames = new List<string>();
        public readonly List<string> CoveredLayerIds = new List<string>();

        public bool HasBakedRect
        {
            get { return BakedRect != null; }
        }

        public double DurationSeconds
        {
            get { return Fps > 0d ? FrameCount / Fps : 0d; }
        }
    }
}
