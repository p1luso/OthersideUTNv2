using UnityEngine;
using UnityEngine.Rendering.PostProcessing;
using UnityEngine.SceneManagement;

// Player options, saved between sessions (PlayerPrefs) and applied to every scene
// as it loads. The options screen (SettingsPanel) reads and writes these.
public static class GameSettings
{
    const string Prefix = "otherside.";

    public static float MasterVolume { get => Get("master", 1f); set { Set("master", value); ApplyAudio(); } }
    public static float MusicVolume { get => Get("music", 1f); set { Set("music", value); ApplyAudio(); } }
    public static float MouseSensitivity { get => Get("mouse", 0.5f); set { Set("mouse", value); ApplyMouse(); } }
    // -1 (darker) .. 1 (brighter); 0 is the game as designed.
    public static float Brightness { get => Get("brightness", 0f); set { Set("brightness", value); ApplyBrightness(); } }

    public static bool Fullscreen
    {
        get => PlayerPrefs.GetInt(Prefix + "fullscreen", Screen.fullScreen ? 1 : 0) == 1;
        set { PlayerPrefs.SetInt(Prefix + "fullscreen", value ? 1 : 0); Screen.fullScreen = value; }
    }

    public static int Quality
    {
        get => Mathf.Clamp(PlayerPrefs.GetInt(Prefix + "quality", QualitySettings.GetQualityLevel()), 0, QualitySettings.names.Length - 1);
        set { PlayerPrefs.SetInt(Prefix + "quality", value); QualitySettings.SetQualityLevel(value, true); }
    }

    public static void SetResolution(int width, int height)
    {
        PlayerPrefs.SetInt(Prefix + "resw", width);
        PlayerPrefs.SetInt(Prefix + "resh", height);
        Screen.SetResolution(width, height, Fullscreen);
    }

    public static void Save() => PlayerPrefs.Save();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Init()
    {
        SceneManager.sceneLoaded += (_, __) => ApplyAll();
        if (PlayerPrefs.HasKey(Prefix + "quality")) QualitySettings.SetQualityLevel(Quality, true);
        if (PlayerPrefs.HasKey(Prefix + "resw"))
            Screen.SetResolution(PlayerPrefs.GetInt(Prefix + "resw"), PlayerPrefs.GetInt(Prefix + "resh"), Fullscreen);
    }

    public static void ApplyAll()
    {
        ApplyAudio();
        ApplyMouse();
        ApplyBrightness();
    }

    static void ApplyAudio()
    {
        AudioListener.volume = MasterVolume;
        var music = Object.FindAnyObjectByType<Music>();
        if (music != null) music._volumeMusicFromOptions = MusicVolume;
    }

    static void ApplyMouse()
    {
        var movement = Object.FindAnyObjectByType<Movement>();
        if (movement != null) movement.MouseSensitivity = MouseSensitivity;
    }

    // A low-priority post-processing volume that only lifts or lowers the image,
    // so the fear effects (higher priority) still work on top.
    static PostProcessVolume _brightnessVolume;
    static ColorGrading _grading;

    static void ApplyBrightness()
    {
        var layer = Object.FindAnyObjectByType<PostProcessLayer>();
        if (layer == null) return;

        if (_brightnessVolume == null)
        {
            int index = LayerMask.NameToLayer("Post");
            if (index < 0 || (layer.volumeLayer.value & (1 << index)) == 0)
            {
                for (index = 0; index < 32 && (layer.volumeLayer.value & (1 << index)) == 0; index++) { }
                if (index == 32) return;
            }
            _grading = ScriptableObject.CreateInstance<ColorGrading>();
            _grading.enabled.Override(true);
            _grading.gamma.Override(new Vector4(1f, 1f, 1f, 0f));
            _brightnessVolume = PostProcessManager.instance.QuickVolume(index, 50f, _grading);
        }
        // Gamma's offset (w) lifts the dark tones without washing out the highlights.
        _grading.gamma.value = new Vector4(1f, 1f, 1f, Brightness * 0.35f);
    }

    static float Get(string key, float fallback) => PlayerPrefs.GetFloat(Prefix + key, fallback);
    static void Set(string key, float value) => PlayerPrefs.SetFloat(Prefix + key, value);
}
