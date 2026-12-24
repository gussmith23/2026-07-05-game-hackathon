using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Window > Cloud Lab. Lists the cloud designs in the open scene side by side: a rank and notes
/// per design, a moonlit / daytime switch, a flash you can hold on while looking, and (hidden
/// unless asked for) live sliders for each one's material.
/// "Save feedback" writes everything to CloudLab/feedback.json in the project folder, which is
/// what the next round of designs is made from.
/// </summary>
public class CloudLabWindow : EditorWindow
{
    const string ScenePath = "Assets/Scenes/CloudLab.unity";
    Vector2 scroll;
    string lastSaved;
    bool showSettings;      // the sliders are optional; ranking and notes are the main thing

    [MenuItem("Window/Cloud Lab")]
    static void Open() => GetWindow<CloudLabWindow>("Cloud Lab");

    void OnHierarchyChange() => Repaint();

    void OnGUI()
    {
        var lab = FindAnyObjectByType<CloudLab>();
        if (lab == null)
        {
            EditorGUILayout.HelpBox("The open scene is not the cloud lab.", MessageType.Info);
            if (GUILayout.Button("Open the cloud lab scene") && EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                EditorSceneManager.OpenScene(ScenePath);
            return;
        }

        var variants = lab.GetComponentsInChildren<CloudLabVariant>().OrderBy(v => v.transform.position.x).ToArray();
        var storm = FindAnyObjectByType<LightningFlicker>();

        EditorGUILayout.LabelField("Round " + lab.round + "  (designs left to right as in the scene)", EditorStyles.boldLabel);
        if (lab.sun != null)
        {
            int now = lab.daytime ? 1 : 0;
            int pick = GUILayout.Toolbar(now, new[] { "Moonlit", "Daytime" }, GUILayout.Height(24));
            if (pick != now) ApplyLook(lab, pick == 1);
        }
        if (storm != null)
        {
            EditorGUI.BeginChangeCheck();
            float flash = EditorGUILayout.Slider(new GUIContent("Hold a flash", "0 = moonlight only. Drag up to see the clouds lit from inside."), storm.previewFlash, 0f, 1f);
            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(storm, "Cloud lab flash");
                storm.previewFlash = flash;
                EditorUtility.SetDirty(storm);
                storm.Refresh();
                EditorApplication.QueuePlayerLoopUpdate();
                SceneView.RepaintAll();
            }
        }

        showSettings = EditorGUILayout.ToggleLeft("Show fine-tuning sliders (optional)", showSettings);

        scroll = EditorGUILayout.BeginScrollView(scroll);
        EditorGUILayout.BeginHorizontal();
        foreach (var v in variants) DrawVariant(v, variants);
        EditorGUILayout.EndHorizontal();
        EditorGUILayout.EndScrollView();

        EditorGUILayout.LabelField("Overall notes");
        EditorGUI.BeginChangeCheck();
        string overall = EditorGUILayout.TextArea(lab.overallNotes, GUILayout.MinHeight(48));
        if (EditorGUI.EndChangeCheck()) { Undo.RecordObject(lab, "Cloud lab notes"); lab.overallNotes = overall; EditorUtility.SetDirty(lab); }

        if (GUILayout.Button("Save feedback", GUILayout.Height(30))) Save(lab, variants);
        if (!string.IsNullOrEmpty(lastSaved)) EditorGUILayout.HelpBox("Saved to " + lastSaved, MessageType.None);
    }

    /// <summary>Switches the lab scene's sun, sky, fog and ambient light to the day or night set-up.</summary>
    public static void ApplyLook(CloudLab lab, bool daytime)
    {
        var look = daytime ? lab.day : lab.night;
        Undo.RecordObjects(new Object[] { lab, lab.sun, lab.sun.transform }, "Cloud lab lighting");
        lab.daytime = daytime;
        lab.sun.transform.rotation = Quaternion.Euler(look.lightEuler);
        lab.sun.color = look.lightColor;
        lab.sun.intensity = look.lightIntensity;
        var storm = FindAnyObjectByType<LightningFlicker>();
        if (storm != null) storm.RecaptureLight();      // in Play mode it would otherwise put the old light back
        if (lab.post != null) { Undo.RecordObject(lab.post, "Cloud lab lighting"); lab.post.weight = look.postWeight; EditorUtility.SetDirty(lab.post); }
        if (look.sky != null) RenderSettings.skybox = look.sky;
        RenderSettings.fogColor = look.fogColor;
        RenderSettings.fogDensity = look.fogDensity;
        RenderSettings.ambientSkyColor = look.ambientSky;
        RenderSettings.ambientEquatorColor = look.ambientEquator;
        RenderSettings.ambientGroundColor = look.ambientGround;
        foreach (var label in lab.GetComponentsInChildren<TextMesh>()) { Undo.RecordObject(label, "Cloud lab lighting"); label.color = look.labelColor; EditorUtility.SetDirty(label); }
        DynamicGI.UpdateEnvironment();
        EditorUtility.SetDirty(lab);
        EditorUtility.SetDirty(lab.sun);
        if (!Application.isPlaying) EditorSceneManager.MarkSceneDirty(lab.gameObject.scene);    // not allowed while playing
        EditorApplication.QueuePlayerLoopUpdate();
        SceneView.RepaintAll();
    }

