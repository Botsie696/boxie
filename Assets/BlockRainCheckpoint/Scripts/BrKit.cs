using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// "Block Rain" mesh kit for BlockRainCheckpoint/Prop: boxes and unit cubes. Vertex colour rgb = colour (linear), a = jewel
/// mix (tile walls) or glow (piece cubes); uv0.x = kind (see BrProp.shader), uv0.y = 1 on a rooted foot.
/// Piece cubes (kind 10) carry their 0..1 position inside the cube in uv1: the shader draws one bevelled block per cube face.
/// </summary>
public sealed class BrKit
{
    public const float KWall = 0f, KPlain = 1f, KTop = 2f, KGloss = 3f, KWindow = 4f, KFlag = 5f, KWater = 7f, KPiece = 10f;

    /// <summary>The seven falling-block shapes: four cells each (x right, y up), I O T S Z J L.</summary>
    public static readonly Vector2Int[][] Shapes =
    {
        new[] { new Vector2Int(0, 0), new Vector2Int(1, 0), new Vector2Int(2, 0), new Vector2Int(3, 0) },   // I
        new[] { new Vector2Int(0, 0), new Vector2Int(1, 0), new Vector2Int(0, 1), new Vector2Int(1, 1) },   // O
        new[] { new Vector2Int(0, 0), new Vector2Int(1, 0), new Vector2Int(2, 0), new Vector2Int(1, 1) },   // T
        new[] { new Vector2Int(0, 0), new Vector2Int(1, 0), new Vector2Int(1, 1), new Vector2Int(2, 1) },   // S
        new[] { new Vector2Int(1, 0), new Vector2Int(2, 0), new Vector2Int(0, 1), new Vector2Int(1, 1) },   // Z
        new[] { new Vector2Int(0, 0), new Vector2Int(1, 0), new Vector2Int(2, 0), new Vector2Int(0, 1) },   // J
        new[] { new Vector2Int(0, 0), new Vector2Int(1, 0), new Vector2Int(2, 0), new Vector2Int(2, 1) },   // L
    };

    /// <summary>The eight jewel block colours (sRGB hex), as BrCommon.hlsl's BrJewel.</summary>
    public static readonly string[] Jewels = { "34DCD2", "FFC43A", "9E64FF", "84DE4C", "FF6076", "4292FF", "FF8A3C", "FF74CE" };

    readonly List<Vector3> v = new List<Vector3>(2048);
    readonly List<Vector3> n = new List<Vector3>(2048);
    readonly List<Color> c = new List<Color>(2048);
    readonly List<Vector2> uv = new List<Vector2>(2048);
    readonly List<Vector3> cube = new List<Vector3>(2048);   // uv1: where the vertex is inside its piece cube (0..1), 0 elsewhere
    bool inCube;
    Vector3 cubeMin;
    float cubeSize = 1f;
    readonly List<int> t = new List<int>(4096);

    /// <summary>Vertex alpha of what is built next (jewel mix / glow / flag weight).</summary>
    public float Alpha;
    public bool FlagGrade;
    public float FlagX0, FlagLen = 1f;

    public int Triangles => t.Count / 3;

    public static Color L(string hex) { ColorUtility.TryParseHtmlString("#" + hex, out Color col); return col.linear; }
    public static Color Jewel(int i) => L(Jewels[((i % Jewels.Length) + Jewels.Length) % Jewels.Length]);

    int Vert(Vector3 p, Vector3 nrm, Color col, float kind)
    {
        col.a = FlagGrade ? Mathf.Clamp01((p.x - FlagX0) / Mathf.Max(1e-3f, FlagLen)) : Alpha;
        v.Add(p); n.Add(nrm); c.Add(col); uv.Add(new Vector2(kind, 0f));
        cube.Add(inCube ? (p - cubeMin) / cubeSize : Vector3.zero);
        return v.Count - 1;
    }

    public void Quad(Vector3 a, Vector3 b, Vector3 d, Vector3 e, Vector3 nrm, Color col, float kind)
    {
        Vector3 cr = Vector3.Cross(b - a, d - a);
        if (Vector3.Dot(cr, nrm) < 0f) { Vector3 tmp = b; b = e; e = tmp; }
        int i0 = Vert(a, nrm, col, kind), i1 = Vert(b, nrm, col, kind), i2 = Vert(d, nrm, col, kind), i3 = Vert(e, nrm, col, kind);
        t.Add(i0); t.Add(i1); t.Add(i2);
        t.Add(i0); t.Add(i2); t.Add(i3);
    }

