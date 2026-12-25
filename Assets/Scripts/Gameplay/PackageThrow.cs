using UnityEngine;

// Physics-based toss off the truck bed: random launch angle/power/spin, arcs and
// tumbles under real 3D gravity, lands and settles on the terrain naturally. This is a
// separate 3D Rigidbody/Collider from the existing 2D trigger collider (PackagePickup),
// which keeps working for player pickup regardless of this rigidbody's simulation.
[RequireComponent(typeof(Rigidbody))]
public class PackageThrow : MonoBehaviour
{
    public float minThrowAngle = 25f;
    public float maxThrowAngle = 55f;
    public float minThrowSpeed = 4f;
    public float maxThrowSpeed = 7f;
    public float minSpin = 180f;
    public float maxSpin = 540f;

    Rigidbody rb;

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        rb.isKinematic = true;
    }

    public float approxFlightTime = 1.1f;

    // landZ: the depth the package should come down at (the thrower may stand nearer the camera).
    public void Throw(Vector3 fromPosition, float landZ)
    {
        transform.position = fromPosition;
        transform.rotation = Quaternion.identity;
        rb.isKinematic = false;
        rb.linearVelocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;

        float direction = Random.value < 0.5f ? 1f : -1f;
        float angle = Random.Range(minThrowAngle, maxThrowAngle) * Mathf.Deg2Rad;
        float speed = Random.Range(minThrowSpeed, maxThrowSpeed);
        Vector3 velocity = new Vector3(Mathf.Cos(angle) * direction, Mathf.Sin(angle), 0f) * speed;
        velocity.z = (landZ - fromPosition.z) / approxFlightTime;
        rb.linearVelocity = velocity;

        rb.angularVelocity = Random.insideUnitSphere * Random.Range(minSpin, maxSpin) * Mathf.Deg2Rad;
    }

    // The same silly tumbling toss, but aimed: it comes down on the target after flightTime
    // seconds however it spins (a longer flight is a higher lob).
    public void ThrowTo(Vector3 fromPosition, Vector3 target, float flightTime)
    {
        transform.position = fromPosition;
        transform.rotation = Random.rotation;
        rb.isKinematic = false;
        rb.linearVelocity = (target - fromPosition) / flightTime - 0.5f * flightTime * Physics.gravity;
        rb.angularVelocity = Random.insideUnitSphere * Random.Range(minSpin, maxSpin) * Mathf.Deg2Rad;
    }

    // Stop it dead where it lies (or put it somewhere and stop it there).
    public void Settle(Vector3? at = null)
    {
        if (at.HasValue) transform.SetPositionAndRotation(at.Value, Quaternion.identity);
        if (!rb.isKinematic)
        {
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
        }
        rb.isKinematic = true;
    }
}
