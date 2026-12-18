using UnityEngine;

namespace Kvartal.DemoPistol
{
    // Presentation only; no input, extra camera, colliders or gameplay queries.
    public sealed class D1View : MonoBehaviour
    {
        public GameObject artPrefab;
        public GameObject hands, pistol;
        public Transform slide;
        public Transform magazine;
        public Transform flash;
        public Transform fleck;
        public AnimationClip idleClip, flashClip, reloadClip;

        Camera boundCamera;
        D1View art;
        Vector3 slideRest, magazineRest, fleckRest;
        float aim, clock, pulse;
        bool warned;

        public bool HasArt => art != null;
        internal GameObject HandsArt => art != null ? art.hands : null;
        internal GameObject PistolArt => art != null ? art.pistol : null;
        internal bool FlashVisible => art != null && art.flash != null && art.flash.gameObject.activeInHierarchy;
        internal bool FleckVisible => art != null && art.fleck != null && art.fleck.gameObject.activeInHierarchy;
        internal float SlideTravel => art != null && art.slide != null ? Vector3.Distance(art.slide.localPosition, slideRest) : 0f;
        internal float MagazineTravel => art != null && art.magazine != null ? Vector3.Distance(art.magazine.localPosition, magazineRest) : 0f;
        // A wiring check, not a substitute for reviewing rendered frames.
        public bool HasVisibleArt => HasArt && art.gameObject.activeInHierarchy
            && VisibleRenderer(art.hands) && VisibleRenderer(art.pistol);

        static bool VisibleRenderer(GameObject model)
        {
            if (model == null) return false;
            foreach (var renderer in model.GetComponentsInChildren<Renderer>(false))
                if (renderer.enabled && renderer.gameObject.activeInHierarchy) return true;
            return false;
        }

        public void Bind(Camera camera)
        {
            if (boundCamera == camera && HasArt) return;
            if (art != null) { art.gameObject.SetActive(false); Destroy(art.gameObject); }
            boundCamera = camera;
            art = null;
            if (camera == null) return;
            var prefab = artPrefab != null ? artPrefab : Resources.Load<GameObject>("D1ViewArt");
            if (prefab == null || !prefab.TryGetComponent<D1View>(out _))
            {
                if (!warned) Debug.LogWarning("D1 view art is missing; prepare it via Kvartal/Проверки/D1: подготовить модели.", this);
                warned = true;
                return;
            }
            art = Instantiate(prefab, camera.transform, false).GetComponent<D1View>();
            if (art.slide != null) slideRest = art.slide.localPosition;
            if (art.magazine != null) magazineRest = art.magazine.localPosition;
            if (art.fleck != null) fleckRest = art.fleck.localPosition;
            art.gameObject.SetActive(false);
            aim = clock = pulse = 0f;
        }

        public void Present(bool visible, bool aiming, float reload01, float deltaTime)
        {
            if (art == null) return;
            if (!visible)
            {
                art.gameObject.SetActive(false);
                aim = clock = pulse = 0f;
                return;
            }
            art.gameObject.SetActive(true);
            float dt = Mathf.Max(0f, deltaTime);
            clock += dt;
            aim = Mathf.MoveTowards(aim, aiming && reload01 < 0f ? 1f : 0f, dt * 7f);
            float blend = Mathf.SmoothStep(0f, 1f, aim);
            float flashAge = 0.22f - pulse;
            float kick = pulse > 0f ? Mathf.Exp(-21f * Mathf.Max(0f, flashAge)) : 0f;
            float reload = reload01 < 0f ? 0f : Mathf.Sin(Mathf.Clamp01(reload01) * Mathf.PI);
            art.transform.localPosition = Vector3.Lerp(new Vector3(0.03f, -0.07f, 0.42f),
                new Vector3(0f, -0.03f, 0.40f), blend) + new Vector3(0f, -0.04f * reload, -0.025f * kick);
            art.transform.localRotation = Quaternion.Euler(-4f * kick + 12f * reload, 0f, -10f * reload);

            if (art.hands != null)
            {
                if (reload01 >= 0f && art.reloadClip != null)
                    art.reloadClip.SampleAnimation(art.hands, Mathf.Clamp01(reload01) * art.reloadClip.length);
                else if (pulse > 0f && art.flashClip != null)
                    art.flashClip.SampleAnimation(art.hands, Mathf.Clamp01(flashAge / 0.22f) * art.flashClip.length);
                else if (art.idleClip != null && art.idleClip.length > 0f)
                    art.idleClip.SampleAnimation(art.hands, clock % art.idleClip.length);
            }

            // Authored local motion on dedicated pivots; not used by the simulation.
            if (art.slide != null) art.slide.localPosition = slideRest + Vector3.back * (0.018f * kick);
            if (art.magazine != null) art.magazine.localPosition = magazineRest + Vector3.down * (0.1f * reload);
            if (art.flash != null) art.flash.gameObject.SetActive(pulse > 0.18f);
            if (art.fleck != null)
            {
                art.fleck.gameObject.SetActive(pulse > 0f);
                art.fleck.localPosition = fleckRest + new Vector3(flashAge, 0.5f * flashAge - 5f * flashAge * flashAge, 0f);
                art.fleck.localRotation = Quaternion.Euler(0f, flashAge * 2200f, flashAge * 1500f);
            }
            pulse = Mathf.Max(0f, pulse - dt);
        }

        public void Flash() => pulse = 0.22f;

        void OnDisable()
        {
            if (art != null) art.gameObject.SetActive(false);
            pulse = 0f;
        }

        void OnDestroy()
        {
            if (art != null) Destroy(art.gameObject);
        }
    }
}
