using System.IO;
using UnityEngine;

/// <summary>
/// DEV: records the final mix (what the AudioListener hears) into a preallocated buffer, then saves a 16-bit WAV.
/// Used to measure music vs effect levels, clipping and the music's loop seam without ears:
///   AudioCapture.Begin(seconds) ... AudioCapture.Save(path)   (play mode; the listener gets the component)
/// Nothing here runs unless Begin is called.
/// </summary>
public class AudioCapture : MonoBehaviour
{
    static AudioCapture active;
    float[] data;
    int write, channels = 2, rate;
    volatile bool recording;

    public static int Frames => active != null ? active.write / active.channels : 0;
    public static int Rate => active != null ? active.rate : 0;

    public static void Begin(float seconds)
    {
        // the listener that is actually hearing (a splash's own listener sits disabled once the game's camera has one)
        AudioListener l = null;
        foreach (var c in FindObjectsByType<AudioListener>(FindObjectsSortMode.None))
            if (c.isActiveAndEnabled) { l = c; break; }
        if (l == null) l = FindFirstObjectByType<AudioListener>();
        if (l == null) { Debug.LogWarning("[AudioCapture] no listener"); return; }
        active = l.GetComponent<AudioCapture>() ?? l.gameObject.AddComponent<AudioCapture>();
        active.rate = AudioSettings.outputSampleRate;
        active.data = new float[Mathf.CeilToInt(seconds * active.rate) * 2];
        active.write = 0;
        active.recording = true;
    }

    void OnAudioFilterRead(float[] buf, int ch)
    {
        if (!recording || data == null) return;
        channels = ch;
        int n = Mathf.Min(buf.Length, data.Length - write);
        System.Array.Copy(buf, 0, data, write, n);
        write += n;
        if (write >= data.Length) recording = false;
    }

    public static string Save(string path)
    {
        if (active == null) return "nothing recorded";
        active.recording = false;
        var a = active;
        using (var w = new BinaryWriter(File.Create(path)))
        {
            int bytes = a.write * 2;
            w.Write(System.Text.Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + bytes); w.Write(System.Text.Encoding.ASCII.GetBytes("WAVE"));
            w.Write(System.Text.Encoding.ASCII.GetBytes("fmt ")); w.Write(16); w.Write((short)1); w.Write((short)a.channels); w.Write(a.rate);
            w.Write(a.rate * a.channels * 2); w.Write((short)(a.channels * 2)); w.Write((short)16);
            w.Write(System.Text.Encoding.ASCII.GetBytes("data")); w.Write(bytes);
            for (int i = 0; i < a.write; i++) w.Write((short)Mathf.Clamp(a.data[i] * 32767f, -32768f, 32767f));
        }
        float peak = 0f; int over = 0;
        for (int i = 0; i < a.write; i++) { float v = Mathf.Abs(a.data[i]); if (v > peak) peak = v; if (v > 1f) over++; }
        return $"{a.write / a.channels / (float)a.rate:0.0}s @ {a.rate} x{a.channels}, peak {peak:0.000}, {over} samples over 1.0 -> {path}";
    }
}
