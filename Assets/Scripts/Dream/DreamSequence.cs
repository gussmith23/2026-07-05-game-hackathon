using System.Collections;
using UnityEngine;

/// <summary>
/// The dream. Night, a storm with something in it. She climbs up and fires a rocket; it wanders
/// off lazily, reaches the cloud and hits something. In that instant the rain and all sound
/// stop. The clouds part a little around one edge of whatever it is, panels begin to open, and
/// the dream fades out.
///
/// The shot starts close on the house, under the cloud. When the rocket goes up the camera eases
/// back to a wide view that takes in the size of the storm, and then stays there: nothing about
/// the reveal moves the camera.
///
/// Everything it moves is placed in the scene; this only plays the beats in order.
/// The rocket launch arrives through OnRocketLaunched, wired to the roof arrow's On Launch.
/// </summary>
public class DreamSequence : MonoBehaviour
{
    [System.Serializable]
    public class PartingCloud
    {
        public Transform cloud;
        [Tooltip("How far it moves (world units) as the clouds pull apart.")]
        public Vector3 offset;
    }

    [Header("Opening")]
    public ScreenFade fade;
    public float fadeInDuration = 4f;

    [Header("Storm")]
    public LightningFlicker lightning;
    public ParticleSystem rain;
    public AudioSource rainSound;

    [Header("Rocket")]
    public GroundPlayerController player;
    public RocketPathFlight rocket;
    [Tooltip("Velocity it is knocked away with when it hits.")]
    public Vector3 bounceVelocity = new Vector3(-3.5f, 2f, -9f);
    [Tooltip("Switched on when the rocket is set down, to hand the shot to the wide camera before it goes off (Cinemachine blends to it).")]
    public GameObject launchCamera;

    [Header("Fuse and flame (the only light out here besides the storm and the roof lamp)")]
    [Tooltip("A point light at the foot of the rocket. Authored at intensity 0.")]
    public Light fuseLight;
    public float fuseBrightness = 5f;
    [Tooltip("Seconds after the rocket is set down at which the fuse sputters and dies.")]
    public float[] fuseFailedTries = { 1.6f, 3.4f };
    [Tooltip("Seconds after the rocket is set down at which it finally catches.")]
    public float fuseCatchesAt = 5.2f;
    [Tooltip("A point light at the rocket's tail. Authored at intensity 0; lit while it flies.")]
    public Light flameLight;
    public float flameBrightness = 9f;
    [Tooltip("The visible flame at the rocket's tail. Authored switched off; it burns from launch on, sputtering as the rocket falls and guttering once it is on the ground.")]
    public Transform flame;

    [Header("Impact")]
    [Tooltip("Optional: the research station on the horizon, which fires as the rocket strikes.")]
    public StationFiring station;
    public AudioSource clank;
    public ParticleSystem sparks;
    [Range(0f, 1f)] public float impactFlash = 0.8f;
    [Tooltip("Silence, after the impact, before anything else happens.")]
    public float silenceBeforeReveal = 3f;

    [Header("Reveal")]
    public PartingCloud[] partingClouds;
    public float partDuration = 9f;
    [Tooltip("The thing in the clouds, and how far it pushes out toward us.")]
    public Transform hull;
    public Vector3 hullAdvance = new Vector3(0f, 0f, -10f);
    public float hullAdvanceDuration = 12f;
    [Tooltip("Until the reveal it is only a black shape against the lightning (its material's Presence is 0); these are brought up to fully seen as it emerges.")]
    public Renderer[] hullRenderers;

    [Header("Panels")]
    public float panelsStartAfter = 6f;
    [Tooltip("Hinge pivots (local X along the top edge of each door).")]
    public Transform[] doors;
    [Tooltip("Degrees each door swings out about its top edge.")]
    public float doorAngle = 55f;
    public float doorOpenDuration = 4.5f;
    public float delayBetweenDoors = 0.9f;
    [Tooltip("The lit openings behind the doors; they share one material, which is brightened as the doors open.")]
    public Renderer[] openings;
    public float openingGlow = 6f;

    [Header("Ending")]
    public float endAfterPanels = 4f;
    public float fadeToWhiteDuration = 3.5f;
    public float fadeToBlackDuration = 3f;

    static readonly int Intensity = Shader.PropertyToID("_Intensity");
    static readonly int Presence = Shader.PropertyToID("_Presence");
    bool placed;
    bool launched;
    bool flying;

    IEnumerator Start()
    {
        SetOpeningGlow(0f);
        if (fade != null) yield return StartCoroutine(fade.FadeTo(Color.clear, fadeInDuration));
    }

    /// <summary>Called by the roof arrow the moment the rocket is set down.</summary>
    public void OnRocketPlaced()
    {
        if (placed) return;
        placed = true;
        if (launchCamera != null) launchCamera.SetActive(true);
        StartCoroutine(LightFuse());
    }

    IEnumerator LightFuse()
    {
        if (fuseLight == null) yield break;
        float start = Time.time;
        foreach (float at in fuseFailedTries)
        {
            while (Time.time - start < at && !launched) yield return null;
            // A spark, a second of hope, nothing.
            for (float t = 0f; t < 0.45f && !launched; t += Time.deltaTime)
            {
                fuseLight.intensity = fuseBrightness * Random.Range(0.25f, 1f) * (1f - t / 0.45f);
                yield return null;
            }
            fuseLight.intensity = 0f;
        }
        while (Time.time - start < fuseCatchesAt && !launched) yield return null;
        float seed = Random.value * 100f;
        while (!launched)
        {
            fuseLight.intensity = fuseBrightness * (0.55f + 0.45f * Mathf.PerlinNoise(seed, Time.time * 14f));
            yield return null;
        }
        fuseLight.intensity = 0f;
    }

