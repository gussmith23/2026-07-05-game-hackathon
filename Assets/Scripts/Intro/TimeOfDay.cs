using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Blends the sky, sun, fog and ambient light from whatever they are now to one of the authored
/// phases (e.g. sunrise -> full morning as the drive arrives, or a grey sky for the storm).
/// The scene's own saved lighting is the starting look; this only runs when BlendTo is called.
/// </summary>
public class TimeOfDay : MonoBehaviour
{
    [System.Serializable]
    public class Phase
    {
        public string name;
        [Header("Sun light")]
        [Tooltip("Off = leave the light alone (the storm timelines animate its intensity themselves).")]
        public bool affectsLight = true;
        public Vector3 lightEuler;
        public Color lightColor = Color.white;
        public float lightIntensity = 1f;
        [Header("Sky")]
        public Color horizonColor = Color.white;
        public Color midColor = Color.white;
        public Color zenithColor = Color.blue;
        [Tooltip("Direction to the visible sun disc, as a rotation (pitch, yaw).")]
        public Vector2 sunDiscPitchYaw;
        public float sunIntensity = 4f;
        public Color glowColor = Color.white;
        public float glowAmount = 0.5f;
        public float starAmount;
        [Header("Fog and ambient")]
        public Color fogColor = Color.white;
        public float fogDensity = 0.005f;
        public Color ambientSky = Color.white;
        public Color ambientEquator = Color.gray;
        public Color ambientGround = Color.gray;
        [Tooltip("Weight of the Grade Volume in this phase.")]
        [Range(0f, 1f)] public float gradeWeight;
    }

    public Light sun;
    [Tooltip("Optional post-processing volume faded in/out per phase (e.g. the daylight grade).")]
    public Volume gradeVolume;
    public Phase[] phases;

    Material runtimeSky;
    Coroutine running;

    public void BlendTo(string phaseName, float duration)
    {
        foreach (var phase in phases)
        {
            if (phase.name != phaseName) continue;
            if (running != null) StopCoroutine(running);
            running = StartCoroutine(Blend(phase, duration));
            return;
        }
        Debug.LogWarning($"[TimeOfDay] No phase named '{phaseName}'.", this);
    }

    IEnumerator Blend(Phase to, float duration)
    {
        // Work on a copy of the sky material so the asset on disk is never modified by playing.
        if (runtimeSky == null)
        {
            runtimeSky = new Material(RenderSettings.skybox);
            RenderSettings.skybox = runtimeSky;
        }

        Quaternion fromRotation = sun.transform.rotation;
        Color fromLightColor = sun.color;
        float fromIntensity = sun.intensity;
        Color fromHorizon = runtimeSky.GetColor("_HorizonColor");
        Color fromMid = runtimeSky.GetColor("_MidColor");
        Color fromZenith = runtimeSky.GetColor("_ZenithColor");
        Vector3 fromSunDir = ((Vector3)runtimeSky.GetVector("_SunDirection")).normalized;
        float fromSunIntensity = runtimeSky.GetFloat("_SunIntensity");
        Color fromGlow = runtimeSky.GetColor("_GlowColor");
        float fromGlowAmount = runtimeSky.GetFloat("_GlowAmount");
        float fromStars = runtimeSky.GetFloat("_StarAmount");
        Color fromFog = RenderSettings.fogColor;
        float fromFogDensity = RenderSettings.fogDensity;
        Color fromSky = RenderSettings.ambientSkyColor;
        Color fromEquator = RenderSettings.ambientEquatorColor;
        Color fromGround = RenderSettings.ambientGroundColor;
        float fromGrade = gradeVolume != null ? gradeVolume.weight : 0f;

        Quaternion toRotation = Quaternion.Euler(to.lightEuler);
        Vector3 toSunDir = Quaternion.Euler(to.sunDiscPitchYaw.x, to.sunDiscPitchYaw.y, 0f) * Vector3.forward;

        float t = 0f;
        while (t < 1f)
        {
            t = duration > 0f ? Mathf.Min(1f, t + Time.deltaTime / duration) : 1f;
            float f = t * t * (3f - 2f * t);

            if (to.affectsLight)
            {
                sun.transform.rotation = Quaternion.Slerp(fromRotation, toRotation, f);
                sun.color = Color.Lerp(fromLightColor, to.lightColor, f);
                sun.intensity = Mathf.Lerp(fromIntensity, to.lightIntensity, f);
            }
            runtimeSky.SetColor("_HorizonColor", Color.Lerp(fromHorizon, to.horizonColor, f));
            runtimeSky.SetColor("_MidColor", Color.Lerp(fromMid, to.midColor, f));
            runtimeSky.SetColor("_ZenithColor", Color.Lerp(fromZenith, to.zenithColor, f));
            runtimeSky.SetVector("_SunDirection", Vector3.Slerp(fromSunDir, toSunDir, f));
            runtimeSky.SetFloat("_SunIntensity", Mathf.Lerp(fromSunIntensity, to.sunIntensity, f));
            runtimeSky.SetColor("_GlowColor", Color.Lerp(fromGlow, to.glowColor, f));
            runtimeSky.SetFloat("_GlowAmount", Mathf.Lerp(fromGlowAmount, to.glowAmount, f));
            runtimeSky.SetFloat("_StarAmount", Mathf.Lerp(fromStars, to.starAmount, f));
            RenderSettings.fogColor = Color.Lerp(fromFog, to.fogColor, f);
            RenderSettings.fogDensity = Mathf.Lerp(fromFogDensity, to.fogDensity, f);
            RenderSettings.ambientSkyColor = Color.Lerp(fromSky, to.ambientSky, f);
            RenderSettings.ambientEquatorColor = Color.Lerp(fromEquator, to.ambientEquator, f);
            RenderSettings.ambientGroundColor = Color.Lerp(fromGround, to.ambientGround, f);
            if (gradeVolume != null) gradeVolume.weight = Mathf.Lerp(fromGrade, to.gradeWeight, f);
            yield return null;
        }
        running = null;
    }

    void OnDestroy()
    {
        if (runtimeSky != null) Destroy(runtimeSky);
    }
}
