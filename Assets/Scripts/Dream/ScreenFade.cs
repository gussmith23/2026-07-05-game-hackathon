using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// A full-screen colour over everything, for fading in and out. Whatever colour and opacity
/// the Image has in the scene is how the scene starts (e.g. solid black to open on a fade in).
/// </summary>
[RequireComponent(typeof(Image))]
public class ScreenFade : MonoBehaviour
{
    Image image;

    void Awake()
    {
        image = GetComponent<Image>();
    }

    public IEnumerator FadeTo(Color color, float duration)
    {
        Color from = image.color;
        // Fading up from clear: take the new colour straight away so it doesn't tint through the old one.
        if (from.a <= 0.001f) from = new Color(color.r, color.g, color.b, 0f);
        float t = 0f;
        while (t < 1f)
        {
            t = duration > 0f ? Mathf.Min(1f, t + Time.deltaTime / duration) : 1f;
            image.color = Color.Lerp(from, color, t * t * (3f - 2f * t));
            yield return null;
        }
    }
}
