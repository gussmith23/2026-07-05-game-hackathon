using System.Collections;
using UnityEngine;

/// <summary>
/// The research station taking its sample. Idle, its mast beacons blink slowly, out of step. When
/// Fire() is called a charge climbs the collars of each mast, pass after pass and faster each time,
/// the beacons go white, and the rail of flash lamps fires up at the sky in volleys. Then it all
/// drains away and the slow blinking comes back.
///
/// The same station sits on the horizon of the other vignettes, so the colours and the pace are
/// settings: a dream can run it slow and violet.
/// </summary>
public class StationFiring : MonoBehaviour
{
    [System.Serializable]
    public class Mast
    {
        [Tooltip("The collars up this mast, bottom first.")]
        public Renderer[] collars;
        public Renderer beacon;
        [Tooltip("Optional: a soft disc round the beacon, so its blink carries from far away.")]
        public Renderer glare;
        [Tooltip("Optional: lights the ground around the mast as it charges.")]
        public Light glowLight;
    }

    public Mast[] masts;
    [Tooltip("The lamp faces along the rail, in the order they fire.")]
    public Renderer[] lamps;
    [Tooltip("Optional: a soft disc over the rail that swells with every flash, so the firing reads from far away.")]
    public Renderer burst;
    [Tooltip("Optional: lights the yard with every flash.")]
    public Light flashLight;

    [Header("Colour")]
    [ColorUsage(false, true)] public Color beaconColor = new Color(6f, 0.5f, 0.3f);
    [ColorUsage(false, true)] public Color chargeColor = new Color(1.6f, 3.2f, 6f);
    [ColorUsage(false, true)] public Color flashColor = new Color(7f, 7.5f, 9f);
    public float burstAmount = 0.025f;
    public float glareAmount = 0.35f;
    public float flashLightIntensity = 8f;
    public float mastLightIntensity = 5f;

    [Header("Idle")]
    [Tooltip("Seconds between blinks of the first mast's beacon; the others run a little slower.")]
    public float beaconPeriod = 2.6f;
    public float beaconOnTime = 0.22f;

    [Header("Firing")]
    [Tooltip("Stretches every wait in the firing. 1 = normal; 2 = half speed.")]
    public float pace = 1f;
    [Tooltip("How long each climb up the masts takes, first to last.")]
    public float[] climbTimes = { 1.5f, 1.0f, 0.6f, 0.35f };
    public int volleys = 3;
    public float lampInterval = 0.07f;
    public float volleyGap = 0.45f;
    public float drainTime = 3f;

    [Header("Sound")]
    public AudioSource fireSound;
    [Tooltip("Seconds the sound lags the light, for a station seen from far off.")]
    public float soundDelay;

    public bool Firing { get; private set; }

    static readonly int Glow = Shader.PropertyToID("_Glow");
    static readonly int GlowColor = Shader.PropertyToID("_GlowColor");

    MaterialPropertyBlock block;
    float[] charge;        // per mast: how much the whole mast is glowing
    float[] front;         // per mast: where the climbing band is, in collars (negative = none)
    float[] lampGlow;
    float burstGlow;
    float whiteBeacons;
    float seed;

    void Awake()
    {
        block = new MaterialPropertyBlock();
        charge = new float[masts.Length];
        front = new float[masts.Length];
        for (int i = 0; i < front.Length; i++) front[i] = -10f;
        lampGlow = new float[lamps.Length];
        seed = Random.value * 50f;
    }

    /// <summary>Wire to whatever means "the rocket has reached the cloud".</summary>
    public void Fire()
    {
        if (!Firing && isActiveAndEnabled) StartCoroutine(FireRoutine());
    }

