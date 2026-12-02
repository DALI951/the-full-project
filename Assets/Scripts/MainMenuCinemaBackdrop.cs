using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;

/// <summary>
/// Automatically dresses the MainMenu scene with the painterly Age of Empires golden-hour
/// valley key art (Resources/HUD/main_menu_bg) and starts the orchestral MainMenuMusic.
/// </summary>
public class MainMenuCinemaBackdrop : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
        TryApply(SceneManager.GetActiveScene());
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        TryApply(scene);
    }

    private static void TryApply(Scene scene)
    {
        if (scene.name.IndexOf("Menu", System.StringComparison.OrdinalIgnoreCase) < 0)
            return;

        AudioManager.Instance?.PlayMenuMusic();

        Canvas canvas = Object.FindObjectOfType<Canvas>();
        if (canvas == null) return;
        if (canvas.transform.Find("AoE_MainMenuKeyArt") != null) return;

        Texture2D tex = Resources.Load<Texture2D>("HUD/main_menu_bg");
        if (tex == null) return;

        GameObject bgObj = new GameObject("AoE_MainMenuKeyArt", typeof(RectTransform), typeof(RawImage));
        bgObj.transform.SetParent(canvas.transform, false);
        bgObj.transform.SetAsFirstSibling();

        RectTransform rt = bgObj.GetComponent<RectTransform>();
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;

        RawImage raw = bgObj.GetComponent<RawImage>();
        raw.texture = tex;
        raw.color = new Color(0.92f, 0.90f, 0.86f, 1f);
        raw.raycastTarget = false;

        // Subtle dark slate gradient overlay so gold title & buttons stay razor-legible
        GameObject shade = new GameObject("KeyArtShade", typeof(RectTransform), typeof(Image));
        shade.transform.SetParent(bgObj.transform, false);
        RectTransform srt = shade.GetComponent<RectTransform>();
        srt.anchorMin = Vector2.zero; srt.anchorMax = Vector2.one;
        srt.offsetMin = Vector2.zero; srt.offsetMax = Vector2.zero;
        Image sImg = shade.GetComponent<Image>();
        sImg.color = new Color(0.04f, 0.06f, 0.10f, 0.34f);
        sImg.raycastTarget = false;
    }
}
