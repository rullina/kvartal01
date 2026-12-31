using System;
using UnityEngine;

namespace Kvartal.Vehicles.Pilot
{
    // Map 308c627b. World metres, +X east, +Z south. Probe after the initial physics sync.
    internal static class TavdaLandmarks
    {
        const float PositionTolerance = .002f;
        const float NormalTolerance = .003f;

        internal static void Check(TavdaWorld world)
        {
            if (!world || !world.Floor || !world.Loaded("Q01") || !world.Loaded("Q02"))
                throw new InvalidOperationException("Tavda landmarks require the district floor and Q01/Q02");

            // district.json Q01 exits. Use only the welded floor, even below other colliders.
            Vector3 southSlope = new Vector3(0, .9987864f, -.0492517f);
            Vector3 westSlope = new Vector3(.0492683f, .9987856f, 0);
            Exit(world, "Q04/46033690", -1069f, 34.999466f, -250.2481792f, Vector3.up);
            Exit(world, "Q04/129834803", -1069f, 33.999695f, -372.0377834f, Vector3.up);
            Exit(world, "Q04/129876268", -1069f, 31.999084f, -484.563763f, Vector3.up);
            Exit(world, "Q04/168349910", -1069f, 31.490985f, -500.6482678f, southSlope);
            Exit(world, "Q06/93323493", -1135.2644023f, 31.227083f, -506f, southSlope);
            Exit(world, "Q06/129101940", -1303.6420904f, 30.227312f, -506f, southSlope);
            Exit(world, "Q06/132737931", -1294.7147596f, 30.088799f, -506f, westSlope);
            Exit(world, "Q06/168349910", -1085.9309711f, 31.227083f, -506f, southSlope);
            Exit(world, "Q02/93323493", -1220.9826112f, 34.999466f, -206f, Vector3.up);
            Exit(world, "Q02/245779802", -1333.6639014f, 35.010471f, -206f, westSlope);
            Exit(world, "Q08/46033690", -1369f, 34.245167f, -338.4016115f, new Vector3(-.0492683f, .9987856f, 0));
            Exit(world, "Q08/129101940", -1369f, 33.999695f, -285.4850808f, Vector3.up);
            Exit(world, "Q08/129834803", -1369f, 33.187683f, -461.278925f, new Vector3(.0492611f, .9975738f, -.0491919f));
            Exit(world, "Q08/132737931", -1369f, 34.605672f, -255.0353032f, southSlope);
            Exit(world, "Q08/245779802", -1369f, 34.999466f, -216.6742238f, Vector3.up);
            Exit(world, "Q08/1562536892", -1369f, 34.259862f, -353.6983572f, new Vector3(0, .9987864f, .0492517f));

            CheckSchool();
            Debug.Log("KV-TAVDA LANDMARKS exits=16 solids=12 clear=4");
        }

        internal static void CheckSchool()
        {
            // School No. 1 exterior. Each post pair straddles the opening by 1 cm.
            Vector3 inward = new Vector3(.270644834f, 0, -.962679268f);
            Clear("gate.lateral_0", new Vector3(-1229.770645f, 37f, -315.497321f), inward, 2f);
            Clear("gate.lateral_-2.14", new Vector3(-1231.830778f, 37f, -316.076501f), inward, 2f);
            Clear("gate.lateral_2.14", new Vector3(-1227.710511f, 37f, -314.918141f), inward, 2f);
            Solid("gate.lateral_-2.16", new Vector3(-1231.850032f, 37f, -316.081914f), inward, 2f, .910005f, -inward);
            Solid("gate.lateral_2.16", new Vector3(-1227.691258f, 37f, -314.912728f), inward, 2f, .909999f, -inward);
            Solid("fence.low_rail_-1", new Vector3(-1232.658683f, 36.27f, -316.309255f), inward, 2f,
                1.013565f, new Vector3(-.2820365f, 0, .9594037f));
            Solid("fence.low_rail_1", new Vector3(-1226.882607f, 36.27f, -314.685386f), inward, 2f,
                .969182f, new Vector3(-.2734707f, 0, .9618803f));

            Solid("porch.first_riser", new Vector3(-1226.570837f, 36.04924f, -326.454211f), inward, 1f, .479999f, -inward);
            Solid("porch.tread_1", new Vector3(-1226.393565f, 37.54924f, -327.084766f), Vector3.down, 2f, 1.460f, Vector3.up);
            Solid("porch.tread_2", new Vector3(-1226.298839f, 37.54924f, -327.421704f), Vector3.down, 2f, 1.345f, Vector3.up);
            Solid("porch.tread_3", new Vector3(-1226.204114f, 37.54924f, -327.758642f), Vector3.down, 2f, 1.230f, Vector3.up);
            Solid("porch.tread_4", new Vector3(-1226.109388f, 37.54924f, -328.095579f), Vector3.down, 2f, 1.115f, Vector3.up);
            Solid("porch.landing", new Vector3(-1225.721012f, 37.54924f, -329.477024f), Vector3.down, 2f, .985f, Vector3.up);

            // Stop short of the backing wall, which would still hit if the door vanished.
            Vector3 door = new Vector3(-1225.650645f, 37.64924f, -329.727321f);
            Clear("door.short", door, inward, .75f);
            Solid("door.main.bounded", door, inward, .85f, .800001f, -inward);
            Solid("door.adjacent_wall", new Vector3(-1227.094664f, 37.64924f, -330.133288f), inward, 2f, 1f, -inward);
        }

        static void Exit(TavdaWorld world, string id, float x, float y, float z, Vector3 normal)
        {
            RaycastHit hit;
            Ray ray = new Ray(TavdaSpace.ToGame(new Vector3(x, 40f, z)), Vector3.down);
            if (!world.Floor.Raycast(ray, out hit, 20f))
                throw new InvalidOperationException("Tavda floor missing at " + id);
            Compare(id, hit, new Vector3(x, y, z), 40f - y, normal);
        }

        static void Solid(string id, Vector3 start, Vector3 direction, float limit, float distance, Vector3 normal)
        {
            RaycastHit hit;
            if (!Physics.Raycast(TavdaSpace.ToGame(start), TavdaSpace.ToGame(direction), out hit, limit, 1 << TavdaPayload.Layer, QueryTriggerInteraction.Ignore))
                throw new InvalidOperationException("Tavda missing " + id);
            Compare(id, hit, start + direction * distance, distance, normal);
        }

        static void Clear(string id, Vector3 start, Vector3 direction, float limit)
        {
            RaycastHit hit;
            if (Physics.Raycast(TavdaSpace.ToGame(start), TavdaSpace.ToGame(direction), out hit, limit, 1 << TavdaPayload.Layer, QueryTriggerInteraction.Ignore))
                throw new InvalidOperationException("Tavda blocked " + id + " at " + hit.point.ToString("F5"));
        }

        static void Compare(string id, RaycastHit hit, Vector3 point, float distance, Vector3 normal)
        {
            point = TavdaSpace.ToGame(point);
            normal = TavdaSpace.ToGame(normal);
            // Require positive evidence so NaN also fails.
            if (Vector3.Distance(hit.point, point) <= PositionTolerance &&
                Mathf.Abs(hit.distance - distance) <= PositionTolerance &&
                Vector3.Distance(hit.normal, normal) <= NormalTolerance) return;
            throw new InvalidOperationException(string.Format(
                "Tavda {0} expected {1} d={2:F5} n={3}, got {4} d={5:F5} n={6}",
                id, point.ToString("F5"), distance, normal.ToString("F5"),
                hit.point.ToString("F5"), hit.distance, hit.normal.ToString("F5")));
        }
    }
}
