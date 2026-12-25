using System;
using NUnit.Framework;

namespace Kvartal.DemoCompare.Contracts.Tests
{
    [TestFixture]
    public class SessionTests
    {
        // Test assembly only. Not a simulator or a fallback when a plugin is absent.
        private sealed class Probe : IDemoBackend
        {
            public string BackendId { get; }
            public Status ContactStatus=Status.Accepted, SnapshotStatus=Status.Accepted;
            public bool BadFrame, Throw, BareAccept;
            public int Calls, Resets, Frees;
            private long tick;
            private readonly float initial;
            public Probe(string id,float x) { BackendId=id; initial=x; }
            public Reply Init(SessionConfig _) => Reply.Accept();
            public Reply Step(long n) { tick=n; return Reply.Accept(); }
            public Reply Contact(ContactCommand c)
            {
                Calls++;
                if(Throw) throw new InvalidOperationException("fixture");
                if(ContactStatus!=Status.Accepted) return Reply.Reject(ContactStatus,"fixture");
                return BareAccept ? Reply.Accept() : Reply.Hit(new ContactEvent(7));
            }
            public Reply Snapshot(out NativeSnapshot snapshot)
            {
                snapshot=new NativeSnapshot(BackendId,"fixture",BadFrame ? tick+1 : tick,
                    new[]{new PartPose(7,new Vec3(initial,1,0))});
                return SnapshotStatus==Status.Accepted ? Reply.Accept() : Reply.Reject(SnapshotStatus,"fixture");
            }
            public Reply Reset() { Resets++; tick=0; return Reply.Accept(); }
            public Reply Dispose() { Frees++; return Reply.Accept(); }
        }

        private static SessionConfig Config(int major=1,int minor=0) =>
            new SessionConfig(60,19,"flat","fixture-profile","neutral",major,minor);
        private static ContactCommand Tap(int epoch=0,long tick=0,long seq=1) =>
            new ContactCommand(epoch,tick,seq,new Vec3(0,0,-2),new Vec3(0,0,2),1);
        private static DemoSession Start(Probe p)
        {
            var s=new DemoSession(p);
            Assert.IsTrue(s.Init(Config()).Ok);
            return s;
        }

        [Test]
        public void SameInputDoesNotForceSameOutput()
        {
            var a=Start(new Probe("A",2));
            var b=Start(new Probe("B",5){ContactStatus=Status.Miss});
            var input=Tap();
            Assert.AreEqual(7,a.Contact(input).Event.Value.PartId);
            var miss=b.Contact(input); Assert.AreEqual(Status.Miss,miss.Status); Assert.IsNull(miss.Event);
            Assert.IsTrue(a.Step(1).Ok && b.Step(1).Ok);
            Assert.IsTrue(a.Snapshot(out var sa).Ok);
            Assert.IsTrue(b.Snapshot(out var sb).Ok);
            Assert.AreEqual(2,sa.Parts[0].Position.X); Assert.AreEqual(5,sb.Parts[0].Position.X);
            Assert.IsNull(sa.Parts[0].Orientation);
        }

        [TestCase(Status.Miss)]
        [TestCase(Status.Unsupported)]
        [TestCase(Status.Unavailable)]
        [TestCase(Status.Failed)]
        public void NonHitNeverProducesEventOrRetries(Status outcome)
        {
            var p=new Probe("A",0){ContactStatus=outcome}; var s=Start(p);
            var r=s.Contact(Tap());
            Assert.AreEqual(outcome,r.Status); Assert.IsNotEmpty(r.Reason); Assert.IsNull(r.Event);
            Assert.IsFalse(s.Contact(Tap()).Ok); Assert.AreEqual(1,p.Calls);
        }

        [Test]
        public void ErrorsAndUnavailableFrameDoNotLeakBackendOutput()
        {
            var p=new Probe("A",1); var s=Start(p);
            Assert.IsTrue(s.Snapshot(out _).Ok);
            p.SnapshotStatus=Status.Unavailable;
            Assert.IsFalse(s.Snapshot(out var missing).Ok); Assert.IsNull(missing);
            Assert.AreEqual(DemoSession.Phase.Faulted,s.State);
            Assert.IsTrue(s.Dispose().Ok); Assert.IsFalse(s.Dispose().Ok);
            Assert.AreEqual(1,p.Frees);
        }

        [Test]
        public void InitStepResetDisposeAreGuarded()
        {
            var p=new Probe("A",1); var s=new DemoSession(p);
            Assert.IsFalse(s.Reset().Ok); Assert.IsFalse(s.Step(1).Ok);
            Assert.AreEqual(Status.Unsupported,s.Init(Config(2)).Status);
            Assert.AreEqual(Status.Unsupported,s.Init(Config(1,1)).Status);
            Assert.IsTrue(s.Init(Config()).Ok); Assert.IsFalse(s.Init(Config()).Ok);
            Assert.IsFalse(s.Step(2).Ok); Assert.IsTrue(s.Step(1).Ok); Assert.IsFalse(s.Step(1).Ok);
            Assert.IsTrue(s.Reset().Ok); Assert.AreEqual(0,s.Tick); Assert.AreEqual(1,s.Epoch);
            Assert.IsFalse(s.Reset().Ok); Assert.IsFalse(s.Contact(Tap()).Ok);
            Assert.IsTrue(s.Contact(Tap(1)).Ok); Assert.IsTrue(s.Reset().Ok); Assert.AreEqual(2,p.Resets);
            Assert.IsTrue(s.Dispose().Ok); Assert.IsFalse(s.Dispose().Ok); Assert.IsFalse(s.Reset().Ok);
            Assert.IsFalse(s.Snapshot(out var after).Ok); Assert.IsNull(after);
        }

        [Test]
        public void InvalidInputsCannotEnterNative()
        {
            var p=new Probe("A",0); var s=Start(p);
            Assert.IsFalse(s.Contact(new ContactCommand(0,0,1,default,default,1)).Ok);
            Assert.IsFalse(s.Contact(new ContactCommand(0,0,1,default,new Vec3(float.NaN,0,0),1)).Ok);
            Assert.IsFalse(s.Contact(new ContactCommand(0,0,1,default,new Vec3(1,0,0),float.PositiveInfinity)).Ok);
            Assert.IsFalse(s.Contact(Tap(seq:0)).Ok); Assert.IsFalse(s.Contact(Tap(tick:1)).Ok);
            Assert.AreEqual(0,p.Calls);
        }

        [Test]
        public void BackendExceptionAndFalseSuccessFailClosed()
        {
            foreach (bool throws in new[]{true,false})
            {
                var p=new Probe("A",1) {Throw=throws,BareAccept=!throws}; var s=Start(p);
                var r=s.Contact(Tap()); Assert.AreEqual(Status.Failed,r.Status); Assert.IsNull(r.Event);
                Assert.IsFalse(s.Snapshot(out var f).Ok); Assert.IsNull(f);
            }
        }

        [Test]
        public void StaleFrameFaultsAndSnapshotOwnsItsMemory()
        {
            var p=new Probe("A",0){BadFrame=true}; var s=Start(p);
            Assert.IsFalse(s.Snapshot(out var bad).Ok); Assert.IsNull(bad);
            var parts=new[]{new PartPose(7,new Vec3(1,0,0))};
            var frame=new NativeSnapshot("A","fixture",0,parts);
            parts[0]=default; Assert.AreEqual(7,frame.Parts[0].PartId);
        }
    }
}
