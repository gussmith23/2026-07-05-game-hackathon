using System.Collections;
using UnityEngine;

/// <summary>
/// The whole opening, in one scene: the drive and its conversation, the arrival (the road
/// brakes, the camera swings round from behind the truck into the side-on gameplay view and
/// sunrise turns to morning), then the hand-over -- the character gets out and the truck
/// drives off.
/// </summary>
public class IntroSequence : MonoBehaviour
{
    [System.Serializable]
    public struct Line
    {
        [Tooltip("Index into Speakers.")]
        public int speaker;
        [TextArea] public string text;
    }

    [Header("Drive")]
    public TreadmillWorld world;
    [Tooltip("One balloon per character in the cab.")]
    public BalloonDialog[] speakers;
    [Tooltip("The conversation during the drive: any number of lines, advanced with Enter.")]
    public Line[] lines;
    public float delayBeforeFirstLine = 2f;
    public float pauseBetweenLines = 0.35f;
    [Tooltip("The house starts coming over the horizon when this line appears (it takes a while to arrive). Past the end = after the last line.")]
    public int beginArrivalAtLine = 3;

    [Header("Arrival")]
    [Tooltip("The chase camera; switching it off hands the shot to the gameplay camera (Cinemachine blends).")]
    public GameObject driveCamera;
    [Tooltip("Road distance left (world-chunk units) at which the camera starts swinging round.")]
    public float swingCameraAtDistance = 14f;
    [Tooltip("Should match the Cinemachine Brain's default blend time.")]
    public float cameraSwingDuration = 5f;
    [Tooltip("Things that belong to the gameplay view (e.g. the drifting clouds) and only appear once the camera starts to swing.")]
    public GameObject[] enableAtCameraSwing;
    public TimeOfDay timeOfDay;
    public string arrivalPhase = "Morning";
    public float timeOfDayBlendDuration = 7f;

    [Header("Hand-over")]
    public TruckSuspension truck;
    public BalloonDialog arrivalBalloon;
    [TextArea] public string arrivalText = "Well, here it is -- your home for the summer";
    public GameObject player;
    public Vector3 playerDropPosition;
    public float truckExitX = -22f;
    public float driveAwayDuration = 3f;

    IEnumerator Start()
    {
        if (player != null) player.SetActive(false);
        yield return new WaitForSeconds(delayBeforeFirstLine);

        for (int i = 0; i < lines.Length; i++)
        {
            if (i == beginArrivalAtLine) world.BeginArrival();
            bool lineWaiting = true;
            speakers[lines[i].speaker].Show(lines[i].text, () => lineWaiting = false);
            yield return new WaitUntil(() => !lineWaiting);
            yield return new WaitForSeconds(pauseBetweenLines);
        }
        world.BeginArrival();

        // Nearly there: swing the camera round and let the morning come up while the truck brakes.
        yield return new WaitUntil(() => world.HasArrived || world.RemainingDistance <= swingCameraAtDistance);
        if (driveCamera != null) driveCamera.SetActive(false);
        foreach (var go in enableAtCameraSwing) if (go != null) go.SetActive(true);
        if (timeOfDay != null) timeOfDay.BlendTo(arrivalPhase, timeOfDayBlendDuration);
        float swingEnds = Time.time + cameraSwingDuration;

        yield return new WaitUntil(() => world.HasArrived && Time.time >= swingEnds);

        bool waiting = true;
        arrivalBalloon.Show(arrivalText, () => waiting = false);
        yield return new WaitUntil(() => !waiting);

        if (player != null)
        {
            player.transform.position = playerDropPosition;
            player.SetActive(true);
        }

        yield return StartCoroutine(truck.DriveToX(truckExitX, driveAwayDuration));
    }
}
