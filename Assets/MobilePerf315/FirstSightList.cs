using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// One shader set-up the first run will draw: shader + material keywords + render-state numbers + the mesh's vertex
/// layout - what an iPhone needs to build its pipeline state. Recorded in the editor (FirstDrawProbe), never edited by hand.
/// </summary>
[System.Serializable]
public class FirstSightSpec
{
    public Shader shader;
    public string shaderName;
    public string[] keywords;
    public string[] floatNames;
    public float[] floatValues;
    public string[] intNames;
    public int[] intValues;
    public string[] passesOff;
    public int renderQueue;
    /// <summary>VertexAttributeDescriptor as (attribute, format, dimension, stream) quadruples.</summary>
    public int[] layout;
    public bool castShadows;
    public float firstSeen;
    public string note;

    /// <summary>What makes two set-ups the same pipeline for the phone (the note and timings aside).</summary>
    public string Key()
    {
        string[] kw = keywords != null ? (string[])keywords.Clone() : new string[0];
        System.Array.Sort(kw, System.StringComparer.Ordinal);
        return shaderName + "|" + string.Join(" ", kw) + "|" + (layout != null ? string.Join(",", layout) : "") + "|" + renderQueue
               + "|" + (passesOff != null ? string.Join(",", passesOff) : "") + "|" + castShadows;
    }

    /// <summary>A throwaway material set up like the recorded one, or null if its shader is missing / unsupported here.</summary>
    public Material MakeMaterial()
    {
        Shader sh = shader != null ? shader : Shader.Find(shaderName);
        if (sh == null || !sh.isSupported || layout == null || layout.Length < 4) return null;
        var mat = new Material(sh) { name = "Warmup " + sh.name, hideFlags = HideFlags.DontSave };
        if (floatNames != null)
            for (int i = 0; i < floatNames.Length && i < floatValues.Length; i++) mat.SetFloat(floatNames[i], floatValues[i]);
        if (intNames != null)
            for (int i = 0; i < intNames.Length && i < intValues.Length; i++) mat.SetInteger(intNames[i], intValues[i]);
        mat.shaderKeywords = keywords ?? new string[0];
        if (passesOff != null) foreach (string p in passesOff) mat.SetShaderPassEnabled(p, false);
        mat.renderQueue = renderQueue;
        return mat;
    }
}

/// <summary>The shader set-ups a level's opening shows, per art level (FirstSightWarmup). The tutorial's world differs per
/// start A/B group, so there is one list per possible first world.</summary>
public class FirstSightList : ScriptableObject
{
    public int artLevel;
    public string recorded;
    public List<FirstSightSpec> specs = new List<FirstSightSpec>();
}
