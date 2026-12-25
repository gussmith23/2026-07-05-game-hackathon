using System.Collections;
using UnityEngine;

/// <summary>
/// The flood vignette. Before dawn, raining, the plain under water to the rooftop and the house dry
/// inside. The mailman comes by boat and tosses the box onto the roof. She builds the rocket and
/// fires it; when it reaches the cloud the station fires, the rain stops, the overcast breaks, the
/// sun comes up and the water drains away. Then a hold and a fade.
/// </summary>
public class FloodSequence : MonoBehaviour
{
    public ScreenFade fade;
    public float fadeInDuration = 3f;
    public FloodWater water;

    [Header("The delivery")]
    public Boat boat;
    [Tooltip("Seconds after the start before the boat sets off.")]
    public float boatDelay = 4f;
    [Tooltip("World X where the boat stops to throw.")]
    public float boatStopX = -6.4f;
    public float approachDuration = 20f;
    public float pauseBeforeToss = 0.8f;
    [Tooltip("The box riding in the boat; hidden when the real one is thrown.")]
    public GameObject boxInBoat;
    [Tooltip("Where the throw starts: his hand.")]
    public Transform tossFrom;
    public PackageThrow package;
    [Tooltip("Where on the roof the box comes down.")]
    public Vector3 roofTarget = new Vector3(-9.3f, -2.65f, -0.1f);
    [Tooltip("The box must end up inside this (world) or it is put back on the roof target.")]
    public Bounds roofBounds = new Bounds(new Vector3(-10f, -2.6f, 0.05f), new Vector3(3.1f, 1.2f, 1.5f));
    public Vector2 tossFlightTime = new Vector2(1.2f, 1.7f);
    public float pauseAfterToss = 1.6f;
    public float turnDuration = 3.5f;
    [Tooltip("World X the boat leaves to, back the way it came.")]
    public float boatLeaveX = 95f;
    public float leaveDuration = 26f;

    [Header("Something large, passing once")]
    public Swimmer passer;
    [Tooltip("Seconds after the start.")]
    public float passerDelay = 34f;

    [Header("The launch")]
    [Tooltip("Switched on when the rocket is set down: the camera pulls back.")]
    public GameObject wideCamera;
    public Transform rocket;
    [Tooltip("World height at which the rocket is in the cloud.")]
    public float cloudHeight = 24f;
    [Tooltip("If the rocket never gets that high, carry on after this many seconds.")]
    public float cloudTimeout = 14f;

    [Header("The clearing")]
    public StationFiring station;
    public ParticleSystem rain;
    public AudioSource rainSound;
    [Tooltip("The rain thins and stops over this long.")]
    public float rainStopDuration = 1.5f;
    public TimeOfDay timeOfDay;
    public string sunrisePhase = "Sunrise";
    public float sunriseDuration = 30f;
    [Tooltip("The overcast, nearest the horizon first: each thins in turn.")]
    public Renderer[] overcast;
    public float overcastThinDuration = 14f;
    public float overcastStagger = 4f;
    [Tooltip("Seconds after the rain stops before the water starts to fall.")]
    public float drainDelay = 4f;
    public float drainDuration = 26f;
    public Swimmer[] swimmers;
    public AudioSource lapping;
    [Tooltip("Dripping and first birds; fades in as the water goes.")]
    public AudioSource dawnSound;
    public float dawnVolume = 0.4f;

    [Header("Ending")]
    public float holdDuration = 6f;
    public float fadeOutDuration = 3f;

    static readonly int Density = Shader.PropertyToID("_Density");
    bool launched;

    IEnumerator Start()
    {
        if (dawnSound != null) dawnSound.volume = 0f;
        StartCoroutine(Deliver());
        if (passer != null) StartCoroutine(Pass());
        if (fade != null) yield return StartCoroutine(fade.FadeTo(Color.clear, fadeInDuration));
    }

    IEnumerator Deliver()
    {
        yield return new WaitForSeconds(boatDelay);
        yield return StartCoroutine(boat.TravelTo(boatStopX, approachDuration));
        yield return new WaitForSeconds(pauseBeforeToss);

        if (boxInBoat != null) boxInBoat.SetActive(false);
        package.gameObject.SetActive(true);
        float flight = Random.Range(tossFlightTime.x, tossFlightTime.y);
        package.ThrowTo(tossFrom.position, roofTarget, flight);
        StartCoroutine(KeepOnRoof(flight));

        yield return new WaitForSeconds(pauseAfterToss);
        yield return StartCoroutine(boat.TurnAround(turnDuration));
        yield return StartCoroutine(boat.TravelTo(boatLeaveX, leaveDuration));
        boat.gameObject.SetActive(false);
    }

