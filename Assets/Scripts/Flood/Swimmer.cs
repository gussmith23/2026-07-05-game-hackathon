using UnityEngine;

/// <summary>
/// Something swimming in the flood: travels along X, bobs, wags, and turns up again at the other
/// end. It keeps under the surface as the water drains, and is gone once there is no room left.
/// </summary>
public class Swimmer : MonoBehaviour
{
    public FloodWater water;
    [Tooltip("Metres a second along X. Negative swims left. The model's nose points along +X.")]
    public float speed = 0.5f;
    public float minX = -30f;
    public float maxX = 20f;
    [Tooltip("Off = it passes once and is gone.")]
    public bool comesBack = true;
    [Tooltip("On = it turns round at each end. Off = it turns up again at the other end (keep the ends out of sight).")]
    public bool turnsBack;
    [Tooltip("Which way it goes when the water drains: -1 left, 1 right, 0 the way it is heading.")]
    public int exitDirection;
    public float bob = 0.08f;
    public float bobsPerSecond = 0.3f;
    [Tooltip("Side-to-side wag, in degrees.")]
    public float wag = 9f;
    public float wagsPerSecond = 1.6f;
    [Tooltip("How far under the surface it stays.")]
    public float clearance = 0.25f;

    float homeY;
    float phase;
    float hurry = 1f;
    float facing;

    void Awake()
    {
        homeY = transform.position.y;
        phase = Mathf.Abs(transform.position.x * 1.7f + transform.position.z * 3.1f);
        facing = speed >= 0f ? 0f : 180f;
    }

    /// <summary>The water is going: swim off faster and do not come back.</summary>
    public void Leave()
    {
        hurry = 2.5f;
        comesBack = false;
        if (exitDirection != 0) speed = Mathf.Abs(speed) * exitDirection;
    }

    void Update()
    {
        Vector3 p = transform.position;
        p.x += speed * hurry * Time.deltaTime;
        if (p.x > maxX || p.x < minX)
        {
            if (!comesBack) { gameObject.SetActive(false); return; }
            if (turnsBack) { speed = -speed; p.x = Mathf.Clamp(p.x, minX, maxX); }
            else p.x = p.x > maxX ? minX : maxX;
        }

        float t = Time.time + phase;
        float y = homeY + Mathf.Sin(t * bobsPerSecond * Mathf.PI * 2f) * bob;
        if (water != null)
        {
            float ceiling = water.level - clearance;
            if (ceiling < water.groundY + 0.12f) { gameObject.SetActive(false); return; }
            y = Mathf.Min(y, ceiling);
        }
        p.y = y;

        // Swing round rather than flip when it turns.
        facing = Mathf.MoveTowards(facing, speed >= 0f ? 0f : 180f, 240f * Time.deltaTime);
        transform.SetPositionAndRotation(p, Quaternion.Euler(0f, facing + Mathf.Sin(t * wagsPerSecond * hurry * Mathf.PI * 2f) * wag, 0f));
    }
}
