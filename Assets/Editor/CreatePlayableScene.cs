using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
public static class CreatePlayableScene
{
    [MenuItem("MazeMind/Create Playable Arena Scene")]
    public static void Create()
    {
        var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        GameObject go=new GameObject("MazeMind Game Manager");go.AddComponent<WormArenaBootstrap>();
        EditorSceneManager.SaveScene(scene,"Assets/MazeMindArena.unity");
        EditorBuildSettings.scenes=new[]{new EditorBuildSettingsScene("Assets/MazeMindArena.unity",true)};
        Debug.Log("MazeMind arena scene created. Press Play to start.");
    }
    [InitializeOnLoadMethod]
    static void EnsureScene(){if(!System.IO.File.Exists("Assets/MazeMindArena.unity"))Create();}
}
