# Vehicles

## U-53 · Police cars and helicopters

[PR #42](https://github.com/rullina/kvartal01/pull/42) ports the logic to C#. Use `tests/police_vectors.tscn` to check the Godot vectors and `dotnet test unity/tests/Kvartal.Police.Tests` to compare them with C#. [Details and Unity adapter tasks](../unity/police-port.md).

Step 7 from Gemini Chat 1 adds Unity components for cars and helicopters and connects them to scene effects. On Linux with .NET 8, 8 adapter tests using UnityEngine stubs and 25 original logic tests passed. In Unity on a PC, build the prefabs and check colliders, effects, sound and FPS. [Adapter guide](../unity/police-adapter.md) · [Package commit](https://github.com/rullina/kvartal01/commit/69187d1113f8c807770bec0e6bf4b7632b160cb4).

## U-52 · Niva damage adapter

The combined package from Gemini Chat 1 adds a Unity damage component, automatic part binding and a detachment event. On a PC connect readable meshes, chassis contacts and effects, then check dents, glass, fasteners, hinges, PhysX debris and sound. [Adapter guide](../unity/niva-damage-adapter.md) · [Acceptance log](https://github.com/rullina/kvartal01/issues/79).

### W-03 · Glass in CourtyardNiva

During normal driving, a strong frontal chassis impact loads the windshield. M4 adds two drives to the basic material check and tests cracking, laminated glass and a full reset from inside the vehicle. [Test procedure](../unity/courtyard-niva-demo.md#niva-glazing-during-driving--w-03)

The scene builder creates light and heavy crack materials for the UV atlas in `niva_v2.glb`. Repeated damage leaves the windshield in place with the laminated glass material and hides the shattered side window. Reset restores the original materials and visibility. The built-in Win64 smoke test with `-nivaCheck` feeds test contacts to the U-52 adapter to verify these transitions in the built scene.

### Issue #196 · Niva seating, view and damage in Unity

Driver eye height in `NivaPilot` and `CourtyardNiva` rose to 1.28 m. Press C for an exterior view with 360° mouse orbit. Inside, the driver can turn 135° each way. In the courtyard, headlights and taillights follow the nearest deforming body vertices. Exterior rear parts crumple with the body. Wheels without ground contact stop spinning during a rollover. [Issue #196](https://github.com/rullina/kvartal01/issues/196)
