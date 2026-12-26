using System.IO;
using FeshX.MotionBridge.Editor.Menu;
using NUnit.Framework;
using UnityEngine;
using Clip = FeshX.MotionBridge.MotionBridgeMotionClip;
using Object = UnityEngine.Object;

namespace FeshX.MotionBridge.Tests
{
    public class SampledMotionTests
    {
        private static Clip Example()
        {
            var values = new float[Clip.Stride * 3];
            for (int offset = 0; offset < values.Length; offset += Clip.Stride)
            {
                values[offset] = 960;
                values[offset + 1] = 540;
                values[offset + 3] = values[offset + 7] = values[offset + 11] = 1;
                values[offset + 15] = 100;
            }
            // Mirrored plane anchored 25 px inside its top left corner.
            values[3] = -1;
            values[12] = values[13] = 25;
            values[Clip.Stride + 2] = -1000;
            values[Clip.Stride + 16] = 1000;
            var next = (float[])values.Clone();
            next[0] += 50;
            next[15] = 33;
            next[Clip.Stride + 2] = -2000;
            next[Clip.Stride + 16] = 1200;
            var pass = new Clip.Pass
            {
                id = 23, width = 1920, height = 1080, name = "Main",
                nodes = new[]
                {
                    new Clip.Node {index=3,kind=1,w=100,h=100,name="Mirror"},
                    new Clip.Node {index=2,kind=2,name="Camera"},
                    new Clip.Node {index=1,kind=0,w=100,h=100,name="HUD"}
                },
                frames = new[] {new Clip.Frame {v=values}, new Clip.Frame {v=next}}
            };
            return new Clip {format="motionbridge-motion-1", first=749, fps=60, count=2, passes=new[] {pass}};
        }

        [Test]
        public void ImportsMirrorAnchorAndCameraThenSeeksByLocalFrame()
        {
            var json = new TextAsset(JsonUtility.ToJson(Example()));
            GameObject root = null;
            try
            {
                root = SampledMotionImport.CreateHierarchy(json);
                var player = root.GetComponent<MotionBridgeSamplePlayer>();
                Assert.AreEqual(3,player.targets.Length);
                var plane = player.targets[0].plane;
                var camera = player.targets[1].camera;
                var hud = player.targets[2].plane;
                Assert.IsFalse(camera.enabled);
                Assert.That(plane.localPosition.x, Is.EqualTo(-25).Within(.001));
                Assert.That(plane.localPosition.y, Is.EqualTo(-25).Within(.001));
                Assert.That(plane.localScale.x,Is.EqualTo(-1));
                player.Play();
                Assert.IsTrue(player.IsPlaying);
                player.Seek(4);
                Assert.AreEqual(1,player.Frame);
                Assert.IsFalse(player.IsPlaying);
                Assert.That(plane.localPosition.x, Is.EqualTo(25).Within(.001));
                Assert.That(player.targets[0].opacity.alpha, Is.EqualTo(.33).Within(.001));
                Assert.That(camera.transform.localPosition.z, Is.EqualTo(-2000));
                Assert.That(camera.fieldOfView, Is.EqualTo(2*Mathf.Atan(540f/1200)*Mathf.Rad2Deg).Within(.001));
                Assert.That(hud.localPosition.z, Is.EqualTo(-800));
                player.Seek(-1);
                Assert.AreEqual(0, player.Frame);
                Assert.That(hud.localPosition.z, Is.EqualTo(0));
            }
            finally
            {
                if (root) Object.DestroyImmediate(root);
                Object.DestroyImmediate(json);
            }
        }

        [TestCase("format")]
        [TestCase("missing")]
        [TestCase("stride")]
        [TestCase("camera")]
        [TestCase("zoom")]
        [TestCase("index")]
        [TestCase("clock")]
        public void RejectsBrokenSamples(string problem)
        {
            var c = Example();
            var pass = c.passes[0];
            switch(problem)
            {
                case "format": c.format="unknown"; break;
                case "missing": c.count++; break;
                case "stride": pass.frames[1].v = new float[12]; break;
                case "camera": pass.nodes[2].kind=2; break;
                case "zoom": pass.frames[1].v[Clip.Stride+16]=0; break;
                case "index": pass.nodes[2].index=3; break;
                case "clock": c.fps=0; break;
            }
            Assert.Throws<InvalidDataException>(()=>Clip.Parse(JsonUtility.ToJson(c)));
        }
    }
}
