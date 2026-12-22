using System;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;

/// <summary>
/// A dialog "balloon" that behaves like a real helium balloon on a string tied to the
/// speaking character. Its motion is driven entirely by the physics engine: constant
/// buoyancy lifts it, a spring joint (the "string") tethers it to an anchor that tracks
/// the character, and rigidbody constraints keep it rigid toward the screen (frozen Z
/// position + X/Y rotation) so it only translates and rolls within the screen plane --
/// swinging and bobbing on its own as the character moves. A line that needs acknowledging
/// is advanced with Enter.
/// </summary>
[RequireComponent(typeof(Rigidbody))]
public class BalloonDialog : MonoBehaviour
{
    [Header("Wiring")]
    public GameObject balloonRoot;   // the visible balloon (canvas), hidden when idle
    public Text dialogText;
    [Tooltip("The character the string is tied to (truck, player, ...).")]
    public Transform target;
    [Tooltip("Where on the character the string attaches, world offset from the target.")]
    public Vector3 tieOffset = new Vector3(0f, 0.6f, 0f);
    [Tooltip("Kinematic body the string's far end is pinned to; moved to target+tieOffset each step.")]
    public Rigidbody anchorBody;
    [Tooltip("Optional line drawn from the tie point to the balloon, i.e. the visible string.")]
    public LineRenderer stringLine;

    [Header("Prototype")]
    [Tooltip("Keep the balloon permanently visible (ignoring Show/Hide and the continue key) so its physics can be evaluated in Play mode. Turn off for real dialog use.")]
    public bool previewMode;

    [Header("Balloon physics")]
    [Tooltip("Upward acceleration (no gravity is used) -- the helium that keeps the string taut. Authored for a full-size balloon; multiplied by the balloon's scale.")]
    public float buoyancy = 7f;

    // A balloon can be scaled down to fit a smaller scene; its lift and rest offsets shrink with it.
    float Scale => transform.lossyScale.y;

    Action onContinue;
    Rigidbody rb;
    bool hideOnContinue = true;
    // The balloon's authored facing (it can be turned toward an angled camera); Show() settles
    // back to this rather than to world identity.
    Quaternion restRotation;

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        restRotation = transform.rotation;
        // Gravity off, damping and the constraints that keep it swinging in the screen plane
        // (frozen depth + tilt) are all set on the Rigidbody component itself.

        if (previewMode)
        {
            if (balloonRoot != null) balloonRoot.SetActive(true);
        }
        else
        {
            Hide();
        }
    }

    void Update()
    {
        if (previewMode || onContinue == null) return;
        if (Keyboard.current != null &&
            (Keyboard.current.enterKey.wasPressedThisFrame || Keyboard.current.numpadEnterKey.wasPressedThisFrame))
        {
            Continue();
        }
    }

    void FixedUpdate()
    {
        if (balloonRoot == null || !balloonRoot.activeSelf) return;

        // Keep the string's far end pinned to the character's tie point. MovePosition so the
        // joint sees a proper velocity when the character moves, which is what tugs the balloon.
        if (target != null && anchorBody != null)
            anchorBody.MovePosition(target.position + tieOffset);

        // Helium: a steady upward push floats the balloon and keeps its string taut.
        rb.AddForce(Vector3.up * (buoyancy * Scale), ForceMode.Acceleration);
    }

    void LateUpdate()
    {
        if (stringLine == null) return;
        if (balloonRoot != null && !balloonRoot.activeSelf) { stringLine.enabled = false; return; }
        stringLine.enabled = true;
        stringLine.positionCount = 2;
        Vector3 tie = anchorBody != null ? anchorBody.position
                     : (target != null ? target.position + tieOffset : transform.position);
        // Attach visually at the balloon's rolled-with-it base.
        stringLine.SetPosition(0, tie);
        stringLine.SetPosition(1, transform.position - transform.up * (0.45f * Scale));
    }

    // With a callback the balloon waits for Enter to acknowledge the line; with none it just
    // floats there until Hide() is called.
    public void Show(string text, Action onContinueCallback)
    {
        Show(text, onContinueCallback, true);
    }

    // hideAfterContinue=false: the balloon stays up after the line is acknowledged (e.g. the
    // intro balloon rides away with the truck).
    public void Show(string text, Action onContinueCallback, bool hideAfterContinue)
    {
        hideOnContinue = hideAfterContinue;
        if (dialogText != null) dialogText.text = text;
        onContinue = onContinueCallback;
        if (balloonRoot != null) balloonRoot.SetActive(true);
        // Reset to a settled state above the tie point so it doesn't sling in from stale physics.
        if (target != null)
        {
            Vector3 tie = target.position + tieOffset;
            if (anchorBody != null) anchorBody.position = tie;
            if (rb != null)
            {
                rb.position = tie + Vector3.up * (0.9f * Scale);
                transform.position = rb.position;
                rb.rotation = restRotation;
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
            }
        }
    }

    public void Hide()
    {
        if (balloonRoot != null) balloonRoot.SetActive(false);
        if (stringLine != null) stringLine.enabled = false;
    }

    void Continue()
    {
        if (onContinue == null || balloonRoot == null || !balloonRoot.activeSelf) return;
        var callback = onContinue;
        onContinue = null;
        if (hideOnContinue) Hide();
        callback.Invoke();
    }
}
