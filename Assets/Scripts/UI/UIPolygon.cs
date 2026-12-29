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

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        if (points.Count < 3) return;

        Rect r = rectTransform.rect;
        // convert "top-left, y down" points into the rect's local space
        Vector2 ToLocal(Vector2 p) => new Vector2(r.xMin + p.x, r.yMax - p.y);

        Vector2 centre = Vector2.zero;
        foreach (var p in points) centre += p;
        centre /= points.Count;

        UIVertex v = UIVertex.simpleVert;
        v.color = color;

        v.position = ToLocal(centre);
        vh.AddVert(v);
        foreach (var p in points)
        {
            v.position = ToLocal(p);
            vh.AddVert(v);
        }
        for (int i = 0; i < points.Count; i++)
        {
            int a = 1 + i;
            int b = 1 + (i + 1) % points.Count;
            vh.AddTriangle(0, a, b);
        }
    }

    protected override void OnRectTransformDimensionsChange()
    {
        base.OnRectTransformDimensionsChange();
        SetVerticesDirty();
    }
}
