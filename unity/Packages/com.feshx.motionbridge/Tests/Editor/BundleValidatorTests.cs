using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using NUnit.Framework;
using FeshX.MotionBridge.Editor;
using FeshX.MotionBridge.Editor.Bundle;

namespace FeshX.MotionBridge.Tests
{
    public class BundleValidatorTests
    {
        // 2x2 RGBA PNG，用来满足尺寸与色彩类型校验。
        private const string PngBase64 =
            "iVBORw0KGgoAAAANSUhEUgAAAAIAAAACCAYAAABytg0kAAAAFUlEQVR42mM4oaHxH4QZNE5obAFhAEcCB8fpM9oUAAAAAElFTkSuQmCC";

        private string _directory;

        [SetUp]
        public void SetUp()
        {
            _directory = Path.Combine(Path.GetTempPath(), "mb-tests-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_directory);
            Directory.CreateDirectory(Path.Combine(_directory, "assets"));
            File.WriteAllBytes(Path.Combine(_directory, "assets", "a.png"), Convert.FromBase64String(PngBase64));
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(_directory))
            {
                Directory.Delete(_directory, true);
            }
        }

        [Test]
        public void ValidManifestLoadsWithoutErrors()
        {
            DiagnosticBag diagnostics = Load(ValidManifest());

            Assert.IsFalse(diagnostics.HasErrors, Describe(diagnostics));
            Assert.AreEqual(0, diagnostics.ErrorCount);
        }

        [Test]
        public void MissingAssetFileIsReported()
        {
            DiagnosticBag diagnostics = Load(ValidManifest().Replace("assets/a.png", "assets/missing.png"));
            Assert.IsTrue(Contains(diagnostics, DiagnosticCodes.MissingAsset));
        }

        [Test]
        public void PathTraversalIsRejected()
        {
            DiagnosticBag diagnostics = Load(ValidManifest().Replace("assets/a.png", "../evil.png"));
            Assert.IsTrue(Contains(diagnostics, DiagnosticCodes.UnsafePath));
        }

        [Test]
        public void DuplicateLayerIdIsRejected()
        {
            DiagnosticBag diagnostics = Load(TwoLayersWithSameId());
            Assert.IsTrue(Contains(diagnostics, DiagnosticCodes.DuplicateId));
        }

        [Test]
        public void ParentIdIsBlockedInV1()
        {
            DiagnosticBag diagnostics = Load(ValidManifest().Replace("\"parentId\":null", "\"parentId\":\"layer-parent\""));
            Assert.IsTrue(Contains(diagnostics, DiagnosticCodes.ParentUnsupported));
        }

        [Test]
        public void CropRectMustMatchAssetSize()
        {
            DiagnosticBag diagnostics = Load(ValidManifest().Replace("[0,0,2,2]", "[0,0,4,4]"));
            Assert.IsTrue(Contains(diagnostics, DiagnosticCodes.AssetMismatch));
        }

        [Test]
        public void UnknownFeatureIsRejected()
        {
            DiagnosticBag diagnostics = Load(ValidManifest().Replace("\"ui-image\"", "\"motion-blur-bake\""));
            Assert.IsTrue(Contains(diagnostics, DiagnosticCodes.UnsupportedFeature));
        }

        [Test]
        public void SamplesMustBeStrictlyIncreasing()
        {
            DiagnosticBag diagnostics = Load(ValidManifest().Replace(
                "{\"time\":1,\"value\":[1,1]}",
                "{\"time\":0,\"value\":[1,1]}"));
            Assert.IsTrue(Contains(diagnostics, DiagnosticCodes.BadSamples));
        }

        [Test]
        public void UnsupportedMajorVersionIsRejected()
        {
            DiagnosticBag diagnostics = Load(ValidManifest().Replace("\"version\": \"1.0\"", "\"version\": \"2.0\""));
            Assert.IsTrue(Contains(diagnostics, DiagnosticCodes.UnsupportedMajor));
        }

