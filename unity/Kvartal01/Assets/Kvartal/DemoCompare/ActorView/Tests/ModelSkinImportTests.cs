using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Kvartal.DemoCompare.ActorView.Tests
{
    public sealed class ModelSkinImportTests
    {
        [TestCase("Tactical", 1)]
        [TestCase("Civilian", 1)]
        public void FittedFbxPreservesNativeRig(string modelName, int expectedMeshes)
        {
            var model = Resources.Load<GameObject>("DemoCompareModels/" + modelName);
            Assert.NotNull(model);
            var importer = AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(model)) as ModelImporter;
            Assert.NotNull(importer);
            Assert.That(importer.animationType, Is.EqualTo(ModelImporterAnimationType.Generic));
            Assert.False(importer.importAnimation, "Native simulation supplies the pose.");
            var renderers = model.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            Assert.That(renderers.Length, Is.EqualTo(expectedMeshes));
            Assert.That(model.GetComponentsInChildren<MeshFilter>(true), Is.Empty);
            foreach (var renderer in renderers)
            {
                var mesh = renderer.sharedMesh;
                Assert.NotNull(mesh, renderer.name);
                Assert.That(renderer.bones.Length, Is.EqualTo(17), renderer.name);
                Assert.That(renderer.bones.All(b => b != null && b.name.StartsWith("Arsa_")), Is.True, renderer.name);
                Assert.That(mesh.bindposeCount, Is.EqualTo(renderer.bones.Length), renderer.name);
                Assert.That(mesh.boneWeights.Length, Is.EqualTo(mesh.vertexCount), renderer.name);
                Assert.That(mesh.boneWeights.All(w => Mathf.Abs(w.weight0 + w.weight1 + w.weight2 + w.weight3 - 1f) < .001f),
                    Is.True, renderer.name + " contains unbound vertices.");
                Assert.That(renderer.sharedMaterials.All(m => m != null && m.shader != null), Is.True, renderer.name);
            }
        }
    }
}
