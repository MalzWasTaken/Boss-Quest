using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// A UI shape drawn from corner points: slanted panels, parallelogram bars, triangles, stars.
// Points are in the RectTransform's local space with (0,0) at its TOP-LEFT and y going DOWN,
// matching how the menu layout is written (like the web mockup). Fills as a fan from the
// shape's centre, so convex shapes and star shapes both work.
[RequireComponent(typeof(CanvasRenderer))]
public class UIPolygon : MaskableGraphic
{
    [SerializeField] List<Vector2> points = new List<Vector2>();

    public IReadOnlyList<Vector2> Points => points;

    public void SetPoints(params Vector2[] newPoints)
    {
        points.Clear();
        points.AddRange(newPoints);
        SetVerticesDirty();
    }

    // Points as fractions of the rect (0..1, y down), e.g. a slanted panel
    public void SetNormalizedPoints(params Vector2[] fractions)
    {
        Rect r = rectTransform.rect;
        var pts = new Vector2[fractions.Length];
        for (int i = 0; i < fractions.Length; i++)
            pts[i] = new Vector2(fractions[i].x * r.width, fractions[i].y * r.height);
        SetPoints(pts);
    }

    // A parallelogram filling the rect, slanted like CSS skewX(-angle): top edge shifted right
    public void SetSkewedRect(float skewDegrees)
    {
        Rect r = rectTransform.rect;
        float shift = Mathf.Tan(skewDegrees * Mathf.Deg2Rad) * r.height / 2f;
        SetPoints(new Vector2(shift, 0), new Vector2(r.width + shift, 0),
                  new Vector2(r.width - shift, r.height), new Vector2(-shift, r.height));
    }

    [Tooltip("Soft edge width in screen pixels. Smooths the stair-step edges on slanted shapes.")]
    [SerializeField] float edgeSoftness = 1.2f;

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        int n = points.Count;
        if (n < 3) return;

        Rect r = rectTransform.rect;
        var local = new Vector2[n];
        for (int i = 0; i < n; i++) local[i] = new Vector2(r.xMin + points[i].x, r.yMax - points[i].y);

        Vector2 centre = Vector2.zero;
        foreach (var p in local) centre += p;
        centre /= n;

        // solid fill: a fan from the centre (works for convex shapes and stars)
        UIVertex v = UIVertex.simpleVert;
        v.color = color;
        v.position = centre;
        vh.AddVert(v);
        for (int i = 0; i < n; i++) { v.position = local[i]; vh.AddVert(v); }
        for (int i = 0; i < n; i++) vh.AddTriangle(0, 1 + i, 1 + (i + 1) % n);

        // soft edge: a thin ring around the outline fading to transparent
        float feather = FeatherInLocalUnits();
        if (feather <= 0f) return;

        float area = 0f;
        for (int i = 0; i < n; i++) { Vector2 a = local[i], b = local[(i + 1) % n]; area += a.x * b.y - b.x * a.y; }
        float side = area >= 0f ? 1f : -1f;   // which way is "outward" depends on the winding

        Color32 clear = color;
        clear.a = 0;
        int ringStart = vh.currentVertCount;
        for (int i = 0; i < n; i++)
        {
            Vector2 prev = local[(i - 1 + n) % n], cur = local[i], next = local[(i + 1) % n];
            Vector2 n1 = Outward(cur - prev, side), n2 = Outward(next - cur, side);
            Vector2 dir = n1 + n2;
            dir = dir.sqrMagnitude < 1e-6f ? n1 : dir.normalized;
            float miter = 1f / Mathf.Max(Vector2.Dot(dir, n1), 0.35f);   // keeps corners even, capped at sharp tips
            v.color = clear;
            v.position = cur + dir * feather * miter;
            vh.AddVert(v);
        }
        for (int i = 0; i < n; i++)
        {
            int inA = 1 + i, inB = 1 + (i + 1) % n;
            int outA = ringStart + i, outB = ringStart + (i + 1) % n;
            vh.AddTriangle(inA, outA, outB);
            vh.AddTriangle(inA, outB, inB);
        }
    }

    static Vector2 Outward(Vector2 edge, float side)
    {
        Vector2 nrm = new Vector2(edge.y, -edge.x) * side;
        return nrm.sqrMagnitude < 1e-8f ? Vector2.zero : nrm.normalized;
    }

    // edgeSoftness screen pixels expressed in this shape's own units
    float FeatherInLocalUnits()
    {
        var c = canvas;
        float scale = c != null ? c.scaleFactor : 1f;
        Vector3 lossy = rectTransform.lossyScale;
        Vector3 canvasLossy = c != null ? c.transform.lossyScale : Vector3.one;
        float relative = canvasLossy.x != 0f ? Mathf.Abs(lossy.x / canvasLossy.x) : 1f;
        float perUnit = scale * Mathf.Max(relative, 0.01f);
        return perUnit > 0f ? edgeSoftness / perUnit : 0f;
    }

    protected override void OnRectTransformDimensionsChange()
    {
        base.OnRectTransformDimensionsChange();
        SetVerticesDirty();
    }
}
