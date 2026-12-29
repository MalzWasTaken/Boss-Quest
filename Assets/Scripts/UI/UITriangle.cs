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

    public Vector2 Tip => tip;
    public Vector2 BaseA => baseA;
    public Vector2 BaseB => baseB;
    public float Fade => fade;

    public void Set(Vector2 newTip, Vector2 a, Vector2 b, float newFade)
    {
        tip = newTip; baseA = a; baseB = b; fade = Mathf.Clamp01(newFade);
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        Rect r = rectTransform.rect;
        Vector2 L(Vector2 p) => new Vector2(r.xMin + p.x, r.yMax - p.y);

        UIVertex v = UIVertex.simpleVert;
        Color32 solid = color;

        if (fade <= 0f)
        {
            v.color = solid;
            v.position = L(tip); vh.AddVert(v);
            v.position = L(baseA); vh.AddVert(v);
            v.position = L(baseB); vh.AddVert(v);
            vh.AddTriangle(0, 1, 2);
            return;
        }

        // the fade line crosses both long edges, a fraction "fade" of the way from the point
        Vector2 fa = Vector2.Lerp(tip, baseA, fade);
        Vector2 fb = Vector2.Lerp(tip, baseB, fade);
        Color32 clear = solid; clear.a = 0;

        v.color = clear; v.position = L(tip); vh.AddVert(v);   // 0
        v.color = solid; v.position = L(fa); vh.AddVert(v);    // 1
        v.position = L(fb); vh.AddVert(v);                     // 2
        v.position = L(baseA); vh.AddVert(v);                  // 3
        v.position = L(baseB); vh.AddVert(v);                  // 4
        vh.AddTriangle(0, 1, 2);   // fading point
        vh.AddTriangle(1, 3, 4);   // solid body
        vh.AddTriangle(1, 4, 2);
    }
}