        [Test]
        public void BakedSequenceLoadsWithoutErrors()
        {
            DiagnosticBag diagnostics = Load(BakedManifest(3, true));
            Assert.IsFalse(diagnostics.HasErrors, Describe(diagnostics));
        }

        [Test]
        public void MissingSequenceFrameIsReported()
        {
            DiagnosticBag diagnostics = Load(BakedManifest(3, false));
            Assert.IsTrue(Contains(diagnostics, DiagnosticCodes.MissingAsset));
        }

        [Test]
        public void CoveredLayerMustExist()
        {
            DiagnosticBag diagnostics = Load(BakedManifest(3, true).Replace("[\"l1\"]", "[\"missing-layer\"]"));
            Assert.IsTrue(Contains(diagnostics, DiagnosticCodes.MissingReference));
        }

        [Test]
        public void SequenceSizeMustMatchComposition()
        {
            DiagnosticBag diagnostics = Load(BakedManifest(3, true, 4, 4));
            Assert.IsTrue(Contains(diagnostics, DiagnosticCodes.AssetMismatch));
        }

        private string BakedManifest(int frameCount, bool writeFrames, int sequenceWidth = 2, int sequenceHeight = 2)
        {
            string sequenceDirectory = Path.Combine(_directory, "assets", "seq");
            Directory.CreateDirectory(sequenceDirectory);

            if (writeFrames)
            {
                for (int i = 0; i < frameCount; i++)
                {
                    File.WriteAllBytes(
                        Path.Combine(sequenceDirectory, "frame_" + i.ToString("D6") + ".png"),
                        Convert.FromBase64String(PngBase64));
                }
            }

            string layer = "{\"id\":\"l1\",\"name\":\"Button\",\"parentId\":null,\"orderTopFirst\":1," +
                           "\"role\":\"button\",\"assetId\":\"a1\",\"inSeconds\":0,\"outSeconds\":0.1," +
                           "\"localImageRect\":[0,0,2,2],\"anchor\":[1,1]," +
                           "\"snapshot\":{\"position\":[1,1],\"scalePercent\":[100,100]," +
                           "\"rotationDegrees\":0,\"opacityPercent\":100}}";

            return "{" +
                   "\"format\":\"feshx.motionbridge\"," +
                   "\"version\":\"1.0\"," +
                   "\"composition\":{\"id\":\"c1\",\"name\":\"Comp\",\"width\":2,\"height\":2," +
                   "\"fps\":{\"numerator\":30,\"denominator\":1},\"rangeSeconds\":[0,0.1],\"handoffSeconds\":0.09}," +
                   "\"assets\":[{\"id\":\"a1\",\"path\":\"assets/a.png\",\"kind\":\"png\"," +
                   "\"width\":2,\"height\":2,\"alpha\":\"straight\"}]," +
                   "\"layers\":[" + layer + "]," +
                   "\"transition\":{\"mode\":\"baked\",\"sequence\":{" +
                   "\"pathPattern\":\"assets/seq/frame_{index}.png\"," +
                   "\"frameCount\":" + frameCount + "," +
                   "\"fps\":{\"numerator\":30,\"denominator\":1}," +
                   "\"width\":" + sequenceWidth + ",\"height\":" + sequenceHeight + "," +
                   "\"coveredLayerIds\":[\"l1\"]}}," +
                   "\"requiredFeatures\":[\"baked-sequence\"]}";
        }

        [Test]
        public void PartialBakedRectWithMatchingFramesLoads()
        {
            DiagnosticBag diagnostics = Load(PartialManifest(4, 4, "[0,0,2,2]", string.Empty, "[\"l1\"]"));
            Assert.IsFalse(diagnostics.HasErrors, Describe(diagnostics));
        }

        [Test]
        public void PartialBakedRectSizeMustMatchFrames()
        {
            DiagnosticBag diagnostics = Load(PartialManifest(4, 4, "[0,0,2,2]", ",\"width\":4,\"height\":4", "[\"l1\"]"));
            Assert.IsTrue(Contains(diagnostics, DiagnosticCodes.AssetMismatch));
        }

