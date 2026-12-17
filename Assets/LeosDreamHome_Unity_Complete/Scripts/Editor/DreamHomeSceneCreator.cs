#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace LeosDreamHome.Editor
{
    public static class DreamHomeSceneCreator
    {
        [MenuItem("Leo's Dream Home/Create Ready-To-Play Scene (MainGame.unity)")]
        public static void CreatePlayableScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            if (Camera.main != null)
            {
                Camera.main.orthographic = true;
                Camera.main.orthographicSize = 5.4f;
                Camera.main.backgroundColor = new Color(0.55f, 0.82f, 0.96f);
                Camera.main.transform.position = new Vector3(0f, -0.55f, -10f);
            }

            if (!AssetDatabase.IsValidFolder("Assets/Scenes"))
                AssetDatabase.CreateFolder("Assets", "Scenes");

            string scenePath = "Assets/Scenes/MainGame.unity";
            EditorSceneManager.SaveScene(scene, scenePath);
            AssetDatabase.Refresh();
            Debug.Log("[Leo's Dream Home] Saved Assets/Scenes/MainGame.unity! Press Play to start.");
        }
    }
}
#endif
