using UnityEngine;

namespace Arcana.Brewing
{
    public sealed class CauldronLiquid : MonoBehaviour
    {
        [SerializeField] private MeshRenderer surface;
        [SerializeField] private ParticleSystem bubbles;
        [SerializeField] private ParticleSystem steam;
        [Tooltip("Vertical offset from the fitted waterline, in metres.")]
        [SerializeField, Range(-0.08f, 0.08f)] private float heightOffset;
        [SerializeField, Range(0, 2)] private float flow = 1f;
        [SerializeField, Min(0.01f)] private float usableRadius = 1.24f;
        [SerializeField, Min(0.01f)] private float usableDepth = 2.20f;

        private MaterialPropertyBlock properties;
        private float motion;
        private float phase;
        public float SurfaceY => surface.transform.position.y;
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

        public void Hide()
        {
            bubbles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            steam.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            surface.gameObject.SetActive(false);
            phase = motion = 0f;
        }
    }
}
