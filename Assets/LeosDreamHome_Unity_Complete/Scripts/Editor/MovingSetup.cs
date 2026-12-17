using UnityEditor;
using UnityEditor.SceneManagement;
using System.Linq;
using System.Collections.Generic;
namespace LeosDreamHome {
public static class MovingSetup {
    [MenuItem("Jay Jays/Set Up Scenes")]
    static void Setup() {
        if (EditorApplication.isPlayingOrWillChangePlaymode || !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        if (!AssetDatabase.IsValidFolder("Assets/Scenes")) AssetDatabase.CreateFolder("Assets","Scenes");
        var paths = new[]{"StartScene","MainGame","EndScene"}.Select(n=>"Assets/Scenes/"+n+".unity").ToArray();
        foreach(var path in paths) {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(path)!=null) continue;
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Additive);
            if (!EditorSceneManager.SaveScene(scene,path)) return;
            EditorSceneManager.CloseScene(scene,true);
        }
        var list = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes.Where(s=>!paths.Contains(s.path)));
        list.Insert(0,new EditorBuildSettingsScene(paths[0],true));
        list.Add(new EditorBuildSettingsScene(paths[1],true));
        list.Add(new EditorBuildSettingsScene(paths[2],true));
        EditorBuildSettings.scenes=list.ToArray();
        EditorSceneManager.OpenScene(paths[0]);
    }
}
}
