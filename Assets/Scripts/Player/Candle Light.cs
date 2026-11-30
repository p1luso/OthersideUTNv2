using UnityEngine;

public class CandleLight : MonoBehaviour
{
    public Transform _candle;
    public Light _light;
    public bool lightOn;
    public float zoomInDistance = 15f;  // Valor del Far Clip Plane al acercar
    public Unity.Cinemachine.CinemachineVirtualCamera _camera;

    private float originalFarClipPlane;
    private bool originalFog;
    private Color originalFogColor;
    private float originalFogDensity;
    public Color fogColor = Color.gray;
    public float fogDensity = 0.05f;

    // False when the candle has burned out (see CandleWax): it can't be lit.
    [HideInInspector] public bool canLight = true;

    // True while the flame is burning.
    public bool IsLit => _light != null && _light.enabled;

    void Start()
    {
        // Almacena el valor original del Far Clip Plane
        originalFarClipPlane = _camera.m_Lens.FarClipPlane;

        // Almacena los valores originales de la niebla
        originalFog = RenderSettings.fog;
        originalFogColor = RenderSettings.fogColor;
        originalFogDensity = RenderSettings.fogDensity;
    }

    // Puts the flame out (or back on, if it's allowed to burn).
    public void SetLit(bool lit)
    {
        if (lit && !canLight) return;
        if (IsLit == lit) return;
        lightOn = !lit;
        _light.enabled = lit;
        _candle.gameObject.SetActive(lit);
    }

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.Mouse1))
        {
            SetLit(!IsLit);
        }

        // The world thickens as souls are taken (WorldDirector).
        float fogScale = WorldDirector.Instance != null ? WorldDirector.Instance.FogMultiplier : 1f;

        if (enabled)
        {
            if (lightOn)
            {
                _camera.m_Lens.FarClipPlane = zoomInDistance;

                // Configura la niebla
                RenderSettings.fog = true;
                RenderSettings.fogColor = fogColor;
                RenderSettings.fogDensity = fogDensity * fogScale;
            }
            else
            {
                _camera.m_Lens.FarClipPlane = originalFarClipPlane;

                // Restaura los valores originales de la niebla
                RenderSettings.fog = originalFog || fogScale > 1f;
                RenderSettings.fogColor = originalFogColor;
                RenderSettings.fogDensity = originalFogDensity * fogScale;
            }
        }
    }
}
