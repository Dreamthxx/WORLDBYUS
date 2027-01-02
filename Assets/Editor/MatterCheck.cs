using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
public static class MatterCheck
{
    public static void Run()
    {
        if(!Application.isBatchMode)throw new System.InvalidOperationException("Batch mode only");
        if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-bakeHeads")>=0)SculptHeads.Bake();
        if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-bakeKitchen")>=0)Boxsand.EditorTools.CharacterBake.BakeKitchen();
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
            var host=Object.FindFirstObjectByType<AudioListener>().gameObject;
            if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-motionCheck")>=0)host.AddComponent<MotionProbe>();
            else if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-primitiveCheck")>=0)host.AddComponent<PrimitiveProbe>();
            else if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-interfaceCheck")>=0)host.AddComponent<InterfaceProbe>();
            else if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-constructCheck")>=0||
                System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-designCheck")>=0)host.AddComponent<ConstructProbe>();
            else if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-abilityCheck")>=0)host.AddComponent<AbilityPlayProbe>();
            else if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-kitchenCheck")>=0)host.AddComponent<KitchenProbe>();
            else host.AddComponent<MatterProbe>();
        };
    }
}
