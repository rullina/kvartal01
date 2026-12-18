using System;
using UnityEngine;
namespace Kvartal.School.Destruction.UnityAdapters {
  public static class DestructionAxes {
    public static Vector3 ToUnity(System.Numerics.Vector3 g) => new Vector3(g.X, g.Y, -g.Z);
  }
}
namespace Kvartal.School.Fracture.Spike {
  public sealed class OwnCutScenarioSource : ISpikeScenarioSource {
    public static Func<string, FractureCatalog> CatalogLoader;
    public string ProviderId => "own"; public string Version => "";
    public ISpikeScenario Create(string id) => null;
  }
}