    /// <summary>An axis-aligned box: sides in one colour / kind, the top in another. No bottom unless asked.</summary>
    public void Box(Vector3 min, Vector3 max, Color side, float sideKind, Color top, float topKind, bool bottom = false)
    {
        Vector3 p000 = min, p100 = new Vector3(max.x, min.y, min.z), p010 = new Vector3(min.x, max.y, min.z), p110 = new Vector3(max.x, max.y, min.z);
        Vector3 p001 = new Vector3(min.x, min.y, max.z), p101 = new Vector3(max.x, min.y, max.z), p011 = new Vector3(min.x, max.y, max.z), p111 = max;
        Quad(p000, p010, p110, p100, Vector3.back, side, sideKind);
        Quad(p101, p111, p011, p001, Vector3.forward, side, sideKind);
        Quad(p001, p011, p010, p000, Vector3.left, side, sideKind);
        Quad(p100, p110, p111, p101, Vector3.right, side, sideKind);
        Quad(p010, p011, p111, p110, Vector3.up, top, topKind);
        if (bottom) Quad(p000, p100, p101, p001, Vector3.down, side * 0.6f, sideKind);
    }

    public void Box(Vector3 min, Vector3 max, Color col, float kind, bool bottom = false) => Box(min, max, col, kind, col, kind, bottom);

    /// <summary>One unit cube centred on whole units: a bevelled block on every face in the shader (it carries its own 0..1
    /// block coordinates, so the mesh may be moved, scaled or merged afterwards).</summary>
    public void Cube(int x, int y, int z, Color col)
    {
        inCube = true;
        cubeMin = new Vector3(x - 0.5f, y - 0.5f, z - 0.5f);
        cubeSize = 1f;
        Box(cubeMin, cubeMin + Vector3.one, col, KPiece, col, KPiece, true);
        inCube = false;
    }

    /// <summary>A cube of any size (its lower corner at min), drawn as one bevelled block.</summary>
    public void CubeAt(Vector3 min, float size, Color col)
    {
        inCube = true;
        cubeMin = min;
        cubeSize = Mathf.Max(1e-4f, size);
        Box(min, min + Vector3.one * size, col, KPiece, col, KPiece, true);
        inCube = false;
    }

    /// <summary>A whole piece of one colour lying flat (its cells along x / z at height y), or standing up (x / y).</summary>
    public void Piece(int shape, Color col, Vector3Int at, bool standing, int turns = 0)
    {
        foreach (Vector2Int cell in Turned(shape, turns))
        {
            if (standing) Cube(at.x + cell.x, at.y + cell.y, at.z, col);
            else Cube(at.x + cell.x, at.y, at.z + cell.y, col);
        }
    }

    /// <summary>The shape's cells turned a quarter `turns` times, moved so the lowest cell is at 0, 0.</summary>
    public static Vector2Int[] Turned(int shape, int turns)
    {
        Vector2Int[] src = Shapes[((shape % 7) + 7) % 7];
        var o = new Vector2Int[4];
        int minX = int.MaxValue, minY = int.MaxValue;
        for (int i = 0; i < 4; i++)
        {
            Vector2Int p = src[i];
            for (int k = 0; k < (turns & 3); k++) p = new Vector2Int(-p.y, p.x);
            o[i] = p;
            minX = Mathf.Min(minX, p.x); minY = Mathf.Min(minY, p.y);
        }
        for (int i = 0; i < 4; i++) o[i] -= new Vector2Int(minX, minY);
        return o;
    }

    /// <summary>Marks every vertex at y = 0 as a rooted foot (uv.y = 1): the shader pulls it far below the runner.</summary>
    public Mesh Build(string name, bool rootFeet = false)
    {
        if (rootFeet)
            for (int i = 0; i < v.Count; i++)
                if (v[i].y <= 1e-4f) uv[i] = new Vector2(uv[i].x, 1f);
        var m = new Mesh { name = name };
        if (v.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        m.SetVertices(v); m.SetNormals(n); m.SetColors(c); m.SetUVs(0, uv); m.SetUVs(1, cube); m.SetTriangles(t, 0);
        m.RecalculateBounds();
        return m;
    }
}
