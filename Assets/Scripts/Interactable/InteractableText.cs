using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

// Shows the note for the soul just taken.
//
// Reading stops time (enemies freeze where they are instead of being hidden),
// pauses world sounds and muffles the music behind a low-pass filter, and fades
// the whole sheet in and out with a paper rustle. Close with E, the button, or
// Esc (handled by CodigoMenuPausa). Closing can only happen once per note, so
// the soul counter can't be advanced twice.
public class InteractableText : MonoBehaviour
{
    public GameObject canvas;
    public TextMeshProUGUI textMeshPro;
    public PlayerInteraction playerInteraction;
    public Movement playerMovement;
    public Pause _pause;

    public PostInteractableText postInteractableText;

    [TextArea(3, 10)]
    public List<string> texts;
    [Tooltip("Seconds to fade the note in.")]
    public float fadeInSeconds = 0.6f;
    [Tooltip("Seconds to fade the note out.")]
    public float fadeOutSeconds = 0.35f;
    [Tooltip("Low-pass cutoff (Hz) on everything still audible while reading.")]
    public float muffledCutoff = 900f;

    [HideInInspector]
    public bool isShowing = false;

    bool _busy;                 // opening or closing: ignore new requests
    CanvasGroup _group;
    Transform _sheet;           // the paper, scaled in slightly as it appears
    AudioLowPassFilter _muffle;
    AudioSource _paper;
    readonly List<AudioSource> _keptPlaying = new List<AudioSource>();

    void Start()
    {
        playerInteraction = GameObject.FindGameObjectWithTag("Player").GetComponent<PlayerInteraction>();
        playerMovement = GameObject.FindGameObjectWithTag("Player").GetComponent<Movement>();

        _group = canvas.GetComponent<CanvasGroup>();
        if (_group == null) _group = canvas.AddComponent<CanvasGroup>();
        var panel = canvas.transform.Find("Panel");
        _sheet = panel != null ? panel : canvas.transform;

        _paper = gameObject.AddComponent<AudioSource>();
        _paper.spatialBlend = 0f;
        _paper.playOnAwake = false;
        _paper.ignoreListenerPause = true;   // plays while the world is paused
        _paper.clip = ProceduralAudio.PaperRustle();

        canvas.SetActive(false);
    }

    void Update()
    {
        if (isShowing && !_busy && Input.GetKeyDown(KeyCode.E)) HideText();
    }

    public void ShowText()
    {
        if (isShowing || _busy) return;
        StartCoroutine(Open());
    }

    public void HideText()
    {
        if (!isShowing || _busy) return;
        StartCoroutine(Close());
    }

    IEnumerator Open()
    {
        _busy = true;

        int index = Mathf.Clamp(playerInteraction.interactionCount - 1, 0, texts.Count - 1);
        // Notes are signed by the player's past attempts ({p}, {p2}... see LoopStory).
        textMeshPro.text = texts.Count > 0 ? LoopStory.Format(texts[index]) : "";
        var c = textMeshPro.color; c.a = 1f; textMeshPro.color = c;

        // Freeze the world.
        Time.timeScale = 0f;
        playerMovement.enabled = false;
        Cursor.visible = true;
        Cursor.lockState = CursorLockMode.None;
        Muffle(true);
        _paper.pitch = Random.Range(0.95f, 1.05f);
        _paper.Play();

        canvas.SetActive(true);
        _group.interactable = true;
        _group.blocksRaycasts = true;
        yield return Fade(0f, 1f, fadeInSeconds, 0.94f, 1f);

        isShowing = true;
        _busy = false;
        _pause.InteractableTextShowing();
    }

    IEnumerator Close()
    {
        _busy = true;
        isShowing = false;
        _group.interactable = false;
        _paper.pitch = Random.Range(1.05f, 1.15f);
        _paper.Play();

        yield return Fade(1f, 0f, fadeOutSeconds, 1f, 1.02f);
        canvas.SetActive(false);

        Muffle(false);
        Time.timeScale = 1f;
        Cursor.visible = false;
        Cursor.lockState = CursorLockMode.Locked;
        _pause.InteractableTextNotShowing();
        _busy = false;

        postInteractableText.postInteractionCheck = true;
        postInteractableText.ShowText();
    }

    IEnumerator Fade(float from, float to, float seconds, float scaleFrom, float scaleTo)
    {
        float t = 0f;
        while (t < seconds)
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.SmoothStep(0f, 1f, t / seconds);
            _group.alpha = Mathf.Lerp(from, to, k);
            _sheet.localScale = Vector3.one * Mathf.Lerp(scaleFrom, scaleTo, k);
            yield return null;
        }
        _group.alpha = to;
        _sheet.localScale = Vector3.one;
    }

    // While reading: world sounds pause, the music keeps going muffled.
    void Muffle(bool on)
    {
        var listener = FindAnyObjectByType<AudioListener>();
        if (listener != null)
        {
            if (_muffle == null) _muffle = listener.GetComponent<AudioLowPassFilter>();
            if (_muffle == null) _muffle = listener.gameObject.AddComponent<AudioLowPassFilter>();
            _muffle.cutoffFrequency = on ? muffledCutoff : 22000f;
            _muffle.enabled = on;
        }

        if (on)
        {
            _keptPlaying.Clear();
            var music = FindAnyObjectByType<Music>();
            if (music != null)
            {
                foreach (var s in music.GetComponentsInChildren<AudioSource>())
                {
                    if (!s.ignoreListenerPause) { s.ignoreListenerPause = true; _keptPlaying.Add(s); }
                }
            }
        }
        else
        {
            foreach (var s in _keptPlaying) if (s != null) s.ignoreListenerPause = false;
            _keptPlaying.Clear();
        }
        AudioListener.pause = on;
    }
}