    void DrawVariant(CloudLabVariant v, CloudLabVariant[] all)
    {
        EditorGUILayout.BeginVertical("box", GUILayout.MinWidth(250));
        EditorGUILayout.LabelField(v.name, EditorStyles.boldLabel);
        EditorGUILayout.LabelField(v.design, EditorStyles.wordWrappedMiniLabel);

        EditorGUI.BeginChangeCheck();
        int rank = EditorGUILayout.IntPopup("Rank", v.rank, new[] { "not ranked", "1st", "2nd", "3rd", "4th" }, new[] { 0, 1, 2, 3, 4 });
        string notes = EditorGUILayout.TextArea(v.notes, GUILayout.MinHeight(40));
        if (EditorGUI.EndChangeCheck()) { Undo.RecordObject(v, "Cloud lab verdict"); v.rank = rank; v.notes = notes; EditorUtility.SetDirty(v); }

        var renderer = v.GetComponent<MeshRenderer>();
        var mat = renderer != null ? renderer.sharedMaterial : null;
        if (mat != null && showSettings)
        {
            EditorGUILayout.Space(4);
            var shader = mat.shader;
            for (int i = 0; i < shader.GetPropertyCount(); i++)
            {
                string prop = shader.GetPropertyName(i);
                var label = new GUIContent(shader.GetPropertyDescription(i));
                EditorGUI.BeginChangeCheck();
                switch (shader.GetPropertyType(i))
                {
                    case ShaderPropertyType.Range:
                        var lim = shader.GetPropertyRangeLimits(i);
                        float r = EditorGUILayout.Slider(label, mat.GetFloat(prop), lim.x, lim.y);
                        if (EditorGUI.EndChangeCheck()) { Undo.RecordObject(mat, "Cloud lab tune"); mat.SetFloat(prop, r); EditorUtility.SetDirty(mat); }
                        break;
                    case ShaderPropertyType.Float:
                        float f = EditorGUILayout.FloatField(label, mat.GetFloat(prop));
                        if (EditorGUI.EndChangeCheck()) { Undo.RecordObject(mat, "Cloud lab tune"); mat.SetFloat(prop, f); EditorUtility.SetDirty(mat); }
                        break;
                    case ShaderPropertyType.Color:
                        bool hdr = (shader.GetPropertyFlags(i) & ShaderPropertyFlags.HDR) != 0;
                        Color c = EditorGUILayout.ColorField(label, mat.GetColor(prop), true, false, hdr);
                        if (EditorGUI.EndChangeCheck()) { Undo.RecordObject(mat, "Cloud lab tune"); mat.SetColor(prop, c); EditorUtility.SetDirty(mat); }
                        break;
                    default:
                        EditorGUI.EndChangeCheck();
                        break;
                }
            }
            if (GUILayout.Button("Copy these settings to the others"))
            {
                foreach (var other in all)
                {
                    var om = other.GetComponent<MeshRenderer>().sharedMaterial;
                    if (other == v || om == null || om.shader != mat.shader) continue;
                    Undo.RecordObject(om, "Cloud lab copy settings");
                    om.CopyPropertiesFromMaterial(mat);
                    EditorUtility.SetDirty(om);
                }
            }
        }
        EditorGUILayout.EndVertical();
    }

    [System.Serializable] class Feedback { public int round; public string savedAt; public string lookingAt; public string overallNotes; public List<VariantFeedback> designs = new List<VariantFeedback>(); }
    [System.Serializable] class VariantFeedback { public string name, design, mesh, material, shader; public int rank; public string notes; public List<Setting> settings = new List<Setting>(); }
    [System.Serializable] class Setting { public string property, label, value; }

    void Save(CloudLab lab, CloudLabVariant[] variants)
    {
        var fb = new Feedback { round = lab.round, savedAt = System.DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"), lookingAt = lab.daytime ? "daytime" : "moonlit", overallNotes = lab.overallNotes };
        foreach (var v in variants)
        {
            var mat = v.GetComponent<MeshRenderer>().sharedMaterial;
            var filter = v.GetComponent<MeshFilter>();
            var vf = new VariantFeedback { name = v.name, design = v.design, rank = v.rank, notes = v.notes,
                mesh = filter != null && filter.sharedMesh != null ? filter.sharedMesh.name : "", material = mat != null ? mat.name : "", shader = mat != null ? mat.shader.name : "" };
            if (mat != null)
            {
                var shader = mat.shader;
                for (int i = 0; i < shader.GetPropertyCount(); i++)
                {
                    string prop = shader.GetPropertyName(i);
                    var type = shader.GetPropertyType(i);
                    string value = type == ShaderPropertyType.Color ? mat.GetColor(prop).ToString("F3")
                        : type == ShaderPropertyType.Range || type == ShaderPropertyType.Float ? mat.GetFloat(prop).ToString("F3") : null;
                    if (value != null) vf.settings.Add(new Setting { property = prop, label = shader.GetPropertyDescription(i), value = value });
                }
            }
            fb.designs.Add(vf);
        }
        string dir = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "CloudLab");
        Directory.CreateDirectory(dir);
        string path = Path.Combine(dir, "feedback.json");
        File.WriteAllText(path, JsonUtility.ToJson(fb, true));
        File.WriteAllText(Path.Combine(dir, "feedback-round-" + lab.round + ".json"), JsonUtility.ToJson(fb, true));
        AssetDatabase.SaveAssets();
        if (!Application.isPlaying) EditorSceneManager.SaveOpenScenes();    // not allowed while playing; the feedback file is written either way
        lastSaved = path;
    }
}
