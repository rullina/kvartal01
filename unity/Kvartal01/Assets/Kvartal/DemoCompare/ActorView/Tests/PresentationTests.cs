using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;

namespace Kvartal.DemoCompare.ActorView.Tests
{
    public sealed class PresentationTests
    {
        GameObject root;
        MannequinView view;
        static readonly PoseSource A = PoseSource.Arsa, O = PoseSource.Open;
        // Independently specified as pairs (ARSA ID = array index, mapped Open ID = value).
        static readonly int[] OpenIds = {0,7,10,11,12,14,15,16,18,19,20,1,2,3,4,5,6};
        static readonly Vector3[] Centres =
        {
            new Vector3(0,.93f,0),new Vector3(0,1.09f,0),new Vector3(0,1.32f,0),new Vector3(0,1.51f,0),new Vector3(0,1.69f,0),
            new Vector3(-.29f,1.40f,0),new Vector3(-.39f,1.53f,.02f),new Vector3(-.44f,1.69f,.03f),
            new Vector3(.27f,1.31f,0),new Vector3(.29f,1.08f,.01f),new Vector3(.30f,.88f,.07f),
            new Vector3(-.105f,.65f,0),new Vector3(-.11f,.29f,0),new Vector3(-.11f,.075f,.06f),
            new Vector3(.105f,.65f,0),new Vector3(.11f,.29f,0),new Vector3(.11f,.075f,.06f)
        };

        [SetUp] public void SetUp()
        {
            root = new GameObject("C2 EditMode fixture");
            root.layer = 31;
            view = root.AddComponent<MannequinView>();
        }
        [TearDown] public void TearDown() => Object.DestroyImmediate(root);

        static PartPose[] Fixture(PoseSource source, Vector3 offset)
        {
            var f = new List<PartPose>();
            for (int i = 0; i < Centres.Length; ++i)
                f.Add(new PartPose(source == A ? i : OpenIds[i], Centres[i]+offset,
                    Quaternion.Euler(i%3*6, i%4*3, i==5 ? 62 : i==6 ? 13 : 0)));
            if (source == O)
                foreach (int id in new[] {8,9,13,17})
                    f.Add(new PartPose(id, offset+new Vector3(0,1.27f,0),Quaternion.identity));
            f.Reverse(); // Index in a snapshot is NOT the native ID.
            return f.ToArray();
        }

        [Test] public void EqualFixtureProducesEqualGeometryMaterialColorAndWorldAxes()
        {
            root.transform.SetPositionAndRotation(new Vector3(2,3,4),Quaternion.Euler(0,73,0));
            var before = new Matrix4x4[17];
            var colors = new Color[17];
            var vertices = new Vector3[0];
            int tint = Shader.PropertyToID("_BaseColor");
            var props = new MaterialPropertyBlock();
            foreach (var source in new[]{A,O})
            {
                Assert.That(view.ApplySnapshot(source,Fixture(source,Vector3.zero)),Is.True);
                Assert.That(root.GetComponentsInChildren<MeshRenderer>().Length, Is.EqualTo(17));
                Assert.That(root.GetComponentsInChildren<Collider>().Length,Is.Zero);
                Assert.That(root.GetComponentsInChildren<Rigidbody>().Length,Is.Zero);
                for (int i=0;i<17;++i)
                {
                    int id = source == A ? i : OpenIds[i];
                    Assert.That(view.TryAnchor(source,id,out Transform anchor),Is.True);
                    Assert.That((anchor.position-Centres[i]).magnitude,Is.LessThan(.00001f));
                    var shape = anchor.GetChild(0);
                    var mf = shape.GetComponent<MeshFilter>();
                    shape.GetComponent<MeshRenderer>().GetPropertyBlock(props);
                    if(source == A)
                    {
                        before[i] = shape.localToWorldMatrix;
                        colors[i] = props.GetColor(tint);
                        vertices = mf.sharedMesh.vertices;
                    }
                    else
                    {
                        for (int k=0;k<16;k++) Assert.That(shape.localToWorldMatrix[k],Is.EqualTo(before[i][k]).Within(.00001f));
                        Assert.That(props.GetColor(tint),Is.EqualTo(colors[i]));
                        CollectionAssert.AreEqual(vertices,mf.sharedMesh.vertices);
                    }
                }
            }
            Assert.That(colors[7],Is.Not.EqualTo(colors[10]),"left/right markers must be distinguishable");
            Assert.That(view.TryAnchor(O,13,out var clavicle),Is.True);
            Assert.That(clavicle.childCount,Is.Zero);
            Assert.That(view.TryAnchor(A,13,out _),Is.False,"wrong namespace");
        }

        [Test] public void CalibratedShellDoesNotChangeNativeAnchor()
        {
            Vector3 target=new Vector3(3,2,4), nativeCentre=new Vector3(2,2,4);
            var nativeTurn=Quaternion.Euler(0,90,0);
            var localOffset=Quaternion.Inverse(nativeTurn)*(target-nativeCentre);
            var p=new PartPose(15,nativeCentre,nativeTurn,localOffset,Quaternion.Inverse(nativeTurn));
            Assert.That(view.ApplySnapshot(O,new[]{p}),Is.True);
            Assert.That(view.TryAnchor(O,15,out var anchor),Is.True);
            Assert.That((anchor.position-nativeCentre).magnitude,Is.LessThan(.00001f));
            Assert.That((anchor.forward-Vector3.right).magnitude,Is.LessThan(.00001f));
            Assert.That((anchor.GetChild(0).position-target).magnitude,Is.LessThan(.00001f));
            Assert.That((anchor.GetChild(0).forward-Vector3.forward).magnitude,Is.LessThan(.00001f));
        }

