using System;
using System.Collections.Generic;

namespace Kvartal.Game.PredatorArt
{
    public static class AnimalRigPaths
    {
        // Procedural paths are relative to PredatorVisual.transform.
        public const string DogHolderName = "Adult dog";
        public const string WolfHolderName = "Adult wolf";
        public const string BiteAnchorPath = "Body/Head/Mandible/Bite";

        // Indices match CanineRig.Joints for both species.
        public static IReadOnlyList<string> ProceduralBonePaths { get; } = Array.AsReadOnly(new[]
        {
            "Body",
            "Body/Chest",
            "Body/Hips",
            "Body/Head",
            "Body/Head/Mandible",
            "Body/Head/Ear L",
            "Body/Head/Ear R",
            "Body/Hips/Tail",
            "Body/Hips/Tail/Brush",
            "Body/Shoulder L front",
            "Body/Elbow L front",
            "Body/Carpus L front",
            "Body/Paw L front",
            "Body/Shoulder R front",
            "Body/Elbow R front",
            "Body/Carpus R front",
            "Body/Paw R front",
            "Body/Hip L rear",
            "Body/Stifle L rear",
            "Body/Hock L rear",
            "Body/Paw L rear",
            "Body/Hip R rear",
            "Body/Stifle R rear",
            "Body/Hock R rear",
            "Body/Paw R rear",
        });

        public const string ShepherdSkinRootPath = "Ground alignment/Shepherd/Arm_Shepherd/Root_bone";

