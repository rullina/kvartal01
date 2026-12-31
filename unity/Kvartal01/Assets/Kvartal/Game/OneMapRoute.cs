#if KVARTAL_ONE_MAP
using System.Collections.Generic;
using Kvartal.Vehicles.Pilot;
using UnityEngine;

namespace Kvartal.Game
{
    internal static class OneMapRoute
    {
        // Centreline of existing surfaces. No point beyond the map boundary.
        internal static Vector3[] Build(TavdaWorld world, out int park)
        {
            var points = new List<Vector3>();
            foreach (var p in new Vector2[] {
                new(1295.27f,70), new(1286.65f,40), new(1275.15f,0), new(1266.91f,-27),
                new(1241.95f,-101), new(1236.5f,-140), new(1232.56f,-155), new(1227.97f,-173),
                new(1225.14f,-188), new(1220.983f,-206), new(1217.52f,-221)})
                points.Add(world.Street(p.x,p.y));
            park = points.Count - 1;
            foreach (var p in new Vector2[] { new(1205.337f,-267.334f), new(1193.56f,-287.64f),
                new(1197.48f,-302.53f), new(1230.87f,-312.61f), new(1229.50f,-316.46f),
                new(1229.36f,-317.85f), new(1237,-322.4f) })
                points.Add(world.Street(p.x,p.y));
            return points.ToArray();
        }

        internal static Vector3[] ToParking(TavdaWorld world)
        {
            var path=Build(world,out int park);
            var points=new List<Vector3> { world.Street(1227.35f,-320.1f) };
            for (int i=path.Length-3;i>park;i--) points.Add(path[i]);
            points.Add(world.Street(1215.15f,-222.7f));
            return points.ToArray();
        }
    }
}
#endif
