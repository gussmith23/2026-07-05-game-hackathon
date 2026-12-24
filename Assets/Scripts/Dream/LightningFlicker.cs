using UnityEngine;

/// <summary>
/// The lights inside the storm. Each source is a point somewhere in or behind the clouds: it can
/// glow steadily (a faint constant backlight) and/or fire stuttering flashes at random. The
/// clouds (Dream/VolumeCloud) are lit by these through global shader values, so the colour is
/// light shining through the cloud, not paint on it. Flashes also spill onto the ground by
/// briefly raising, and tinting, one real light.
/// Runs in Edit mode too (steady glow only), so the scene looks the same before pressing Play.
/// </summary>
[ExecuteAlways]
public class LightningFlicker : MonoBehaviour
{
    const int MaxSources = 8;
    static readonly int LightPos = Shader.PropertyToID("_StormLightPos");
    static readonly int LightColor = Shader.PropertyToID("_StormLightColor");

    [System.Serializable]
    public class Source
    {
        [Tooltip("Where the light is. Put it behind or inside the cloud it should light.")]
        public Transform point;
        [ColorUsage(false, true)] public Color color = Color.white;
        [Tooltip("How far its light reaches through the cloud.")]
        public float radius = 30f;
        [Tooltip("Constant brightness, flashes or not (0 = dark between flashes).")]
        public float steady;
        [Tooltip("Brightness added at the peak of a flash (0 = never flashes).")]
        public float flash = 1f;
        public Vector2 secondsBetweenStrikes = new Vector2(3f, 9f);

        [System.NonSerialized] public float level;
        [System.NonSerialized] public float nextStrike = -1f;
        [System.NonSerialized] public int flickersLeft;
        [System.NonSerialized] public float nextFlicker;
    }

    public Source[] sources;

    [Tooltip("Holds every flashing source at this level, in Edit mode too. For looking at a flash while tuning; leave at 0.")]
    [Range(0f, 1f)] public float previewFlash;

    [Header("Spill onto the ground")]
    [Tooltip("Light that flashes brighten (normally the moon / main light).")]
    public Light flashLight;
    public float lightBoost = 1.6f;
    [Tooltip("How fast a flash dies away.")]
    public float decayPerSecond = 5f;

    readonly Vector4[] positions = new Vector4[MaxSources];
    readonly Vector4[] colors = new Vector4[MaxSources];
    float baseIntensity;
    Color baseColor;
    bool captured;
    bool stopped;

    void OnEnable()
    {
        if (Application.isPlaying && flashLight != null)
        {
            baseIntensity = flashLight.intensity;
            baseColor = flashLight.color;
            captured = true;
        }
    }

    /// <summary>Call after changing the flash light's own colour or brightness, so flashes return to the new values.</summary>
    public void RecaptureLight()
    {
        if (!captured || flashLight == null) return;
        baseIntensity = flashLight.intensity;
        baseColor = flashLight.color;
    }

    void Update() => Refresh();

    // In Edit mode nothing calls Update until the scene changes, so a changed field shows at once.
    void OnValidate() { if (isActiveAndEnabled) Refresh(); }

    /// <summary>Works out every source's brightness and hands the result to the cloud shaders.</summary>
    public void Refresh()
    {
        if (sources == null) return;
        bool playing = Application.isPlaying;
        float total = 0f;
        Color tint = Color.black;

        for (int i = 0; i < MaxSources; i++)
        {
            if (i >= sources.Length || sources[i].point == null)
            {
                colors[i] = Vector4.zero;
                continue;
            }
            var s = sources[i];
            if (playing)
            {
                if (s.nextStrike < 0f) s.nextStrike = Time.time + Random.Range(0.5f, s.secondsBetweenStrikes.y);
                if (!stopped && s.flash > 0f)
                {
                    if (s.flickersLeft == 0 && Time.time >= s.nextStrike)
                    {
                        s.flickersLeft = Random.Range(2, 6);
                        s.nextFlicker = Time.time;
                        s.nextStrike = Time.time + Random.Range(s.secondsBetweenStrikes.x, s.secondsBetweenStrikes.y);
                    }
                    if (s.flickersLeft > 0 && Time.time >= s.nextFlicker)
                    {
                        s.level = Mathf.Max(s.level, Random.Range(0.45f, 1f));
                        s.flickersLeft--;
                        s.nextFlicker = Time.time + Random.Range(0.04f, 0.16f);
                    }
                }
                s.level = Mathf.MoveTowards(s.level, 0f, decayPerSecond * Time.deltaTime * Mathf.Max(s.level, 0.15f));
            }

            float brightness = s.steady + s.flash * Mathf.Max(s.level, previewFlash);
            Vector3 p = s.point.position;
            positions[i] = new Vector4(p.x, p.y, p.z, s.radius);
            colors[i] = (Vector4)(s.color * brightness);
            total += s.level;
            tint += s.color * s.level;
        }

        Shader.SetGlobalVectorArray(LightPos, positions);
        Shader.SetGlobalVectorArray(LightColor, colors);

        if (captured && flashLight != null)
        {
            float spill = Mathf.Clamp01(total);
            float brightest = Mathf.Max(tint.maxColorComponent, 0.0001f);
            flashLight.intensity = baseIntensity + lightBoost * spill;
            flashLight.color = Color.Lerp(baseColor, Color.Lerp(Color.white, tint / brightest, 0.6f), spill);
        }
    }

    /// <summary>Every source flashes at once, right now.</summary>
    public void Strike(float strength = 1f)
    {
        if (sources == null) return;
        foreach (var s in sources) s.level = Mathf.Max(s.level, strength);
    }

    /// <summary>No more flashes. Whatever glows steadily carries on.</summary>
    public void StopStorm()
    {
        stopped = true;
        if (sources == null) return;
        foreach (var s in sources) s.flickersLeft = 0;
    }

    void OnDisable()
    {
        Shader.SetGlobalVectorArray(LightColor, new Vector4[MaxSources]);
    }
}
