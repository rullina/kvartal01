#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.TestTools.Utils;

namespace Kvartal.Actors.Civilian.Tests
{
    [PrebuildSetup(typeof(CivilianMaterialAuthoring))]
    public sealed class CivilianPlayModeTests
    {
        const string PrefabPath = "Assets/Kvartal/Actors/Civilian/CivilianHumanoid.prefab";
        const string IdleName = "rb_m_idle_neutral_01";
        const string WalkName = "rb_m_walk_neutral";
        static readonly int Idle = Animator.StringToHash(IdleName);
        static readonly int Walk = Animator.StringToHash(WalkName);
        static readonly int GroundSpeed = Animator.StringToHash("GroundSpeed");
        static readonly float WalkSpeed = CivilianVisual.WalkSpeed;

        Scene previous, fixture;
        int captureRate;
        float timeScale;
        Mesh sampledMesh;
        CivilianEvidence evidence;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            previous = SceneManager.GetActiveScene();
            fixture = SceneManager.CreateScene("I-21 Civilian PlayMode");
            SceneManager.SetActiveScene(fixture);
            captureRate = Time.captureFramerate;
            timeScale = Time.timeScale;
            Time.captureFramerate = 60;
            Time.timeScale = 1f;
            sampledMesh = new Mesh();
            evidence = new CivilianEvidence();
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            evidence?.Dispose();
            Object.Destroy(sampledMesh);
            Time.captureFramerate = captureRate;
            Time.timeScale = timeScale;
            SceneManager.SetActiveScene(previous);
            yield return SceneManager.UnloadSceneAsync(fixture);
        }

        [UnityTest]
        public IEnumerator IdleWalkTurnStopAndResetOneInstance()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            Assert.That(prefab, Is.Not.Null);
            var first = new Walker(prefab, new Vector3(-1.45f, 0, -.2f));
            var other = new Walker(prefab, new Vector3(1.45f, 0, -.65f));
            AssertHumanoid(first);
            AssertHumanoid(other);
            first.Reset();
            other.Reset();
            Vector3[] initial = first.Pose();
            yield return null;
            AssertState(first, Idle);
            AssertState(other, Idle);
            AssertFacing(first);
            AssertFacing(other);
            evidence.Capture("01-idle", first.Root, other.Root);

            var vertices = new List<Vector3>();
            float lowest = float.PositiveInfinity;
            float highestSole = float.NegativeInfinity;
            string lowestAt = "";
            void CheckSupport(Walker walker, string phase)
            {
                walker.Skin.BakeMesh(sampledMesh);
                sampledMesh.GetVertices(vertices);
                Assert.That(vertices.Count, Is.GreaterThan(0));
                float sole = float.PositiveInfinity;
                foreach (Vector3 vertex in vertices)
                    sole = Mathf.Min(sole, walker.Skin.transform.TransformPoint(vertex).y);
                if (sole < lowest)
                {
                    lowest = sole;
                    lowestAt = phase;
                }
                highestSole = Mathf.Max(highestSole, sole);
                Assert.That(walker.Animator.transform.localPosition, Is.EqualTo(walker.ModelOrigin)
                    .Using(Vector3ComparerWithEqualsOperator.Instance), "The animated child drifted from its mount.");
                Assert.That(Quaternion.Angle(walker.Animator.transform.localRotation, walker.ModelRotation),
                    Is.LessThan(.1f), "The Animator rotated its mount.");
            }
            CheckSupport(first, "initial idle");
            CheckSupport(other, "initial idle");

            // Stagger the start so a shared animation clock or a broadcast reset is observable.
            for (int frame = 0; frame < 12; frame++)
            {
                other.Step(WalkSpeed, 0f);
                yield return null;
            }
            bool enteringWalk = false;
            float leftHigh = float.NegativeInfinity, rightHigh = float.NegativeInfinity;
            for (int frame = 0; frame < 96; frame++)
            {
                first.Step(WalkSpeed, 0f);
                other.Step(WalkSpeed, 0f);
                yield return null;
                enteringWalk |= first.Animator.IsInTransition(0);
                if (frame % 4 == 0) CheckSupport(first, "straight walk");
                float feet = first.Left.position.y - first.Right.position.y;
                leftHigh = Mathf.Max(leftHigh, feet);
                rightHigh = Mathf.Max(rightHigh, -feet);
                if (frame == 45) evidence.Capture("02-walk", first.Root, other.Root);
            }
            Assert.That(enteringWalk, Is.True, "Idle → walk blend was never observed.");
            AssertState(first, Walk);
            Assert.That(first.Root.position.z - first.Spawn.z, Is.EqualTo(WalkSpeed * 96 / 60).Within(.025f));
            Assert.That(leftHigh, Is.GreaterThan(.06f), "The left foot did not swing.");
            Assert.That(rightHigh, Is.GreaterThan(.06f), "The right foot did not swing.");

