using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;

namespace Kvartal.Bootstrap.Tests
{
    public class SavedPhysicsTests
    {
        [Test]
        public void ProjectKeepsTheCourtyardStep()
        {
            Assert.AreEqual(.02f, Time.fixedDeltaTime, 1e-7f);
            Assert.IsTrue(File.Exists("ProjectSettings/TimeManager.asset"));
        }

        [Test]
        public void SavedMatrixMatchesStartupAndPreservesUnmanagedLayers()
        {
            // Read the saved bytes even if another test has already called PhysicsSetup.Apply().
            string yaml = File.ReadAllText("ProjectSettings/DynamicsManager.asset");
            string hex = Regex.Match(yaml, @"m_LayerCollisionMatrix: ([0-9a-fA-F]+)").Groups[1].Value;
            Assert.AreEqual(256, hex.Length);
            for (int i = 0; i < 32; i++)
            for (int j = 0; j < 32; j++)
            {
                string a = LayerMask.LayerToName(i), b = LayerMask.LayerToName(j);
                bool expected = !PhysicsSetup.GameLayers.Contains(a) || !PhysicsSetup.GameLayers.Contains(b) ||
                    PhysicsSetup.CollidingPairs.Any(pair =>
                        pair[0] == a && pair[1] == b || pair[0] == b && pair[1] == a);
                int rowByte = Convert.ToByte(hex.Substring(i * 8 + j / 8 * 2, 2), 16);
                Assert.AreEqual(expected, (rowByte & (1 << (j % 8))) != 0, $"Layers {i} and {j}");
            }
        }
    }
}