        [Test] public void MovingAnchorRetainsLocalPointAndNormalThenRetiresOnLossOrReset()
        {
            int id=7; var p=new Vector3(2,3,4); var offset=new Vector3(.04f,.03f,.02f);
            Assert.That(view.ApplySnapshot(A,new[]{new PartPose(id,p,Quaternion.identity)}),Is.True);
            Assert.That(view.TryAnchor(A,id,out var first),Is.True);
            var marker=new GameObject("C3 test marker").transform;
            marker.SetParent(first,false);
            marker.localPosition=offset;
            var localNormal=first.InverseTransformDirection(Vector3.forward);
            var turn=Quaternion.Euler(0,90,0);
            Assert.That(view.ApplySnapshot(A,new[]{new PartPose(id,p+Vector3.up,turn)}),Is.True);
            Assert.That(view.TryAnchor(A,id,out var still),Is.True);
            Assert.That(still,Is.SameAs(first));
            Assert.That((marker.position-(p+Vector3.up+turn*offset)).magnitude,Is.LessThan(.00001f));
            Assert.That((still.TransformDirection(localNormal)-Vector3.right).magnitude,Is.LessThan(.00001f));
            Assert.That(view.ApplySnapshot(A,new PartPose[0]),Is.True);
            Assert.That(first == null,Is.True);
            Assert.That(marker == null,Is.True);
            Assert.That(view.TryAnchor(A,id,out _),Is.False);
            Assert.That(view.ApplySnapshot(A,new[]{new PartPose(id,p,Quaternion.identity)}),Is.True);
            Assert.That(view.TryAnchor(A,id,out var replacement),Is.True);
            Assert.That(replacement,Is.Not.SameAs(first));
            view.ResetView();
            Assert.That(replacement == null,Is.True);
        }

        [Test] public void UnknownIdDuplicateMalformedOrScaledInputCannotKeepAStaleActor()
        {
            var ok=new PartPose(0,Vector3.zero,Quaternion.identity);
            foreach (var bad in new[]{
                new[]{new PartPose(17,Vector3.zero,Quaternion.identity)},new[]{ok,ok},
                new[]{new PartPose(-1,Vector3.zero,Quaternion.identity)},
                new[]{new PartPose(1,new Vector3(float.NaN,0,0),Quaternion.identity)},
                new[]{new PartPose(1,Vector3.zero,new Quaternion(0,0,0,0))}
            })
            {
                Assert.That(view.ApplySnapshot(A,new[]{ok}),Is.True);
                Assert.That(view.ApplySnapshot(A,bad),Is.False);
                Assert.That(view.TryAnchor(A,0,out _),Is.False);
                Assert.That(view.TryAnchor(A,17,out _),Is.False);
                Assert.That(root.GetComponentsInChildren<MeshRenderer>().Length,Is.Zero);
            }
            Assert.That(view.ApplySnapshot((PoseSource)99,new[]{ok}),Is.False);
            Assert.That(view.ApplySnapshot(O,null),Is.False);
            Assert.That(NativePoseMap.TrySlot(O,21,out _),Is.False);
            root.transform.localScale=new Vector3(-1,1,1);
            Assert.That(view.ApplySnapshot(A,new[]{ok}),Is.False);
        }

        [Test] public void EqualFixtureProducesSameNonEmptyCameraImage()
        {
            if (SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null)
                Assert.Ignore("No graphics device: pixel equivalence not checked.");
            var cameraObject=new GameObject("C2 test camera");
            var rt=RenderTexture.GetTemporary(160,160,24,RenderTextureFormat.ARGB32);
            var old=RenderTexture.active;
            var tex=new Texture2D(160,160,TextureFormat.RGBA32,false);
            try
            {
                var cam=cameraObject.AddComponent<Camera>();
                cam.enabled=false; cam.cullingMask=1<<31; cam.orthographic=true; cam.orthographicSize=1.1f;
                cam.nearClipPlane=.1f; cam.farClipPlane=8; cam.clearFlags=CameraClearFlags.SolidColor;
                cam.backgroundColor=Color.magenta; cam.allowHDR=false; cam.allowMSAA=false;
                var offset=new Vector3(900,0,900);
                cam.transform.SetPositionAndRotation(offset+new Vector3(0,.94f,-3),Quaternion.identity);
                cam.targetTexture=rt;
                Color32[] prev=null;
                foreach(var source in new[]{A,O})
                {
                    Assert.That(view.ApplySnapshot(source,Fixture(source,offset)),Is.True);
                    if (GraphicsSettings.currentRenderPipeline)
                    {
                        var request=new RenderPipeline.StandardRequest { destination=rt };
                        if (!RenderPipeline.SupportsRenderRequest(cam,request))
                            Assert.Ignore("Pipeline has no StandardRequest; graphical test not run.");
                        RenderPipeline.SubmitRenderRequest(cam,request);
                    }
                    else cam.Render();
                    RenderTexture.active=rt;
                    tex.ReadPixels(new Rect(0,0,160,160),0,0,false); tex.Apply(false);
                    var pixels=tex.GetPixels32();
                    int visible=0;
                    foreach (var c in pixels) if (!c.Equals(pixels[0])) ++visible;
                    Assert.That(visible,Is.GreaterThan(350),"empty/unrendered fixture");
                    if(prev!=null) CollectionAssert.AreEqual(prev,pixels);
                    prev=pixels;
                }
            }
            finally
            {
                Object.DestroyImmediate(cameraObject);
                RenderTexture.active=old; RenderTexture.ReleaseTemporary(rt); Object.DestroyImmediate(tex);
            }
        }
    }
}