    IEnumerator FlameFlicker()
    {
        if (flameLight == null) yield break;
        float seed = Random.value * 100f;
        Vector3 flameSize = flame != null ? flame.localScale : Vector3.one;
        if (flame != null) flame.gameObject.SetActive(true);
        // It never goes out: steady in flight, sputtering as it falls, low and guttering on the ground.
        while (true)
        {
            float flicker = Mathf.PerlinNoise(seed, Time.time * 11f);
            float burn = flying ? 0.7f + 0.3f * flicker
                : rocket.Landed ? 0.22f + 0.3f * flicker * flicker
                : 0.3f + 0.7f * Mathf.PerlinNoise(seed + 7f, Time.time * 5f) * flicker;
            flameLight.intensity = flameBrightness * burn;
            if (flame != null) flame.localScale = flameSize * (0.55f + 0.7f * burn);
            yield return null;
        }
    }

    /// <summary>Called by the roof arrow once the rocket has been set down and its fuse has run.</summary>
    public void OnRocketLaunched()
    {
        if (launched) return;
        launched = true;
        StartCoroutine(Play());
    }

    IEnumerator Play()
    {
        // From here on she only watches.
        if (player != null) player.enabled = false;

        if (launchCamera != null) launchCamera.SetActive(true);
        flying = true;
        StartCoroutine(FlameFlicker());
        yield return StartCoroutine(rocket.Fly());
        flying = false;

        // The impact: everything stops at once.
        if (rainSound != null) rainSound.Stop();
        if (rain != null) rain.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        if (lightning != null)
        {
            lightning.StopStorm();
            lightning.Strike(impactFlash);   // the spark, seen through the cloud; the last light the storm gives
        }
        if (clank != null) clank.Play();
        if (sparks != null)
        {
            sparks.transform.position = rocket.transform.position;
            sparks.Play();
        }
        rocket.Tumble(bounceVelocity);
        if (station != null) station.Fire();

        yield return new WaitForSeconds(silenceBeforeReveal);

        StartCoroutine(PartClouds());
        StartCoroutine(AdvanceHull());

        yield return new WaitForSeconds(panelsStartAfter);
        for (int i = 0; i < doors.Length; i++)
        {
            StartCoroutine(OpenDoor(doors[i]));
            if (i == 0) StartCoroutine(RaiseGlow());
            yield return new WaitForSeconds(delayBetweenDoors);
        }
        yield return new WaitForSeconds(doorOpenDuration + endAfterPanels);

        if (fade != null)
        {
            yield return StartCoroutine(fade.FadeTo(Color.white, fadeToWhiteDuration));
            yield return StartCoroutine(fade.FadeTo(Color.black, fadeToBlackDuration));
        }
    }

    IEnumerator PartClouds()
    {
        var from = new Vector3[partingClouds.Length];
        for (int i = 0; i < from.Length; i++) from[i] = partingClouds[i].cloud.position;
        float t = 0f;
        while (t < 1f)
        {
            t = Mathf.Min(1f, t + Time.deltaTime / partDuration);
            float f = t * t * (3f - 2f * t);
            for (int i = 0; i < from.Length; i++)
                partingClouds[i].cloud.position = from[i] + partingClouds[i].offset * f;
            yield return null;
        }
    }

    IEnumerator AdvanceHull()
    {
        if (hull == null) yield break;
        Vector3 from = hull.position;
        float t = 0f;
        while (t < 1f)
        {
            t = Mathf.Min(1f, t + Time.deltaTime / hullAdvanceDuration);
            // Starts moving at once and never quite seems to stop.
            hull.position = from + hullAdvance * (1f - (1f - t) * (1f - t));
            SetFloat(hullRenderers, Presence, Mathf.SmoothStep(0f, 1f, t * 1.6f));
            yield return null;
        }
    }

    IEnumerator OpenDoor(Transform door)
    {
        Quaternion from = door.localRotation;
        Quaternion to = from * Quaternion.Euler(doorAngle, 0f, 0f);
        float t = 0f;
        while (t < 1f)
        {
            t = Mathf.Min(1f, t + Time.deltaTime / doorOpenDuration);
            door.localRotation = Quaternion.Slerp(from, to, t * t * (3f - 2f * t));
            yield return null;
        }
    }

    IEnumerator RaiseGlow()
    {
        float duration = doorOpenDuration + delayBetweenDoors * doors.Length;
        float t = 0f;
        while (t < 1f)
        {
            t = Mathf.Min(1f, t + Time.deltaTime / duration);
            SetOpeningGlow(openingGlow * t * t);
            yield return null;
        }
    }

    void SetOpeningGlow(float value)
    {
        SetFloat(openings, Intensity, value);
    }

    static void SetFloat(Renderer[] renderers, int property, float value)
    {
        if (renderers == null) return;
        var block = new MaterialPropertyBlock();
        foreach (var r in renderers)
        {
            if (r == null) continue;
            r.GetPropertyBlock(block);
            block.SetFloat(property, value);
            r.SetPropertyBlock(block);
        }
    }
}
