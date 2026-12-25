using UnityEngine;

/// <summary>
/// Makes the curved world's unbent point travel with a camera. The world's bend normally keeps one
/// fixed spot level (where the house is); with this in a scene, that spot moves by however far the
/// target has moved since the scene began, so a camera flying off across the fields always has
/// level ground beneath it while the land ahead and behind falls away.
///
/// Only scenes that contain this component are affected: the shift is a global shader value that
/// is zero by default and is put back to zero when this is switched off.
/// </summary>
public class CurveFollowsCamera : MonoBehaviour
{
    [Tooltip("The camera (or camera rig) whose travel the bend follows.")]
    public Transform target;

    static readonly int CurveFollow = Shader.PropertyToID("_CurveFollow");
    Vector3 start;

    void OnEnable()
    {
        start = target.position;
        Shader.SetGlobalVector(CurveFollow, Vector4.zero);
    }

    void LateUpdate()
    {
        Vector3 moved = target.position - start;
        Shader.SetGlobalVector(CurveFollow, new Vector4(moved.x, moved.z, 0f, 0f));
    }

    void OnDisable()
    {
        Shader.SetGlobalVector(CurveFollow, Vector4.zero);
    }
}
