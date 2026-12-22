using UnityEngine;

/// <summary>
/// Scales a wheel's dust trail with how fast the ground is passing under the truck, and makes
/// the dust hang back with the ground (whether it is the road or the truck that is moving).
/// </summary>
[RequireComponent(typeof(ParticleSystem))]
public class DustBySpeed : MonoBehaviour
{
    public TruckSuspension truck;
    [Tooltip("Emission rate at Full Speed.")]
    public float rateAtFullSpeed = 30f;
    [Tooltip("Ground speed (world units per second) that counts as full dust.")]
    public float fullSpeed = 5f;
    [Tooltip("How much of the ground's speed the dust keeps (1 = stays put on the road).")]
    [Range(0f, 1f)] public float drag = 0.8f;

    ParticleSystem particles;

    void Awake()
    {
        particles = GetComponent<ParticleSystem>();
    }

    void Update()
    {
        float groundSpeed = truck.GroundSpeed;
        var emission = particles.emission;
        emission.rateOverTime = rateAtFullSpeed * Mathf.Clamp01(Mathf.Abs(groundSpeed) / fullSpeed);

        // Velocity of the road relative to the camera's world: only the treadmill part moves dust.
        float roadSpeed = truck.world != null ? truck.world.CurrentWorldSpeed : 0f;
        Vector3 drift = -truck.transform.forward * (roadSpeed * drag);
        var velocity = particles.velocityOverLifetime;
        velocity.x = new ParticleSystem.MinMaxCurve(drift.x - 0.2f, drift.x + 0.2f);
        velocity.z = new ParticleSystem.MinMaxCurve(drift.z - 0.2f, drift.z + 0.2f);
    }
}
