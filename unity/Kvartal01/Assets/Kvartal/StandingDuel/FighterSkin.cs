using Kvartal.DemoReactions;
using UnityEngine;
using UnityEngine.Rendering;
using static Kvartal.Duel.DuelStage;

namespace Kvartal.Duel
{
    internal sealed class FighterSkin
    {
        readonly SwatRig rig;
        readonly Transform pelvis, spine, chest, head;
        readonly Chain leftArm, rightArm, leftLeg, rightLeg;
        readonly Quaternion soleL, soleR;

        sealed class Chain
        {
            public readonly Transform Start, Joint, End;
            readonly Transform glove;
            public Chain(SwatRig rig, string side, DuelStage stage = null, Material colour = null)
            {
                string prefix = "Bip01 " + side + " ";
                bool arm = stage != null;
                Start = rig.Bone(prefix + (arm ? "UpperArm" : "Thigh"));
                Joint = rig.Bone(prefix + (arm ? "Forearm" : "Calf"));
                End = rig.Bone(prefix + (arm ? "Hand" : "Foot"));
                if (!arm) return;
                End.localScale = Vector3.one * .38f;
                glove = Child("Перчатка", rig.transform);
                void Pad(string label, Material m, float x, float z, float w, float h, float d)
                {
                    stage.Shape(label, glove, m, new Vector3(x, 0, z), new Vector3(w, h, d), PrimitiveType.Sphere);
                }
                Pad("Кисть", stage.Black, 0, -.032f, .151f, .136f, .166f);
                Pad("Накладка", colour, 0, .007f, .17f, .155f, .156f);
                Pad("Большой палец", colour, side == "L" ? .065f : -.065f, -.036f, .068f, .094f, .115f);
                Pad("Манжета", colour, 0, -.118f, .138f, .13f, .109f);
                Pad("Лента", stage.White, 0, -.125f, .141f, .132f, .046f);
            }

            public void Apply(Limb limb)
            {
                Start.position = World(limb.Start);
                Start.rotation = Quaternion.FromToRotation(Joint.position - Start.position,
                    World(limb.Joint - limb.Start)) * Start.rotation;
                var direction = World(limb.End - limb.Joint);
                Joint.rotation = Quaternion.FromToRotation(End.position - Joint.position, direction) * Joint.rotation;
                if (glove)
                    glove.SetPositionAndRotation(World(limb.End),
                        Quaternion.LookRotation(direction, Mathf.Abs(direction.normalized.y) > .97f ?
                            Vector3.forward : Vector3.up));
            }
        }

        public FighterSkin(DuelStage stage, bool player)
        {
            rig = SwatRig.Create(Child(player ? "Синий" : "Красный", stage.Root));
            rig.enabled = false;
            rig.GetComponent<Animator>().enabled = false;
            rig.Rifle.gameObject.SetActive(false);
            rig.BindPose();
            var skin = rig.Skins[0];
            var mesh = stage.Own(Object.Instantiate(skin.sharedMesh));
            mesh.SetTriangles(System.Array.Empty<int>(), 4); // No holstered pistol.
            skin.sharedMesh = mesh;
            if (player)
            {
                skin.gameObject.layer = 30;
                var local = Child("Первое лицо", rig.transform).gameObject.AddComponent<SkinnedMeshRenderer>();
                local.gameObject.layer = 31;
                var body = stage.Own(Object.Instantiate(mesh));
                // The full head and equipment remain visible in the side view and shadows.
                body.subMeshCount = 1;
                // The microphone cable shares the jacket material. Hide the head-weighted
                // triangles as well, so the microphone cannot cross the first-person lens.
                var bones = skin.bones;
                var neck = rig.Bone("Bip01 Head");
                var weights = body.boneWeights;
                bool AtHead(int index) => bones[weights[index].boneIndex0].IsChildOf(neck);
                var triangles = body.GetTriangles(0);
                int count = 0;
                for (int i = 0; i < triangles.Length; i += 3)
                {
                    if (AtHead(triangles[i]) || AtHead(triangles[i + 1]) || AtHead(triangles[i + 2])) continue;
                    for (int j = 0; j < 3; j++) triangles[count++] = triangles[i + j];
                }
                body.SetTriangles(triangles, 0, count, 0, false);
                local.sharedMesh = body;
                local.sharedMaterial = skin.sharedMaterials[0];
                local.bones = skin.bones;
                local.rootBone = skin.rootBone;
                local.updateWhenOffscreen = true;
                local.shadowCastingMode = ShadowCastingMode.Off;
            }
            pelvis = rig.Bone("Bip01 Pelvis");
            spine = rig.Bone("Bip01 Spine");
            chest = rig.Bone("Bip01 Spine2");
            head = rig.Bone("Bip01 Head");
            var colour = player ? stage.Blue : stage.Red;
            leftArm = new Chain(rig, "L", stage, colour);
            rightArm = new Chain(rig, "R", stage, colour);
            leftLeg = new Chain(rig, "L");
            rightLeg = new Chain(rig, "R");
            soleL = leftLeg.End.rotation;
            soleR = rightLeg.End.rotation;
        }

        public void Pose(Fighter f)
        {
            var p = f.Body;
            rig.BindPose();
            var yaw = Quaternion.Euler(0, f.Yaw * Mathf.Rad2Deg, 0);
            var tilt = Quaternion.FromToRotation(Vector3.up, World(p.Chest - p.Pelvis));
            var face = head.rotation;
            pelvis.position = World(p.Pelvis);
            pelvis.rotation = tilt * Quaternion.Euler(0, p.Hips * Mathf.Rad2Deg, 0) * pelvis.rotation;
            spine.rotation = Quaternion.FromToRotation(chest.position - spine.position,
                World(p.Chest) - spine.position) * spine.rotation;
            chest.rotation = Quaternion.AngleAxis((p.Shoulders - p.Hips) * Mathf.Rad2Deg, tilt * Vector3.up)
                * chest.rotation;
            head.SetPositionAndRotation(World(p.Head) - tilt * Vector3.up * .095f,
                tilt * yaw * Quaternion.Euler(5 - f.Pitch * 24, 0, 0) * face);
            leftArm.Apply(p.Left);
            rightArm.Apply(p.RightArm);
            leftLeg.Apply(p.FrontLeg);
            rightLeg.Apply(p.RearLeg);
            // A planted boot keeps its heading until that foot steps.
            leftLeg.End.rotation = Quaternion.Euler(0, f.Feet.LeftYaw * Mathf.Rad2Deg, 0) * soleL;
            var footYaw = Quaternion.Euler(0, f.Feet.RightYaw * Mathf.Rad2Deg, 0);
            float lift = Mathf.Clamp01(p.RearLeg.End.Y - .11f);
            rightLeg.End.rotation = Quaternion.Slerp(footYaw, yaw, lift) *
                Quaternion.Euler(-68 * lift, 0, 0) * soleR;
        }
    }
}
