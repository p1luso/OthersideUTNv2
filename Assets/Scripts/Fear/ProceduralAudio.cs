using UnityEngine;

// Builds the fear system's sounds in code, so they need no audio assets.
public static class ProceduralAudio
{
    const int SampleRate = 44100;

    // One "lub-dub" heartbeat: two low thumps with a falling pitch.
    public static AudioClip Heartbeat()
    {
        float length = 0.7f;
        var data = new float[(int)(SampleRate * length)];
        AddThump(data, 0.00f, 62f, 1.00f);
        AddThump(data, 0.24f, 52f, 0.75f);
        return Make("Heartbeat", data);
    }

    // A seamless low drone. Every frequency fits a whole number of cycles in the
    // clip, so it loops without a click.
    public static AudioClip Drone()
    {
        float length = 8f;
        var data = new float[(int)(SampleRate * length)];
        for (int i = 0; i < data.Length; i++)
        {
            float t = (float)i / SampleRate;
            float swell = 0.6f + 0.4f * Mathf.Sin(2f * Mathf.PI * 0.25f * t);     // 2 swells per loop
            float s = Mathf.Sin(2f * Mathf.PI * 41f * t) * 0.45f
                    + Mathf.Sin(2f * Mathf.PI * 41.5f * t) * 0.35f                  // slow beating against 41 Hz
                    + Mathf.Sin(2f * Mathf.PI * 61.75f * t) * 0.18f
                    + Mathf.Sin(2f * Mathf.PI * 123.5f * t) * 0.06f * swell;
            data[i] = s * swell * 0.7f;
        }
        return Make("Drone", data);
    }

    // A dissonant hit for the moment an enemy spots the player.
    public static AudioClip Stinger()
    {
        float length = 1.6f;
        var data = new float[(int)(SampleRate * length)];
        var rng = new System.Random(7);
        float[] freqs = { 233f, 247f, 262f, 370f, 392f, 523f, 554f };
        for (int i = 0; i < data.Length; i++)
        {
            float t = (float)i / SampleRate;
            float env = Mathf.Exp(-t * 2.6f) * Mathf.Clamp01(t * 200f);
            float s = 0f;
            foreach (float f in freqs)
            {
                float phase = 2f * Mathf.PI * f * t * (1f + 0.02f * t);              // slight upward bend
                s += 2f * (phase / (2f * Mathf.PI) % 1f) - 1f;                         // saw wave
            }
            s /= freqs.Length;
            float boom = Mathf.Sin(2f * Mathf.PI * (48f - 18f * t) * t) * Mathf.Exp(-t * 3.5f);
            float noise = ((float)rng.NextDouble() * 2f - 1f) * Mathf.Exp(-t * 18f) * 0.6f;
            data[i] = Mathf.Clamp(s * env * 0.55f + boom * 0.8f + noise, -1f, 1f);
        }
        return Make("Stinger", data);
    }

    static void AddThump(float[] data, float start, float freq, float gain)
    {
        int offset = (int)(start * SampleRate);
        int length = (int)(0.22f * SampleRate);
        for (int i = 0; i < length && offset + i < data.Length; i++)
        {
            float t = (float)i / SampleRate;
            float pitch = freq * (1f - 0.35f * t / 0.22f);
            float env = Mathf.Exp(-t * 22f) * Mathf.Clamp01(t * 400f);
            data[offset + i] += Mathf.Sin(2f * Mathf.PI * pitch * t) * env * gain;
        }
    }

    static AudioClip Make(string name, float[] data)
    {
        var clip = AudioClip.Create(name, data.Length, 1, SampleRate, false);
        clip.SetData(data, 0);
        return clip;
    }
}
