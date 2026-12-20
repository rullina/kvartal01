using System.Linq;
using NUnit.Framework;
using UnityEngine;
using Kvartal.DemoReactions;

namespace Kvartal.I13.Tests
{
    public class BenchTests
    {
        [Test] public void Mapping(){
            var rig=Resources.Load<SwatProfile>("D2Swat");
            Assert.AreEqual(21,Officer.Slots.Length);
            CollectionAssert.IsSubsetOf(Officer.Slots.Select(n=>"Bip01 "+n).Distinct().ToArray(),rig.slots);
            CollectionAssert.AreEquivalent(Enumerable.Range(0,17),NativeBody.MapA.Distinct());
            Assert.AreEqual(4,NativeBody.MapA[12]);
            Assert.AreEqual(6,NativeBody.MapA[15]);
        }
        [TestCase(0,"torso")][TestCase(2,"leg")][TestCase(12,"head")][TestCase(19,"arm")]
        public void Zones(int slot,string expected)=>Assert.AreEqual(expected,Officer.Zone(slot));
        [Test] public void OneContactPerAction(){
            var gate=new ContactGate();
            Assert.False(gate.Accept(1,false));Assert.True(gate.Accept(1,true));
            Assert.False(gate.Accept(1,true));Assert.True(gate.Accept(2,true));
            gate.Reset();Assert.True(gate.Accept(1,true));
        }
        [TestCase(0,.34f)][TestCase(1,.37f)]
        public void SignedDistanceInsidePanel(int box,float centreDepth){
            var centre=NativeBody.Center(box);
            var face=centre+Vector3.forward*NativeBody.Half(box).z;
            Assert.That(Bench.PanelDepth(centre,box),Is.EqualTo(centreDepth).Within(1e-6f));
            Assert.That(Bench.PanelDepth(face,box),Is.EqualTo(0f).Within(1e-6f));
            Assert.That(Bench.PanelDepth(face+Vector3.forward*.12f,box),Is.EqualTo(-.12f).Within(1e-6f));
        }
        [Test] public void MissingPluginCannotSpawnStockD2(){
            // Editor CI does not stage either x64 plugin in Assets.
            foreach(bool open in new[]{true,false})
                Assert.Throws<System.DllNotFoundException>(()=>new NativeBody(open,1301));
        }
    }
}
