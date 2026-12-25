using System.Collections;
using UnityEngine;

/// <summary>
/// The mailman's skiff. Rides on the flood's surface, rocking a little, and is sent along X by the
/// scene's sequence. The model's bow points along -X; it turns to face the way it travels.
/// </summary>
public class Boat : MonoBehaviour
{
    public FloodWater water;
    [Tooltip("How far the boat's origin sits above the water's surface.")]
    public float ride = 0f;
    public float bob = 0.03f;
    public float rock = 2.5f;
    public float rocksPerSecond = 0.35f;
    [Tooltip("Bow lifts by this many degrees at full speed.")]
    public float trim = 3f;
    public float fullSpeed = 4f;
    public ParticleSystem churn;
    public AudioSource motor;
    public float motorIdleVolume = 0.25f;
    public float motorFullVolume = 0.6f;

    float heading;      // 0 = bow along -X, 180 = bow along +X
    float speed;

    void Update()
    {
        float t = Time.time * rocksPerSecond * Mathf.PI * 2f;
        Vector3 p = transform.position;
        if (water != null) p.y = water.level + ride + Mathf.Sin(t * 1.3f) * bob;
        float going = Mathf.Clamp01(Mathf.Abs(speed) / fullSpeed);
        transform.SetPositionAndRotation(p, Quaternion.Euler(Mathf.Sin(t) * rock, heading, -trim * going + Mathf.Sin(t * 0.7f) * rock * 0.4f));

        if (churn != null)
        {
            var emission = churn.emission;
            emission.enabled = going > 0.05f;
        }
        if (motor != null)
        {
            motor.volume = Mathf.Lerp(motorIdleVolume, motorFullVolume, going);
            motor.pitch = Mathf.Lerp(0.8f, 1.1f, going);
        }
    }

    /// <summary>Motor to a world X, easing away and easing in.</summary>
    public IEnumerator TravelTo(float x, float duration)
    {
        float from = transform.position.x;
        float previous = from;
        for (float t = 0f; t < 1f; t += Time.deltaTime / duration)
        {
            float s = t * t * (3f - 2f * t);
            Vector3 p = transform.position;
            p.x = Mathf.Lerp(from, x, s);
            speed = (p.x - previous) / Mathf.Max(Time.deltaTime, 1e-4f);
            previous = p.x;
            transform.position = p;
            yield return null;
        }
        Vector3 end = transform.position;
        end.x = x;
        transform.position = end;
        speed = 0f;
    }

    /// <summary>Swing the bow round to face the other way.</summary>
    public IEnumerator TurnAround(float duration)
    {
        float from = heading, to = heading + 180f;
        for (float t = 0f; t < 1f; t += Time.deltaTime / duration)
        {
            heading = Mathf.Lerp(from, to, t * t * (3f - 2f * t));
            speed = fullSpeed * 0.3f;
            yield return null;
        }
        heading = to % 360f;
        speed = 0f;
    }
}
