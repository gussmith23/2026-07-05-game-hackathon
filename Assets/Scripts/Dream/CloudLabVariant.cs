using UnityEngine;

/// <summary>One cloud design under comparison in the cloud lab, with the verdict on it.</summary>
public class CloudLabVariant : MonoBehaviour
{
    [Tooltip("What is different about this design.")]
    public string design;
    [Tooltip("1 = favourite. 0 = not ranked.")]
    [Range(0, 9)] public int rank;
    [TextArea(2, 6)] public string notes;
}
