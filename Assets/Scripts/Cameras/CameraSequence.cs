using System.Collections;
using UnityEngine;

/// <summary>
/// The cameras vignette: she straps a camera to the rocket and watches its pictures arrive on
/// her phone as it climbs. Everything up to the launch is the ordinary place (pickup, workbench,
/// ladder, roof arrow); this takes over when the arrow launches the rocket.
/// The pictures are stills: the rocket's camera is switched on for a single frame each time.
/// </summary>
public class CameraSequence : MonoBehaviour
{
    public ScreenFade fade;
    public float fadeInDuration = 2f;

    [Header("The rocket's camera")]
    public Transform rocket;
    [Tooltip("Looks down from the rocket into the phone's picture. Authored switched off; it is switched on for one frame per still.")]
    public Camera rocketCamera;
    [Tooltip("How far the view tips off straight-down as the rocket wobbles, in degrees.")]
    public float tilt = 9f;
    [Tooltip("How fast the view turns as the rocket spins, in degrees per second.")]
    public float spin = 40f;
    [Tooltip("Seconds between pictures.")]
    public float stillInterval = 1.1f;

    [Header("The wide shot")]
    [Tooltip("Switched on when the rocket is set down, so the view pulls back to take in the cloud before it goes (Cinemachine blends to it).")]
    public GameObject wideCamera;

    [Header("Her phone")]
    [Tooltip("Looks down at the phone from her head. Its picture fills the panel. Authored switched off.")]
    public Camera phoneCamera;
    [Tooltip("The third of the screen that shows the phone camera's picture. Authored switched off, in its shown position; it slides in from the right.")]
    public RectTransform phonePanel;
    [Tooltip("Her. The phone camera sits at her head.")]
    public Transform head;
    public Vector3 headOffset = new Vector3(0f, 0.55f, 0.2f);
    [Tooltip("Which way the phone camera looks: pitch down, turn, roll.")]
    public Vector3 lookEuler = new Vector3(52f, -10f, 0f);
    [Tooltip("The hand and phone, a child of the phone camera, authored in its held-up position.")]
    public Transform phone;
    [Tooltip("Where it waits out of frame before the launch, relative to its held-up position.")]
    public Vector3 loweredOffset = new Vector3(0.03f, -0.3f, 0f);
    public float raiseDuration = 1.2f;
    [Tooltip("How much the held phone drifts about.")]
    public float handSway = 0.006f;
    public Renderer phoneScreen;
    public AudioSource shutterSound;
    public AudioSource staticSound;

    [Header("Cloud")]
    [Tooltip("Height at which the pictures start to haze over.")]
    public float cloudBase = 30f;
    [Tooltip("Height by which the picture is all cloud and the link breaks up.")]
    public float cloudDeep = 42f;
    [Tooltip("Seconds of static and dropouts before the phone settles on the last picture.")]
    public float breakupDuration = 5f;
    [Tooltip("Optional: the research station on the horizon, which fires as the rocket enters the cloud.")]
    public StationFiring station;

    [Header("The truck, passing while the rocket climbs")]
    public TruckSuspension truck;
    public float truckDriveToX = 40f;
    public float truckDriveDuration = 14f;

    [Header("Ending")]
    public float holdDuration = 5f;
    public float fadeOutDuration = 3f;

    static readonly int BlinkId = Shader.PropertyToID("_Blink");
    static readonly int StaticId = Shader.PropertyToID("_Static");
    static readonly int DropoutId = Shader.PropertyToID("_Dropout");
    static readonly int HazeId = Shader.PropertyToID("_Haze");

    MaterialPropertyBlock block;
    Vector3 heldPosition;
    Quaternion heldRotation;
    float raised;       // 0 = out of frame, 1 = held up
    float blink, noise, dropout, haze;
    bool launched;
    float seed;

    Rigidbody2D rocketBody;

    void Awake()
    {
        block = new MaterialPropertyBlock();
        rocketBody = rocket.GetComponent<Rigidbody2D>();
        heldPosition = phone.localPosition;
        heldRotation = phone.localRotation;
        seed = Random.value * 100f;
        noise = 1f;     // nothing received yet
        PlacePhone();
        ApplyScreen();
    }

    IEnumerator Start()
    {
        if (fade != null) yield return StartCoroutine(fade.FadeTo(Color.clear, fadeInDuration));
    }

    /// <summary>Called by the roof arrow the moment the rocket is set down.</summary>
    public void OnRocketPlaced()
    {
        if (wideCamera != null) wideCamera.SetActive(true);
        // The truck is already under way, far down the road, by the time the rocket can see it.
        if (truck != null) StartCoroutine(truck.DriveToX(truckDriveToX, truckDriveDuration));
    }

