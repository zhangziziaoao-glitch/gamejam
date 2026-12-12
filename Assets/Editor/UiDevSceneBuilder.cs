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

            System.IO.Directory.CreateDirectory("Assets/Scenes");
            bool saved = EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.Refresh();

            Debug.Log(saved
                ? "T05: UI_Dev 场景已生成 " + ScenePath
                : "T05: UI_Dev 场景保存失败");
        }
    }
}
