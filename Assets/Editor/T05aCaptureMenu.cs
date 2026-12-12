using GameJam.Game;
using UnityEditor;
using UnityEngine;

// 〔2026-12-12 Claude 新建：一键出 T05a 验收截图。点菜单 → 重搭房间 → 自动进 Play → 截白天火 0 / 白天火 6 / 夜里火 0 / 夜里火 12
//   四张到 Art_Source/T05a/captures/ → 自动退出 Play。Game 视图请先选 1920×1080，截图就是这个尺寸。〕
[InitializeOnLoad]
public static class T05aCaptureMenu
{
    private const string PendingKey = "GameJam.T05a.CapturePending";

    static T05aCaptureMenu()
    {
        EditorApplication.playModeStateChanged += OnPlayModeChanged;
    }

    [MenuItem("GameJam/T05a 截 4 张对照图")]
    public static void BuildAndCapture()
    {
        if (EditorApplication.isPlaying)
        {
            StartCapture();
            return;
        }

        GreyboxSceneBuilder.Build();
        SessionState.SetBool(PendingKey, true);
        EditorApplication.isPlaying = true;
    }

    private static void OnPlayModeChanged(PlayModeStateChange change)
    {
        if (change != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(PendingKey, false))
            return;
        SessionState.SetBool(PendingKey, false);
        StartCapture();
    }

    private static void StartCapture()
    {
        // 搭场景脚本把 GreyboxCapture 挂在 GreyboxController 物体上
        GameObject host = GameObject.Find("GreyboxController");
        GreyboxCapture capture = host != null ? host.GetComponent<GreyboxCapture>() : null;
        if (capture == null)
        {
            Debug.LogError("T05a: 场景里找不到 GreyboxCapture，先点 GameJam/T05a Build Room");
            return;
        }
        capture.CaptureComparison(() => EditorApplication.isPlaying = false);
    }
}
