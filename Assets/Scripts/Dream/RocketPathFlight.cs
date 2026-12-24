using System;
using System.Collections;
using UnityEngine;

/// <summary>
/// Flies a rocket along a hand-placed path instead of by physics: a smooth curve through the
/// waypoints (children of Path, in order), at an unhurried, slightly uneven pace, nose along
/// its direction of travel. Made for the dream, where the rocket loops about lazily.
/// The waypoints can be dragged around in the Scene view; the path is drawn as a gizmo.
/// </summary>
public class RocketPathFlight : MonoBehaviour
{
    [Tooltip("Parent of the waypoints. The rocket visits its children in order.")]
    public Transform path;
    [Tooltip("Average speed along the path, in units per second.")]
    public float speed = 6f;
    [Tooltip("How much the pace wanders (0 = steady).")]
    [Range(0f, 0.9f)] public float paceWander = 0.45f;
    [Tooltip("The rocket grows by this factor over the flight, so it stays readable as it heads off into the distance.")]
    public float endScale = 1f;
    public ParticleSystem trail;

    [Header("Tumbling away afterwards")]
    public float tumbleGravity = 6f;
    public float tumbleSpin = 300f;
    [Tooltip("Height of the ground where nothing solid is found beneath it.")]
    public float groundY = -4.85f;
    [Tooltip("How far above the ground its centre comes to rest, lying on its side.")]
    public float restHeight = 0.15f;

    public bool Arrived { get; private set; }
    /// <summary>True once it has fallen back to earth and come to rest.</summary>
    public bool Landed { get; private set; }

    Vector3 velocity;
    Vector3 spinAxis;
    bool tumbling;

    public IEnumerator Fly()
    {
        int count = path.childCount;
        Vector3 startScale = transform.localScale;
        if (trail != null) trail.Play();

        float length = 0f;
        Vector3 previous = Point(0f, count);
        for (int i = 1; i <= count * 12; i++)
        {
            Vector3 next = Point(i / (count * 12f) * (count - 1), count);
            length += Vector3.Distance(previous, next);
            previous = next;
        }

        float travelled = 0f;
        float seed = UnityEngine.Random.value * 100f;
        while (travelled < length)
        {
            float pace = 1f + (Mathf.PerlinNoise(seed, Time.time * 0.5f) - 0.5f) * 2f * paceWander;
            // Ease away from the roof rather than leaping off it.
            float ease = Mathf.Clamp01(travelled / 3f + 0.15f);
            travelled += speed * pace * ease * Time.deltaTime;
            float f = Mathf.Clamp01(travelled / length);
            float t = f * (count - 1);
            Vector3 position = Point(t, count);
            Vector3 ahead = Point(Mathf.Min(t + 0.02f, count - 1), count);
            Vector3 direction = ahead - position;
            if (direction.sqrMagnitude > 1e-8f)
            {
                velocity = direction.normalized * speed;
                transform.rotation = Quaternion.FromToRotation(Vector3.up, direction.normalized);
            }
            transform.position = position;
            transform.localScale = startScale * Mathf.Lerp(1f, endScale, f);
            yield return null;
        }
        Arrived = true;
    }

    /// <summary>Knocked back the way it came, end over end, and left to fall.</summary>
    public void Tumble(Vector3 bounceVelocity)
    {
        if (trail != null) trail.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        velocity = bounceVelocity;
        spinAxis = UnityEngine.Random.onUnitSphere;
        tumbling = true;
    }

    void Update()
    {
        if (!tumbling) return;
        velocity += Vector3.down * tumbleGravity * Time.deltaTime;
        transform.position += velocity * Time.deltaTime;
        transform.Rotate(spinAxis, tumbleSpin * Time.deltaTime, Space.World);

        // Back to earth: one dull bounce, then it lies where it fell.
        Vector3 position = transform.position;
        float ground = Physics.Raycast(position + Vector3.up * 3f, Vector3.down, out RaycastHit hit, 80f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
            ? hit.point.y : groundY;
        if (position.y > ground + restHeight) return;
        position.y = ground + restHeight;
        transform.position = position;
        if (velocity.y < -2.5f)
        {
            velocity = new Vector3(velocity.x * 0.35f, -velocity.y * 0.22f, velocity.z * 0.35f);
            tumbleSpin *= 0.4f;
            return;
        }
        tumbling = false;
        Landed = true;
        transform.rotation = Quaternion.Euler(0f, transform.eulerAngles.y, 90f);
    }

    // Catmull-Rom through the waypoints; t runs 0 .. count-1.
    Vector3 Point(float t, int count)
    {
        int i = Mathf.Min(Mathf.FloorToInt(t), count - 2);
        float u = t - i;
        Vector3 p0 = path.GetChild(Mathf.Max(i - 1, 0)).position;
        Vector3 p1 = path.GetChild(i).position;
        Vector3 p2 = path.GetChild(i + 1).position;
        Vector3 p3 = path.GetChild(Mathf.Min(i + 2, count - 1)).position;
        return 0.5f * ((2f * p1) + (-p0 + p2) * u + (2f * p0 - 5f * p1 + 4f * p2 - p3) * u * u + (-p0 + 3f * p1 - 3f * p2 + p3) * u * u * u);
    }

    void OnDrawGizmos()
    {
        if (path == null || path.childCount < 2) return;
        int count = path.childCount;
        Gizmos.color = new Color(1f, 0.5f, 0.9f);
        Vector3 previous = Point(0f, count);
        for (int i = 1; i <= count * 12; i++)
        {
            Vector3 next = Point(i / (count * 12f) * (count - 1), count);
            Gizmos.DrawLine(previous, next);
            previous = next;
        }
        for (int i = 0; i < count; i++) Gizmos.DrawWireSphere(path.GetChild(i).position, 0.25f);
    }
}
