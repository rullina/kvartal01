using System;
using Kvartal.DemoPistol;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Kvartal.I13
{
    [DisallowMultipleComponent]
    public sealed partial class DuoCombat : MonoBehaviour
    {
        static readonly Vector3 LeftRest = new Vector3(-.18f, -.16f, .34f);
        static readonly Vector3 RightRest = new Vector3(.18f, -.16f, .34f);
        static readonly Vector3 LeftExtended = new Vector3(0f, -.02f, .86f);

        readonly DuoPunch punch = new DuoPunch();
        Camera view;
        D1Session gun;
        Action<Segment, Vector3, Vector3, Vector3> onPunch;
        Transform gloves, leftGlove;
        Material black, blue, white;
        Vector3 strikeOrigin;

        public void Bind(Camera view, D1Session gun, Action<Segment, Vector3, Vector3, Vector3> onPunch)
        {
            if (!view) throw new ArgumentNullException(nameof(view));
            if (!gun) throw new ArgumentNullException(nameof(gun));
            if (onPunch == null) throw new ArgumentNullException(nameof(onPunch));

            ResetDuo();
            if (this.view != view) ReleaseGloves();
            this.view = view;
            this.gun = gun;
            this.onPunch = onPunch;
        }

        // The coordinator calls this after installing the view, including frames with blocked input.
        public void Tick(bool canAct)
        {
            if (!isActiveAndEnabled || !view || !gun)
            {
                ResetDuo();
                return;
            }

            bool ready = canAct && view.isActiveAndEnabled && Time.timeScale > 0f;
            TickPunch(ready, ready && PunchPressed(), Time.deltaTime);
            if (gun) gun.TickAfterView(ready && !punch.Active);
        }

        void TickPunch(bool canAct, bool pressed, float dt)
        {
            bool wasActive = punch.Active;
            bool sweep = punch.Advance(canAct, pressed, gun.IsReloading, dt, out float from, out float to);
            Transform eyes = view.transform;
            if (!wasActive && punch.Active)
            {
                strikeOrigin = eyes.TransformPoint(LeftRest);
                if (!gloves) CreateGloves();
            }

            if (gloves)
            {
                leftGlove.localPosition = Vector3.Lerp(LeftRest, LeftExtended, punch.Extension);
                gloves.gameObject.SetActive(punch.Active);
            }

            if (sweep)
            {
                // Both endpoints use this frame's camera pose. Turning or walking does not add reach.
                Vector3 start = eyes.TransformPoint(Vector3.Lerp(LeftRest, LeftExtended, from));
                Vector3 end = eyes.TransformPoint(Vector3.Lerp(LeftRest, LeftExtended, to));
                ResolveContact(eyes.position, start, end);
            }
        }

        static bool PunchPressed()
        {
#if ENABLE_INPUT_SYSTEM
            return Keyboard.current?.fKey.wasPressedThisFrame == true;
#else
            return Input.GetKeyDown(KeyCode.F);
#endif
        }

        public void ResetDuo()
        {
            punch.Reset();
            strikeOrigin = default;
            if (gloves) gloves.gameObject.SetActive(false);
        }

        void OnDisable() => ResetDuo();

        void OnDestroy() => ReleaseGloves();

        void CreateGloves()
        {
            ReleaseGloves();
            black = Bench.Paint(Color.black);
            blue = Bench.Paint(new Color(.065f, .18f, .32f));
            white = Bench.Paint(Color.white);
            gloves = new GameObject("Два бойца · перчатки").transform;
            gloves.SetParent(view.transform, false);
            leftGlove = CreateGlove(1f, LeftRest);
            CreateGlove(-1f, RightRest);
        }

        // Same pads as Bench.Hand, sourced from StandingDuel #221.
        Transform CreateGlove(float sign, Vector3 rest)
        {
            var hand = new GameObject("Перчатка").transform;
            hand.SetParent(gloves, false);
            hand.localPosition = rest;

            void Pad(float x, float z, float width, float height, float depth, Material paint)
            {
                var pad = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                pad.GetComponent<Collider>().enabled = false;
                pad.GetComponent<Renderer>().sharedMaterial = paint;
                pad.transform.SetParent(hand, false);
                pad.transform.localScale = new Vector3(width, height, depth);
                pad.transform.localPosition = new Vector3(x, 0f, z);
            }

            Pad(0f, -.032f, .151f, .136f, .166f, black);
            Pad(0f, .007f, .17f, .155f, .156f, blue);
            Pad(sign * .065f, -.036f, .068f, .094f, .115f, blue);
            Pad(0f, -.118f, .138f, .13f, .109f, blue);
            Pad(0f, -.125f, .141f, .132f, .046f, white);
            return hand;
        }

        void ReleaseGloves()
        {
            if (gloves)
            {
                gloves.gameObject.SetActive(false);
                Release(gloves.gameObject);
            }
            Release(black);
            Release(blue);
            Release(white);
            gloves = leftGlove = null;
            black = blue = white = null;
        }

        static void Release(UnityEngine.Object item)
        {
            if (!item) return;
            if (Application.isPlaying) Destroy(item);
            else DestroyImmediate(item);
        }
    }
}
