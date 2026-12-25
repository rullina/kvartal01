using NUnit.Framework;
using UnityEngine;

namespace Kvartal.I13.Tests
{
    public class P7OPENContactTests
    {
        [TestCase(.12f,.1f,.08f,.37f)]
        [TestCase(-.12f,-.1f,.08f,.37f)]
        [TestCase(0f,0f,.04f,.14f)]
        public void FrontSweepStaysInsideOneStep(float x,float y,float crossing,float travel){
            var foot=new Vector3(x,y,NativeBody.Half(0).z-crossing);
            float time=P7OPENContact.TimeBack(foot,travel);
            Assert.That(time,Is.GreaterThan(0f).And.LessThan(NativeBody.Dt));
            Assert.That(crossing-travel*time/NativeBody.Dt,Is.EqualTo(-.02f).Within(1e-6f));
        }

        [TestCase(0,0,1.8f,.37f)]  // still ahead
        [TestCase(0,0,1.3f,.37f)]  // already behind
        [TestCase(.8f,0,1.6f,.37f)]
        [TestCase(-.8f,0,1.6f,.37f)]
        [TestCase(0,-.36f,1.6f,.37f)]
        [TestCase(0,.36f,1.6f,.37f)]
        [TestCase(0,0,1.6f,0f)]
        [TestCase(0,0,1.6f,-.37f)]
        public void NoFrontCrossingKeepsEndPose(float x,float y,float z,float travel){
            Assert.That(P7OPENContact.TimeBack(new Vector3(x,y,z),travel),Is.Zero);
        }
    }
}