        [Test]
        public void PartialBakedRectRequiresCoveredLayers()
        {
            DiagnosticBag diagnostics = Load(PartialManifest(4, 4, "[0,0,2,2]", string.Empty, "[]"));
            Assert.IsTrue(Contains(diagnostics, DiagnosticCodes.MissingField));
        }

        [Test]
        public void BakedRectOutsideCompositionIsRejected()
        {
            DiagnosticBag diagnostics = Load(PartialManifest(4, 4, "[0,0,8,8]", string.Empty, "[\"l1\"]"));
            Assert.IsTrue(Contains(diagnostics, DiagnosticCodes.BadNumber));
        }

        private string PartialManifest(int compWidth, int compHeight, string bakedRect, string declaredSize,
            string coveredIds)
        {
            string sequenceDirectory = Path.Combine(_directory, "assets", "seq");
            Directory.CreateDirectory(sequenceDirectory);
            for (int i = 0; i < 3; i++)
            {
                File.WriteAllBytes(
                    Path.Combine(sequenceDirectory, "frame_" + i.ToString("D6") + ".png"),
                    Convert.FromBase64String(PngBase64));
            }

            string layer = "{\"id\":\"l1\",\"name\":\"Card\",\"parentId\":null,\"orderTopFirst\":1," +
                           "\"role\":\"layer\",\"assetId\":\"a1\",\"inSeconds\":0,\"outSeconds\":0.1," +
                           "\"localImageRect\":[0,0,2,2],\"anchor\":[1,1]," +
                           "\"snapshot\":{\"position\":[1,1],\"scalePercent\":[100,100]," +
                           "\"rotationDegrees\":0,\"opacityPercent\":100}}";

            return "{" +
                   "\"format\":\"feshx.motionbridge\"," +
                   "\"version\":\"1.0\"," +
                   "\"composition\":{\"id\":\"c1\",\"name\":\"Comp\"," +
                   "\"width\":" + compWidth + ",\"height\":" + compHeight + "," +
                   "\"fps\":{\"numerator\":30,\"denominator\":1},\"rangeSeconds\":[0,0.1],\"handoffSeconds\":0.09}," +
                   "\"assets\":[{\"id\":\"a1\",\"path\":\"assets/a.png\",\"kind\":\"png\"," +
                   "\"width\":2,\"height\":2,\"alpha\":\"straight\"}]," +
                   "\"layers\":[" + layer + "]," +
                   "\"transition\":{\"mode\":\"baked\",\"sequence\":{" +
                   "\"pathPattern\":\"assets/seq/frame_{index}.png\"," +
                   "\"frameCount\":3," +
                   "\"fps\":{\"numerator\":30,\"denominator\":1}," +
                   "\"bakedRect\":" + bakedRect +
                   declaredSize + "," +
                   "\"coveredLayerIds\":" + coveredIds + "}}," +
                   "\"requiredFeatures\":[\"partial-baked-sequence\"]}";
        }

        [Test]
        public void ThreeDManifestLoadsWithoutErrors()
        {
            DiagnosticBag diagnostics = Load(ThreeDManifest(true, null, "native_3d_plane"));
            Assert.IsFalse(diagnostics.HasErrors, Describe(diagnostics));
        }

        [Test]
        public void ThreeDWorldPositionDoesNotTriggerTwoDSnapshotAnchorWarning()
        {
            string json = ThreeDManifest(true, null, "native_3d_plane")
                .Replace("\"position\":[1,1],\"scalePercent\"", "\"position\":[7,9],\"scalePercent\"");
            DiagnosticBag diagnostics = Load(json);

            foreach (Diagnostic diagnostic in diagnostics)
            {
                Assert.AreNotEqual(DiagnosticCodes.SnapshotMismatch, diagnostic.Code, Describe(diagnostics));
            }
        }

        [Test]
        public void ThreeDLayerRequiresCamera()
        {
            DiagnosticBag diagnostics = Load(ThreeDManifest(false, null, "native_3d_plane"));
            Assert.IsTrue(Contains(diagnostics, DiagnosticCodes.MissingField));
        }

