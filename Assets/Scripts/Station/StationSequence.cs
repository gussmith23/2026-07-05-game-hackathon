using System.Collections;
using UnityEngine;

/// <summary>
/// The push-in vignette. An ordinary launch from the roof; as the rocket leaves, the camera lets go
/// of the house and travels straight into the picture, low over the fields, until the research
/// station that has been blinking on the horizon fills the frame. It arrives as the rocket reaches
/// the cloud, which is when the station fires. Then a hold and a fade.
/// </summary>
public class StationSequence : MonoBehaviour
{
    public ScreenFade fade;
    public float fadeInDuration = 2.5f;

    [Header("The push-in")]
    [Tooltip("The camera rig that travels. It starts wherever it is authored.")]
    public Transform cameraRig;
    [Tooltip("Where the rig ends up: in front of the station, looking at it.")]
    public Transform arrival;
    public float travelDuration = 12f;
    [Tooltip("How far above the straight line the camera rises mid-way, to clear the house and the trees.")]
    public float rise = 5f;
    [Tooltip("Below 1, the rise comes early in the journey (up and over the house) and the descent is long and shallow.")]
    public float riseBias = 0.7f;
    [Tooltip("Extra downward pitch mid-way, in degrees, so the fields are seen rolling underneath.")]
    public float dip = 7f;

    [Header("The station")]
    public StationFiring station;
    [Tooltip("Seconds between arriving and the station firing.")]
    public float fireAfterArrival = 0.8f;

    [Header("Sound")]
    [Tooltip("Evening insects at the house; fades out with distance.")]
    public AudioSource homeAmbience;
    [Tooltip("The station's hum; fades in on approach.")]
    public AudioSource stationHum;
    public float humVolume = 0.35f;

    [Header("Ending")]
    public float holdDuration = 4f;
    public float fadeOutDuration = 3f;

    bool started;
    float homeVolume;

    IEnumerator Start()
    {
        if (homeAmbience != null) homeVolume = homeAmbience.volume;
        if (stationHum != null) stationHum.volume = 0f;
        if (fade != null) yield return StartCoroutine(fade.FadeTo(Color.clear, fadeInDuration));
    }

    /// <summary>Called by the roof arrow as the rocket leaves.</summary>
    public void OnRocketLaunched()
    {
        if (started) return;
        started = true;
        StartCoroutine(Play());
    }

    IEnumerator Play()
    {
        Vector3 fromPosition = cameraRig.position;
        Quaternion fromRotation = cameraRig.rotation;

        for (float t = 0f; t < 1f; t += Time.deltaTime / travelDuration)
        {
            // Slow away from the house, slow onto the station.
            float s = t * t * t * (t * (6f * t - 15f) + 10f);
            float arc = Mathf.Sin(Mathf.Pow(s, riseBias) * Mathf.PI);
            Vector3 position = Vector3.Lerp(fromPosition, arrival.position, s) + Vector3.up * (rise * arc);
            Quaternion rotation = Quaternion.Slerp(fromRotation, arrival.rotation, s) * Quaternion.Euler(dip * arc, 0f, 0f);
            cameraRig.SetPositionAndRotation(position, rotation);

            if (homeAmbience != null) homeAmbience.volume = homeVolume * (1f - s);
            if (stationHum != null) stationHum.volume = humVolume * s * s;
            yield return null;
        }
        cameraRig.SetPositionAndRotation(arrival.position, arrival.rotation);

        yield return new WaitForSeconds(fireAfterArrival);
        station.Fire();
        yield return null;
        while (station.Firing) yield return null;

        yield return new WaitForSeconds(holdDuration);
        if (fade != null) yield return StartCoroutine(fade.FadeTo(Color.black, fadeOutDuration));
    }
}
