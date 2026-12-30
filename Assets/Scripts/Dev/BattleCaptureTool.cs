using System;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;

// Dev-only helper: press F9 in a battle to save clean camera renders (no UI) for design mockups.
// Saves outside the project, to <persistentDataPath>/BattleCaptures/<time>/ : with-ui, clean, turned a little right, other shoulder, wide.
public class BattleCaptureTool : MonoBehaviour
{
    public Key key = Key.F9;
    public float[] turnDegrees = { 8f, 16f };
    public float wideFovScale = 1.3f;

    BattleMenuUI menu;

    void Start() => menu = FindAnyObjectByType<BattleMenuUI>();

    void Update()
    {
        if (Keyboard.current == null || !Keyboard.current[key].wasPressedThisFrame) return;
        var cam = Camera.main;
        if (cam == null) { Debug.LogWarning("[Capture] no main camera"); return; }

        string dir = Path.Combine(Application.persistentDataPath, "BattleCaptures",
                                  DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss"));
        Directory.CreateDirectory(dir);
        ScreenCapture.CaptureScreenshot(Path.Combine(dir, "0-with-ui.png"));   // written at end of frame

        Vector3 pos = cam.transform.position;
        Quaternion rot = cam.transform.rotation;
        float fov = cam.fieldOfView;
        try
        {
            Save(cam, Path.Combine(dir, "1-clean.png"));
            foreach (float deg in turnDegrees)
            {
                cam.transform.rotation = Quaternion.AngleAxis(deg, Vector3.up) * rot;
                Save(cam, Path.Combine(dir, $"2-turned-{deg:0}.png"));
            }
            cam.transform.rotation = rot;

            var hero = menu != null ? menu.CurrentHero : null;
            if (hero != null && TryEnemyCentre(out Vector3 enemies))
            {
                OtherShoulder(hero.transform.position, enemies, pos, rot * Vector3.forward,
                              out Vector3 p2, out Vector3 f2);
                cam.transform.SetPositionAndRotation(p2, Quaternion.LookRotation(f2, Vector3.up));
                Save(cam, Path.Combine(dir, "3-other-shoulder.png"));
                cam.transform.SetPositionAndRotation(pos, rot);
            }

            cam.fieldOfView = fov * wideFovScale;
            Save(cam, Path.Combine(dir, "4-wide.png"));
        }
        finally
        {
            cam.transform.SetPositionAndRotation(pos, rot);
            cam.fieldOfView = fov;
        }
        Debug.Log($"[Capture] saved battle renders to {dir}");
    }

    static bool TryEnemyCentre(out Vector3 centre)
    {
        centre = Vector3.zero;
        if (BattleManager.Instance == null) return false;
        int n = 0;
        foreach (var e in BattleManager.Instance.enemies)
            if (e != null && e.IsAlive) { centre += e.transform.position; n++; }
        if (n == 0) return false;
        centre /= n;
        return true;
    }

    // Mirrors the camera across the line from the hero to the enemies (the other shoulder)
    public static void OtherShoulder(Vector3 hero, Vector3 enemies, Vector3 camPos, Vector3 camForward,
                                     out Vector3 pos, out Vector3 forward)
    {
        Vector3 ahead = enemies - hero; ahead.y = 0f;
        Vector3 right = Vector3.Cross(Vector3.up, ahead.normalized);
        pos = camPos - 2f * Vector3.Dot(camPos - hero, right) * right;
        forward = camForward - 2f * Vector3.Dot(camForward, right) * right;
    }

    static void Save(Camera cam, string path)
    {
        int w = Screen.width, h = Screen.height;
        var rt = RenderTexture.GetTemporary(w, h, 24);
        var oldTarget = cam.targetTexture;
        var oldActive = RenderTexture.active;
        cam.targetTexture = rt;
        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
        tex.Apply();
        File.WriteAllBytes(path, tex.EncodeToPNG());
        cam.targetTexture = oldTarget;
        RenderTexture.active = oldActive;
        RenderTexture.ReleaseTemporary(rt);
        Destroy(tex);
    }
}
