using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Transformers;

namespace Arcana.Brewing
{
    // XRI's instantaneous grab bypasses rigidbody contacts. Constrain its target
    // in both update passes, keeping the original dynamic grip and ray controls.
    public sealed class SpoonGrabTransformer : XRGeneralGrabTransformer
    {
        // Dimensions measured relative to the ProcessingTest liquid anchor.
        // BrewingTest uses the same meshes at a different uniform scale.
        private const float Inner = .665f, Outer = 1.06f, Rim = .108f, Floor = -1.115f;
        private const float Step = .05f;
        private Transform water;
        private Transform tap;
        private Vector3 tapBase, tapRight, tapForward;
        private float scale;

        // Overlapping spheres along the wooden spoon's local Y axis, from the
        // wide bowl to the knob. Each pair gives the centre height and radius.
        private static readonly Vector2[] Profile =
        {
            new(-.435f,.338f), new(-.248f,.38f), new(-.045f,.34f), new(.114f,.245f),
            new(.245f,.155f), new(.38f,.13f), new(.52f,.13f), new(.66f,.13f),
            new(.80f,.13f), new(.94f,.13f), new(1.08f,.15f), new(1.22f,.17f),
            new(1.36f,.17f), new(1.465f,.17f)
        };

        public void Fit(Transform liquidAnchor, Transform bowl, BrewTap faucet)
        {
            water = liquidAnchor;
            scale = Mathf.Abs(water.lossyScale.x) / .5244f;
            tap = faucet != null ? faucet.transform : null;

            // The authored tip extended below the curved base even before grabbing.
            var body = GetComponent<Rigidbody>();
            var lean = Vector3.ProjectOnPlane(transform.up, Vector3.up).normalized;
            // Keep the grip low and to one side so it does not obscure the instructions.
            Quaternion adjust = Quaternion.AngleAxis(-26f, Vector3.up) *
                Quaternion.AngleAxis(6f, Vector3.Cross(Vector3.up, lean));
            Vector3 restingBowl = water.position - scale * (.60f * Vector3.up + .105f * (adjust * lean));
            body.position = restingBowl - adjust * (bowl.position - transform.position);
            body.rotation = adjust * transform.rotation;
            transform.SetPositionAndRotation(body.position, body.rotation);
        }

        public override void Process(XRGrabInteractable grab, XRInteractionUpdateOrder.UpdatePhase phase,
            ref Pose targetPose, ref Vector3 localScale)
        {
            base.Process(grab, phase, ref targetPose, ref localScale);
            if (water == null || !grab.isSelected) return;
            Vector3 origin = water.position;
            if (tap != null)
            {
                tapBase = (tap.position - origin) / scale;
                tapRight = tap.right;
                tapForward = tap.forward;
            }
            Vector3 position = (transform.position - origin) / scale;
            Quaternion rotation = transform.rotation;
            Vector3 travel = (targetPose.position - origin) / scale - position;
            float arc = Quaternion.Angle(rotation, targetPose.rotation) * Mathf.Deg2Rad * 1.65f;
            int steps = Mathf.Max(1, Mathf.CeilToInt((travel.magnitude + arc) / Step));
            Vector3 delta = travel / steps;
            Quaternion start = rotation;

            // Sweep rotation as well as translation. Bound the work for tracking
            // discontinuities without ever increasing the distance per step.
            for (int i = 1; i <= Mathf.Min(steps, 96); i++)
            {
                Quaternion next = Quaternion.Slerp(start, targetPose.rotation, (float)i / steps);
                Vector3 candidate = position + delta;
                if (!Resolve(ref candidate, next)) break;
                position = candidate;
                rotation = next;
            }
            targetPose = new Pose(origin + position * scale, rotation);
        }

        private bool Resolve(ref Vector3 position, Quaternion rotation)
        {
            var axis = rotation * Vector3.up;
            var offset = rotation * new Vector3(0, 0, -.025f);
            for (int pass = 0; pass < 5; pass++)
            {
                bool clear = true;
                foreach (var sample in Profile)
                {
                    var point = position + offset + axis * sample.x;
                    Vector3 push = Contact(point, sample.y);
                    if (push.sqrMagnitude < 1e-10f) continue;
                    position += push;
                    clear = false;
                }
                if (clear) return true;
            }
            // Opposing contacts can wedge the spoon. Keep the last safe pose.
            return false;
        }

        private static bool Separate(Vector3 d, float radius, out Vector3 push)
        {
            push = Vector3.zero;
            if (d.sqrMagnitude >= radius * radius) return false;
            push = d.normalized * radius - d;
            return true;
        }

        private Vector3 Contact(Vector3 point, float radius)
        {
            if (tap != null && point.y > -radius)
            {
                // Stem, valve and curved outlet of the brass tap.
                Vector3 p = point - tapBase;
                Vector3 d = p - Vector3.up * Mathf.Clamp(p.y, 0, .46f);
                if (Separate(d, radius + .09f, out var push)) return push;
                d = p - .247f * Vector3.up + .131f * tapForward;
                if (Separate(d, radius + .13f, out push)) return push;
                d = p - tapRight * Mathf.Clamp(Vector3.Dot(tapRight, p), 0, .27f) - .435f * Vector3.up;
                if (Separate(d, radius + .125f, out push)) return push;
            }

            if (point.y >= Rim + radius) return Vector3.zero;
            Vector3 radial = new Vector3(point.x, 0, point.z);
            float distance = radial.magnitude;
            if (distance < Inner && point.y < Floor + radius)
                return Vector3.up * (Floor + radius - point.y);

            // Nearest point on the annular wall in radial/height coordinates.
            // Above the lip, the spoon is free to slide out or be reinserted.
            float side = distance - Mathf.Clamp(distance, Inner, Outer);
            float above = Mathf.Max(0, point.y - Rim);
            float gap = Mathf.Sqrt(side * side + above * above);
            if (gap >= radius) return Vector3.zero;
            Vector3 normal = radial * (side / Mathf.Max(distance, .0001f)) + Vector3.up * above;
            return normal * ((radius - gap) / Mathf.Max(gap, .0001f));
        }
    }
}
