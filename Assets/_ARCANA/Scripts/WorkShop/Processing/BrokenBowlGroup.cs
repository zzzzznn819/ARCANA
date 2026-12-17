using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;

[DisallowMultipleComponent]
public sealed class BrokenBowlGroup : MonoBehaviour
{
    // The profile follows the existing bowl from the outer foot to the inner wall.
    private static readonly Vector2[] Profile =
    {
        new Vector2(.043f, .009f), new Vector2(.056f, .017f), new Vector2(.078f, .040f),
        new Vector2(.090f, .056f), new Vector2(.096f, .065f),
        new Vector2(.090f, .066f), new Vector2(.084f, .054f), new Vector2(.072f, .039f),
        new Vector2(.051f, .022f), new Vector2(.038f, .016f)
    };

    private sealed class Fragment
    {
        public Transform Transform;
        public Mesh Mesh;
        public Vector3[] Vertices;
        public Pose Impact;
        public Pose Landing;
        public Vector3 FloorPoint;
        public float Hop;
    }

    private readonly List<Fragment> fragments = new List<Fragment>();
    private XRInteractionManager interactionManager;
    private InteractionLayerMask interactionLayers;
    private XRBaseInteractable.MovementType movementType;
    private Vector3 floorNormal;
    private float duration;
    private float revealedAt = -1f;
    private bool settled;

    public bool IsSettled => settled;
    public int FragmentCount => fragments.Count;

    public void Initialize(XRGrabInteractable original, Material[] materials, Collider floor, Vector3 normal,
        int count, float scatter, float seconds, AudioClip sound, float volume)
    {
        interactionManager = original.interactionManager;
        interactionLayers = original.interactionLayers;
        movementType = original.movementType;
        floorNormal = normal;
        duration = Mathf.Max(.1f, seconds);
        Transform bowl = original.transform;
        float angle = 0f;
        for (int i = 0; i < count; i++)
        {
            float end = i == count - 1 ? 2f * Mathf.PI :
                (i + 1f + .27f * Mathf.Sin((i + 1) * 4.6f)) * (2f * Mathf.PI / count);
            float radialAngle = (angle + end) * .5f;
            Mesh mesh = BuildShard(angle, end, i, bowl.lossyScale, out var pivot);
            angle = end;

            var child = new GameObject($"Ceramic Shard {i + 1}");
            child.layer = gameObject.layer;
            child.transform.SetParent(transform, false);
            child.AddComponent<MeshFilter>().sharedMesh = mesh;
            child.AddComponent<MeshRenderer>().sharedMaterials = materials;
            child.SetActive(false);

            Vector3 direction = bowl.rotation * new Vector3(Mathf.Cos(radialAngle), 0f, Mathf.Sin(radialAngle));
            direction = Vector3.ProjectOnPlane(direction, Vector3.up).normalized;
            if (direction.sqrMagnitude < .001f)
                direction = new Vector3(Mathf.Cos(radialAngle), 0f, Mathf.Sin(radialAngle));
            Vector3 floorPoint = BowlBreakage.FindFloorPoint(floor,
                transform.position + direction * scatter * (.61f + .32f * Mathf.Sin(i * 3.7f + .8f)), transform.position);
            var fragment = new Fragment
            {
                Transform = child.transform,
                Mesh = mesh,
                Vertices = mesh.vertices,
                Impact = new Pose(bowl.position + bowl.rotation * pivot, bowl.rotation),
                Landing = new Pose(floorPoint, Quaternion.Euler(80f + 30f * Mathf.Sin(i * 2.7f),
                    radialAngle * Mathf.Rad2Deg + i * 31f, 17f * Mathf.Cos(i * 2.3f))),
                FloorPoint = floorPoint,
                Hop = (.026f + .016f * Mathf.Abs(Mathf.Sin(i * 1.9f))) * Mathf.Abs(bowl.lossyScale.x)
            };
            fragment.Landing.position = SeatOnFloor(fragment, fragment.Landing.position, fragment.Landing.rotation);
            child.transform.SetPositionAndRotation(fragment.Impact.position, fragment.Impact.rotation);
            fragments.Add(fragment);
        }

        if (sound != null && volume > 0f)
        {
            var speaker = gameObject.AddComponent<AudioSource>();
            speaker.playOnAwake = false;
            speaker.spatialBlend = 1f;
            speaker.minDistance = 1f;
            speaker.maxDistance = 7f;
            speaker.dopplerLevel = 0f;
            speaker.PlayOneShot(sound, volume);
        }
    }

    public void Reveal()
    {
        revealedAt = Time.time;
        foreach (Fragment fragment in fragments)
            fragment.Transform.gameObject.SetActive(true);
    }

