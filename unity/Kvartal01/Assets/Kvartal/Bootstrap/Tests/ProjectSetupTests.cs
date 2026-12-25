using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Kvartal.Bootstrap.Tests
{
    /// <summary>Check project setup (U-00c) including TagManager layers, matrix, Input Actions and package list.</summary>
    public class ProjectSetupTests
    {
        [Test]
        public void GameLayersHaveNumbersFromLayersDoc()
        {
            // Unity layer = Godot layer + 7 (docs/unity/layers.md).
            Assert.AreEqual(8, LayerMask.NameToLayer(PhysicsSetup.World));
            Assert.AreEqual(9, LayerMask.NameToLayer(PhysicsSetup.Hitbox));
            Assert.AreEqual(10, LayerMask.NameToLayer(PhysicsSetup.Vehicle));
            Assert.AreEqual(11, LayerMask.NameToLayer(PhysicsSetup.Player));
            Assert.AreEqual(12, LayerMask.NameToLayer(PhysicsSetup.Debris));
            Assert.AreEqual(17, LayerMask.NameToLayer(PhysicsSetup.DoorGhost));
            Assert.AreEqual(28, LayerMask.NameToLayer(PhysicsSetup.MovementCapsule));
        }

        [Test]
        public void CollisionMatrixFollowsLayersDoc()
        {
            PhysicsSetup.Apply();
            int world = LayerMask.NameToLayer(PhysicsSetup.World);
            int vehicle = LayerMask.NameToLayer(PhysicsSetup.Vehicle);
            int hitbox = LayerMask.NameToLayer(PhysicsSetup.Hitbox);
            int player = LayerMask.NameToLayer(PhysicsSetup.Player);
            Assert.IsFalse(Physics.GetIgnoreLayerCollision(world, player), "The world and player must collide");
            Assert.IsFalse(Physics.GetIgnoreLayerCollision(vehicle, hitbox), "Vehicles and hitboxes must collide");
            Assert.IsTrue(Physics.GetIgnoreLayerCollision(world, hitbox), "Hitboxes must ignore physical world collisions and remain raycast targets");
            Assert.IsTrue(Physics.GetIgnoreLayerCollision(hitbox, hitbox));
        }

        [Test]
        public void InputActionsFileHasPhysicalKeys()
        {
            string path = Path.Combine(Application.dataPath, "Kvartal/Input/Kvartal.inputactions");
            Assert.IsTrue(File.Exists(path), path);
            string text = File.ReadAllText(path);
            StringAssert.Contains("\"name\": \"Move\"", text);
            StringAssert.Contains("<Keyboard>/w", text);
            StringAssert.DoesNotContain("#(", text, "Bind keys by physical position, independent of keyboard layout");
        }

        [Test]
        public void ManifestHasRenderPipelineAndLocalPackages()
        {
            string path = Path.Combine(Application.dataPath, "../Packages/manifest.json");
            string text = File.ReadAllText(path);
            StringAssert.Contains("com.unity.render-pipelines.universal", text);
            StringAssert.Contains("com.kvartal.story", text);
        }

        [Test]
        public void ProjectUsesKvartalUrpWithoutBootstrap()
        {
            var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/Kvartal/Rendering/Kvartal_URP.asset");
            Assert.IsNotNull(pipeline);
            Assert.AreSame(pipeline, GraphicsSettings.defaultRenderPipeline);
            for (int i = 0; i < QualitySettings.names.Length; i++)
                Assert.AreSame(pipeline, QualitySettings.GetRenderPipelineAssetAt(i), QualitySettings.names[i]);
            Assert.AreEqual("Assets/UniversalRenderPipelineGlobalSettings.asset",
                AssetDatabase.GetAssetPath(GraphicsSettings.GetSettingsForRenderPipeline<UniversalRenderPipeline>()));
        }
    }
}
