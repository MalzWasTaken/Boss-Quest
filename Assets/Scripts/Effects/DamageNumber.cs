using UnityEngine;
using TMPro;
using System.Collections;

public class DamageNumber : MonoBehaviour
{
    public float floatSpeed = 80f;
    public float fadeSpeed = 1.5f;
    public float lifetime = 1.2f;
    [Tooltip("Bold outlined numbers matching the new battle menu")]
    public bool useStyledNumbers = true;
    static readonly Color HealGreen = new Color(0.43f, 0.91f, 0.66f);

    private TMP_Text text;
    private CanvasGroup canvasGroup;

    void Awake()
    {
        text = GetComponent<TMP_Text>();
        canvasGroup = gameObject.AddComponent<CanvasGroup>();
    }

    public void Setup(float damage, bool isCrit)
    {
        text.text = ((int) damage).ToString();
        if (useStyledNumbers)
        {
            Restyle(isCrit ? StyledBattleMenu.Gold : StyledBattleMenu.Bone, isCrit ? 1.45f : 1.15f);
        }
        else
        {
            text.color = isCrit ? Color.yellow : Color.white;
            if (isCrit) text.fontSize = 40f;
        }
        StartCoroutine(Animate());
    }

    void Restyle(Color color, float sizeMultiplier)
    {
        var font = BattleMenuFonts.Anton;
        if (font != null) text.font = font;
        text.fontSize *= sizeMultiplier;
        text.color = color;
        text.outlineColor = StyledBattleMenu.Ink;
        text.outlineWidth = 0.28f;
        StartCoroutine(Pop());
    }

    // a quick punch in before floating away
    IEnumerator Pop()
    {
        for (float t = 0f; t < 0.14f; t += Time.deltaTime)
        {
            transform.localScale = Vector3.one * Mathf.Lerp(1.6f, 1f, t / 0.14f);
            yield return null;
        }
        transform.localScale = Vector3.one;
    }

    IEnumerator Animate()
    {
        float elapsed = 0f;
        Vector3 startPos = transform.position;

        while(elapsed < lifetime)
        {
            elapsed += Time.deltaTime;
            transform.position += Vector3.up * floatSpeed * Time.deltaTime;
            canvasGroup.alpha = 1f - (elapsed / lifetime);
            yield return null;
        }

        Destroy(gameObject);
    }

    public void SetupHeal(float amount)
    {
        text.text = $"+{Mathf.RoundToInt(amount)}";
        if (useStyledNumbers) Restyle(HealGreen, 1.15f);
        else text.color = Color.green;
        StartCoroutine(Animate());
    }
}