    private void Update()
    {
        if (revealedAt < 0f || settled)
            return;

        float time = Mathf.Clamp01((Time.time - revealedAt) / duration);
        float progress = 1f - Mathf.Pow(1f - time, 3f);
        foreach (Fragment fragment in fragments)
        {
            Vector3 position = Vector3.Lerp(fragment.Impact.position, fragment.Landing.position, progress);
            position += floorNormal * (Mathf.Sin(time * Mathf.PI) * fragment.Hop);
            Quaternion rotation = Quaternion.Slerp(fragment.Impact.rotation, fragment.Landing.rotation, progress);
            fragment.Transform.SetPositionAndRotation(SeatOnFloor(fragment, position, rotation), rotation);
        }
        if (time >= 1f)
            Settle();
    }

    private Vector3 SeatOnFloor(Fragment fragment, Vector3 position, Quaternion rotation)
    {
        float lowest = float.PositiveInfinity;
        foreach (Vector3 vertex in fragment.Vertices)
            lowest = Mathf.Min(lowest, Vector3.Dot(position + rotation * vertex - fragment.FloorPoint, floorNormal));
        return position + floorNormal * Mathf.Max(0f, .003f - lowest);
    }

    private void Settle()
    {
        settled = true;
        var body = gameObject.AddComponent<Rigidbody>();
        body.mass = .22f;
        body.interpolation = RigidbodyInterpolation.Interpolate;
        body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        body.constraints = RigidbodyConstraints.FreezeAll;
        foreach (Fragment fragment in fragments)
        {
            var collider = fragment.Transform.gameObject.AddComponent<MeshCollider>();
            collider.convex = true;
            collider.sharedMesh = fragment.Mesh;
        }

        var grab = gameObject.AddComponent<XRGrabInteractable>();
        grab.interactionManager = interactionManager;
        grab.interactionLayers = interactionLayers;
        grab.movementType = movementType;
        grab.useDynamicAttach = true;
        grab.selectEntered.AddListener(_ => body.constraints = RigidbodyConstraints.None);
    }

    private void OnDestroy()
    {
        foreach (Fragment fragment in fragments)
            Destroy(fragment.Mesh);
    }

    private static Mesh BuildShard(float start, float end, int shard, Vector3 scale, out Vector3 pivot)
    {
        const int subdivisions = 4;
        int rows = Profile.Length;
        var vertices = new Vector3[rows * (subdivisions + 1)];
        pivot = Vector3.zero;
        for (int step = 0; step <= subdivisions; step++)
        for (int row = 0; row < rows; row++)
        {
            int level = Mathf.Min(row, rows - row - 1);
            float left = start + .042f * Mathf.Sin(level * 3.5f + shard * 1.9f);
            float right = end + .042f * Mathf.Sin(level * 3.5f + (shard + 1) * 1.9f);
            float angle = Mathf.Lerp(left, right, step / (float)subdivisions);
            Vector2 point = Profile[row];
            float foot = (row == 0 || row == rows - 1) ? .009f * Mathf.Cos(angle * 3f) : 0f;
            Vector3 vertex = Vector3.Scale(new Vector3((point.x + foot) * Mathf.Cos(angle),
                point.y, (point.x + foot) * Mathf.Sin(angle)), scale);
            vertices[step * rows + row] = vertex;
            pivot += vertex;
        }
        pivot /= vertices.Length;
        for (int i = 0; i < vertices.Length; i++)
            vertices[i] -= pivot;

        var glaze = new List<int>();
        var footBand = new List<int>();
        var rimBand = new List<int>();
        for (int step = 0; step < subdivisions; step++)
        for (int row = 0; row < rows; row++)
        {
            int next = (row + 1) % rows;
            int a = step * rows + row;
            int b = (step + 1) * rows + row;
            AddQuad(row == 0 ? footBand : row == 3 ? rimBand : glaze, a, step * rows + next,
                (step + 1) * rows + next, b);
        }
        for (int level = 0; level < rows / 2 - 1; level++)
        {
            int inner = rows - 1 - level;
            AddQuad(glaze, level, inner, inner - 1, level + 1);
            int far = subdivisions * rows;
            AddQuad(glaze, far + level + 1, far + inner - 1, far + inner, far + level);
        }

        var mesh = new Mesh { name = "Ceramic wall fragment", vertices = vertices, subMeshCount = 3 };
        mesh.SetTriangles(glaze, 0);
        mesh.SetTriangles(footBand, 1);
        mesh.SetTriangles(rimBand, 2);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    private static void AddQuad(List<int> triangles, int a, int b, int c, int d)
    {
        triangles.Add(a);
        triangles.Add(b);
        triangles.Add(c);
        triangles.Add(a);
        triangles.Add(c);
        triangles.Add(d);
    }
}
