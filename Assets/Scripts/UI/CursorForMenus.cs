using UnityEngine;
using UnityEngine.SceneManagement;

// Scenes without first-person control (main menu, the ending) need a visible,
// free cursor. The game scene locks it, and that lock carried into the ending,
// leaving the player unable to click anything.
public static class CursorForMenus
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Init()
    {
        SceneManager.sceneLoaded += (scene, _) => Apply(scene);
        Apply(SceneManager.GetActiveScene());
    }

    static void Apply(Scene scene)
    {
        if (scene.name == "Game Scene") return;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }
}
