using System.Collections;
using UnityEngine;

/// <summary>
/// Raycast spring-damper suspension for the truck. Each wheel casts down onto the road's
/// collision mesh and pushes the body up with a spring, which is what makes the truck bounce
/// over the bumps. During the drive the Rigidbody is frozen in X/Z (the treadmill world moves
/// instead); once the world has stopped, DriveToX() moves the truck along the road for real.
///
/// The truck is authored at real-world size and then scaled down into the scene. All lengths
/// and gravity here are multiplied by that scale, so it bounces like a full-size truck no
/// matter how small it is drawn (the Rigidbody's own Use Gravity is off for that reason).
/// </summary>
[RequireComponent(typeof(Rigidbody))]
public class TruckSuspension : MonoBehaviour
{
    [System.Serializable]
    public class Wheel
    {
        [Tooltip("Where the suspension mounts to the body (child of the truck, above the wheel).")]
        public Transform mount;
        [Tooltip("The wheel pivot, moved to follow the ground and spun to match road speed.")]
        public Transform visual;
    }

    public Wheel[] wheels;
    public TreadmillWorld world;
    public LayerMask groundMask = ~0;
    public float wheelRadius = 0.44f;
    [Tooltip("Spring length at full droop, from the mount down to the wheel centre.")]
    public float suspensionLength = 0.55f;
    public float springStrength = 34000f;
    public float damperStrength = 2800f;

    [Tooltip("Loose things riding in the bed; they are carried along when the truck is turned round.")]
    public Rigidbody[] cargo;

    Rigidbody rb;
    float spinDegrees;
    bool driving;

    float Scale => transform.lossyScale.y;

    /// <summary>Speed over the ground along the truck's nose, in world units per second.</summary>
    public float GroundSpeed =>
        (world != null ? world.CurrentWorldSpeed : 0f) + Vector3.Dot(rb.linearVelocity, transform.forward);

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
    }

    void FixedUpdate()
    {
        // The road chunks are moved by transform in Update; make sure the rays see them.
        Physics.SyncTransforms();

        float scale = Scale;
        rb.AddForce(Physics.gravity * scale, ForceMode.Acceleration);

        foreach (var wheel in wheels)
        {
            Vector3 origin = wheel.mount.position;
            Vector3 down = -transform.up;
            float maxDistance = (suspensionLength + wheelRadius) * scale;
            float wheelDrop = suspensionLength * scale;

            if (Physics.Raycast(origin, down, out var hit, maxDistance, groundMask, QueryTriggerInteraction.Ignore))
            {
                // Work the spring out at full size, then scale the force back down.
                float compression = (maxDistance - hit.distance) / scale;
                float velocityAlongSpring = Vector3.Dot(rb.GetPointVelocity(origin), -down) / scale;
                float force = compression * springStrength - velocityAlongSpring * damperStrength;
                if (force > 0f) rb.AddForceAtPosition(-down * (force * scale), origin);
                wheelDrop = hit.distance - wheelRadius * scale;
            }

            if (wheel.visual != null)
                wheel.visual.position = origin + down * wheelDrop;
        }
    }

    void Update()
    {
        spinDegrees += GroundSpeed / (wheelRadius * Scale) * Mathf.Rad2Deg * Time.deltaTime;
        foreach (var wheel in wheels)
            if (wheel.visual != null) wheel.visual.localRotation = Quaternion.Euler(spinDegrees, 0f, 0f);
    }

    /// <summary>
    /// Drive along world X to targetX, easing in and out, with the suspension still live.
    /// </summary>
    public IEnumerator DriveToX(float targetX, float duration)
    {
        // One drive at a time: a second request waits for the first to finish.
        while (driving) yield return null;
        driving = true;
        rb.constraints &= ~RigidbodyConstraints.FreezePositionX;
        float startX = rb.position.x;
        float t = 0f;
        var wait = new WaitForFixedUpdate();
        while (t < duration)
        {
            t += Time.fixedDeltaTime;
            float f = Mathf.Clamp01(t / duration);
            f = f * f * (3f - 2f * f);
            float wantedX = Mathf.Lerp(startX, targetX, f);
            var v = rb.linearVelocity;
            v.x = (wantedX - rb.position.x) / Time.fixedDeltaTime;
            rb.linearVelocity = v;
            yield return wait;
        }
        var stopped = rb.linearVelocity;
        stopped.x = 0f;
        rb.linearVelocity = stopped;
        rb.constraints |= RigidbodyConstraints.FreezePositionX;
        driving = false;
    }

    /// <summary>Spin the truck round to face the other way along the road (do it off-screen).</summary>
    public void TurnAround()
    {
        var half = Quaternion.AngleAxis(180f, Vector3.up);
        Vector3 pivot = rb.position;
        foreach (var item in cargo)
        {
            if (item == null) continue;
            Vector3 position = pivot + half * (item.position - pivot);
            Quaternion itemRotation = half * item.rotation;
            item.position = position;
            item.rotation = itemRotation;
            item.transform.SetPositionAndRotation(position, itemRotation);
            item.linearVelocity = Vector3.zero;
            item.angularVelocity = Vector3.zero;
        }

        var rotation = rb.rotation * Quaternion.Euler(0f, 180f, 0f);
        rb.rotation = rotation;
        transform.rotation = rotation;
    }
}
