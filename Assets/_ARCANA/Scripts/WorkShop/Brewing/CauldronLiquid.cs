using UnityEngine;

namespace Arcana.Brewing
{
    public sealed class CauldronLiquid : MonoBehaviour
    {
        [SerializeField] private MeshRenderer surface;
        [SerializeField] private ParticleSystem bubbles;
        [SerializeField] private ParticleSystem steam;
        [SerializeField] private AudioSource drainSource;
        [Tooltip("Vertical offset from the fitted waterline, in metres.")]
        [SerializeField, Range(-0.08f, 0.08f)] private float heightOffset;
        [SerializeField, Range(0, 2)] private float flow = 1f;
        [SerializeField, Min(0.01f)] private float usableRadius = 1.24f;
        [SerializeField, Min(0.01f)] private float usableDepth = 2.20f;
        [SerializeField, Min(0.01f)] private float maxRise = .21f;

        private MaterialPropertyBlock properties;
        private Vector3 fullScale;
        private float drainVolume;
        private bool draining;
        private float startY;
        private float motion;
        private float phase;
        public float SurfaceY => surface.transform.position.y;
        public float Waterline => transform.position.y + heightOffset;
        public float Rise => Mathf.Min(maxRise, Depth * .45f);
        public float Depth => usableDepth + heightOffset;
        public bool IsVisible => surface.gameObject.activeSelf;

        public bool InFootprint(Vector3 point, float margin = 0f)
        {
            Vector3 offset = point - surface.transform.position;
            float radius = usableRadius + margin;
            return offset.x * offset.x + offset.z * offset.z <= radius * radius;
        }

        public bool Contains(Vector3 point) => InFootprint(point) &&
            point.y <= SurfaceY && point.y >= SurfaceY - Depth;

        public void Preview(Color color)
        {
            surface.gameObject.SetActive(true);
            Apply(color, false);
        }

        public void Fill(Color color, float level)
        {
            surface.gameObject.SetActive(true);
            Apply(color, true);
            surface.transform.position -= Vector3.up * (Rise * (1 - level));
        }

        public void Apply(Color color, bool stirring)
        {
            surface.transform.position = transform.position + Vector3.up * heightOffset;
            motion = Mathf.MoveTowards(motion, stirring ? 1 : 0, Time.deltaTime * 3f);
            phase += Time.deltaTime * (1f + motion * 2f) * flow;
            properties ??= new MaterialPropertyBlock();
            properties.SetColor("_Color", color);
            properties.SetFloat("_Phase", phase);
            properties.SetFloat("_Flow", flow * (0.32f + motion * 0.68f));
            surface.SetPropertyBlock(properties);
        }

        public void Boil()
        {
            bubbles.Play();
            steam.Play();
        }

        public void BeginEmptying()
        {
            StopBoiling();
            startY = SurfaceY;
            fullScale = surface.transform.localScale;
        }

        public void Empty(float t, bool purge)
        {
            phase += Time.deltaTime * flow * 2f;
            properties.SetFloat("_Phase", phase);
            properties.SetFloat("_Flow", flow * (1f - t));
            if (purge)
            {
                // Break the surface into shrinking patches under the smoke.
                properties.SetFloat("_Dissolve", Mathf.SmoothStep(0, 1, t / .65f));
            }
            else
            {
                float fall = Mathf.SmoothStep(0, 1, t);
                UpdateDrainSound(t, fall);
                var tr = surface.transform;
                var p = tr.position;
                p.y = Mathf.Lerp(startY, Waterline - Depth, fall);
                tr.position = p;
                float radius = (1f - .32f * fall * fall) *
                    (1f - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.73f, 1, t)));
                tr.localScale = fullScale * radius;
            }
            surface.SetPropertyBlock(properties);
        }

        private void UpdateDrainSound(float t, float fall)
        {
            if (drainSource == null || drainSource.clip == null) return;
            // Use the actual surface fall so lifting faster also shortens the fade.
            if (!draining)
            {
                drainVolume = drainSource.volume;
                drainSource.volume = 0f;
                drainSource.Play();
                draining = true;
            }
            float attack = Mathf.SmoothStep(0f, 1f, t / .08f);
            drainSource.volume = drainVolume * attack * (1f - fall * fall);
        }

        public void StopDrainSound()
        {
            if (!draining) return;
            draining = false;
            if (drainSource == null) return;
            drainSource.Stop();
            drainSource.volume = drainVolume;
        }

        private void StopBoiling()
        {
            bubbles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            steam.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        public void Hide()
        {
            StopDrainSound();
            StopBoiling();
            surface.gameObject.SetActive(false);
            if (fullScale != Vector3.zero) surface.transform.localScale = fullScale;
            properties?.SetFloat("_Dissolve", 0f);
            surface.transform.position = transform.position + Vector3.up * heightOffset;
            phase = motion = 0f;
        }
    }
}