    /// <summary>Called by the roof arrow as the rocket leaves.</summary>
    public void OnRocketLaunched()
    {
        if (launched) return;
        launched = true;
        StartCoroutine(Play());
    }

    IEnumerator Play()
    {
        StartCoroutine(RaisePhone());

        // Pictures on the way up, hazing over as it nears the cloud.
        float highest = rocket.position.y;
        while (true)
        {
            float height = rocket.position.y;
            float depth = Mathf.InverseLerp(cloudBase, cloudDeep, height);
            bool fallingBack = height < highest - 1.5f;
            highest = Mathf.Max(highest, height);
            if (depth >= 1f || fallingBack) break;
            yield return StartCoroutine(TakeStill(depth));
            yield return new WaitForSeconds(stillInterval);
        }

        // In the cloud the link comes and goes, then it is gone; the last picture stays.
        if (staticSound != null) staticSound.Play();
        if (station != null) station.Fire();
        for (float t = 0f; t < breakupDuration; t += Time.deltaTime)
        {
            float f = t / breakupDuration;
            float burst = Mathf.PerlinNoise(seed, Time.time * 3.5f);
            noise = Mathf.Clamp01(Mathf.Sin(f * Mathf.PI) * (0.35f + 0.9f * burst));
            dropout = burst > 0.62f ? 1f : 0f;
            if (staticSound != null) staticSound.volume = noise;
            yield return null;
        }
        noise = 0.04f;
        dropout = 0f;
        if (staticSound != null) staticSound.Stop();

        yield return new WaitForSeconds(holdDuration);
        if (fade != null) yield return StartCoroutine(fade.FadeTo(Color.black, fadeOutDuration));
    }

    IEnumerator TakeStill(float depth)
    {
        float turn = Time.time * spin;
        Vector2 lean = new Vector2(Mathf.PerlinNoise(seed + 3f, Time.time * 0.9f) - 0.5f, Mathf.PerlinNoise(seed + 9f, Time.time * 0.9f) - 0.5f) * 2f * tilt;
        // The camera rides the rocket and looks back down its tail, so as the rocket arcs over, the view
        // swings out across the country behind it.
        Vector2 heading = rocketBody != null ? rocketBody.linearVelocity : Vector2.up;
        Vector3 back = heading.sqrMagnitude > 0.01f ? -(Vector3)heading.normalized : Vector3.down;
        rocketCamera.transform.SetPositionAndRotation(rocket.position, Quaternion.LookRotation(back, Vector3.forward) * Quaternion.Euler(lean.x, lean.y, turn));
        rocketCamera.enabled = true;
        yield return new WaitForEndOfFrame();
        rocketCamera.enabled = false;

        haze = depth;
        noise = 0.04f + 0.25f * depth;
        if (shutterSound != null) shutterSound.Play();
        for (blink = 1f; blink > 0f; blink -= Time.deltaTime / 0.25f) yield return null;
        blink = 0f;
    }

    IEnumerator RaisePhone()
    {
        phoneCamera.enabled = true;
        phonePanel.gameObject.SetActive(true);
        float width = phonePanel.rect.width;
        for (float t = 0f; t < 1f; t += Time.deltaTime / raiseDuration)
        {
            raised = t * t * (3f - 2f * t);
            phonePanel.anchoredPosition = new Vector2(width * (1f - Mathf.Clamp01(raised * 1.6f)), 0f);
            yield return null;
        }
        raised = 1f;
        phonePanel.anchoredPosition = Vector2.zero;
    }

    void LateUpdate()
    {
        if (phoneCamera.enabled)
            phoneCamera.transform.SetPositionAndRotation(head.position + headOffset, Quaternion.Euler(lookEuler));
        PlacePhone();
        ApplyScreen();
    }

    void PlacePhone()
    {
        Vector3 sway = new Vector3(Mathf.PerlinNoise(seed, Time.time * 0.6f) - 0.5f, Mathf.PerlinNoise(seed + 5f, Time.time * 0.5f) - 0.5f, 0f) * 2f * handSway;
        phone.localPosition = heldPosition + loweredOffset * (1f - raised) + sway * raised;
        phone.localRotation = heldRotation * Quaternion.Euler(0f, 0f, sway.x / Mathf.Max(handSway, 1e-5f) * 1.5f);
    }

    void ApplyScreen()
    {
        phoneScreen.GetPropertyBlock(block);
        block.SetFloat(BlinkId, blink);
        block.SetFloat(StaticId, noise);
        block.SetFloat(DropoutId, dropout);
        block.SetFloat(HazeId, haze);
        phoneScreen.SetPropertyBlock(block);
    }
}