            for (int frame = 1; frame <= 42; frame++)
            {
                first.Step(WalkSpeed, 65f * frame / 42);
                other.Step(WalkSpeed, -32f * frame / 42);
                yield return null;
                if (frame % 3 == 0)
                {
                    CheckSupport(first, "turn");
                    CheckSupport(other, "turn");
                }
            }
            Assert.That(Quaternion.Angle(first.Root.rotation, Quaternion.Euler(0, 65, 0)), Is.LessThan(.1f));
            AssertState(first, Walk);
            evidence.Capture("03-turn", first.Root, other.Root);

            bool enteringIdle = false;
            Vector3 stopped = default;
            for (int frame = 0; frame < 44; frame++)
            {
                first.Step(WalkSpeed * Mathf.Max(0f, 1f - frame / 14f), 65f);
                other.Step(WalkSpeed, -32f);
                if (frame == 14) stopped = first.Root.position;
                yield return null;
                enteringIdle |= first.Animator.IsInTransition(0);
                if (frame % 4 == 0) CheckSupport(first, "stop");
            }
            Assert.That(enteringIdle, Is.True, "Walk → idle blend was never observed.");
            AssertState(first, Idle);
            Assert.That(first.Root.position, Is.EqualTo(stopped).Using(Vector3ComparerWithEqualsOperator.Instance));
            evidence.Capture("04-stop", first.Root, other.Root);