        [Test]
        public void ThreeDReflectedAndShearedBasesAreRejected()
        {
            string json = ThreeDManifest(true, null, "native_3d_plane");
            DiagnosticBag reflected = Load(json.Replace("\"basisX\":[1,0,0]", "\"basisX\":[-1,0,0]"));
            Assert.IsTrue(Contains(reflected, DiagnosticCodes.UnsupportedFeature), Describe(reflected));
            DiagnosticBag sheared = Load(json.Replace("\"basisY\":[0,1,0]", "\"basisY\":[0.2,1,0]"));
            Assert.IsTrue(Contains(sheared, DiagnosticCodes.UnsupportedFeature), Describe(sheared));
        }

        [Test]
        public void CameraRotationIsRejectedInP0()
        {
            DiagnosticBag diagnostics = Load(ThreeDManifest(true, "[10,0,0]", "native_3d_plane"));
            Assert.IsTrue(Contains(diagnostics, DiagnosticCodes.UnsupportedFeature));
        }

        [Test]
        public void CameraWorldBasisRequiresFeatureAndUnitOrthonormalAxes()
        {
            string original = ThreeDManifest(true, null, "native_3d_plane");
            string basis = ",\"basisX\":[0.8,0,-0.6],\"basisY\":[0,1,0],\"basisZ\":[0.6,0,0.8]";
            string withBasis = original.Replace("\"zoom\":10}", "\"zoom\":10" + basis + "}");
            Assert.IsTrue(Contains(Load(withBasis), DiagnosticCodes.MissingField));
            string valid = withBasis.Replace("\"requiredFeatures\":[\"native-3d-plane\"]",
                "\"requiredFeatures\":[\"native-3d-plane\",\"world-camera-basis\"]");
            DiagnosticBag ok = Load(valid);
            Assert.IsFalse(ok.HasErrors, Describe(ok));
            Assert.IsTrue(Contains(Load(valid.Replace("[0.8,0,-0.6]", "[0,0,0]")), DiagnosticCodes.UnsupportedFeature));
            Assert.IsTrue(Contains(Load(valid.Replace("[0,1,0]", "[0.2,1,0]")), DiagnosticCodes.UnsupportedFeature));
            Assert.IsTrue(Contains(Load(valid.Replace("[0,1,0]", "[0,-1,0]")), DiagnosticCodes.UnsupportedFeature));
            Assert.IsTrue(Contains(Load(valid.Replace("[0.8,0,-0.6]", "[1.6,0,-1.2]")), DiagnosticCodes.UnsupportedFeature));
            Assert.IsTrue(Contains(Load(valid.Replace(",\"basisY\":[0,1,0]", "")), DiagnosticCodes.MissingField));
        }

        [Test]
        public void TwoNodeCameraWithoutWorldBasisIsRejected()
        {
            string json = ThreeDManifest(true, null, "native_3d_plane");
            Assert.IsTrue(Contains(Load(json.Replace("single-node", "two-node")), DiagnosticCodes.UnsupportedFeature));
            Assert.IsTrue(Contains(Load(json.Replace("\"zoom\":10}", "\"zoom\":10,\"targetPoint\":[1,1,0]}")),
                DiagnosticCodes.UnsupportedFeature));
        }

        [Test]
        public void DeclaredWorldCameraBasisMustBePresent()
        {
            string json = ThreeDManifest(true, null, "native_3d_plane")
                .Replace("\"requiredFeatures\":[\"native-3d-plane\"]",
                    "\"requiredFeatures\":[\"native-3d-plane\",\"world-camera-basis\"]");
            Assert.IsTrue(Contains(Load(json), DiagnosticCodes.MissingField));
        }