    // The toss is aimed and the roof has a rim, but nothing is left to chance: once it has had
    // time to land and tumble, it is stopped where it lies, or put back if it somehow got away.
    IEnumerator KeepOnRoof(float flight)
    {
        yield return new WaitForSeconds(flight + 1.5f);
        if (!package.gameObject.activeSelf) yield break;       // already picked up
        if (roofBounds.Contains(package.transform.position)) package.Settle();
        else package.Settle(roofTarget);
    }

    IEnumerator Pass()
    {
        passer.gameObject.SetActive(false);
        yield return new WaitForSeconds(passerDelay);
        if (!launched) passer.gameObject.SetActive(true);
    }

    /// <summary>Called by the roof arrow when the rocket is set down.</summary>
    public void OnRocketPlaced()
    {
        if (wideCamera != null) wideCamera.SetActive(true);
    }

    /// <summary>Called by the roof arrow as the rocket leaves.</summary>
    public void OnRocketLaunched()
    {
        if (launched) return;
        launched = true;
        StartCoroutine(Clear());
    }

    IEnumerator Clear()
    {
        for (float waited = 0f; waited < cloudTimeout && rocket.position.y < cloudHeight; waited += Time.deltaTime) yield return null;

        if (station != null) station.Fire();

        // The rain thins and stops, and its sound with it.
        float rainRate = 0f, rainVolume = rainSound != null ? rainSound.volume : 0f, rainOnWater = water.rain;
        ParticleSystem.EmissionModule emission = default;
        if (rain != null) { emission = rain.emission; rainRate = emission.rateOverTime.constant; }
        for (float t = 0f; t < 1f; t += Time.deltaTime / rainStopDuration)
        {
            float left = 1f - t;
            if (rain != null) emission.rateOverTime = rainRate * left * left;
            if (rainSound != null) rainSound.volume = rainVolume * left;
            water.rain = rainOnWater * left;
            yield return null;
        }
        if (rain != null) emission.rateOverTime = 0f;
        if (rainSound != null) rainSound.Stop();
        water.rain = 0f;

        if (timeOfDay != null) timeOfDay.BlendTo(sunrisePhase, sunriseDuration);
        for (int i = 0; i < overcast.Length; i++) StartCoroutine(Thin(overcast[i], i * overcastStagger));

        yield return new WaitForSeconds(drainDelay);
        foreach (var swimmer in swimmers) if (swimmer != null && swimmer.isActiveAndEnabled) swimmer.Leave();

        float fromLevel = water.level, lapVolume = lapping != null ? lapping.volume : 0f;
        if (dawnSound != null) dawnSound.Play();
        for (float t = 0f; t < 1f; t += Time.deltaTime / drainDuration)
        {
            // Slow to start, steady, slow to finish.
            float s = t * t * (3f - 2f * t);
            water.level = Mathf.Lerp(fromLevel, water.groundY, s);
            if (lapping != null) lapping.volume = lapVolume * (1f - s);
            if (dawnSound != null) dawnSound.volume = dawnVolume * Mathf.Clamp01(t * 3f);
            yield return null;
        }
        water.level = water.groundY;
        if (lapping != null) lapping.Stop();

        yield return new WaitForSeconds(holdDuration);
        if (fade != null) yield return StartCoroutine(fade.FadeTo(Color.black, fadeOutDuration));
    }

    IEnumerator Thin(Renderer cloud, float delay)
    {
        if (cloud == null) yield break;
        yield return new WaitForSeconds(delay);
        var block = new MaterialPropertyBlock();
        float from = cloud.sharedMaterial.GetFloat(Density);
        for (float t = 0f; t < 1f; t += Time.deltaTime / overcastThinDuration)
        {
            cloud.GetPropertyBlock(block);
            block.SetFloat(Density, from * (1f - t) * (1f - t));
            cloud.SetPropertyBlock(block);
            yield return null;
        }
        cloud.gameObject.SetActive(false);
    }
}
