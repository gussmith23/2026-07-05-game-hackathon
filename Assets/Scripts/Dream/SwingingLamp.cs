using UnityEngine;

/// <summary>A lamp hanging from its pivot, pushed about by the wind: swings about its local Z, unevenly.</summary>
public class SwingingLamp : MonoBehaviour
{
    [Tooltip("Degrees to either side.")]
    public float swing = 16f;
    public float swingsPerSecond = 0.55f;
    [Tooltip("How much gusts knock it off its regular swing.")]
    [Range(0f, 1f)] public float gustiness = 0.5f;

    Quaternion rest;
    float seed;

    void OnEnable()
    {
        rest = transform.localRotation;
        seed = Random.value * 100f;
    }

    void Update()
    {
        float regular = Mathf.Sin(Time.time * swingsPerSecond * Mathf.PI * 2f);
        float gust = (Mathf.PerlinNoise(seed, Time.time * 0.7f) - 0.5f) * 2f;
        transform.localRotation = rest * Quaternion.Euler(0f, 0f, swing * Mathf.Lerp(regular, gust, gustiness * 0.6f));
    }
}
