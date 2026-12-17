using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text.Json;
using Kvartal.Route;

static class NivaCheck
{
    public static void Run()
    {
        var car = new NivaSource(Path.Combine("../../..", NivaSource.FileName),
            text => JsonSerializer.Deserialize<NivaSource.Document>(text, new JsonSerializerOptions { IncludeFields = true }));
        var data = car.Data;
        int surfaces = 0, triangles = 0;
        var seen = new HashSet<string>();
        void Visit(int index)
        {
            var n = data.nodes[index];
            if (!seen.Add(n.name)) throw new InvalidDataException("Repeated node "+n.name);
            if (n.children != null) foreach (int child in n.children) Visit(child);
            if (n.IsPivot) return;
            foreach (var p in data.meshes[n.mesh].primitives)
            {
                var xyz = car.Floats(p.attributes.POSITION, 3);
                if (n.name.StartsWith("Wheel",StringComparison.Ordinal))
                {
                    for (int v=0; v<xyz.Length; v+=3)
                    {
                        float x = RouteRun.Park.X+n.translation[0]+xyz[v];
                        if (x<=RoutePlan.DriveLeft+.085f || x>=RoutePlan.DriveRight-.085f)
                            throw new InvalidDataException(n.name+" crosses the kerb");
                    }
                }
                var normals = car.Floats(p.attributes.NORMAL, 3);
                var uv = car.Floats(p.attributes.TEXCOORD_0, 2);
                var ix = car.Triangles(p);
                if (xyz.Length!=normals.Length || xyz.Length/3!=uv.Length/2 || ix.Length%3!=0 ||
                    ix.Min()<0 || ix.Max()>=xyz.Length/3 || p.material>=data.materials.Length ||
                    xyz.Concat(normals).Concat(uv).Any(f => !float.IsFinite(f))) throw new InvalidDataException(n.name);
                triangles += ix.Length/3;
                surfaces++;
            }
        }
        Visit(data.scenes[0].nodes[0]);
        foreach (string part in new[] {"Shell","Tailgate","WheelFL","WheelRL","WheelFR","WheelRR","TailLampL","TailLampR"})
            if (!seen.Contains(part)) throw new InvalidDataException(part);
        foreach (var m in data.materials)
        {
            var img = car.Albedo(m);
            if (img.Length<32 || !((img[0]==255 && img[1]==216) || (img[0]==137 && img[1]==80)))
                throw new InvalidDataException("Bad texture "+m.name);
        }
        if (seen.Count!=33 || triangles!=74933 || surfaces!=46) throw new InvalidDataException("Niva geometry");
        Console.WriteLine($"PASS Niva V2: {seen.Count} nodes, {surfaces} surfaces, {triangles} triangles, 8 base maps");
    }
}