            // Reset while the first Animator is walking and the second has an established phase.
            for (int frame = 0; frame < 22; frame++)
            {
                first.Step(WalkSpeed, 65f);
                other.Step(WalkSpeed, -32f);
                yield return null;
            }
            AssertState(first, Walk);
            float otherPhase = other.Animator.GetCurrentAnimatorStateInfo(0).normalizedTime;
            Vector3 otherPosition = other.Root.position;
            first.Reset();
            AssertState(first, Idle);
            Assert.That(first.Animator.GetFloat(GroundSpeed), Is.Zero);
            Assert.That(first.Root.position, Is.EqualTo(first.Spawn).Using(Vector3ComparerWithEqualsOperator.Instance));
            Assert.That(Quaternion.Angle(first.Root.rotation, Quaternion.identity), Is.LessThan(.1f));
            Vector3[] restored = first.Pose();
            for (int i = 0; i < initial.Length; i++)
                Assert.That(Vector3.Distance(initial[i], restored[i]), Is.LessThan(.005f));
            Assert.That(other.Animator.GetCurrentAnimatorStateInfo(0).normalizedTime, Is.EqualTo(otherPhase));
            for (int frame = 0; frame < 18; frame++)
            {
                other.Step(WalkSpeed, -32f);
                yield return null;
            }
            AssertState(other, Walk);
            Assert.That(other.Animator.GetCurrentAnimatorStateInfo(0).normalizedTime, Is.GreaterThan(otherPhase + .15f));
            Assert.That(Vector3.Distance(otherPosition, other.Root.position), Is.GreaterThan(.35f));
            AssertState(first, Idle);
            AssertFacing(first);
            CheckSupport(first, "reset idle");
            evidence.Capture("05-reset", first.Root, other.Root);
            other.Step(0f, -32f);
            for (int frame = 0; frame < 15; frame++) yield return null;
            AssertState(other, Idle);
            CheckSupport(other, "other idle");
            Debug.Log(System.FormattableString.Invariant($"I-21 sole clearance: {lowest:F3} to {highestSole:F3} m ({lowestAt}); swings: {leftHigh:F3}, {rightHigh:F3} m"));
            Assert.That(lowest, Is.GreaterThanOrEqualTo(-.045f), "The sole penetrates the floor.");
            Assert.That(highestSole, Is.LessThanOrEqualTo(.060f), "Both soles lift off the floor.");
        }

        static void AssertHumanoid(Walker walker)
        {
            var animator = walker.Animator;
            Assert.That(animator.avatar, Is.Not.Null);
            Assert.That(animator.avatar.isValid && animator.avatar.isHuman, Is.True);
            Assert.That(animator.applyRootMotion, Is.False);
            Assert.That(walker.Left, Is.Not.Null);
            Assert.That(walker.Right, Is.Not.Null);
            Assert.That(walker.Root.GetComponentInChildren<Collider>(), Is.Null);
            Assert.That(walker.Root.GetComponentInChildren<Rigidbody>(), Is.Null);
            Assert.That(walker.Skin.sharedMaterials.Select(material => material.name),
                Is.EquivalentTo(new[] { "m002_body", "m002_head", "m002_opacity" }));
            foreach (var material in walker.Skin.sharedMaterials)
            {
                Assert.That(material.GetTexture("_BaseMap"), Is.Not.Null, material.name);
                if (material.name != "m002_opacity")
                    Assert.That(material.GetTexture("_BumpMap"), Is.Not.Null, material.name);
            }
            Assert.That(animator.runtimeAnimatorController.animationClips.Select(clip => clip.name),
                Is.EquivalentTo(new[] { IdleName, WalkName }));
            foreach (var clip in animator.runtimeAnimatorController.animationClips)
            {
                Assert.That(clip.humanMotion && clip.isLooping, Is.True, clip.name);
                Assert.That(clip.length, Is.EqualTo(clip.name == WalkName ? 1.066667f : 11.666667f).Within(.035f));
            }
        }

        static void AssertState(Walker walker, int hash)
        {
            Assert.That(walker.Animator.IsInTransition(0), Is.False);
            Assert.That(walker.Animator.GetCurrentAnimatorStateInfo(0).shortNameHash, Is.EqualTo(hash));
        }

        static void AssertFacing(Walker walker)
        {
            Vector3 leftToe = walker.Animator.GetBoneTransform(HumanBodyBones.LeftToes).position;
            Vector3 rightToe = walker.Animator.GetBoneTransform(HumanBodyBones.RightToes).position;
            Vector3 toes = leftToe - walker.Left.position + rightToe - walker.Right.position;
            Vector3 forward = Vector3.ProjectOnPlane(toes, Vector3.up).normalized;
            Assert.That(Vector3.Dot(forward, walker.Root.forward), Is.GreaterThan(.75f),
                "The model must face the direction of travel.");
        }

        sealed class Walker
        {
            readonly CivilianVisual visual;
            public readonly Transform Root;
            public readonly Animator Animator;
            public readonly SkinnedMeshRenderer Skin;
            public readonly Transform Left, Right;
            public readonly Vector3 Spawn, ModelOrigin;
            public readonly Quaternion ModelRotation;

            public Walker(GameObject prefab, Vector3 position)
            {
                Spawn = position;
                Root = new GameObject("NPC owner").transform;
                Root.position = position;
                visual = Object.Instantiate(prefab, Root, false).GetComponent<CivilianVisual>();
                Animator = visual.GetComponentInChildren<Animator>();
                Skin = visual.GetComponentInChildren<SkinnedMeshRenderer>();
                ModelOrigin = Animator.transform.localPosition;
                ModelRotation = Animator.transform.localRotation;
                Left = Animator.GetBoneTransform(HumanBodyBones.LeftFoot);
                Right = Animator.GetBoneTransform(HumanBodyBones.RightFoot);
            }

            public void Step(float speed, float yaw)
            {
                Root.rotation = Quaternion.Euler(0, yaw, 0);
                Root.position += Root.forward * (speed * Time.deltaTime);
                visual.SetPlanarSpeed(speed);
            }

            public void Reset()
            {
                Root.SetPositionAndRotation(Spawn, Quaternion.identity);
                visual.ResetPose();
            }

            public Vector3[] Pose() => new[]
            {
                Animator.GetBoneTransform(HumanBodyBones.Hips).position,
                Animator.GetBoneTransform(HumanBodyBones.Head).position,
                Left.position, Right.position
            };
        }
    }
}
#endif
