#if UNITY_EDITOR
using System;
using Boxsand;
using Boxsand.Magic;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

// MatterCheck.Run -motionCheck. Sample after locomotion, casting and cloth.
[DefaultExecutionOrder(90)]
public sealed partial class MotionProbe : MonoBehaviour
{
    sealed class IdleCheck
    {
        readonly Transform left,right,hips,chest;
        readonly Vector3 l,r,center;
        readonly Quaternion neutral;
        float drift,breath;

        internal IdleCheck(Func<RigSocket,Transform> at,BodyProfile body)
        {
            for(int i=0;i<(int)RigSocket.Count;i++){
                var joint=(RigSocket)i;
                if(body.Supports(joint)!=(at(joint)!=null))throw new Exception("Socket mismatch "+joint);
            }
            left=at(RigSocket.LeftFoot);right=at(RigSocket.RightFoot);
            hips=at(RigSocket.Hips);chest=at(RigSocket.Chest);
            l=left.position;r=right.position;center=hips.position;neutral=chest.rotation;
        }

        internal void Sample()
        {
            drift=Mathf.Max(drift,Vector3.Distance(l,left.position));
            drift=Mathf.Max(drift,Vector3.Distance(r,right.position));
            drift=Mathf.Max(drift,Vector3.ProjectOnPlane(hips.position-center,Vector3.up).magnitude);
            breath=Mathf.Max(breath,Quaternion.Angle(neutral,chest.rotation));
        }

        internal void Verify(string actor)
        {
            string info=$"M1001 {actor} drift={drift:F5}m chest={breath:F2}deg";
            if(!(drift<.002f&&breath>.3f))throw new Exception(info);
            Debug.Log("MOTION_CHECK "+info);
        }
    }

    readonly AbilityRigs pool=new();
    AbilityRigs.Rig player;
    IdleCheck idle;
    OrbitCamera orbit;
    HumanMotor motor;
    Keyboard keyboard;
    WalkCheck walk;
    readonly bool capture=Array.IndexOf(Environment.GetCommandLineArgs(),"-motionFrames")>=0;
    GoblinRig preview;
    int frame;
    void Start()
    {
        Time.captureFramerate=30;
        motor=FindFirstObjectByType<HumanMotor>();
        orbit=FindFirstObjectByType<OrbitCamera>();
        orbit.FreeAim=false;
        orbit.ResetView(0,0);
    }

    static void CheckGaze(string actor,Func<RigSocket,Transform> at,int side)
    {
        var head=at(RigSocket.Head);
        var chest=at(RigSocket.Chest);
        float yaw=side*Mathf.DeltaAngle(0,head.eulerAngles.y);
        float shoulder=side*Mathf.DeltaAngle(0,chest.eulerAngles.y);
        float lift=side*head.forward.y;
        string info=$"M1002 {actor} side={side} head={yaw:F1} chest={shoulder:F1} vertical={lift:F2}";
        if(!(yaw>58&&yaw<86&&shoulder>16&&shoulder<44&&yaw-shoulder<=45&&lift>.08f))
            throw new Exception(info);
        Debug.Log("MOTION_CHECK "+info);
    }

    // Measure the rendered ankles in world space, independently of the gait's phase.
    sealed class WalkCheck
    {
        readonly Transform[] feet;
        readonly Vector3[] anchor=new Vector3[2];
        readonly bool[] down=new bool[2];
        readonly int[] contacts=new int[2];
        readonly float floor;
        float drift;
        int held;
        internal WalkCheck(Func<RigSocket,Transform> at,float floor)
        {
            feet=new[]{at(RigSocket.LeftFoot),at(RigSocket.RightFoot)};
            this.floor=floor;
        }
        internal void Sample()
        {
            for(int i=0;i<2;i++){
                var p=feet[i].position;
                bool contact=p.y<=floor+.001f;
                if(contact&&!down[i]){anchor[i]=p;contacts[i]++;}
                if(contact&&down[i]){
                    held++;
                    drift=Mathf.Max(drift,Vector3.ProjectOnPlane(p-anchor[i],Vector3.up).magnitude);
                }
                down[i]=contact;
            }
        }
        internal void Verify(string actor)
        {
            string info=$"M2001 {actor} left={contacts[0]} right={contacts[1]} held={held} drift={drift:F5}m";
            if(!(contacts[0]>=2&&contacts[1]>=2&&held>=10&&drift<.005f))throw new Exception(info);
            Debug.Log("MOTION_CHECK "+info);
        }
    }

