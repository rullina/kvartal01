using System;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Kvartal.DemoCompare.ActorView.Tests
{
    public sealed class ProtectedNeckTests
    {
        [TestCase("Civilian", PoseSource.Arsa)]
        [TestCase("Tactical", PoseSource.Arsa)]
        [TestCase("Civilian", PoseSource.Open)]
        [TestCase("Tactical", PoseSource.Open)]
        public void SameSnapshotDrivesBothLinks(string modelName, PoseSource source)
        {
            var prefab = Resources.Load<GameObject>("DemoCompareModels/" + modelName);
            Assert.NotNull(prefab);
            var root = new GameObject("Moving adult");
            var mesh = new Mesh();
            try
            {
                var imported = prefab.GetComponentInChildren<SkinnedMeshRenderer>().bones;
                Vector3 Rest(VisualSlot slot) => imported.Single(t => t.name == "Arsa_" + slot).position;
                var pelvis = Rest(VisualSlot.Pelvis);
                var up = Rest(VisualSlot.Head) - pelvis;
                var right = Rest(VisualSlot.RightUpperArm) - Rest(VisualSlot.LeftUpperArm);
                var align = Quaternion.Inverse(Quaternion.LookRotation(Vector3.Cross(right, up), up));
                float cn = Vector3.Distance(Rest(VisualSlot.Chest), Rest(VisualSlot.Neck));
                float nh = Vector3.Distance(Rest(VisualSlot.Neck), Rest(VisualSlot.Head));
                var lane = new Vector3(1220.84f, 35f, -206.60f);
                root.transform.SetPositionAndRotation(lane, Quaternion.Euler(0f, 37f, 0f));
                int chestId = source == PoseSource.Arsa ? 2 : 10;
                int neckId = chestId + 1, headId = chestId + 2;
                var rest = new PartPose[NativePoseMap.Count(source)];
                for (int id = 0; id < rest.Length; ++id)
                {
                    Assert.True(NativePoseMap.TrySlot(source, id, out var slot));
                    var p = slot == VisualSlot.AnchorOnly ? pelvis : Rest(slot);
                    // Open centres differ from the visual joints.
                    var offset = source == PoseSource.Open && id == headId ? Vector3.down * .062f : Vector3.zero;
                    rest[id] = new PartPose(id, lane + align * p + offset, Quaternion.identity);
                }

                var view = new ArsaModelView(prefab, root.transform, source, rest, lane,
                    modelName == "Tactical", protectPose: true);
                var skin = root.GetComponentInChildren<SkinnedMeshRenderer>();
                var bones = skin.bones;
                var chest = bones.Single(t => t.name == "Arsa_Chest");
                var neck = bones.Single(t => t.name == "Arsa_Neck");
                var head = bones.Single(t => t.name == "Arsa_Head");
                var neutral = head.rotation;
                var start = head.position;
                float peak = 0;
                void Check(PartPose[] frame)
                {
                    peak = Mathf.Max(peak, Mathf.Abs(Vector3.Distance(chest.position, neck.position) - cn));
                    peak = Mathf.Max(peak, Mathf.Abs(Vector3.Distance(neck.position, head.position) - nh));
                    for (int id = chestId; id <= headId; ++id)
                    {
                        var p = frame.Single(x => x.NativeId == id);
                        Assert.That(Vector3.Distance(view.Anchor(id).position, p.Position), Is.LessThan(.00025f));
                    }
                }

                Check(rest);
                // Mirror ArsaModelView's vertex space before TransformVector. Both prefabs
                // have a 100x renderer scale. A world-space shift must be applied only once.
                // One fast rigid translation must move the actual head and neck vertices on this call.
                skin.BakeMesh(mesh, true);
                var vertices = mesh.vertices;
                var shift = new Vector3(.23f, -.18f, .31f);
                var moved = rest.Select(p => new PartPose(p.NativeId, p.Position + shift, p.Rotation)).ToArray();
                view.Present(moved);
                Check(moved);
                skin.BakeMesh(mesh, true);
                var after = mesh.vertices;
                var weights = skin.sharedMesh.boneWeights;
                int checkedVertices = 0;
                float worst = 0;
                for (int i = 0; i < weights.Length; ++i)
                {
                    var bone = bones[weights[i].boneIndex0];
                    // Exclude vertices blended into independently fitted shoulders and sleeves.
                    if ((bone != neck && bone != head) || weights[i].weight0 < .999f) continue;
                    ++checkedVertices;
                    worst = Mathf.Max(worst, (skin.transform.TransformVector(after[i] - vertices[i]) - shift).magnitude);
                }
                Assert.That(checkedVertices, Is.GreaterThan(0));
                Assert.That(worst, Is.LessThan(.001f), "stale skinned vertex");

                var turn = Quaternion.Euler(24f, -17f, 9f);
                moved[neckId] = new PartPose(neckId, moved[neckId].Position + Vector3.forward * .18f, turn);
                moved[headId] = new PartPose(headId, moved[headId].Position + Vector3.up * .25f, turn);
                Array.Reverse(moved);
                view.Present(moved);
                Check(moved);
                Assert.That(Quaternion.Angle(head.rotation, turn * neutral), Is.LessThan(.1f));
                Assert.That(Quaternion.Angle(view.Anchor(headId).rotation, turn), Is.LessThan(.1f));

                var folded = (PartPose[])rest.Clone();
                folded[neckId] = new PartPose(neckId, rest[chestId].Position, turn);
                folded[headId] = new PartPose(headId, rest[chestId].Position, turn);
                view.Present(folded);
                Check(folded);
                view.Present(rest);
                Check(rest);
                Assert.That(peak, Is.LessThan(.0005f), "peak link error in metres");
                Assert.That(Vector3.Distance(head.position, start), Is.LessThan(.00025f));
                Assert.That(Quaternion.Angle(head.rotation, neutral), Is.LessThan(.1f));
            }
            finally
            {
                Object.DestroyImmediate(mesh);
                Object.DestroyImmediate(root);
            }
        }
    }
}
