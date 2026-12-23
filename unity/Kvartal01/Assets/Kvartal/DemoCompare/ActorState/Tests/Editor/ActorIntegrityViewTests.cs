using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Kvartal.DemoCompare.ActorState.Tests
{
    public sealed class ActorIntegrityViewTests
    {
        GameObject actor;
        ActorIntegrityView view;
        Renderer intact;
        Renderer variant;
        BoxCollider collider;

        [SetUp]
        public void SetUp()
        {
            actor = new GameObject("test-mannequin");
            view = actor.AddComponent<ActorIntegrityView>();
            collider = actor.AddComponent<BoxCollider>();
            intact = Child("intact");
            variant = Child("variant");
            variant.enabled = false;
            Assert.IsTrue(view.BindVisual("panel", intact, variant));
        }

        Renderer Child(string name)
        {
            var child = new GameObject(name);
            child.transform.SetParent(actor.transform, false);
            return child.AddComponent<MeshRenderer>();
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(actor);

        [Test]
        public void VisualStateFollowsMovementAndResetPreservesPreset()
        {
            const IntegrityMode mode = IntegrityMode.VisualOnly;
            Assert.AreEqual(IntegrityResult.Disabled, view.Apply("off", "panel", true, mode, false, false));
            Assert.IsTrue(intact.enabled);
            Assert.IsFalse(variant.enabled);
            view.ConfigureOptions(true, false);
            Assert.AreEqual(IntegrityResult.Duplicate, view.Apply("off", "panel", true, mode, false, false));
            Assert.AreEqual(IntegrityResult.Rejected, view.Apply(null, "panel", false, mode, false, false));
            Assert.AreEqual(IntegrityResult.VisualApplied, view.Apply("evt", "panel", true, mode, false, false));
            Assert.AreEqual(IntegrityResult.Duplicate, view.Apply("evt", "panel", true, mode, false, false));
            actor.transform.position = new Vector3(3, 0, 0);
            Assert.AreEqual(actor.transform.position, variant.transform.position);
            Assert.IsFalse(intact.enabled);
            Assert.IsTrue(variant.enabled);
            Assert.IsTrue(collider.enabled);
            Assert.AreEqual("evt", view.GetPartState("panel").VisualEventId);
            Assert.IsFalse(view.GetPartState("panel").HasNativeDetachment);
            view.ConfigureOptions(false, false);
            view.ResetState();
            Assert.IsTrue(intact.enabled);
            Assert.IsFalse(variant.enabled);
            Assert.AreEqual(IntegrityResult.Disabled, view.Apply("evt", "panel", true, mode, false, false));
        }

        [Test]
        public void NativeCapabilityAloneNeverChangesPhysicsOrSubstitutesVisuals()
        {
            const IntegrityMode mode = IntegrityMode.NativeDetachment;
            view.ConfigureOptions(true, true);
            LogAssert.Expect(LogType.Warning, "[DemoCompare/ActorState] Unsupported: event=, part=panel, mode=NativeDetachment");
            Assert.AreEqual(IntegrityResult.Unsupported, view.Apply(null, "panel", false, mode, false, false, true));
            LogAssert.Expect(LogType.Warning, "[DemoCompare/ActorState] NotConfirmed: event=cap, part=panel, mode=NativeDetachment");
            Assert.AreEqual(IntegrityResult.NotConfirmed, view.Apply("cap", "panel", true, mode, true, false));
            Assert.IsFalse(view.GetPartState("panel").HasNativeDetachment);
            Assert.AreEqual(IntegrityResult.NativeRecorded, view.Apply("native", "panel", true, mode, true, true));
            Assert.AreEqual("native", view.GetPartState("panel").NativeEventId);
            Assert.IsFalse(view.GetPartState("panel").HasVisualVariant);
            Assert.IsTrue(intact.enabled);
            Assert.IsFalse(variant.enabled);
            Assert.IsTrue(collider.enabled);
            Assert.IsNull(actor.GetComponentInChildren<Rigidbody>());
            Assert.AreSame(actor.transform, intact.transform.parent);
            view.ResetState();
            Assert.IsFalse(view.GetPartState("panel").HasNativeDetachment);
        }

        [Test]
        public void UnknownPresentationIsReportedAndNotStored()
        {
            Assert.IsFalse(view.BindVisual("another", intact, variant));
            view.ConfigureOptions(true, true);
            LogAssert.Expect(LogType.Warning, "[DemoCompare/ActorState] UnavailableVisual: event=evt, part=missing, mode=VisualOnly");
            Assert.AreEqual(IntegrityResult.UnavailableVisual,
                view.Apply("evt", "missing", true, IntegrityMode.VisualOnly, false, false));
            Assert.IsFalse(view.GetPartState("missing").HasVisualVariant);
        }
    }
}
