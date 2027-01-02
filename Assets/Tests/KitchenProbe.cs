#if UNITY_EDITOR
using System;
using System.IO;
using Boxsand;
using Boxsand.Magic;
using Boxsand.Environment;
using UnityEditor;
using UnityEditor.Media;
using Unity.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

[DefaultExecutionOrder(200)]
public sealed class KitchenProbe:MonoBehaviour
{
    RangeGate gate;
    Camera lens;
    Keyboard keyboard;
    HumanMotor player;
    int frame,film;
    float hp;
    bool movie;
    MediaEncoder encoder;
    SpellAudio soundtrack;
    readonly float[] samples=new float[4800];
    Vector3 origin,endEye,embeddedR,embeddedL;
    Quaternion endRotation;
    float endFov,originalFar;
    readonly Vector3[] lastUpper=new Vector3[2];
    float minBend=180,maxBend,peakStep,walkAngle,walkFlare;
    int minFrame,peakFrame;
    void Posture(Transform chest,string name,bool left=false)
    {
        var shoulder=chest.Find(left?"Shoulder L":"Shoulder R");
        var elbow=shoulder.Find("Elbow");
        var wrist=elbow.Find("Wrist");
        var origin=GiantKitchen.Center;
        float angle=Vector3.Angle(elbow.position-shoulder.position,Vector3.down);
        Debug.Log($"KITCHEN {name} from vertical={angle:F1} joint heights {shoulder.position.y-origin.y:F1}/{elbow.position.y-origin.y:F1}/{wrist.position.y-origin.y:F1}");
        if(angle>(name=="WalkSide"?30:50)||shoulder.position.y-wrist.position.y<9)
            throw new Exception("Chef shoulder raised or elbow flared: "+name);
        var target=origin+new Vector3(left?12:-12,19,chest.position.z-origin.z-10);
        if(name=="WalkSide")Detail(name,target+Vector3.forward*6,new(-31,-5,-18));
        else Detail(name,target,new(left?41:-41,0,-5));
    }
    void CheckArms(Transform chest,int f)
    {
        for(int i=0;i<2;i++){
            var shoulder=chest.Find(i==0?"Shoulder R":"Shoulder L");
            var elbow=shoulder.Find("Elbow");
            var wrist=elbow.Find("Wrist");
            var upper=shoulder.position-elbow.position;
            float bend=Vector3.Angle(upper,wrist.position-elbow.position);
            float step=Vector3.Angle(lastUpper[i],upper);
            if(!float.IsFinite(bend)||!float.IsFinite(step)||bend<28||bend>165||step>25)
                throw new Exception($"Chef arm {i} at {f}: elbow {bend:F1}, upper arm step {step:F1}");
            if(step>peakStep){peakStep=step;peakFrame=f;}
            if(bend<minBend){minBend=bend;minFrame=f;}
            maxBend=Mathf.Max(maxBend,bend);
            lastUpper[i]=upper;
        }
        if(f==719)Debug.Log($"KITCHEN arms min={minBend:F1} f{minFrame} max={maxBend:F1} peak={peakStep:F1} f{peakFrame}");
    }
    void Start()
    {
        InputSystem.settings=Instantiate(InputSystem.settings);
        InputSystem.settings.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
        CheckKitchenSound();
        keyboard=InputSystem.AddDevice<Keyboard>();
        Time.captureFramerate=20;
        gate=FindFirstObjectByType<RangeGate>();
        lens=FindFirstObjectByType<OrbitCamera>().GetComponent<Camera>();
        player=FindFirstObjectByType<HumanMotor>();
        movie=Array.IndexOf(Environment.GetCommandLineArgs(),"-kitchenMovie")>=0;
    }
    static void CheckKitchenSound()
    {
        var mixer=new SpellAudio(48000);
        var samples=new float[1024];
        for(var cue=SpellAudio.Cue.Chop;cue<SpellAudio.Cue.Count;cue++){
            for(int k=0;k<3;k++){
                mixer.Post(cue,.76f,.7f);
                float left=0,right=0;
                for(int n=0;n<84;n++){
                    mixer.Render(samples,2);
                    for(int i=0;i<samples.Length;i+=2){
                        left+=samples[i]*samples[i];
                        right+=samples[i+1]*samples[i+1];
                    }
                }
                if(!(right>.01f&&left>0&&right>5*left))
                    throw new Exception($"Failed to play {cue} sample {k}");
            }
        }
        Debug.Log("KITCHEN audio passed 24 stereo mixes");
    }
    void BeginRecording()
    {
        if(Array.IndexOf(Environment.GetCommandLineArgs(),"-introMovie")<0)return;
        var video=new VideoTrackAttributes{width=768,height=432,frameRate=new MediaRational(20),
            includeAlpha=false,bitRateMode=VideoBitrateMode.High};
        var sound=new AudioTrackAttributes{channelCount=2,sampleRate=new MediaRational(48000),language="kor"};
        soundtrack=new SpellAudio(48000);
        encoder=new MediaEncoder("Logs/ChefEntrance.mp4",video,sound);
    }
    void Shot(string name,int w=1280,int h=720,bool filmFrame=false)
    {
        var prev=RenderTexture.active;
        var prior=lens.targetTexture;
        var tex=RenderTexture.GetTemporary(w,h,24);
        lens.targetTexture=tex;lens.Render();RenderTexture.active=tex;
        var image=new Texture2D(w,h,filmFrame?TextureFormat.RGBA32:TextureFormat.RGB24,false);
        image.ReadPixels(new Rect(0,0,w,h),0,0);
        File.WriteAllBytes("Logs/Kitchen"+name+".png",image.EncodeToPNG());
        if(filmFrame){
            GiantKitchen.IntroAudio(soundtrack,(film-1)/20f,film/20f);
            soundtrack.Render(samples,2);
            using var chunk=new NativeArray<float>(samples,Allocator.Temp);
            if(!encoder.AddFrame(image)||!encoder.AddSamples(chunk))
                throw new Exception("Failed to encode the opening");
        }
        Destroy(image);lens.targetTexture=prior;RenderTexture.active=prev;
        RenderTexture.ReleaseTemporary(tex);
    }
    void Detail(string name,Vector3 target,Vector3 eye)
    {
        var t=lens.transform;
        var p=t.position;var q=t.rotation;
        try{
            t.position=target+eye;
            t.LookAt(target);
            Shot(name);
        }finally{t.SetPositionAndRotation(p,q);}
    }
    void LateUpdate()
    {
        try{
            int f=++frame;
            void KeyDown(Key key)=>InputSystem.QueueStateEvent(keyboard,new KeyboardState(key));
            if(f==1&&BodyProfile.Find("chef")!=null)throw new Exception("Kitchen boss exposed as a skin");
            if(f==7){originalFar=lens.farClipPlane;origin=player.transform.position;hp=player.Vitals.Health;KeyDown(Key.F8);}
            if(f is 8 or 199 or 727 or 744 or 749 or 757 or 767 or 888 or 899)InputSystem.QueueStateEvent(keyboard,new KeyboardState());
            if(f==8&&gate.Kitchen is {InIntro:true} scene){
                ++film;
                if(film==1){KeyDown(Key.D);if(movie)BeginRecording();}
                if(film==25&&Mathf.Abs(player.transform.position.x)>.01f)
                    throw new Exception("Input moved the falling player");
                if(movie)Shot("Intro"+film.ToString("000"),768,432,encoder!=null);
                if(film is 14 or 41 or 64 or 92 or 112 or 135 or 167 or 195 or 225 or 253)Shot("Scene"+film);
                if(film>=117&&film<=149){
                    var chest=GameObject.Find("Galley(Clone)").transform.Find("Chef/Waist/Chest");
                    foreach(string arm in new[]{"Shoulder L","Shoulder R"}){
                        var joint=chest.Find(arm);
                        float tilt=Vector3.Angle(joint.Find("Elbow").position-joint.position,Vector3.down);
                        walkAngle=Mathf.Max(walkAngle,tilt);
                        var downArm=(joint.Find("Elbow").position-joint.position).normalized;
                        walkFlare=Mathf.Max(walkFlare,Mathf.Abs(Mathf.Asin(downArm.x)*Mathf.Rad2Deg));
                    }
                    if(film==140)Posture(chest,"WalkSide");
                }
                if(film==50&&!player.Grounded)throw new Exception("Cinematic landing failed");
                if(film>266||player.Vitals.Health!=hp)throw new Exception("Intro timed out or hurt the player");
                endEye=lens.transform.position;
                endRotation=lens.transform.rotation;
                endFov=lens.fieldOfView;
                frame--;return;
            }
            if(f==8){
                encoder?.Dispose();encoder=null;
                if(film<260||!player.Grounded)throw new Exception("Missing opening");
                Debug.Log($"KITCHEN walk angle={walkAngle:F1} lateral spread={walkFlare:F1}");
                Debug.Log($"KITCHEN intro landed, frames={film} camera={lens.transform.position}");
                if(Vector3.Distance(endEye,lens.transform.position)>.05f||
                    Quaternion.Angle(endRotation,lens.transform.rotation)>.15f||Mathf.Abs(endFov-lens.fieldOfView)>.1f)
                    throw new Exception("Camera jumped during handoff");
            }
            if(f==10&&gate.Kitchen==null)throw new Exception("F8 failed to enter");
            if(f==14)Debug.Log($"KITCHEN enter {player.transform.position} {lens.transform.position} {lens.fieldOfView}");
            if(f is 43 or 122 or 143 or 244 or 265 or 286 or 311 or 327 or 386 or 448 or 477 or 489 or 519 or 550 or 640 or 668)Shot((f>=380?f-40:f).ToString());
            if(f>=20&&f<=719){
                var room=GameObject.Find("Galley(Clone)").transform;
                var chest=room.Find("Chef/Waist/Chest");
                var board=room.Find("Board");
                var burner=room.Find("Wok/Range");
                var knife=room.Find("Cleaver");var other=room.Find("Second cleaver");
                var wrist=chest.Find("Shoulder R/Elbow/Wrist");
                var left=chest.Find("Shoulder L/Elbow/Wrist");
                if(f==43)Posture(chest,"IdleSide");
                if(f==143)Posture(chest,"CutSide",gate.Kitchen.Mark.x>0);
                CheckArms(chest,f);
                if(f==314){
                    embeddedR=knife.position;
                    embeddedL=other.position;
                }
                if(f>=324&&f<=337){
                    if(Vector3.Distance(embeddedR,knife.position)>.01f||Vector3.Distance(embeddedL,other.position)>.01f||
                       Vector3.Distance(wrist.TransformPoint(-ChefMotion.GripOffset(1)),knife.position)<11||
                       Vector3.Distance(left.TransformPoint(-ChefMotion.GripOffset(-1)),other.position)<11)
                        throw new Exception("Both cleavers must stay planted without the chef holding them");
                }
                if(f==327){
                    foreach(var item in new[]{(cut:"Cut 1",blade:knife),(cut:"Cut 2",blade:other)}){
                        var scar=board.Find(item.cut);
                        if(!scar.GetComponent<Renderer>().enabled||
                            Vector3.Distance(scar.TransformPoint(12,0,0),item.blade.TransformPoint(12,-6.43f,0))>.04f)
                            throw new Exception("Wall left a cut away from its blade");
                    }
                }
                if(f==402){
                    int splits=0;
                    foreach(Transform child in board)if(child.GetComponent<Renderer>().enabled)splits++;
                    if(splits!=3)throw new Exception($"Expected three marks, got {splits}");
                    Detail("Cuts",board.position,new(0,27,-7));
                }
                if(f<=420){
                    void Grip(Transform hand,Transform tool){
                        if(f>=305&&f<=361)return;
                        var p=hand.TransformPoint(-ChefMotion.GripOffset(hand==wrist?1:-1));
                        if(Vector3.Distance(p,tool.position)>.04f)
                            throw new Exception($"Detached {tool.name} on frame {f}");
                    }
                    Grip(wrist,knife);Grip(left,other);
                }
                if(f==43){
                    Detail("Reach",left.TransformPoint(-ChefMotion.GripOffset(-1)),new(5,5,-9));
                    var face=chest.Find("Head");
                    Detail("Face",face.TransformPoint(0,.081f,.141f),new(-7,-10,-15));
                    Detail("Jacket",chest.TransformPoint(0,.34f,.195f),new(-10,1,-18));
                }
                if(f==143){
                    if(!room.Find("Splinters").GetComponent<Renderer>().enabled)
                        throw new Exception("Missing chip burst");
                    var active=gate.Kitchen.Mark.x<=0?knife:other;
                    var point=active.TransformPoint(12,-6.8f,0);
                    var mark=gate.Kitchen.Mark+GiantKitchen.Center;
                    var scar=board.Find("Cut 0");
                    if(!scar.GetComponent<Renderer>().enabled||
                        Vector3.Distance(scar.TransformPoint(12,0,0),mark)>.04f||
                        Vector3.Distance(mark,GiantKitchen.Center+Vector3.back*5)>.55f)
                        throw new Exception("Bad impact scatter or misplaced cut");
                    if(point.y>board.position.y||Vector3.ProjectOnPlane(point-mark,Vector3.up).magnitude>.07f)
                        throw new Exception("The edge missed its lock");
                    if(Mathf.Abs(active.InverseTransformPoint(player.transform.position).z)<.7f)
                        throw new Exception("Blade crossed the player");
                    Detail("Grip",active.position,new(active==knife?-5:5,4,-6));
                }
                if(board.position.x-burner.position.x<39)
                    throw new Exception("Burner crossed under the board");
                if(Mathf.Abs(burner.position.x)>10&&burner.position.y+3.34f>GiantKitchen.Center.y)
                    throw new Exception("Wok rim crossed the chopping surface");
                if(f is 261 or 286 or 311 or 323 or 414){
                    float y=board.position.y;
                    var a=knife.TransformPoint(12,-6.8f,0);
                    var b=other.TransformPoint(12,-6.8f,0);
                    if(f==261&&(a.y-y<9||b.y-y<9))throw new Exception("Missing two-hand preparation");
                    int count=(a.y<=y?1:0)+(b.y<=y?1:0);
                    int expected=f switch{286=>1,311 or 323=>2,_=>0};
                    if(count!=expected||a.x>=b.x)throw new Exception($"Wall count at {f}: {count}, expected {expected}");
                }
            }
            if(f==193)KeyDown(Key.D);
            if(f==731){
                var board=GameObject.Find("Galley(Clone)").transform.Find("Board");
                foreach(Transform cut in board)if(cut.GetComponent<Renderer>().enabled)
                    throw new Exception("Reset left cracks on the chopping block");
            }
            if(movie&&f>=12&&f<=720&&f%2==0)Shot("Frame"+f.ToString("000"),768,432);
            if(f>=20&&f<=720){
                if(player.Vitals.Health!=hp||player.transform.position.y<GiantKitchen.Center.y-.4f)
                    throw new Exception($"Unsafe platform at {f}: {player.transform.position}");
                if(f==550){
                    var chest=player.transform.position+Vector3.up;
                    if(lens.WorldToViewportPoint(chest).y<.09f||Physics.Linecast(lens.transform.position,chest,1))
                        throw new Exception("Camera below rim or view occluded by wok");
                    if(!Physics.Raycast(chest,Vector3.down,out var hit,1.3f,1)||hit.normal.y<.7f)
                        throw new Exception("Missing wok floor");
                }
                if(f==530&&!player.Grounded)throw new Exception("No wok support");
            }
            if(f==726)KeyDown(Key.R);
            if(f==730&& (gate.Kitchen.Selection!=GiantKitchen.Show.Auto||gate.Kitchen.PreferredMood.HasValue||
                Vector3.Distance(player.transform.position,GiantKitchen.Center+Vector3.back*5)>.15f))
                throw new Exception("Kitchen reset did not restore the start");
            if(f==743)KeyDown(Key.F8);
            if(f==747){
                if(gate.Kitchen!=null||Mathf.Abs(originalFar-lens.farClipPlane)>.001f||Vector3.Distance(origin,player.transform.position)>.25f)throw new Exception("F8 return");
                KeyDown(Key.F8);
            }
            if(f==751){
                FindFirstObjectByType<LabControls>().ReplayKitchen();
                if(!gate.Kitchen.InIntro||gate.Kitchen.IntroTime!=0)throw new Exception("Replay failed");
            }
            if(f==752)KeyDown(Key.R);
            if(f==753)InputSystem.QueueStateEvent(keyboard,new KeyboardState());
            if(f==754&&(gate.Kitchen.InIntro||!player.Grounded))throw new Exception("Intro skip failed");
            if(f==755){
                if(gate.Kitchen==null)throw new Exception("Repeat entry");
                KeyDown(Key.F8);
            }
            if(f==760){
                if(gate.Kitchen!=null||GameObject.Find("Galley(Clone)"))throw new Exception("Kitchen leak");
                player.Relocate(gate.transform.position);
            }
            if(f==766){
                if(!gate.Inside)throw new Exception("Could not enter sector 02");
                KeyDown(Key.F8);
            }
            if(f==770){
                if(gate.Kitchen==null||gate.Inside)throw new Exception("F8 from sector 02");
                gate.Kitchen.Select(GiantKitchen.Show.Watch);
                player.Relocate(GiantKitchen.Center+new Vector3(11,.05f,1));
            }
            if(f==858)KeyDown(Key.Space);
            if(f==881){
                var cook=GameObject.Find("Galley(Clone)").transform.Find("Chef/Waist/Chest/Head");
                if(cook.forward.x<.1f||player.transform.position.y<GiantKitchen.Center.y+1)
                    throw new Exception($"Gaze or flight {cook.forward} {player.transform.position}");
                if(gate.Kitchen.Selection!=GiantKitchen.Show.Watch)throw new Exception("Mode lost");
                Shot("Flight");
            }
            if(f==898) {
                gate.Kitchen.Restart();
                gate.Kitchen.SelectMood(ChefMotion.Mood.Furious);
            }
            if(f>898&&f<=1178){
                int index=f-898;
                var room=GameObject.Find("Galley(Clone)").transform;
                var plank=room.Find("Board");
                var foot=plank.InverseTransformPoint(player.transform.position);
                if(Mathf.Abs(foot.x)<18&&Mathf.Abs(foot.z)<12&&foot.y<-.03f)
                    throw new Exception($"Toss crossed the player at {index}: {foot}");
                if(index==67){
                    var board=room.Find("Board");
                    if(board.localPosition.y<5||Quaternion.Angle(board.localRotation,Quaternion.identity)<10)
                        throw new Exception("Furious exchange did not throw the board");
                    Shot("Toss");
                }
                if(movie&&index%2==0&&index<=126)Shot("Toss"+index.ToString("000"),768,432);
                if(index==141&&(!player.Grounded||player.Vitals.Health!=hp))
                    throw new Exception("No support after throw");
            }
            if(f==1181)KeyDown(Key.F8);
            if(f==1182)InputSystem.QueueStateEvent(keyboard,new KeyboardState());
            if(f==1187){
                if(!gate.Inside||gate.Kitchen!=null)throw new Exception("Sector 02 return");
                if(walkAngle>32||walkFlare>21)throw new Exception("Walk lost its relaxed shoulder posture");
                Debug.Log("KITCHEN_CHECK passed both sectors, scatter, cracks, release, regrip, rail, toss, ground, reset, gaze, flight and exit");
                EditorApplication.Exit(0);
            }
        }catch(Exception e){encoder?.Dispose();Debug.LogException(e);enabled=false;EditorApplication.Exit(1);}
    }
}
#endif
