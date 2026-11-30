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

    // One heavy stone footfall: a deep thud with a short crack of grit on top.
    // Each seed gives a slightly different step so a sequence never sounds looped.
    public static AudioClip StoneStep(int seed)
    {
        float length = 0.5f;
        var data = new float[(int)(SampleRate * length)];
        var rng = new System.Random(seed);
        float baseFreq = 42f + (float)rng.NextDouble() * 14f;
        float crackDecay = 30f + (float)rng.NextDouble() * 25f;
        float low = 0f;
        for (int i = 0; i < data.Length; i++)
        {
            float t = (float)i / SampleRate;
            float thud = Mathf.Sin(2f * Mathf.PI * baseFreq * (1f - 0.4f * t) * t) * Mathf.Exp(-t * 9f) * Mathf.Clamp01(t * 300f);
            float n = (float)rng.NextDouble() * 2f - 1f;
            low += (n - low) * 0.25f;
            float crack = low * Mathf.Exp(-t * crackDecay) * 1.6f;
            data[i] = Mathf.Clamp(thud * 0.9f + crack, -1f, 1f);
        }
        return Make("StoneStep", data);
    }

    // A breathy, unintelligible whisper: noise shaped by shifting "vowel" bands.
    public static AudioClip Whisper(int seed)
    {
        float length = 1.8f;
        var data = new float[(int)(SampleRate * length)];
        var rng = new System.Random(seed);
        float bp1 = 0f, bp1v = 0f, bp2 = 0f, bp2v = 0f;
        for (int i = 0; i < data.Length; i++)
        {
            float t = (float)i / SampleRate;
            float n = (float)rng.NextDouble() * 2f - 1f;
            // Two resonant filters whose centres drift like a mouth forming syllables.
            float f1 = 500f + 350f * Mathf.Sin(2f * Mathf.PI * 2.3f * t + seed);
            float f2 = 1700f + 700f * Mathf.Sin(2f * Mathf.PI * 3.7f * t + seed * 0.5f);
            Resonate(ref bp1, ref bp1v, n, f1, 0.06f);
            Resonate(ref bp2, ref bp2v, n, f2, 0.08f);
            float syllables = Mathf.Max(0f, Mathf.Sin(2f * Mathf.PI * 3.3f * t + seed)) * 0.8f + 0.2f;
            float env = Mathf.Clamp01(t * 6f) * Mathf.Clamp01((length - t) * 3f);
            data[i] = Mathf.Clamp((bp1 * 0.6f + bp2 * 0.4f) * syllables * env * 0.6f, -1f, 1f);
        }
        return Make("Whisper", data);
    }

    // Old paper being unfolded: a few crisp, uneven crackles.
    public static AudioClip PaperRustle()
    {
        float length = 0.55f;
        var data = new float[(int)(SampleRate * length)];
        var rng = new System.Random(23);
        float high = 0f, prev = 0f;
        // Three overlapping crinkles at slightly random times.
        float[] starts = { 0f, 0.09f + (float)rng.NextDouble() * 0.05f, 0.22f + (float)rng.NextDouble() * 0.08f };
        for (int i = 0; i < data.Length; i++)
        {
            float t = (float)i / SampleRate;
            float n = (float)rng.NextDouble() * 2f - 1f;
            high = 0.9f * (high + n - prev);
            prev = n;
            float env = 0f;
            foreach (float s in starts)
            {
                if (t >= s) env += Mathf.Exp(-(t - s) * 22f);
            }
            // Crackle: random gating makes it sound like paper, not hiss.
            float gate = rng.NextDouble() < 0.35 ? 1f : 0.25f;
            data[i] = Mathf.Clamp(high * env * gate * 0.45f, -1f, 1f);
        }
        return Make("PaperRustle", data);
    }

    // Echolocation: two dry tongue-clicks close together.
    public static AudioClip Click(int seed)
    {
        float length = 0.28f;
        var data = new float[(int)(SampleRate * length)];
        var rng = new System.Random(seed);
        float band = 0f, low = 0f;
        float[] starts = { 0f, 0.07f + (float)rng.NextDouble() * 0.04f };
        float freq = 1800f + (float)rng.NextDouble() * 900f;
        for (int i = 0; i < data.Length; i++)
        {
            float t = (float)i / SampleRate;
            float env = 0f;
            foreach (float s in starts) if (t >= s) env += Mathf.Exp(-(t - s) * 140f);
            float n = ((float)rng.NextDouble() * 2f - 1f) * env;
            Resonate(ref band, ref low, n, freq, 0.04f);
            data[i] = Mathf.Clamp(band * 3f, -1f, 1f);
        }
        return Make("Click", data);
    }

    // A hoarse, rising shriek for the moment it hears you.
    public static AudioClip Shriek()
    {
        float length = 1.1f;
        var data = new float[(int)(SampleRate * length)];
        var rng = new System.Random(31);
        float band = 0f, low = 0f, band2 = 0f, low2 = 0f;
        for (int i = 0; i < data.Length; i++)
        {
            float t = (float)i / SampleRate;
            float pitch = 380f + 520f * Mathf.Clamp01(t / 0.5f);   // rises, then holds
            float n = (float)rng.NextDouble() * 2f - 1f;
            Resonate(ref band, ref low, n, pitch * 2.1f, 0.03f);
            Resonate(ref band2, ref low2, n, pitch * 3.4f, 0.05f);
            float voice = Mathf.Sin(2f * Mathf.PI * pitch * t) * 0.25f;
            float env = Mathf.Clamp01(t * 25f) * Mathf.Clamp01((length - t) * 3f);
            data[i] = Mathf.Clamp((band * 1.6f + band2 * 0.9f + voice) * env, -1f, 1f);
        }
        return Make("Shriek", data);
    }

    // A wick going out: a short hiss that fades into nothing.
    public static AudioClip Hiss()
    {
        float length = 0.8f;
        var data = new float[(int)(SampleRate * length)];
        var rng = new System.Random(5);
        float high = 0f, prev = 0f;
        for (int i = 0; i < data.Length; i++)
        {
            float t = (float)i / SampleRate;
            float n = (float)rng.NextDouble() * 2f - 1f;
            high = 0.85f * (high + n - prev);   // simple high-pass: airy, not rumbly
            prev = n;
            float env = Mathf.Clamp01(t * 80f) * Mathf.Exp(-t * 4.5f);
            data[i] = high * env * 0.5f;
        }
        return Make("Hiss", data);
    }

    // State-variable band-pass: 'band' is the output, 'low' is internal state.
    static void Resonate(ref float band, ref float low, float x, float freq, float damping)
    {
        float f = 2f * Mathf.Sin(Mathf.PI * freq / SampleRate);
        float q = 2f * damping + 0.1f;
        low += f * band;
        float high = x - low - q * band;
        band += f * high;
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
