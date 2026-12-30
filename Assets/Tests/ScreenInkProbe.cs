#if UNITY_EDITOR
using Boxsand;
using Boxsand.Magic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UIElements;

public sealed partial class MatterProbe
{
    bool screenTrial;
    int captured;
    float faint=1,peak;
    readonly double[][] inkTimes={new double[60],new double[60]};
    readonly System.Diagnostics.Stopwatch inkTimer=new();
    Texture2D pixel;

    void TrialKeyboard()
    {
        // Batch mode has no focused Game view. Only change a transient copy.
        var input=Instantiate(InputSystem.settings);
        input.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        input.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
        InputSystem.settings=input;
        trialKeys=InputSystem.AddDevice<Keyboard>();
    }
    bool ScreenTrial(int t)
    {
        var ink=duelHud.Ink;
        var camera=Camera.main;
        var v=walker.Vitals;
        if(t==1){
            TrialKeyboard();
            duelHud.BeginInkBoard();
            var view=camera.transform;
            Check(Vector2.Dot(ScreenInk.Bearing(view.forward,view),Vector2.down)>.99f&&
                Vector2.Dot(ScreenInk.Bearing(-view.right,view),Vector2.left)>.99f,"screen-relative attack direction");
        }
        if(captured!=0){duelHud.SaveInk(captured);captured=0;}
        if(t is >=46 and <=67 or >=75 and <=113 or >=125 and <=144 or >=158 and <=190 or >=200 and <=216){
            Shot("GoblinInk"+t,camera.transform.position,camera.transform.position+camera.transform.forward,camera.fieldOfView);
            duelHud.ClearInkBoard();captured=t;
        }
        if(t==58)Check(ink.Focused,"strong contact draws lines");
        if(t==68){
            portal.ToggleDuel();spells.Clear();
            walker.Relocate(new Vector3(0,.05f,-8));
            controls.CameraRig.ResetView(9,0);
            v.Damage(78);
        }
        if(t==78){
            Check(ink.Danger>0&&!ink.Focused,"faint border for low HP");
            walker.ReceiveHit(15,Vector3.left*3,walker.transform.position+Vector3.up,Vector3.left,DamageCause.GoblinSwing);
        }
        if(t==81)Check(!ink.Focused,"light contact skips heavy lines");
        if(t>=86&&t<=120){peak=Mathf.Max(peak,ink.Danger);faint=Mathf.Min(faint,ink.Danger);}
        if(t==115){
            Check(peak-faint>.035f&&faint>.3f,"critical double pulse at 7 percent");
            v.Heal(93);
        }
        if(t==124)InputSystem.QueueStateEvent(trialKeys,new KeyboardState(Key.Space));
        if(t==127){
            Check(!ink.Active,"healing clears warning");
            InputSystem.QueueStateEvent(trialKeys,new KeyboardState(Key.Q,Key.W));
        }
        if(t==130)Check(ink.Rushing&&walker.DashActive,"dash streaks");
        if(t==134)InputSystem.QueueStateEvent(trialKeys,new KeyboardState());
        if(t==141){
            Check(!ink.Active,"dash trail clears");
            InputSystem.QueueStateEvent(trialKeys,new KeyboardState(Key.Space,Key.W,Key.LeftShift));
        }
        if(t==168){
            Check(walker.Flying&&ink.Rushing,"boost flight streaks");
            controls.CameraRig.ResetView(32,0);
            InputSystem.QueueStateEvent(trialKeys,new KeyboardState(Key.C));
        }
        if(t==178)Check(!walker.Grounded&&ink.Rushing,"dive streaks");
        if(t==190){
            InputSystem.QueueStateEvent(trialKeys,new KeyboardState());
            walker.Relocate(new Vector3(-3,.05f,-7));
            controls.CameraRig.ResetView(10,13);
        }
        if(t==195||t==202){
            var warp=new SpellRecipe("warp test");warp.Add(Rune.Warp);
            var dest=new Vector3(3,0,4);
            if(t==195){
                cover=GameObject.CreatePrimitive(PrimitiveType.Cube);
                cover.transform.position=dest+Vector3.up;
                Physics.SyncTransforms();
            }
            spells.Cast(warp,walker.transform.position+Vector3.up,Vector3.forward,dest);
        }
        if(t==198){
            Check(!ink.Warping&&walker.transform.position.z<0,"blocked warp has no screen effect");
            cover.SetActive(false);Destroy(cover);
        }
        if(t==205)Check(ink.Warping&&walker.transform.position.z>0,"successful warp folds screen");
        if(t==215)Check(!ink.Active,"warp trail ends");
        if(t==217){
            v.Damage(93);
            ink.Gain=0;
        }
        if(t==220){
            Check(!ink.Active,"zero gain disables ink");
            ink.Gain=1;
            pixel=new Texture2D(1,1);
            duelHud.ShowHelp(true);
        }
        if(t==224){
            duelHud.CheckInkSlider(Check);
            duelHud.ShowHelp(false);
        }
        // Alternate identical stationary 1440x900 HUD frames. Fence each sample on a
        // single pixel, discard the first five frames of each batch after switching.
        if(t>=230){
            int index=t-230;
            if(index>0){
                duelHud.FenceInk(pixel);
                int frame=(index-1)%20,batch=(index-1)/20;
                if(frame>=5)inkTimes[batch%2][batch/2*15+frame-5]=inkTimer.Elapsed.TotalMilliseconds;
            }
            if(index==160){
                foreach(var times in inkTimes)System.Array.Sort(times);
                Debug.Log($"MAT ink frame median ms off {inkTimes[0][30]:F3} on {inkTimes[1][30]:F3}");
                duelHud.EndInkBoard();
                Destroy(pixel);InputSystem.RemoveDevice(trialKeys);
                return true;
            }
            ink.Gain=index/20%2;
            ink.Hurt(Vector3.forward,walker.transform.position+Vector3.up,1,camera);
            inkTimer.Restart();
        }
        return false;
    }
}

namespace Boxsand
{
    public sealed partial class SpellWorkshop
    {
        internal void BeginInkBoard(){
            board=RenderTexture.GetTemporary(1440,900,24,RenderTextureFormat.ARGB32);
            GetComponent<UIDocument>().panelSettings.targetTexture=board;
        }
        internal void ClearInkBoard(){
            var old=RenderTexture.active;
            RenderTexture.active=board;
            GL.Clear(true,true,Color.clear);
            RenderTexture.active=old;
        }
        internal void FenceInk(Texture2D pixel){
            var old=RenderTexture.active;
            RenderTexture.active=board;
            pixel.ReadPixels(new Rect(0,0,1,1),0,0,false);
            RenderTexture.active=old;
        }
        internal void SaveInk(int frame)=>SaveBoard("InkBoard"+frame,true);
        internal void CheckInkSlider(System.Action<bool,string> check){
            var settings=root.Q("settings");
            var label=settings.Query<Label>().ToList().Single(s=>s.text.StartsWith("화면 가장자리"));
            var slider=(Slider)label.parent[label.parent.IndexOf(label)+1];
            float recoil=controls.CameraRig.Feedback;
            slider.value=.4f;
            check(Ink.Gain==.4f&&controls.CameraRig.Feedback==recoil&&
                root.worldBound.Contains(slider.worldBound.center)&&root.Q("sheet").worldBound.height<=root.worldBound.height,
                "separate screen ink slider fits settings");
            slider.value=1;
        }
        internal void EndInkBoard(){
            GetComponent<UIDocument>().panelSettings.targetTexture=null;
            RenderTexture.ReleaseTemporary(board);
        }
    }
}
#endif