    void StartWalk()
    {
        orbit.ResetView(0,0);
        var settings=Instantiate(InputSystem.settings);
        settings.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
        InputSystem.settings=settings;
        keyboard=InputSystem.AddDevice<Keyboard>();
        InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.W));
    }

    void CheckCopies()
    {
        var world=FindFirstObjectByType<SpellWorld>();
        AbilityRigs.Rig Spawn(BodyProfile profile,bool option)
        {
            var plan=new Blueprint(1){profile=profile,skinOption=option};
            plan.Finish();
            return pool.Add(world,null,new AbilityCommand{duration=15},preview:plan);
        }
        var first=Spawn(BodyProfile.Goblin,true);
        var goblin=first.view;
        var hand=goblin.At(RigSocket.RightHand);
        var start=hand.rotation;
        if(!BodyProfile.Goblin.TryMotion("Swing",out int swing))throw new Exception("Swing missing");
        first.Animate(new AbilityCommand{count=swing,speed=1});
        first.Tick(.4f);
        if(Quaternion.Angle(start,hand.rotation)<10)throw new Exception("Swing inactive");
        pool.Release(first);
        player=Spawn(BodyProfile.Human,false);
        if(goblin.root.gameObject.activeSelf||!BodyProfile.Human.TryMotion("Hold",out int hold)||
            !BodyProfile.Human.TryMotion("Mirror",out int mirror)||BodyProfile.Human.TryMotion("Swing",out _))
            throw new Exception("Player profile or pool switch");
        player.Animate(new AbilityCommand{count=hold});
        var head=player.view.At(RigSocket.Head);
        var held=head.localRotation;
        head.localRotation*=Quaternion.Euler(0,30,0);
        player.Tick(0);
        if(Quaternion.Angle(held,head.localRotation)>.1f)throw new Exception("Hold accumulated overlay");
        pool.Release(player);
        var second=Spawn(BodyProfile.Goblin,false);
        if(second.view!=goblin||goblin.At(RigSocket.Club).localScale.x>.001f||
            Quaternion.Angle(start,hand.rotation)>.1f)throw new Exception("Pooled goblin reset");
        pool.Release(second);
        int commonErrors=0;
        foreach(var profile in BodyProfile.Models){
            if(BodyProfile.Find(profile.key)!=profile)throw new Exception("Missing profile "+profile.key);
            var copy=Spawn(profile,true);
            if(copy.view.root.GetComponentInChildren<EntityMotor>()||copy.view.root.GetComponentInChildren<Collider>())
                throw new Exception("Game logic on model "+profile.key);
            var joint=copy.view.At(RigSocket.Head);
            copy.Tick(0);
            var neutral=joint.localRotation;
            copy.Bend(new AbilityCommand{count=(int)RigSocket.Head,direction=Vector3.up*20});
            for(int n=0;n<4;n++)copy.Tick(0);
            if(Mathf.Abs(Quaternion.Angle(neutral,joint.localRotation)-20)>.1f)
                throw new Exception("Paused bone offset "+profile.key);
            copy.Bend(new AbilityCommand{count=(int)RigSocket.Head});
            copy.Tick(0);
            if(Quaternion.Angle(neutral,joint.localRotation)>.1f)throw new Exception("Bone reset "+profile.key);
            foreach(string id in new[]{"M1001","M1002","M2001","M2002","M3002","M3003","M3004","M7001","M7003"}){
                if(!profile.TryMotion(id,out int clip))throw new Exception("Missing "+id+" on "+profile.key);
                copy.Animate(new AbilityCommand{count=clip,speed=1});
                for(int i=0;i<40;i++)copy.Tick(1f/30);
            }
            if(Mathf.Abs(copy.view.At(RigSocket.Chest).up.y)>.25f)throw new Exception("Independent death "+profile.key);
            CheckTransitions(copy.view);
            if(profile.Quadruped)CheckQuadruped(copy.view);
            else commonErrors+=CheckCommon(copy);
            pool.Release(copy);
        }
        if(commonErrors>0)throw new Exception($"Common motion failures: {commonErrors}");
        Debug.Log("MOTION_CHECK all profiles: independent playback passed");
        player=Spawn(BodyProfile.Human,false);
        player.Animate(new AbilityCommand{count=mirror});
        idle=new IdleCheck(player.view.At,BodyProfile.Human);
        Debug.Log("MOTION_CHECK profile, swing, hold, pooling passed");
    }

    // Interrupt every registered action in mid-pose, then interrupt the return itself.
    // Compare local joints, independent of the owner's world movement and scale.
    static void CheckTransitions(CharacterView view)
    {
        var model=view.profile;
        const float dt=1f/60;
        var before=new Quaternion[(int)RigSocket.Count];
        var hips=view.At(RigSocket.Hips);
        var origin=view.root.position;
        var facing=view.root.rotation;
        float peak=0,rise=0;
        MotionClip Clip(MotionId id){
            if(!model.TryMotion(id.ToString(),out int index))throw new Exception(model.key+" missing "+id);
            return model.Clip(index);
        }
        var idle=Clip(MotionId.Idle);
        var death=Clip(MotionId.Death);
        void Switch(MotionClip from,MotionClip to){
            var p=hips.localPosition;
            for(int i=0;i<before.Length;i++)
                if(model.Supports((RigSocket)i))before[i]=view.At((RigSocket)i).localRotation;
            view.Evaluate(to,dt,dt,Vector3.zero,0,Vector3.right,false);
            float change=Vector3.Distance(p,hips.localPosition);
            rise=Mathf.Max(change,rise);
            for(int i=0;i<before.Length;i++){
                if(!model.Supports((RigSocket)i))continue;
                float angle=Quaternion.Angle(before[i],view.At((RigSocket)i).localRotation);
                if(!(angle<12&&change<.06f))
                    throw new Exception($"{model.key} {from.key} -> {to.key} {(RigSocket)i} step {angle:F2}° hips {change:F3}m");
                peak=Mathf.Max(peak,angle);
            }
        }
        int count=0;
        foreach(var clip in model.clips){
            if(clip==idle)continue;
            view.ResetPose();
            view.Evaluate(clip,clip.frames/60f,dt,view.NominalVelocity(clip),0,Vector3.right,false);
            Switch(clip,idle);
            var paused=hips.localPosition;
            var frozen=view.At(RigSocket.Chest).localRotation;
            view.Sample(0,view.root.position);
            if(hips.localPosition!=paused||Quaternion.Angle(frozen,view.At(RigSocket.Chest).localRotation)>.1f)
                throw new Exception(model.key+" moved while transition paused");
            Switch(idle,death);
            for(int i=2;i<=74;i++)view.Evaluate(death,i*dt,dt,Vector3.zero,0,Vector3.right,false);
            if(Mathf.Abs(view.At(RigSocket.Chest).up.y)>.25f)throw new Exception(model.key+" stuck in transition after "+clip.key);
            count++;
        }
        view.root.SetPositionAndRotation(origin,facing);
        view.ResetPose();
        Debug.Log($"MOTION_TRANSITION {model.key} clips={count} peak={peak:F2} hips={rise:F3}m");
    }

    // Optional side-by-side review frames from the live player and a patrol rig.
    void Shot(string name,int tick,Vector3 origin,float height)
    {
        if(!capture||tick%2!=0)return;
        const int size=400;
        var cam=new GameObject("Motion camera").AddComponent<Camera>();
        cam.CopyFrom(Camera.main);cam.enabled=false;cam.aspect=1;cam.fieldOfView=37;
        cam.cullingMask|=LayerMask.GetMask("Player");
        var focus=origin+Vector3.up*(height*.5f);
        if(name=="Goblin"&&tick<46)focus+=new Vector3(.15f,-.08f,0);
        bool front=tick<(name.StartsWith("Reaction")?28:name.StartsWith("Ground")?40:46);
        if(name.StartsWith("Reaction")&&tick>=56)focus.y-=height*.16f;
        cam.transform.position=focus+height*(front?new Vector3(.08f,.13f,1.91f):new Vector3(1.83f,.21f,.6f));
        cam.transform.LookAt(focus);
        var target=RenderTexture.GetTemporary(size,size,24);
        var previous=RenderTexture.active;
        var pixels=new Texture2D(size,size,TextureFormat.RGB24,false);
        using var outline=new Boxsand.Frontier.ContourPass(cam);
        cam.targetTexture=target;cam.Render();RenderTexture.active=target;
        pixels.ReadPixels(new Rect(0,0,size,size),0,0);pixels.Apply();
        System.IO.File.WriteAllBytes($"Logs/Motion{name}{tick:D3}.png",pixels.EncodeToPNG());
        cam.targetTexture=null;RenderTexture.active=previous;RenderTexture.ReleaseTemporary(target);
        Destroy(pixels);Destroy(cam.gameObject);
    }

    // Unity skins a mesh once per frame. Advance the review rig in real frames.
    void PreviewGoblin(int tick)
    {
        if(tick==0){
            var host=GoblinRig.Spawn(GoblinRole.Brawler);
            host.position=new Vector3(-2.6f,0,-4);
            preview=new GoblinRig(host,GoblinRole.Brawler,pooled:true);
            preview.ResetPose();
        }
        if(tick<46){
            int side=tick<23?1:-1;
            preview.Pose(GoblinMove.Chase,tick/30f,Vector3.zero,side*90,1/30f,targetPitch:-18*side,tracking:true);
        }else{
            var velocity=Vector3.forward*1.18f;
            preview.root.position+=velocity/30;
            preview.Pose(GoblinMove.Patrol,(tick-46)/30f,velocity,0,1/30f);
        }
        Shot("Goblin",tick,preview.root.position,tick<46?1.47f:1.27f);
        if(tick==107){preview.Dispose();Destroy(preview.root.gameObject);}
    }

    static void CheckGoblin(GoblinRole role)
    {
        var host=GoblinRig.Spawn(role);
        host.localScale=Vector3.one*GoblinRig.Size(role);
        var rig=new GoblinRig(host,role,pooled:true);
        try{
            rig.ResetPose();
            var check=new IdleCheck(rig.At,BodyProfile.Goblin);
            for(int i=1;i<=180;i++){
                rig.Pose(GoblinMove.Idle,i/30f,Vector3.zero,0,1/30f);
                check.Sample();
            }
            check.Verify(role.ToString());
            foreach(int side in new[]{1,-1}){
                for(int i=0;i<23;i++){
                    rig.Pose(GoblinMove.Chase,i/30f,Vector3.zero,side*90,1/30f,targetPitch:-18*side,tracking:true);
                }
                CheckGaze(role.ToString(),rig.At,side);
            }
            rig.ResetPose();
            float size=GoblinRig.Size(role);
            var steps=new WalkCheck(rig.At,.06f*size);
            for(int i=0;i<120;i++){
                var velocity=Vector3.forward*(1.18f/size);
                host.position+=velocity*(size/30f);
                rig.Pose(GoblinMove.Patrol,i/30f,velocity,0,1/30f);
                if(i>=12)steps.Sample();
            }
            steps.Verify(role.ToString());
            CheckInterruptedAttack(rig,role);
        }finally{rig.Dispose();Destroy(host.gameObject);}
    }

    static void CheckInterruptedAttack(GoblinRig rig,GoblinRole role)
    {
        var attack=role switch {
            GoblinRole.Brawler=>GoblinMove.Swing,GoblinRole.Shield=>GoblinMove.Thrust,
            GoblinRole.Scout=>GoblinMove.Stab,GoblinRole.Slinger=>GoblinMove.Sling,
            GoblinRole.Shaman=>GoblinMove.Thorns,GoblinRole.Chief=>GoblinMove.Maul,
            _=>throw new ArgumentOutOfRangeException(nameof(role))
        };
        const float dt=1/30f;
        rig.ResetPose();
        var standing=rig.hips.localPosition;
        var ready=rig.Tip;
        for(int i=0;i<=9;i++)rig.Pose(attack,i*dt,Vector3.zero,0,dt);
        rig.Pose(GoblinMove.Flinch,.075f,Vector3.zero,0,dt,recoil:Vector3.right);
        if(!(rig.chest.up.x>.15f))throw new Exception($"{role} failed to interrupt {attack}");
        for(int i=0;i<=30;i++)rig.Pose(GoblinMove.Dead,i*dt,Vector3.zero,0,dt);
        var tip=rig.Tip;
        var ear=rig.ears[0].localRotation;
        var head=rig.head.rotation;
        var hips=rig.hips.localPosition;
        for(int i=31;i<=60;i++){
            rig.Pose(GoblinMove.Dead,i*dt,Vector3.zero,0,dt);
            if(!(hips.y<standing.y-.2f&&Vector3.Distance(hips,rig.hips.localPosition)<.001f
                &&Vector3.Distance(tip,rig.Tip)<.001f&&Quaternion.Angle(head,rig.head.rotation)<.1f
                &&Quaternion.Angle(ear,rig.ears[0].localRotation)<.1f))
                throw new Exception($"{role} moved after death at frame {i}");
        }
        rig.ResetPose();
        if(!(Vector3.Distance(standing,rig.hips.localPosition)<.001f&&Vector3.Distance(ready,rig.Tip)<.001f))
            throw new Exception($"{role} failed to reset after death");
        Debug.Log($"MOTION_CHECK {role} {attack} -> Flinch -> Dead -> reset passed");
    }

    void LateUpdate()
    {
        try{
            if(++frame<60)return;
            if(frame>348){
                SampleMounted();
                if(review.MoveNext())return;
                InputSystem.RemoveDevice(keyboard);
                Debug.Log("MOTION_CHECK passed");
                enabled=false;EditorApplication.Exit(0);
                return;
            }
            if(capture&&frame>=90&&frame<198)PreviewGoblin(frame-90);
            if(frame==60){CheckCopies();return;}
            player.Tick(Time.deltaTime);
            if(frame<=240)idle.Sample();
            if(frame==240){idle.Verify("Player");orbit.ResetView(-16,78);if(capture)player.root.gameObject.SetActive(false);}
            if(frame>240)Shot("Player",frame-241,motor.transform.position,1.92f);
            if(frame==263){CheckGaze("Player",player.view.At,1);orbit.ResetView(16,-78);}
            if(frame==286){CheckGaze("Player",player.view.At,-1);StartWalk();}
            if(frame<298)return;
            player.root.position=motor.transform.position;
            walk??=new WalkCheck(player.view.At,motor.transform.position.y+.092f);
            walk.Sample();
            if(frame<348)return;
            InputSystem.QueueStateEvent(keyboard,new KeyboardState());
            walk.Verify("Player");
            foreach(GoblinRole role in Enum.GetValues(typeof(GoblinRole)))CheckGoblin(role);
            pool.Dispose();
            review=ReviewSequence();
        }catch(Exception e){Debug.LogException(e);enabled=false;EditorApplication.Exit(1);}
    }
}
#endif
