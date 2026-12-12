using GameJam.Game;
using GameJam.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace GameJam.EditorTools
{
    /// <summary>
    /// 一键搭 UI_Dev 场景：一个 GameController + 一个 UiDevRoot。
    /// 场景文件由编辑器生成，不手写。〔2026-12-12 沃克巴蒂 新建〕
    /// </summary>
    public static class UiDevSceneBuilder
    {
        private const string ScenePath = "Assets/Scenes/UI_Dev.unity";

        [MenuItem("GameJam/T05 Build UI Dev")]
        public static void Build()
        {
            if (EditorSceneManager.GetActiveScene().isDirty)
            {
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                    return;
            }

            UnityEngine.SceneManagement.Scene scene = EditorSceneManager.NewScene(
                NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

            GameObject controller = new GameObject("GameController");
            controller.AddComponent<GameController>();

            GameObject ui = new GameObject("UiDevRoot");
            UiDevRoot root = ui.AddComponent<UiDevRoot>();
            root.game = controller.GetComponent<GameController>();

            // 4 个可点击占位物件，让「点物件 → 高亮 → 再点进面板」这套交互能点能截图。
            // 占位用纯色方块；正式美术到位后替换 Sprite 即可。〔2026-12-12 DSH 改〕
            CreateHotspot("Window",    new Vector3(-6f, 0f, 0f), Hotspot.Window);
            CreateHotspot("Fireplace", new Vector3(-2f, 0f, 0f), Hotspot.Fireplace);
            CreateHotspot("Tree",      new Vector3( 2f, 0f, 0f), Hotspot.Tree);
            CreateHotspot("Bed",       new Vector3( 6f, 0f, 0f), Hotspot.Bed);

            System.IO.Directory.CreateDirectory("Assets/Scenes");
            bool saved = EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.Refresh();

            Debug.Log(saved
                ? "T05: UI_Dev 场景已生成 " + ScenePath
                : "T05: UI_Dev 场景保存失败");
        }

        private static void CreateHotspot(string name, Vector3 position, Hotspot hotspot)
        {
            GameObject go = new GameObject(name);
            go.transform.position = position;
            go.AddComponent<SpriteRenderer>().color = new Color(0.45f, 0.38f, 0.3f, 1f);
            go.AddComponent<BoxCollider2D>();
            HotspotObject hs = go.AddComponent<HotspotObject>();
            hs.hotspot = hotspot;
        }
    }
}