        // Presentation paths are relative to the instantiated Shepherd prefab root.
        // Indices match SkinnedMeshRenderer.bones in the staged prefab.
        public static IReadOnlyList<string> ShepherdSkinBonePaths { get; } = Array.AsReadOnly(new[]
        {
            "Ground alignment/Shepherd/Arm_Shepherd/Root_bone",
            "Ground alignment/Shepherd/Arm_Shepherd/Root_bone/Spine_base",
            "Ground alignment/Shepherd/Arm_Shepherd/Root_bone/Spine_base/Spine_02",
            "Ground alignment/Shepherd/Arm_Shepherd/Root_bone/Spine_base/Spine_02/Spine_03",
            "Ground alignment/Shepherd/Arm_Shepherd/Root_bone/Spine_base/Spine_02/Spine_03/Spine_04",
            "Ground alignment/Shepherd/Arm_Shepherd/Root_bone/Spine_base/Spine_02/Spine_03/Spine_04/Spine_05",
            "Ground alignment/Shepherd/Arm_Shepherd/Root_bone/Spine_base/Spine_02/Spine_03/Spine_04/Spine_05/neck",
            "Ground alignment/Shepherd/Arm_Shepherd/Root_bone/Spine_base/Spine_02/Spine_03/Spine_04/Spine_05/neck/head",
            "Ground alignment/Shepherd/Arm_Shepherd/Root_bone/Spine_base/Spine_02/Spine_03/Spine_04/Spine_05/neck/head/mouth",
            "Ground alignment/Shepherd/Arm_Shepherd/Root_bone/Spine_base/Spine_02/Spine_03/Spine_04/Spine_05/neck/head/mouth/tongue_1",
            "Ground alignment/Shepherd/Arm_Shepherd/Root_bone/Spine_base/Spine_02/Spine_03/Spine_04/Spine_05/neck/head/mouth/tongue_1/tongue_2",
            "Ground alignment/Shepherd/Arm_Shepherd/Root_bone/Spine_base/Spine_02/Spine_03/Spine_04/Spine_05/neck/head/mouth/tongue_1/tongue_2/tongue_3",
            "Ground alignment/Shepherd/Arm_Shepherd/Root_bone/Spine_base/Spine_02/Spine_03/Spine_04/Spine_05/neck/head/mouth/tongue_1/tongue_2/tongue_3/tongue_4",
            "Ground alignment/Shepherd/Arm_Shepherd/Root_bone/Spine_base/Spine_02/Spine_03/Spine_04/Spine_05/neck/head/nose",
            "Ground alignment/Shepherd/Arm_Shepherd/Root_bone/Spine_base/Spine_02/Spine_03/Spine_04/Spine_05/neck/head/eyelid.L",
            "Ground alignment/Shepherd/Arm_Shepherd/Root_bone/Spine_base/Spine_02/Spine_03/Spine_04/Spine_05/neck/head/Ear_01.L",
            "Ground alignment/Shepherd/Arm_Shepherd/Root_bone/Spine_base/Spine_02/Spine_03/Spine_04/Spine_05/neck/head/Ear_01.L/Ear_02.L",
            "Ground alignment/Shepherd/Arm_Shepherd/Root_bone/Spine_base/Spine_02/Spine_03/Spine_04/Spine_05/neck/head/eyelid.R",
            "Ground alignment/Shepherd/Arm_Shepherd/Root_bone/Spine_base/Spine_02/Spine_03/Spine_04/Spine_05/neck/head/Ear_01.R",
            "Ground alignment/Shepherd/Arm_Shepherd/Root_bone/Spine_base/Spine_02/Spine_03/Spine_04/Spine_05/neck/head/Ear_01.R/Ear_02.R",
            "Ground alignment/Shepherd/Arm_Shepherd/Root_bone/Spine_base/Spine_02/Spine_03/Spine_04/Spine_05/neck/head/Mouth.L",
            "Ground alignment/Shepherd/Arm_Shepherd/Root_bone/Spine_base/Spine_02/Spine_03/Spine_04/Spine_05/neck/head/Mouth.R",
            "Ground alignment/Shepherd/Arm_Shepherd/Root_bone/Spine_base/Spine_02/Spine_03/Spine_04/Spine_05/neck/head/eye.L",
            "Ground alignment/Shepherd/Arm_Shepherd/Root_bone/Spine_base/Spine_02/Spine_03/Spine_04/Spine_05/neck/head/eye.R",
            "Ground alignment/Shepherd/Arm_Shepherd/Root_bone/Spine_base/Spine_02/Spine_03/Spine_04/Spine_05/hip_f.L",
            "Ground alignment/Shepherd/Arm_Shepherd/Root_bone/Spine_base/Spine_02/Spine_03/Spine_04/Spine_05/hip_f.L/thigh_f.L",
            "Ground alignment/Shepherd/Arm_Shepherd/Root_bone/Spine_base/Spine_02/Spine_03/Spine_04/Spine_05/hip_f.L/thigh_f.L/leg_f.L",
            "Ground alignment/Shepherd/Arm_Shepherd/Root_bone/Spine_base/Spine_02/Spine_03/Spine_04/Spine_05/hip_f.L/thigh_f.L/leg_f.L/shin_f.L",
            "Ground alignment/Shepherd/Arm_Shepherd/Root_bone/Spine_base/Spine_02/Spine_03/Spine_04/Spine_05/hip_f.L/thigh_f.L/leg_f.L/shin_f.L/foot_f.L",
            "Ground alignment/Shepherd/Arm_Shepherd/Root_bone/Spine_base/Spine_02/Spine_03/Spine_04/Spine_05/hip_f.L/thigh_f.L/leg_f.L/shin_f.L/foot_f.L/claws_f.L",
            "Ground alignment/Shepherd/Arm_Shepherd/Root_bone/Spine_base/Spine_02/Spine_03/Spine_04/Spine_05/hip_f.R",
            "Ground alignment/Shepherd/Arm_Shepherd/Root_bone/Spine_base/Spine_02/Spine_03/Spine_04/Spine_05/hip_f.R/thigh_f.R",
            "Ground alignment/Shepherd/Arm_Shepherd/Root_bone/Spine_base/Spine_02/Spine_03/Spine_04/Spine_05/hip_f.R/thigh_f.R/leg_f.R",
            "Ground alignment/Shepherd/Arm_Shepherd/Root_bone/Spine_base/Spine_02/Spine_03/Spine_04/Spine_05/hip_f.R/thigh_f.R/leg_f.R/shin_f.R",
            "Ground alignment/Shepherd/Arm_Shepherd/Root_bone/Spine_base/Spine_02/Spine_03/Spine_04/Spine_05/hip_f.R/thigh_f.R/leg_f.R/shin_f.R/foot_f.R",
            "Ground alignment/Shepherd/Arm_Shepherd/Root_bone/Spine_base/Spine_02/Spine_03/Spine_04/Spine_05/hip_f.R/thigh_f.R/leg_f.R/shin_f.R/foot_f.R/claws_f.R",
            "Ground alignment/Shepherd/Arm_Shepherd/Root_bone/Spine_base/Tail_01",
            "Ground alignment/Shepherd/Arm_Shepherd/Root_bone/Spine_base/Tail_01/Tail_02",
            "Ground alignment/Shepherd/Arm_Shepherd/Root_bone/Spine_base/Tail_01/Tail_02/Tail_03",
            "Ground alignment/Shepherd/Arm_Shepherd/Root_bone/Spine_base/Tail_01/Tail_02/Tail_03/Tail_04",
            "Ground alignment/Shepherd/Arm_Shepherd/Root_bone/Spine_base/Tail_01/Tail_02/Tail_03/Tail_04/Tail_05",
            "Ground alignment/Shepherd/Arm_Shepherd/Root_bone/Spine_base/hip_b.L",
            "Ground alignment/Shepherd/Arm_Shepherd/Root_bone/Spine_base/hip_b.L/thigh_b.L",
            "Ground alignment/Shepherd/Arm_Shepherd/Root_bone/Spine_base/hip_b.L/thigh_b.L/leg_b.L",
            "Ground alignment/Shepherd/Arm_Shepherd/Root_bone/Spine_base/hip_b.L/thigh_b.L/leg_b.L/shin_b.L",
            "Ground alignment/Shepherd/Arm_Shepherd/Root_bone/Spine_base/hip_b.L/thigh_b.L/leg_b.L/shin_b.L/foot_b.L",
            "Ground alignment/Shepherd/Arm_Shepherd/Root_bone/Spine_base/hip_b.L/thigh_b.L/leg_b.L/shin_b.L/foot_b.L/claws_b.L",
            "Ground alignment/Shepherd/Arm_Shepherd/Root_bone/Spine_base/hip_b.R",
            "Ground alignment/Shepherd/Arm_Shepherd/Root_bone/Spine_base/hip_b.R/thigh_b.R",
            "Ground alignment/Shepherd/Arm_Shepherd/Root_bone/Spine_base/hip_b.R/thigh_b.R/leg_b.R",
            "Ground alignment/Shepherd/Arm_Shepherd/Root_bone/Spine_base/hip_b.R/thigh_b.R/leg_b.R/shin_b.R",
            "Ground alignment/Shepherd/Arm_Shepherd/Root_bone/Spine_base/hip_b.R/thigh_b.R/leg_b.R/shin_b.R/foot_b.R",
            "Ground alignment/Shepherd/Arm_Shepherd/Root_bone/Spine_base/hip_b.R/thigh_b.R/leg_b.R/shin_b.R/foot_b.R/claws_b.R",
            "Ground alignment/Shepherd/Arm_Shepherd/Root_bone/Helper_foot_b.L",
            "Ground alignment/Shepherd/Arm_Shepherd/Root_bone/Helper_foot_b.R",
            "Ground alignment/Shepherd/Arm_Shepherd/Root_bone/Helper_shin_f.L",
            "Ground alignment/Shepherd/Arm_Shepherd/Root_bone/Helper_shin_f.R",
        });
    }
}
