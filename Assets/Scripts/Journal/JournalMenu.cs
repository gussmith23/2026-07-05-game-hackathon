using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// The way in: she holds her journal open at its index. Clicking an entry starts her turning
/// pages while the picture fades out, and the scene that entry names is loaded. A small object
/// goes along (JournalReturn) and brings the player back here when that scene has ended.
/// </summary>
public class JournalMenu : MonoBehaviour
{
    public ScreenFade fade;
    public float fadeInDuration = 1.5f;

    [Tooltip("The scene each index entry opens, in the order the entries call Choose(0), Choose(1)...")]
    public string[] scenes;

    [Header("Turning pages")]
    [Tooltip("The loose sheets, top one first. Each is hinged on the spine at its own origin.")]
    public Transform[] sheets;
    [Tooltip("The spine, in a sheet's own space.")]
    public Vector3 turnAxis = Vector3.forward;
    [Tooltip("Which way round the hinge turns a sheet from the right page over to the left: 1 or -1.")]
    public float turnDirection = 1f;
    public float turnDuration = 0.5f;
    public float turnStagger = 0.34f;
    [Tooltip("Each sheet comes to rest a little short of flat, and a little shorter than the one before.")]
    public float restAngle = 176f;
    public float restStep = 2.5f;
    [Tooltip("What is written on the top sheet; put away once that sheet is past upright, as it would show through from behind.")]
    public GameObject writing;
    public AudioSource turnSound;
    [Tooltip("Seconds after the click before the fade out begins.")]
    public float fadeOutDelay = 0.5f;
    public float fadeOutDuration = 1.4f;

    [Header("Held, not fixed")]
    [Tooltip("The journal and hands; sways a little as she breathes.")]
    public Transform held;
    public float sway = 0.004f;
    public float swaysPerSecond = 0.22f;

    bool chosen;
    Vector3 heldHome;
    Quaternion[] sheetHome;

    IEnumerator Start()
    {
        if (held != null) heldHome = held.localPosition;
        sheetHome = new Quaternion[sheets.Length];
        for (int i = 0; i < sheets.Length; i++) sheetHome[i] = sheets[i].localRotation;
        if (fade != null) yield return StartCoroutine(fade.FadeTo(Color.clear, fadeInDuration));
    }

    void Update()
    {
        if (held == null) return;
        float t = Time.time * swaysPerSecond * Mathf.PI * 2f;
        held.localPosition = heldHome + new Vector3(Mathf.Sin(t * 0.7f) * sway * 0.5f, Mathf.Sin(t) * sway, 0f);
    }

    /// <summary>Called by an index entry's button with its number.</summary>
    public void Choose(int entry)
    {
        if (chosen || entry < 0 || entry >= scenes.Length) return;
        chosen = true;
        StartCoroutine(Open(scenes[entry]));
    }

    IEnumerator Open(string scene)
    {
        for (int i = 0; i < sheets.Length; i++) StartCoroutine(Turn(i, i * turnStagger));
        yield return new WaitForSeconds(fadeOutDelay);
        if (fade != null) yield return StartCoroutine(fade.FadeTo(Color.black, fadeOutDuration));

        JournalReturn.Begin(SceneManager.GetActiveScene().name);
        SceneManager.LoadScene(scene);
    }

    IEnumerator Turn(int index, float delay)
    {
        yield return new WaitForSeconds(delay);
        if (turnSound != null) turnSound.PlayOneShot(turnSound.clip);
        float rest = restAngle - index * restStep;
        for (float t = 0f; t < 1f; t += Time.deltaTime / turnDuration)
        {
            // Quick off the page, settling as it lands.
            float s = 1f - (1f - t) * (1f - t);
            sheets[index].localRotation = sheetHome[index] * Quaternion.AngleAxis(rest * s * turnDirection, turnAxis);
            if (index == 0 && writing != null && rest * s > 88f) writing.SetActive(false);
            yield return null;
        }
        sheets[index].localRotation = sheetHome[index] * Quaternion.AngleAxis(rest * turnDirection, turnAxis);
    }
}
