using System;
using System.Collections.Generic;
using Kvartal.DemoCompare.Contracts;
using NUnit.Framework;

namespace Kvartal.DemoCompare.InputView.Tests
{
    // Offline only; Check~ is not a Unity assembly. No UI/native binding before B1 is frozen.
    public class CandidateHandshakeTests
    {
        private sealed class Recorder : IDemoBackend
        {
            public string BackendId { get; }
            public readonly List<ContactCommand> Contacts = new List<ContactCommand>();
            private readonly bool miss;
            public Recorder(string id, bool miss) { BackendId = id; this.miss = miss; }
            public Reply Init(SessionConfig _) => Reply.Accept();
            public Reply Step(long _) => Reply.Accept();
            public Reply Reset() => Reply.Accept();
            public Reply Dispose() => Reply.Accept();
            public Reply Contact(ContactCommand c)
            {
                Contacts.Add(c);
                return miss ? Reply.Reject(Status.Miss, "fixture miss") : Reply.Hit(new ContactEvent(3));
            }
            public Reply Snapshot(out NativeSnapshot frame)
            { frame = null; return Reply.Reject(Status.Unsupported, "not a physics fixture"); }
        }

        // Test conversion, pinned to the 1.0 candidate. No native types or calibrated physics.
        private static ContactCommand ForFixture(ViewIntent intent, DemoSession s)
        {
            var p = intent.Pose;
            double yaw = p.Yaw * Math.PI / 180.0, pitch = p.Pitch * Math.PI / 180.0;
            var from = new Vec3(p.X, p.Y, p.Z);
            // A fixed one-unit segment and strength for the two identical fixture inputs.
            var to = new Vec3(p.X + (float)(Math.Sin(yaw)*Math.Cos(pitch)),
                p.Y - (float)Math.Sin(pitch), p.Z + (float)(Math.Cos(yaw)*Math.Cos(pitch)));
            return new ContactCommand(s.Epoch, s.Tick, checked((long)intent.Serial), from, to, 1f);
        }

        [Test]
        public void TwoIndependentSessionsGetTheSameB1IdentifiersAndDifferentResults()
        {
            var backends = new[] { new Recorder("A", false), new Recorder("B", true) };
            var frames = new[] { new ViewFrame(),
                new ViewFrame { LookX = 90, Forward = 1, Seconds = 0.1f, Held = true, Pressed = true },
                new ViewFrame { Held = true }, new ViewFrame { Blocked = true, Held = true },
                new ViewFrame { Held = true }, new ViewFrame(),
                new ViewFrame { Select = ViewItem.Probe, Pressed = true } };
            var poses = new ViewPose[2, frames.Length];
            for (int b=0; b<backends.Length; b++)
            {
                var s = new DemoSession(backends[b]);
                Assert.That(s.Init(new SessionConfig(60, 11, "fixture", "fixture", "C1")).Ok, Is.True);
                try
                {
                    var m = new InputViewMode(new ViewPose { Y = 1.7f, VerticalFov = 55f }, 3.5f, 1f);
                    for (int i=0; i<frames.Length; i++)
                    {
                        Assert.That(s.Step(i+1).Ok, Is.True);
                        var input = m.Sample(frames[i]); poses[b,i] = m.Pose;
                        if (!input.HasValue) continue;
                        var command = ForFixture(input.Value, s);
                        var reply = s.Contact(command);
                        Assert.That(reply.Status, Is.EqualTo(b==0 ? Status.Accepted : Status.Miss));
                        Assert.That(reply.Event.HasValue, Is.EqualTo(b==0));
                        Assert.That(s.Contact(command).Status, Is.EqualTo(Status.Invalid)); // never retry a miss
                    }
                }
                finally { Assert.That(s.Dispose().Ok, Is.True); }
            }
            Assert.That(backends[0].Contacts.Count, Is.EqualTo(2));
            Assert.That(backends[1].Contacts.Count, Is.EqualTo(2));
            for (int i=0; i<frames.Length; i++) Assert.That(poses[1,i], Is.EqualTo(poses[0,i]));
            for (int i=0; i<2; i++) {
                var a=backends[0].Contacts[i]; var b=backends[1].Contacts[i];
                Assert.That(a.Sequence, Is.EqualTo(i+1)); Assert.That(a.Tick, Is.EqualTo(i==0 ? 2 : 7));
                Assert.That(a.Epoch, Is.Zero);
                Assert.That(b, Is.EqualTo(a)); // epoch, tick, sequence, segment and strength
                Assert.That(a.To.X - a.From.X, Is.EqualTo(1f).Within(1e-5));
            }
        }
    }
}