        [Test]
        public void MultipleThreeDPlanesAreRejectedUntilOrderingIsVerified()
        {
            string json = ThreeDManifest(true, null, "native_3d_plane");
            string layer = "{\"id\":\"l2\",\"name\":\"Other\",\"parentId\":null,\"orderTopFirst\":2," +
                "\"role\":\"layer\",\"assetId\":\"a1\",\"inSeconds\":0,\"outSeconds\":0.1," +
                "\"localImageRect\":[0,0,2,2],\"anchor\":[1,1]," +
                "\"snapshot\":{\"position\":[1,1],\"scalePercent\":[100,100],\"rotationDegrees\":0,\"opacityPercent\":100}," +
                "\"outputMode\":\"native_3d_plane\",\"transform3d\":{\"origin\":[1,1,1]," +
                "\"basisX\":[1,0,0],\"basisY\":[0,1,0],\"basisZ\":[0,0,1]}}";
            json = json.Replace("],\"transition\":", "," + layer + "],\"transition\":");
            Assert.IsTrue(Contains(Load(json), DiagnosticCodes.UnsupportedFeature));
        }

        [Test]
        public void CameraWithTwoDLayerIsRejected()
        {
            string json = ThreeDManifest(true, null, "native_3d_plane");
            string other = "{\"id\":\"two\",\"name\":\"2D\",\"parentId\":null,\"orderTopFirst\":2," +
                "\"role\":\"layer\",\"assetId\":\"a1\",\"inSeconds\":0,\"outSeconds\":0.1," +
                "\"localImageRect\":[0,0,2,2],\"anchor\":[1,1],\"snapshot\":{\"position\":[1,1]," +
                "\"scalePercent\":[100,100],\"rotationDegrees\":0,\"opacityPercent\":100}}";
            json = json.Replace("],\"transition\":", "," + other + "],\"transition\":");
            Assert.IsTrue(Contains(Load(json), DiagnosticCodes.UnsupportedFeature));
        }

        [Test]
        public void UnknownOutputModeIsRejected()
        {
            DiagnosticBag diagnostics = Load(ThreeDManifest(true, null, "magic_3d"));
            Assert.IsTrue(Contains(diagnostics, DiagnosticCodes.UnsupportedFeature));
        }

        [Test]
        public void BakedVisualOutputModeLoadsWithoutCamera()
        {
            DiagnosticBag diagnostics = Load(ValidManifest().Replace("\"outputMode\":\"native_2d\"", "\"outputMode\":\"baked_visual\""));
            Assert.IsFalse(diagnostics.HasErrors, Describe(diagnostics));
        }

        [Test]
        public void EffectHintsAndFallbackModeLoadWithoutErrors()
        {
            string json = ValidManifest().Replace(
                "\"tracks\":[",
                "\"effectHints\":[{\"kind\":\"fill\",\"name\":\"Fill\",\"matchName\":\"ADBE Fill 2\",\"strategy\":\"shader_candidate\",\"color\":[0.2,0.8,0.1]}]," +
                "\"fallbackMode\":\"ae_baked_frame\",\"tracks\":[");
            DiagnosticBag diagnostics = Load(json);
            Assert.IsFalse(diagnostics.HasErrors, Describe(diagnostics));
        }

        private string ThreeDManifest(bool withCamera, string cameraRotation, string outputMode)
        {
            string camera = withCamera
                ? "\"camera\":{\"type\":\"single-node\",\"position\":[1,1,-10],\"zoom\":10" +
                  (string.IsNullOrEmpty(cameraRotation) ? "" : ",\"rotation\":" + cameraRotation) + "},"
                : string.Empty;

            string layer = "{\"id\":\"l1\",\"name\":\"Panel\",\"parentId\":null,\"orderTopFirst\":1," +
                           "\"role\":\"button\",\"assetId\":\"a1\",\"inSeconds\":0,\"outSeconds\":0.1," +
                           "\"localImageRect\":[0,0,2,2],\"anchor\":[1,1]," +
                           "\"snapshot\":{\"position\":[1,1],\"scalePercent\":[100,100]," +
                           "\"rotationDegrees\":0,\"opacityPercent\":100}," +
                           "\"outputMode\":\"" + outputMode + "\"," +
                           "\"transform3d\":{\"origin\":[1,1,0],\"basisX\":[1,0,0]," +
                           "\"basisY\":[0,1,0],\"basisZ\":[0,0,1]}}";

            return "{" +
                   "\"format\":\"feshx.motionbridge\"," +
                   "\"version\":\"1.0\"," +
                   "\"composition\":{\"id\":\"c1\",\"name\":\"Comp\",\"width\":2,\"height\":2," +
                   "\"fps\":{\"numerator\":30,\"denominator\":1},\"rangeSeconds\":[0,0.1],\"handoffSeconds\":0.09}," +
                   camera +
                   "\"assets\":[{\"id\":\"a1\",\"path\":\"assets/a.png\",\"kind\":\"png\"," +
                   "\"width\":2,\"height\":2,\"alpha\":\"straight\"}]," +
                   "\"layers\":[" + layer + "]," +
                   "\"transition\":{\"mode\":\"native\"}," +
                   "\"requiredFeatures\":[\"native-3d-plane\"]}";
        }

