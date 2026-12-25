using UnityEngine;

/// <summary>
/// The flood. Keeps the water's surface and the see-through sheet at the cut at one level, which
/// other scripts raise and lower. Also switches on the section cut (the world nearer the camera
/// than the cut is not drawn, so land and water are seen sliced open), and hands the water shader
/// the rain and the lamps whose light should streak across the surface.
/// </summary>
[ExecuteAlways]
public class FloodWater : MonoBehaviour
{
    [Tooltip("World height of the water's surface.")]
    public float level = -3.1f;
    [Tooltip("World height of the ground at the cut. At or below this the water is gone.")]
    public float groundY = -4.8f;
    [Tooltip("World Z of the cut. Nothing nearer the camera than this is drawn.")]
    public float sectionZ = -3.5f;
    [Range(0f, 1f)] public float rain = 1f;

    [Tooltip("The sheet seen from above. Moved to the level.")]
    public Transform surface;
    [Tooltip("The sheet we look through at the cut. Stretched from the ground to the level.")]
    public Transform section;

    [Tooltip("Shown only once the water is nearly gone: the puddles it leaves.")]
    public GameObject leftBehind;
    public float leftBehindDepth = 0.3f;

    [Tooltip("A land material, for the world's curvature (so a far lamp's reflection sits under it).")]
    public Material landMaterial;
    [Tooltip("Up to four lamps mirrored in the water.")]
    public Light[] glints;
    [Tooltip("How far across the water each lamp's reflection carries.")]
    public float glintReach = 60f;
    public float glintStrength = 0.6f;

    static readonly int SectionCut = Shader.PropertyToID("_SectionCut");
    static readonly int FloodRain = Shader.PropertyToID("_FloodRain");
    static readonly int GlintPos = Shader.PropertyToID("_FloodGlintPos");
    static readonly int GlintCol = Shader.PropertyToID("_FloodGlintCol");

    readonly Vector4[] glintPositions = new Vector4[4];
    readonly Vector4[] glintColors = new Vector4[4];

    public bool Drained => level <= groundY + 0.02f;

    void OnEnable() => Apply();

    void OnDisable()
    {
        // Other scenes share the land shader: leave it uncut.
        Shader.SetGlobalVector(SectionCut, Vector4.zero);
    }

    void OnValidate() => Apply();
    void LateUpdate() => Apply();

    void Apply()
    {
        if (!isActiveAndEnabled) return;
        Shader.SetGlobalVector(SectionCut, new Vector4(1f, sectionZ, 0f, 0f));
        Shader.SetGlobalFloat(FloodRain, rain);

        bool wet = !Drained;
        if (surface != null)
        {
            Vector3 p = surface.position;
            if (!Mathf.Approximately(p.y, level)) surface.position = new Vector3(p.x, level, p.z);
            if (Application.isPlaying && surface.gameObject.activeSelf != wet) surface.gameObject.SetActive(wet);
        }
        if (section != null)
        {
            Vector3 p = section.position;
            Vector3 s = section.localScale;
            float height = Mathf.Max(0.001f, level - groundY);
            if (!Mathf.Approximately(p.y, groundY) || !Mathf.Approximately(s.y, height))
            {
                section.position = new Vector3(p.x, groundY, p.z);
                section.localScale = new Vector3(s.x, height, s.z);
            }
            if (Application.isPlaying && section.gameObject.activeSelf != wet) section.gameObject.SetActive(wet);
        }

        if (leftBehind != null && Application.isPlaying)
        {
            bool show = level < groundY + leftBehindDepth;
            if (leftBehind.activeSelf != show) leftBehind.SetActive(show);
        }

        Vector4 curvature = landMaterial != null ? landMaterial.GetVector("_Curvature") : Vector4.zero;
        Vector4 origin = landMaterial != null ? landMaterial.GetVector("_CurveOrigin") : Vector4.zero;
        for (int i = 0; i < 4; i++)
        {
            Light lamp = glints != null && i < glints.Length ? glints[i] : null;
            if (lamp == null || !lamp.isActiveAndEnabled)
            {
                glintPositions[i] = new Vector4(0f, -1000f, 0f, 1f);
                glintColors[i] = Vector4.zero;
                continue;
            }
            // The world is drawn bent, so the lamp is seen lower than it stands.
            Vector3 p = lamp.transform.position;
            float dx = p.x - origin.x, dz = p.z - origin.y;
            p.y -= curvature.x * dz * dz + curvature.y * dx * dx;
            glintPositions[i] = new Vector4(p.x, p.y, p.z, glintReach);
            glintColors[i] = (Vector4)(lamp.color.linear * (lamp.intensity * glintStrength));
        }
        Shader.SetGlobalVectorArray(GlintPos, glintPositions);
        Shader.SetGlobalVectorArray(GlintCol, glintColors);
    }
}
