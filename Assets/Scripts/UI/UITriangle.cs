using UnityEngine;
using UnityEngine.UI;

// A UI triangle whose point can fade to transparent. Used for the battle menu's connector
// from the hero to the panel. Points use the same "top-left, y down" space as UIPolygon.
[RequireComponent(typeof(CanvasRenderer))]
public class UITriangle : MaskableGraphic
{
    [SerializeField] Vector2 tip, baseA, baseB;
    [Tooltip("0 = solid to the point. 0.4 = the last 40% toward the point fades out.")]
    [SerializeField, Range(0f, 1f)] float fade;
    [Tooltip("Grow the triangle outward by this much on every side (for an outline drawn behind it).")]
    [SerializeField] float expand;
    [Tooltip("How far the outline's point may run past the gold point, in outline widths. Longer spikes are shortened.")]
    [SerializeField] float miterLimit = 20f;

    public Vector2 Tip => tip;
    public Vector2 BaseA => baseA;
    public Vector2 BaseB => baseB;
    public float Fade => fade;
    public float Expand => expand;

    public void Set(Vector2 newTip, Vector2 a, Vector2 b, float newFade, float newExpand = 0f)
    {
        tip = newTip; baseA = a; baseB = b; fade = Mathf.Clamp01(newFade); expand = Mathf.Max(0f, newExpand);
        SetVerticesDirty();
    }

    // The outline of the shape, in "top-left, y down" space: base corner A, the point, base corner B.
    // When expanded, the two outline edges meet in a sharp spike past the point (like an inked
    // comic line), shortened if it would run further than miterLimit outline widths.
    public void GetCorners(out Vector2 a, out Vector2 tipA, out Vector2 tipCap, out Vector2 tipB, out Vector2 b)
    {
        Vector2 mid = (baseA + baseB) * 0.5f;
        Vector2 outOfTip = (tip - mid).sqrMagnitude > 1e-6f ? (tip - mid).normalized : Vector2.up;
        // normals pointing away from the triangle on each long edge
        Vector2 na = Away(tip - baseA, mid - baseA);
        Vector2 nb = Away(baseB - tip, mid - tip);
        a = baseA + na * expand;
        b = baseB + nb * expand;
        tipA = tip + na * expand;
        tipB = tip + nb * expand;
        tipCap = tip + outOfTip * expand;
        if (expand <= 0f) return;

        // where the two pushed-out edges meet: a sharp point past the gold one.
        // Very thin triangles would make that point run far off, so it is shortened (still sharp).
        if (Intersect(tipA, tip - baseA, tipB, tip - baseB, out Vector2 spike)
            && Vector2.Dot(spike - tip, outOfTip) > 0f)
        {
            Vector2 run = spike - tip;
            float max = miterLimit * expand;
            if (run.magnitude > max) spike = tip + run.normalized * max;
            tipA = tipCap = tipB = spike;
        }
    }

    static bool Intersect(Vector2 p, Vector2 r, Vector2 q, Vector2 s, out Vector2 hit)
    {
        float cross = r.x * s.y - r.y * s.x;
        hit = default;
        if (Mathf.Abs(cross) < 1e-6f) return false;
        Vector2 qp = q - p;
        float t = (qp.x * s.y - qp.y * s.x) / cross;
        hit = p + r * t;
        return true;
    }

    static Vector2 Away(Vector2 edge, Vector2 towardInside)
    {
        Vector2 n = new Vector2(-edge.y, edge.x);
        if (n.sqrMagnitude < 1e-8f) return Vector2.zero;
        n.Normalize();
        return Vector2.Dot(n, towardInside) > 0f ? -n : n;
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        Rect r = rectTransform.rect;
        Vector2 L(Vector2 p) => new Vector2(r.xMin + p.x, r.yMax - p.y);
        GetCorners(out Vector2 a, out Vector2 tA, out Vector2 cap, out Vector2 tB, out Vector2 b);

        Color32 solid = color;
        Color32 clear = solid; clear.a = 0;
        Color32 tipColor = fade > 0f ? clear : solid;
        // where the fade starts on each long edge (at the point itself when there is no fade)
        Vector2 fa = Vector2.Lerp(tA, a, fade);
        Vector2 fb = Vector2.Lerp(tB, b, fade);

        UIVertex v = UIVertex.simpleVert;
        void Add(Vector2 p, Color32 c) { v.position = L(p); v.color = c; vh.AddVert(v); }
        Add(a, solid);         // 0
        Add(fa, solid);        // 1
        Add(tA, tipColor);     // 2
        Add(cap, tipColor);    // 3
        Add(tB, tipColor);     // 4
        Add(fb, solid);        // 5
        Add(b, solid);         // 6
        // the point (fades out when fade > 0)
        vh.AddTriangle(1, 2, 3);
        vh.AddTriangle(1, 3, 4);
        vh.AddTriangle(1, 4, 5);
        // the solid body
        vh.AddTriangle(0, 1, 5);
        vh.AddTriangle(0, 5, 6);
    }
}
