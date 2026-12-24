using UnityEngine;

/// <summary>
/// The drive is a treadmill: the truck stays put and these chunks slide past it along this
/// object's local -Z. A chunk that falls far enough behind is moved to the front of the line,
/// so the road is endless and the drive can last as long as the dialog needs.
///
/// BeginArrival() ends the drive: the home location is switched on far ahead (out of sight
/// past the curve of the horizon), rides in with the road, and the whole thing brakes so the
/// location comes to rest exactly at its authored position.
/// </summary>
public class TreadmillWorld : MonoBehaviour
{
    [Tooltip("Identical-length pieces of road + scenery, laid end to end along local Z.")]
    public Transform[] chunks;
    public float chunkLength = 40f;
    [Tooltip("Cruising road speed, in local units (metres) per second.")]
    public float speed = 11f;
    [Tooltip("A chunk whose origin falls behind this local Z is recycled to the front.")]
    public float recycleBehindZ = -60f;

    [Header("Arrival")]
    [Tooltip("Everything that makes up the place we arrive at. Authored (inactive) at its final position; switched on by BeginArrival().")]
    public Transform location;
    [Tooltip("Local Z the 'home' chunk's origin must end up at, so the location sits in the middle of that chunk.")]
    public float homeChunkRestZ = 6.67f;
    [Tooltip("Children of the home chunk (by name) to switch off, e.g. the fence where the house stands.")]
    public string[] hideOnHomeChunk = { "FenceRight", "FenceLeft" };
    [Tooltip("Children to switch off on the chunk just before home (where the truck stops), e.g. the near fence that would stand between the gameplay camera and the road.")]
    public string[] hideOnChunkBeforeHome = { "FenceLeft" };
    [Tooltip("Distance (local units) over which the road brakes to a stop.")]
    public float brakeDistance = 45f;

    /// <summary>Current road speed in local units per second (0 once arrived).</summary>
    public float CurrentSpeed { get; private set; }
    /// <summary>Current road speed in world units per second.</summary>
    public float CurrentWorldSpeed => CurrentSpeed * transform.lossyScale.z;
    public bool IsArriving { get; private set; }
    public bool HasArrived { get; private set; }
    /// <summary>Local distance still to travel before the location is home. Only meaningful while arriving.</summary>
    public float RemainingDistance { get; private set; }

    Vector3 locationRestPosition;

    void Awake()
    {
        CurrentSpeed = speed;
    }

    public void BeginArrival()
    {
        if (IsArriving || HasArrived) return;

        // The farthest chunk ahead is beyond the horizon; it becomes the one the house stands on.
        Transform home = chunks[0];
        foreach (var chunk in chunks)
            if (chunk.localPosition.z > home.localPosition.z) home = chunk;
        Transform beforeHome = null;
        foreach (var chunk in chunks)
            if (Mathf.Abs(chunk.localPosition.z - (home.localPosition.z - chunkLength)) < 0.5f) beforeHome = chunk;
        HideChildren(home, hideOnHomeChunk);
        if (beforeHome != null) HideChildren(beforeHome, hideOnChunkBeforeHome);

        RemainingDistance = home.localPosition.z - homeChunkRestZ;
        IsArriving = true;

        if (location != null)
        {
            locationRestPosition = location.position;
            location.position = locationRestPosition + transform.TransformVector(0f, 0f, RemainingDistance);
            location.gameObject.SetActive(true);
        }
    }

    /// <summary>
    /// Lays the road out exactly as it is once the drive has arrived, without driving there.
    /// For scenes that just take place at the house: run it once from the component's context
    /// menu, save the scene, and leave this component disabled.
    /// </summary>
    [ContextMenu("Snap To Arrived Layout")]
    public void SnapToArrived()
    {
        Transform home = chunks[0];
        foreach (var chunk in chunks)
            if (chunk.localPosition.z > home.localPosition.z) home = chunk;
        float shift = home.localPosition.z - homeChunkRestZ;
        float homeZ = home.localPosition.z;
        float loopLength = chunkLength * chunks.Length;
        foreach (var chunk in chunks)
        {
            if (Mathf.Abs(chunk.localPosition.z - (homeZ - chunkLength)) < 0.5f) HideChildren(chunk, hideOnChunkBeforeHome);
            var p = chunk.localPosition;
            p.z -= shift;
            while (p.z < recycleBehindZ) p.z += loopLength;
            chunk.localPosition = p;
        }
        HideChildren(home, hideOnHomeChunk);
    }

    static void HideChildren(Transform chunk, string[] names)
    {
        foreach (var childName in names)
        {
            var child = chunk.Find(childName);
            if (child != null) child.gameObject.SetActive(false);
        }
    }

    void Update()
    {
        if (HasArrived) return;

        float step;
        if (IsArriving)
        {
            // Constant deceleration over the last brakeDistance; the floor keeps it from crawling forever.
            CurrentSpeed = Mathf.Max(speed * Mathf.Sqrt(Mathf.Clamp01(RemainingDistance / brakeDistance)), 0.25f);
            step = Mathf.Min(CurrentSpeed * Time.deltaTime, RemainingDistance);
            RemainingDistance -= step;
        }
        else
        {
            CurrentSpeed = speed;
            step = CurrentSpeed * Time.deltaTime;
        }

        float loopLength = chunkLength * chunks.Length;
        foreach (var chunk in chunks)
        {
            var p = chunk.localPosition;
            p.z -= step;
            if (p.z < recycleBehindZ) p.z += loopLength;
            chunk.localPosition = p;
        }

        if (IsArriving)
        {
            if (location != null)
                location.position = locationRestPosition + transform.TransformVector(0f, 0f, RemainingDistance);
            if (RemainingDistance <= 0f)
            {
                IsArriving = false;
                HasArrived = true;
                CurrentSpeed = 0f;
            }
        }
    }
}