        private DiagnosticBag Load(string json)
        {
            File.WriteAllText(Path.Combine(_directory, "manifest.json"), json, new UTF8Encoding(false));
            DiagnosticBag diagnostics = new DiagnosticBag();
            BundleLoader.Load(_directory, diagnostics);
            return diagnostics;
        }

        private static bool Contains(DiagnosticBag diagnostics, string code)
        {
            foreach (Diagnostic diagnostic in diagnostics)
            {
                if (diagnostic.Code == code && diagnostic.Severity == DiagnosticSeverity.Error)
                {
                    return true;
                }
            }

            return false;
        }

        private static string Describe(DiagnosticBag diagnostics)
        {
            StringBuilder builder = new StringBuilder();
            foreach (Diagnostic diagnostic in diagnostics)
            {
                builder.AppendLine(diagnostic.ToString());
            }

            return builder.ToString();
        }

        private static string TwoLayersWithSameId()
        {
            string layer = "{\"id\":\"l1\",\"name\":\"L1\",\"parentId\":null,\"orderTopFirst\":%ORDER%,\"role\":\"layer\",\"assetId\":\"a1\",\"inSeconds\":0,\"outSeconds\":1,\"localImageRect\":[0,0,2,2],\"anchor\":[1,1],\"snapshot\":{\"position\":[1,1],\"scalePercent\":[100,100],\"rotationDegrees\":0,\"opacityPercent\":100}}";
            return Header() +
                   "\"layers\":[" + layer.Replace("%ORDER%", "1") + "," + layer.Replace("%ORDER%", "2") + "]," +
                   "\"transition\":{\"mode\":\"native\"}}";
        }

        private static string ValidManifest()
        {
            string layer = "{\"id\":\"l1\",\"name\":\"L1\",\"parentId\":null,\"orderTopFirst\":1,\"role\":\"button\",\"assetId\":\"a1\",\"inSeconds\":0,\"outSeconds\":1,\"localImageRect\":[0,0,2,2],\"anchor\":[1,1],\"snapshot\":{\"position\":[1,1],\"scalePercent\":[100,100],\"rotationDegrees\":0,\"opacityPercent\":100},\"tracks\":[{\"property\":\"position\",\"interpolation\":\"sampled_linear\",\"samples\":[{\"time\":0,\"value\":[1,2]},{\"time\":1,\"value\":[1,1]}]}]}";
            return Header() + "\"layers\":[" + layer + "],\"transition\":{\"mode\":\"native\"},\"requiredFeatures\":[\"ui-image\"]}";
        }

        private static string Header()
        {
            return "{" +
                   "\"format\":\"feshx.motionbridge\"," +
                   "\"version\": \"1.0\"," +
                   "\"sourceProjectId\":\"p1\"," +
                   "\"composition\":{\"id\":\"c1\",\"name\":\"Comp\",\"width\":2,\"height\":2," +
                   "\"fps\":{\"numerator\":30,\"denominator\":1},\"rangeSeconds\":[0,1],\"handoffSeconds\":0.9}," +
                   "\"assets\":[{\"id\":\"a1\",\"path\":\"assets/a.png\",\"kind\":\"png\",\"width\":2,\"height\":2,\"alpha\":\"straight\"}]," +
                   "";
        }
    }
}
