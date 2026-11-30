using TMPro;
using UnityEngine;

// The game's shared UI look, loaded from Resources/UIStyle so screens built in
// code (options) match the hand-made ones (pause, death).
[CreateAssetMenu(menuName = "Otherside/UI Style")]
public class UIStyle : ScriptableObject
{
    public TMP_FontAsset font;
    [Tooltip("The wooden plank used for buttons.")]
    public Sprite plank;
    public Color plankText = new Color(0.22f, 0.18f, 0.14f);
    public Color text = new Color(0.86f, 0.82f, 0.74f);
    public Color accent = new Color(0.62f, 0.06f, 0.05f);
    public Color backdrop = new Color(0.02f, 0f, 0f, 0.95f);

    static UIStyle _loaded;
    public static UIStyle Load()
    {
        if (_loaded == null) _loaded = Resources.Load<UIStyle>("UIStyle");
        if (_loaded == null) _loaded = CreateInstance<UIStyle>();
        return _loaded;
    }
}
