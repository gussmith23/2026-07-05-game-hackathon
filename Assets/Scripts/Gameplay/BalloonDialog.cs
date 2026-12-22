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
/// swinging and bobbing on its own as the character moves. Drop-in API-compatible with
/// DialogBox (Show/Hide + X/Enter to continue).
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
    [Tooltip("Upward acceleration (no gravity is used) -- the helium that keeps the string taut.")]
    public float buoyancy = 7f;
    public float linearDamping = 1.4f;
    public float angularDamping = 2.5f;

    Action onContinue;
    Rigidbody rb;
    bool dismissable = true;

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        rb.useGravity = false;
        rb.linearDamping = linearDamping;
        rb.angularDamping = angularDamping;
        // Rigid toward the screen: no Z translation, no X/Y tilt away from camera -- leaving
        // only in-plane movement (X/Y) and in-plane roll (Z), which is where the swing lives.
        rb.constraints = RigidbodyConstraints.FreezePositionZ
                       | RigidbodyConstraints.FreezeRotationX
                       | RigidbodyConstraints.FreezeRotationY;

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
        if (previewMode || !dismissable) return;
        if (balloonRoot != null && balloonRoot.activeSelf && Keyboard.current != null &&
            (Keyboard.current.xKey.wasPressedThisFrame || Keyboard.current.enterKey.wasPressedThisFrame))
        {
            HandleContinue();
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
        rb.AddForce(Vector3.up * buoyancy, ForceMode.Acceleration);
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
        stringLine.SetPosition(1, transform.position - transform.up * 0.45f);
    }

    public void Show(string text, Action onContinueCallback)
    {
        Show(text, onContinueCallback, true);
    }

    // dismissable=false: the balloon ignores the continue key and stays up until Hide() is
    // called (e.g. it appears with the intro dialog and simply rides away with the truck).
    public void Show(string text, Action onContinueCallback, bool canDismiss)
    {
        dismissable = canDismiss;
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
                rb.position = tie + Vector3.up * 0.9f;
                rb.rotation = Quaternion.identity;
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

    void HandleContinue()
    {
        if (balloonRoot == null || !balloonRoot.activeSelf) return;
        var callback = onContinue;
        onContinue = null;
        Hide();
        callback?.Invoke();
    }
}
