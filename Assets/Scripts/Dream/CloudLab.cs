using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Root of the cloud lab scene: which round of designs this is, overall notes on it, and the two
/// lighting set-ups (moonlit and daytime) the Cloud Lab window switches the scene between.
/// </summary>
public class CloudLab : MonoBehaviour
{
    [System.Serializable]
    public class Look
    {
        public Material sky;
        public Vector3 lightEuler;
        public Color lightColor = Color.white;
        public float lightIntensity = 1f;
        public Color fogColor = Color.white;
        public float fogDensity = 0.003f;
        public Color ambientSky = Color.white;
        public Color ambientEquator = Color.gray;
        public Color ambientGround = Color.gray;
        [Range(0f, 1f)] public float postWeight = 1f;
        public Color labelColor = Color.white;
    }

    public int round = 1;
    [TextArea(3, 8)] public string overallNotes;

    [Header("Lighting set-ups")]
    public bool daytime;
    public Light sun;
    public Volume post;
    public Look night = new Look();
    public Look day = new Look();
}
