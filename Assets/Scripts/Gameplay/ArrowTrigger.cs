using System.Collections;
using UnityEngine;
using UnityEngine.Events;

public class ArrowTrigger : MonoBehaviour
{
    public GameObject carriedRocketVisual;
    public GameObject placedRocket;
    public float delayBeforeLaunch = 2f;
    public string clearSkyPhase = "Morning";
    public float clearSkyBlendDuration = 10f;
    [Tooltip("Off = this scene launches the rocket its own way: only On Launch below is raised.")]
    public bool standardLaunch = true;
    [Tooltip("Raised the moment the rocket is set down, before the wait.")]
    public UnityEvent onPlaced;
    public UnityEvent onLaunch;

    bool used;

    void OnTriggerEnter2D(Collider2D other)
    {
        if (used || !other.CompareTag("Player")) return;
        used = true;
        StartCoroutine(PlaceAndLaunch());
    }

    IEnumerator PlaceAndLaunch()
    {
        if (carriedRocketVisual != null) carriedRocketVisual.SetActive(false);
        placedRocket.SetActive(true);
        onPlaced?.Invoke();

        yield return new WaitForSeconds(delayBeforeLaunch);

        if (standardLaunch)
        {
            FindAnyObjectByType<WeatherController>()?.EndStorm();
            FindAnyObjectByType<TimeOfDay>()?.BlendTo(clearSkyPhase, clearSkyBlendDuration);
            placedRocket.GetComponent<RocketFlight>().Launch();
        }
        onLaunch?.Invoke();
    }
}
