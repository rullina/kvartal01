using Kvartal.Vehicles.Pilot;
using NUnit.Framework;
using UnityEngine;

namespace Kvartal.Game.Tests
{
    public sealed class OneMapTests
    {
        [TestCase(1229.36f,-317.85f)]
        [TestCase(1263,-390)]
        [TestCase(1259.7f,-390)]
        [TestCase(1266.3f,-390)]
        [TestCase(1265,-369)]
        [TestCase(1248,-396)]
        [TestCase(1276,-374)]
        [TestCase(1247,-364)]
        [TestCase(1217.52f,-221)]
        [TestCase(1222.64f,-222.18f)]
        [TestCase(1110,-144)]
        [TestCase(1085,-46)]
        [TestCase(1305,-5)]
        [TestCase(1085,-21)]
        [TestCase(1118,-148)]
        public void StopsAreInsideActualDistrict(float x,float z)
        {
            var local=new Rect(600,600,300,600);
            var plan=TavdaWorld.Plot(new Vector3(x,0,z));
            Assert.That(local.Contains(plan));
            Assert.That(new Rect(0,0,1800,1200).Contains(plan));
        }

        [Test]
        public void DistrictAndPlanUseOneEastWestConversion()
        {
            var gate=new Vector3(1229.36f,0,-317.85f);
            var north=gate+Vector3.back;
            var east=gate+Vector3.left;
            Assert.That(TavdaWorld.Plot(north)-TavdaWorld.Plot(gate),Is.EqualTo(Vector2.down));
            Assert.That(TavdaWorld.Plot(east)-TavdaWorld.Plot(gate),Is.EqualTo(Vector2.right));
            Assert.That(TavdaWorld.Plot(gate+Vector3.up*40),Is.EqualTo(TavdaWorld.Plot(gate)));
        }

        [TestCase(30, -40, 30, 180, 30, 3, 30, 144)]
        [TestCase(270, 20, -10, 20, 217, 20, 3, 20)]
        [TestCase(-30, -30, 180, 180, 3, 3, 144, 144)]
        public void NavigatorKeepsStrokesInView(float x, float y, float x2, float y2,
            float ax, float ay, float bx, float by)
        {
            var box = new Rect(3, 3, 214, 141);
            Assert.That(TavdaWorld.ClipMapSegment(box, new(x,y), new(x2,y2), out var a, out var b));
            Assert.That(Vector2.Distance(a,new(ax,ay)), Is.LessThan(.001f));
            Assert.That(Vector2.Distance(b,new(bx,by)), Is.LessThan(.001f));
        }

        [TestCase(-5, 15, -5, 167)]
        [TestCase(20, 20, 20, 20)]
        public void NavigatorRejectsEmptySegments(float x, float y, float x2, float y2)
        {
            Assert.That(TavdaWorld.ClipMapSegment(new Rect(3,3,214,141), new(x,y), new(x2,y2), out _, out _), Is.False);
        }

        [TestCase(1280,720)]
        [TestCase(1920,1080)]
        [TestCase(2560,1440)]
        [TestCase(3440,1440)]
        [TestCase(1024,768)]
        public void RoadAndHeadingStayOnThePlan(int width,int height)
        {
            var scale = Mathf.Min(width / 1280f,height / 720f);
            var origin = new Vector3((width - 1280 * scale) / 2, (height - 720 * scale) / 2, 0);
            var panel = Matrix4x4.TRS(origin,Quaternion.identity,new Vector3(scale,scale,1));
            void Check(Matrix4x4 box, Vector2 a, Vector2 b)
            {
                var m = TavdaWorld.MapStroke(box,a,b);
                var first = m.MultiplyPoint3x4(Vector3.zero);
                var last = m.MultiplyPoint3x4(Vector3.right * Vector2.Distance(a,b));
                Assert.That(Vector3.Distance(first,box.MultiplyPoint3x4(a)),Is.LessThan(.001f));
                Assert.That(Vector3.Distance(last,box.MultiplyPoint3x4(b)),Is.LessThan(.001f));
                Assert.That(m.MultiplyVector(Vector3.up).magnitude,Is.EqualTo(scale).Within(.0001f));
            }
            Check(panel,new(731,625),new(807,343));
            Check(panel,new(1200,151),new(1200,126));
            Check(panel * Matrix4x4.Translate(new Vector3(22,166,0)),new(114,79),new(103,65));
        }

        [Test]
        public void TheMapEndsAtTheReleaseBoundary()
        {
            Assert.That(TavdaWorld.Plot(new Vector3(1969,0,-1106)),Is.EqualTo(Vector2.zero));
            Assert.That(TavdaWorld.Plot(new Vector3(169,0,94)),Is.EqualTo(new Vector2(1800,1200)));
            Assert.That(TavdaWorld.South,Is.EqualTo(94));
        }
    }
}
