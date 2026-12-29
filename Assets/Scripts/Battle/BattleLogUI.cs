using UnityEngine;
using TMPro;
using System.Collections;
using System.Collections.Generic;

public class BattleLogUI : MonoBehaviour
{
    public static BattleLogUI Instance;

    public GameObject logPanel;
    public TMP_Text logText;
    public float messageDisplayTime = 1.2f;
    [Tooltip("On: messages show as the new slanted ribbon at the top of the screen. Off: the original log box.")]
    public bool useStyledLog = true;

    private Queue<string> messageQueue = new Queue<string>();
    private bool isDisplaying = false;

    void Awake()
    {
        Instance = this;
        logPanel.SetActive(false);
    }

    public void AddMessage(string message)
    {
        messageQueue.Enqueue(message);
        if (!isDisplaying)
            StartCoroutine(DisplayMessages());
    }

    IEnumerator DisplayMessages()
    {
        isDisplaying = true;
        StyledBattleLog styled = useStyledLog ? StyledBattleLog.Get() : null;
        if (styled == null) logPanel.SetActive(true);

        while (messageQueue.Count > 0)
        {
            string message = messageQueue.Dequeue();
            if (styled != null) styled.Show(message);
            else logText.text = message;
            yield return new WaitForSeconds(messageDisplayTime);
        }

        if (styled != null) styled.Hide();
        else logPanel.SetActive(false);
        isDisplaying = false;
    }
}
