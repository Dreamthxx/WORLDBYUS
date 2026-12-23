using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
public static class MatterCheck
{
    public static void Run()
    {
        if(!Application.isBatchMode)throw new System.InvalidOperationException("Batch mode only");
        if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-bakeHeads")>=0)SculptHeads.Bake();
        EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity");
        SessionState.SetBool("MaterialProbe",true);
        EditorApplication.EnterPlaymode();
    }
    [InitializeOnLoadMethod]
    static void Check()
    {
        if(!Application.isBatchMode)return;
        EditorApplication.playModeStateChanged+=state=>{
            if(state!=PlayModeStateChange.EnteredPlayMode||!SessionState.GetBool("MaterialProbe",false))return;
            SessionState.EraseBool("MaterialProbe");
            Object.FindFirstObjectByType<AudioListener>().gameObject.AddComponent<MatterProbe>();
        };
    }
}
