using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Goes along from the journal into whichever scene was chosen, and brings the player back to the
/// journal when that scene is over: every vignette ends by fading to black and holding, so this
/// waits for the scene's fade to have cleared once and then gone black again. Escape goes back at
/// any time. Made by JournalMenu as it leaves; a scene opened on its own has none and is unaffected.
/// </summary>
public class JournalReturn : MonoBehaviour
{
    [Tooltip("How long the picture must have been black before going back.")]
    public float blackFor = 1.2f;

    string journalScene;
    Image fade;
    bool wasClear;
    float black;

    public static void Begin(string journalScene)
    {
        var go = new GameObject("JournalReturn");
        DontDestroyOnLoad(go);
        go.AddComponent<JournalReturn>().journalScene = journalScene;
    }

    void OnEnable() => SceneManager.sceneLoaded += OnSceneLoaded;
    void OnDisable() => SceneManager.sceneLoaded -= OnSceneLoaded;

    void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name == journalScene) { Destroy(gameObject); return; }
        var screenFade = FindAnyObjectByType<ScreenFade>();
        fade = screenFade != null ? screenFade.GetComponent<Image>() : null;
        wasClear = false;
        black = 0f;
    }

    void Update()
    {
        var keyboard = Keyboard.current;
        if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame) { GoBack(); return; }
        if (fade == null) return;

        Color c = fade.color;
        if (c.a < 0.05f) wasClear = true;
        bool isBlack = c.a > 0.99f && c.r + c.g + c.b < 0.1f;
        black = wasClear && isBlack ? black + Time.unscaledDeltaTime : 0f;
        if (black >= blackFor) GoBack();
    }

    void GoBack()
    {
        SceneManager.LoadScene(journalScene);
        Destroy(gameObject);
    }
}