    IEnumerator FireRoutine()
    {
        Firing = true;
        if (fireSound != null) fireSound.PlayDelayed(soundDelay);

        // The charge climbs, each pass quicker and leaving the masts brighter.
        for (int pass = 0; pass < climbTimes.Length; pass++)
        {
            float duration = climbTimes[pass] * pace;
            float level = (pass + 1f) / climbTimes.Length;
            for (float t = 0f; t < 1f; t += Time.deltaTime / duration)
            {
                for (int m = 0; m < masts.Length; m++)
                {
                    // Each mast starts a beat after the last.
                    float local = Mathf.Clamp01(t * 1.25f - m * 0.12f);
                    front[m] = local * (masts[m].collars.Length + 2f) - 1f;
                    charge[m] = Mathf.Max(charge[m], level * 0.3f * local);
                }
                yield return null;
            }
        }
        for (int m = 0; m < masts.Length; m++) { front[m] = -10f; charge[m] = 1f; }
        whiteBeacons = 1f;
        yield return new WaitForSeconds(0.25f * pace);

        // The lamps fire along the rail, then back, then all at once.
        for (int v = 0; v < volleys; v++)
        {
            bool last = v == volleys - 1;
            for (int i = 0; i < lamps.Length; i++)
            {
                int lamp = v % 2 == 0 ? i : lamps.Length - 1 - i;
                lampGlow[lamp] = 1f;
                burstGlow = Mathf.Max(burstGlow, last ? 1f : 0.55f);
                if (!last) yield return new WaitForSeconds(lampInterval * pace);
            }
            yield return new WaitForSeconds(volleyGap * pace);
        }

        // Drain.
        for (float t = 0f; t < 1f; t += Time.deltaTime / (drainTime * pace))
        {
            float left = (1f - t) * (1f - t);
            for (int m = 0; m < masts.Length; m++) charge[m] = left;
            whiteBeacons = left;
            yield return null;
        }
        for (int m = 0; m < masts.Length; m++) charge[m] = 0f;
        whiteBeacons = 0f;
        Firing = false;
    }

    void Update()
    {
        float fade = Mathf.Exp(-Time.deltaTime / (0.16f * pace));
        for (int i = 0; i < lampGlow.Length; i++)
        {
            lampGlow[i] *= fade;
            Set(lamps[i], flashColor, lampGlow[i]);
        }
        burstGlow *= Mathf.Exp(-Time.deltaTime / (0.22f * pace));
        if (burst != null) Set(burst, flashColor, burstGlow * burstAmount);
        if (flashLight != null)
        {
            flashLight.color = Opaque(flashColor);
            flashLight.intensity = burstGlow * flashLightIntensity;
        }

        for (int m = 0; m < masts.Length; m++)
        {
            Mast mast = masts[m];
            float flicker = 0.75f + 0.5f * Mathf.PerlinNoise(seed + m * 7.3f, Time.time * 14f);
            for (int c = 0; c < mast.collars.Length; c++)
            {
                float d = c - front[m];
                // A bright head with a short tail below it, over whatever charge the mast is holding.
                float band = d > 0f ? Mathf.Exp(-d * d * 2.5f) : Mathf.Exp(d * 0.9f);
                Set(mast.collars[c], chargeColor, (band * 1.4f + charge[m] * 0.7f) * flicker);
            }

            float period = beaconPeriod * (1f + 0.17f * m);
            bool blink = Mathf.Repeat(Time.time + m * 0.9f, period) < beaconOnTime;
            Color beacon = Color.Lerp(beaconColor, flashColor, whiteBeacons);
            float beaconGlow = Mathf.Max(blink ? 1f : 0.04f, whiteBeacons * flicker);
            Set(mast.beacon, beacon, beaconGlow);
            // The glare is for the red blink at a distance; white-hot, it would swallow the mast top.
            if (mast.glare != null) Set(mast.glare, beacon, Mathf.Max(blink ? 1f : 0.04f, whiteBeacons * flicker * 0.3f) * glareAmount);

            if (mast.glowLight != null)
            {
                mast.glowLight.color = Opaque(chargeColor);
                mast.glowLight.intensity = (charge[m] + (front[m] > -5f ? 0.3f : 0f)) * flicker * mastLightIntensity;
            }
        }
    }

    void Set(Renderer target, Color color, float amount)
    {
        target.GetPropertyBlock(block);
        block.SetColor(GlowColor, color);
        block.SetFloat(Glow, amount);
        target.SetPropertyBlock(block);
    }

    // A light's colour wants the hue only; its intensity carries the brightness.
    static Color Opaque(Color hdr)
    {
        float max = Mathf.Max(hdr.r, hdr.g, hdr.b, 0.0001f);
        return new Color(hdr.r / max, hdr.g / max, hdr.b / max, 1f);
    }
}
