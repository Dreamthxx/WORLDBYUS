using Boxsand.Magic;
using UnityEngine;
using static UnityEngine.Mathf;
using static UnityEngine.Vector3;

namespace Boxsand
{
    // A range exhibit. The tools contact the set without dealing combat damage.
    internal sealed class GiantKitchen
    {
        internal enum Show { Auto, Watch, Chop, Swap, Fence }
        internal Show Selection { get; private set; }
        internal static readonly Vector3 Center=new(0,180,0);
        readonly Transform room,board,wok,knife,second;
        readonly ChefRig joints;
        readonly HumanMotor hero;
        readonly OrbitCamera orbit;
        readonly SpellAudio audio;
        readonly BoxCollider support;
        readonly MeshCollider bowl;
        readonly Renderer wood,iron,range,chips,face;
        readonly CharacterController body;

        readonly MaterialPropertyBlock shade=new(),expression=new();
        float clock,age,interest,yaw,pitch,lastMovement;
        readonly Renderer[] cracks=new Renderer[9];
        readonly System.Random scatter=new();
        int nextCrack;
        Vector3 previous,wallVariation;
        Show playing;
        int sequence;
        internal GiantKitchen(HumanMotor player,OrbitCamera camera,SpellEffects effects)
        {
            hero=player;body=player.GetComponent<CharacterController>();orbit=camera;audio=effects.Audio;
            room=Object.Instantiate(Resources.Load<GameObject>("Galley"),Center,Quaternion.identity).transform;
            board=room.Find("Board");wok=room.Find("Wok");knife=room.Find("Cleaver");
            for(int i=0;i<cracks.Length;i++){
                var scar=board.Find("Cut "+i%3);
                cracks[i]=(i<3?scar:Object.Instantiate(scar,board,false)).GetComponent<Renderer>();
            }
            wood=board.GetComponent<Renderer>();iron=wok.GetComponent<Renderer>();
            range=wok.Find("Range").GetComponent<Renderer>();
            chips=room.Find("Splinters").GetComponent<Renderer>();
            chips.localBounds=new Bounds(new Vector3(12,1,0),new Vector3(23,6,11));
            second=Object.Instantiate(knife,room,false);
            second.name="Second cleaver";
            var chef=room.Find("Chef");
            doorL=room.Find("Door L");doorR=room.Find("Door R");
            joints=new ChefRig(chef);
            face=joints.head.GetComponent<Renderer>();
            expression.SetVector("_Feet",Center);
            var garments=chef.GetComponentsInChildren<Renderer>();
            shade.SetVector("_Feet",Center);
            foreach(var part in garments)part.SetPropertyBlock(shade);
            support=room.gameObject.AddComponent<BoxCollider>();
            support.center=down*1.25f;support.size=new(35.9f,2.5f,23.9f);
            bowl=wok.gameObject.AddComponent<MeshCollider>();
            bowl.enabled=false;
            bowl.sharedMesh=wok.GetComponent<MeshFilter>().sharedMesh;
            Replay();
        }
        // Supply a depth for reticle convergence on the visual rig without adding
        // solid colliders to a swinging arm or making any part damageable.
        internal Vector3 AimPoint(Ray ray,Vector3 fallback)
        {
            float depth=float.PositiveInfinity;
            void Project(Transform socket,float radius)
            {
                Vector3 d=socket.position-ray.origin;
                float along=Dot(d,ray.direction);
                float r2=radius*radius-d.sqrMagnitude+along*along;
                if(r2>=0&&along>radius)depth=Min(depth,along-Sqrt(r2));
            }
            Project(joints.head,7);
            Project(joints.right.wrist,6);
            Project(joints.left.wrist,6);
            Project(joints.chest,16);
            return float.IsInfinity(depth)?fallback:ray.GetPoint(depth);
        }
        internal bool InIntro {get;private set;}
        internal float IntroTime {get;private set;}
        readonly Transform doorL,doorR;
        internal void Replay()
        {
            Restart();
            hero.Relocate(Center+new Vector3(0,ChefEntrance.Drop(0),-5));
            InIntro=true;
            IntroTime=0;
            Intro(0);
        }
        void Intro(float dt)
        {
            float old=IntroTime;
            float t=IntroTime=Min(ChefEntrance.Duration,old+dt);
            float floor=ChefEntrance.Drop(t);
            if(dt>0)body.Move(up*(Center.y+floor-hero.transform.position.y-(floor<=0?.11f:0)));
            ChefEntrance.Enter(joints,doorL,doorR,knife,second,t);
            Gloves(ChefEntrance.Open(1,t),ChefEntrance.Open(-1,t));
            expression.SetFloat("_Scowl",ChefMotion.Span(8.19f,9.61f,10.74f,13,t));
            face.SetPropertyBlock(expression);
            Shadows(0,0,0);
            IntroAudio(audio,old,t);
            if(t<ChefEntrance.Duration)return;
            InIntro=false;
            previous=hero.transform.position;
            clock=0;
        }
        internal static void IntroAudio(SpellAudio mix,float old,float t)
        {
            void Cue(float at,SpellAudio.Cue cue,float gain,float pan=0){
                if(old<at&&t>=at)mix.Post(cue,gain,pan);
            }
            Cue(.91f,SpellAudio.Cue.Swing,.43f);
            Cue(ChefEntrance.Land,SpellAudio.Cue.Chop,.36f);
            Cue(3.1f,SpellAudio.Cue.Lintel,.48f);
            Cue(3.88f,SpellAudio.Cue.Lintel,.74f);
            Cue(5.38f,SpellAudio.Cue.Chop,.59f);
            for(int i=0;i<4;i++)
                Cue(6.2f+i*1.12f,SpellAudio.Cue.Tread,.55f+i*.13f,i%2==0?-.17f:.17f);
            Cue(10.24f,SpellAudio.Cue.Hone,.45f,-.64f);
            Cue(10.56f,SpellAudio.Cue.Hone,.42f,.64f);
            Cue(11.02f,SpellAudio.Cue.Swing,.37f);
        }
        void Gloves(float rightOpen,float leftOpen)
        {
            expression.SetFloat("_Scowl",0);
            expression.SetFloat("_Release",rightOpen);
            joints.right.glove.SetPropertyBlock(expression);
            expression.SetFloat("_Release",leftOpen);
            joints.left.glove.SetPropertyBlock(expression);
            expression.SetFloat("_Release",0);
        }
        // The orbit camera has already solved the player's chosen zoom and
        // shoulder offset. Blend directly into that pose during the last shot.
        internal void FrameIntro(Camera camera,float feedback)
        {
            float t=IntroTime;
            var tr=camera.transform;
            var actor=hero.transform.position-Center;
            Vector3 eye,look;
            float fov,roll=0;
            float S(float a,float b)=>ChefMotion.S(a,b,t);
            float Kick(float at){
                float d=Max(0,t-at);
                return Sin(d*27)*Exp(-d*7)*feedback;
            }
            if(t<1.44f){
                // Looking past the tumbling robe, the block rushes into view.
                float u=t/1.44f;
                eye=actor+new Vector3(2.9f-4.4f*u,4.95f+3.8f*u,-2.4f-1.1f*u);
                look=actor+new Vector3(.23f-.6f*u,.64f-u*2,.3f);
                roll=14-22*u;
                fov=54+14*u;
            }else if(t<3.12f){
                // A low reverse angle catches the last metres and holds the landing.
                float u=S(1.44f,3.4f);
                eye=Vector3.Lerp(new Vector3(-4.25f,.48f,-7.22f),new Vector3(-1.48f,.75f,-8.45f),u);
                eye.y-=.16f*Kick(ChefEntrance.Land);
                look=new Vector3(.32f,.84f+.76f*actor.y+1.18f*S(2.32f,3.1f),-4.7f+2.5f*u);
                fov=44+4*u;
            }else if(t<5.86f){
                // Door hardware and the silhouette beyond it, viewed from the board.
                float u=InverseLerp(3.12f,5.86f,t);
                eye=new Vector3(-6+4*u,6.7f,19+5*u);
                look=new Vector3(0,18+16*S(3.7f,5.81f),82);
                fov=39+15*u;
                roll=.39f*Kick(5.38f);
            }else if(t>=8.82f&&t<10.37f){
                // His gaze drops to the intruder. Cut back out on the draw.
                float u=S(8.82f,10.37f);
                look=joints.head.TransformPoint(0,.081f,.141f)-Center;
                eye=new Vector3(-10.5f+u*2,22.8f,-4.8f+u);
                fov=40-2*u;
            }else{
                // Keep the same small foreground reference as the chef approaches.
                float u=S(5.86f,10.26f);
                eye=Vector3.Lerp(new Vector3(-2.2f,.42f,-10.5f),new Vector3(-1.35f,.66f,-11.4f),u);
                look=new Vector3(0,27-6*u+1*S(9.56f,11.38f),54-24*u);
                fov=55+14*u;
                for(int i=0;i<4;i++)eye.y-=(.03f+.026f*i)*Kick(6.2f+i*1.12f);
            }
            float blend=S(10.42f,ChefEntrance.Duration);
            var rotation=Quaternion.LookRotation(look-eye,up)*Quaternion.Euler(0,0,roll);
            tr.SetPositionAndRotation(Vector3.Lerp(Center+eye,tr.position,blend),
                Quaternion.Slerp(rotation,tr.rotation,blend));
            camera.fieldOfView=Lerp(fov,camera.fieldOfView,blend);
        }
        internal void Close()
        {
            room.gameObject.SetActive(false);
            Object.Destroy(room.gameObject);
            orbit.KitchenWide=0;
        }
        internal void Restart()
        {
            InIntro=false;
            doorL.localPosition=ChefEntrance.Door(-1,6);doorR.localPosition=ChefEntrance.Door(1,6);
            joints.chest.parent.parent.localPosition=ChefMotion.Station;
            foreach(var scar in cracks)scar.enabled=false;
            nextCrack=0;
            playing=Show.Watch;Selection=Show.Auto;
            sequence=changes=0;PreferredMood=null;age=clock=yaw=pitch=interest=lastMovement=0;
            orbit.KitchenWide=0;
            ReturnToBoard();
            orbit.ResetView(-20.4f,0);
            Tick(0);
        }
        void ReturnToBoard(){
            hero.Relocate(Center+new Vector3(0,.09f,-5));
            previous=hero.transform.position;
        }
        internal void Select(Show mode)
        {
            if(InIntro)Restart();
            Selection=mode;
            // Finish a gesture before reaching for the other tool.
            if(playing==Show.Watch)Next();
        }
        internal void SelectMood(ChefMotion.Mood? mode)
        {
            if(InIntro)Restart();
            PreferredMood=mode;
            Select(Show.Swap);
        }
        void Next()
        {
            playing=Selection;
            if(playing==Show.Auto){
                int i=sequence++%4;
                playing=i switch{0=>Show.Chop,1=>Show.Fence,2=>Show.Swap,_=>Show.Watch};
            }
            if(playing==Show.Chop)MarkBoard();
            if(playing==Show.Fence)wallVariation=new Vector3(Scatter(.65f),Scatter(2),Scatter(.65f));
            if(playing==Show.Swap){
                mood=PreferredMood??(ChefMotion.Mood)(changes++%4);
            }
            clock=0;
        }
        // Sample the player's projection once during the preparation. The final
        // downswing never steers, even if the player dashes or flies away.
        internal Vector3 Mark {get;private set;}
        internal ChefMotion.Mood? PreferredMood {get;private set;}
        int changes;
        ChefMotion.Mood mood;
        float Scatter(float radius)=>((float)scatter.NextDouble()*2-1)*radius;
        void MarkBoard()
        {
            var p=hero.transform.position-Center;
            Mark=new Vector3(Clamp(p.x+Scatter(.38f),-17.9f,17.9f),0,Clamp(p.z+Scatter(.38f),-11.9f,11.9f));
        }

        void Sound(float after,float now,float at,SpellAudio.Cue cue,float strength,float pan=0)
        {
            if(after<at&&now>=at)audio.Post(cue,strength,pan);
        }

        void Strike(Transform edge,float last,float now,float contact,bool doubleCut)
        {
            float pan=Clamp(edge.localPosition.x*.029f,-.72f,.72f);
            Sound(last,now,contact-.33f,SpellAudio.Cue.Swing,.38f,pan);
            Sound(last,now,contact,SpellAudio.Cue.Chop,doubleCut?.91f:1.05f,pan);
            if(last<contact&&now>=contact){
                // The board is at rest on impact. Keep the scar in its local
                // frame when the whole board slides or flies off the range.
                var scar=cracks[nextCrack];
                var origin=edge.localPosition;
                origin.y=.021f+.0015f*nextCrack;
                var heading=Quaternion.Euler(0,edge.localEulerAngles.y,0);
                scar.transform.SetLocalPositionAndRotation(origin,heading);
                var axis=heading*right;
                shade.SetVector("_Cut",new Vector4(origin.x,origin.z,axis.x,axis.z));
                scar.SetPropertyBlock(shade);
                scar.enabled=true;
                nextCrack=(nextCrack+1)%cracks.Length;
                var d=hero.transform.position-edge.TransformPoint(12,-6.8f,0);
                orbit.Impact((doubleCut?1.5f:2.15f)*Lerp(1,.34f,Clamp01(d.magnitude/23)));
            }
            float since=now-contact;
            if(since<0||since>=.65f)return;
            chips.enabled=true;
            var p=edge.localPosition;
            p.y=0;
            chips.transform.SetLocalPositionAndRotation(p,Quaternion.Euler(0,edge.localEulerAngles.y,0));
            shade.SetFloat("_Age",since);
            chips.SetPropertyBlock(shade);
        }

        // Only separate the player from the solid plane of a descending blade.
        // This exhibit does not deal damage, stagger the character or cancel flight.
        void ClearEdge(Transform blade)
        {
            var p=blade.InverseTransformPoint(hero.transform.position);
            if(p.x<3.5f||p.x>22.5f||p.y>1.38f||p.y+body.height< -7.08f)return;
            float space=.55f+body.radius;
            if(Abs(p.z)>=space)return;
            float side=p.z<0?-1:1;
            var local=hero.transform.position-Center;
            if(Abs(local.x)>16.7f||Abs(local.z)>10.7f){
                var n=blade.forward;
                side=Dot(local,n)>0?-1:1;
            }
            body.Move(blade.forward*(side*space-p.z));
        }

        // During the exchange a flat safety floor bridges the carriages. Only
        // lift a spectator when the tilted wood or the arriving rim rises above it.
        void ClearDeck(ChefMotion.Exchange ex)
        {
            var p=hero.transform.position-Center;
            if(p.y<-.45f||p.y>10)return;
            float floor=0;
            if(ex.throwing>0){
                var n=ex.rotation*up;
                float height=ex.board.y-n.x*(p.x-ex.board.x)/n.y;
                var local=Quaternion.Inverse(ex.rotation)*(new Vector3(p.x,height,p.z)-ex.board);
                if(Abs(local.x)<18+body.radius&&Abs(local.z)<12+body.radius)
                    floor=Max(0,height+Abs(n.x)*body.radius);
            }
            if(ex.pan.y> -3.35f){
                var delta=p-ex.pan;
                float r=new Vector2(delta.x,delta.z).magnitude+body.radius;
                if(r<18){
                    float surface=r<7?0:r<10?(r-7)*.074f:r<13?.22f+(r-10)*.294f:
                        r<16.8f?1.1f+(r-13)*.475f:3.34f;
                    floor=Max(floor,ex.pan.y+surface);
                }
            }
            if(floor>0&&p.y<floor+.02f)body.Move(up*(floor+.04f-p.y));
        }

        void Shadows(float swap,float chop,float fence)
        {
            shade.SetVector("_Feet",hero.transform.position);
            shade.SetVector("_Blade",knife.TransformPoint(4,-7,0));
            shade.SetVector("_Tip",knife.TransformPoint(20,-6.65f,0));
            shade.SetVector("_Other",second.TransformPoint(4,-7,0));
            shade.SetVector("_End",second.TransformPoint(20,-6.65f,0));
            shade.SetFloat("_Heat",ChefMotion.Heat(swap));
            shade.SetFloat("_Windup",Max(ChefMotion.Span(.55f,2.4f,ChefMotion.Contact,3.09f,chop),
                ChefMotion.Span(.62f,2.67f,4.24f,4.6f,fence)));
            wood.SetPropertyBlock(shade);
            range.SetPropertyBlock(shade);
            iron.SetPropertyBlock(shade);
        }

        internal void Tick(float dt)
        {
            if(InIntro){Intro(dt);return;}
            float elapsed=clock;
            age+=dt;
            clock+=dt;
            float duration=playing switch{
                Show.Chop=>ChefMotion.ChopDuration,Show.Swap=>ChefMotion.SwapDuration,
                Show.Fence=>ChefMotion.FenceDuration,_=>3.8f
            };
            if(clock>=duration){Next();elapsed=0;}
            float swap=playing==Show.Swap?clock:0;
            float chop=playing==Show.Chop?clock:0;
            float fence=playing==Show.Fence?clock:0;
            // Keep a level support through the handoff. Once seated, the actual dished
            // mesh takes over. Standing spectators need not jump to watch the animation.
            var ex=new ChefMotion.Exchange(swap,mood);
            bool seated=ex.seated;
            if(bowl.enabled&&!seated){bowl.enabled=false;support.enabled=true;}
            float after=Max(0,fence>0?fence-(fence>=ChefMotion.Second?ChefMotion.Second:ChefMotion.First):chop-ChefMotion.Contact);
            float compression=-.13f*Sin(after*24)*Exp(-after*6);
            board.SetLocalPositionAndRotation(ex.board+up*compression,ex.rotation);
            wok.localPosition=ex.pan;
            if(swap>0&&!bowl.enabled)ClearDeck(ex);
            if(seated&&!bowl.enabled){
                var p=hero.transform.position-Center;
                float r=new Vector2(p.x,p.z).magnitude;
                if(r>16)ReturnToBoard();
                support.enabled=false;bowl.enabled=true;
            }
            var feet=hero.transform.position-Center;
            if(feet.y< -4||feet.y>54||feet.x*feet.x+feet.z*feet.z>35*35)ReturnToBoard();
            var delta=hero.transform.position-previous;
            if(delta.sqrMagnitude>dt*dt||hero.Flying)lastMovement=age;
            previous=hero.transform.position;
            // Delayed gaze and a curious head tilt. Gaze continues to follow after the cutting mark is locked.
            var focus=hero.transform.position+up-Center;
            float observe=Clamp01((age-2)*.24f);
            float investigate=hero.Flying?1:age-lastMovement>1.45f?.88f:.2f;
            interest=Lerp(interest,observe*investigate,1-Exp(-dt*1.6f));
            float aim=Atan2(-focus.x,Max(3,26-focus.z))*Rad2Deg;
            yaw=Lerp(yaw,Clamp(aim,-50,50)*observe,1-Exp(-dt*1.85f));
            float elevation=Atan2(26-focus.y,Max(4,26-focus.z))*Rad2Deg;
            pitch=Lerp(pitch,Clamp(elevation-42,-55,19)*observe,1-Exp(-dt*1.55f));

            var target=playing==Show.Fence?wallVariation:Mark;
            var primary=ChefMotion.Knife(1,chop,fence,target,ex,age);
            var secondary=ChefMotion.Knife(-1,chop,fence,target,ex,age);
            ChefMotion.Pose(joints,chop,swap,fence,Mark,yaw,pitch,interest,age,ex,primary,secondary);
            knife.SetLocalPositionAndRotation(primary.position,primary.rotation);
            second.SetLocalPositionAndRotation(secondary.position,secondary.rotation);
            float scowl=Max(ChefMotion.Span(.37f,2.2f,3.7f,5.64f,chop),
                ChefMotion.Span(.33f,1.92f,4.46f,6.74f,fence));
            expression.SetFloat("_Scowl",Max(.24f*interest,Max(scowl,ex.anger*ex.stow)));
            face.SetPropertyBlock(expression);
            Gloves(ChefMotion.OpenHand(swap,ex,fence,true),ChefMotion.OpenHand(swap,ex,fence,false));
            chips.enabled=false;
            if(playing==Show.Chop){
                var active=Mark.x<=0?knife:second;
                Strike(active,elapsed,chop,ChefMotion.Contact,false);
                Sound(elapsed,chop,4.08f,SpellAudio.Cue.Hone,.34f);
                ClearEdge(active);
            }else if(playing==Show.Fence){
                Strike(knife,elapsed,fence,ChefMotion.First,true);
                Strike(second,elapsed,fence,ChefMotion.Second,true);
                Sound(elapsed,fence,7.72f,SpellAudio.Cue.Hone,.29f,-.55f);
                Sound(elapsed,fence,8.09f,SpellAudio.Cue.Hone,.34f,.55f);
                ClearEdge(knife);
                ClearEdge(second);
            }else if(playing==Show.Swap){
                Sound(elapsed,swap,1.24f,SpellAudio.Cue.Hone,.29f);
                float pushStart=mood switch{ChefMotion.Mood.Calm=>2.24f,ChefMotion.Mood.Brisk=>2.34f,_=>2.58f};
                Sound(elapsed,swap,pushStart,SpellAudio.Cue.Board,.39f+.23f*ex.anger,.23f);
                if(mood==ChefMotion.Mood.Brisk)Sound(elapsed,swap,3.01f,SpellAudio.Cue.Board,.32f,.45f);
                if(mood==ChefMotion.Mood.Furious){
                    Sound(elapsed,swap,2.85f,SpellAudio.Cue.Swing,.58f,.47f);
                    Sound(elapsed,swap,3.72f,SpellAudio.Cue.Chop,.84f,.69f);
                    if(elapsed<3.72f&&swap>=3.72f)orbit.Impact(1.2f);
                }
                Sound(elapsed,swap,4.65f,SpellAudio.Cue.Wok,.66f+.15f*ex.anger);
                Sound(elapsed,swap,4.86f,SpellAudio.Cue.Sizzle,.21f);
                Sound(elapsed,swap,5.56f,SpellAudio.Cue.Sizzle,.12f);
                Sound(elapsed,swap,9.62f,SpellAudio.Cue.Wok,.44f);
                Sound(elapsed,swap,10.52f,SpellAudio.Cue.Board,.51f);
                Sound(elapsed,swap,12.79f,SpellAudio.Cue.Hone,.26f);
                if((elapsed<4.65f&&swap>=4.65f)||(elapsed<ChefMotion.SwapDuration-pushStart&&swap>=ChefMotion.SwapDuration-pushStart))orbit.Impact(.75f+.43f*ex.anger);
            }
            Shadows(swap,chop,fence);
            orbit.KitchenWide=Max(ChefMotion.Span(.1f,2.14f,4.8f,6.1f,swap),
                ChefMotion.Span(7.9f,9.26f,12.1f,13.95f,swap));
            orbit.KitchenWide=Max(orbit.KitchenWide,.52f*ex.pull);
            orbit.KitchenWide=Max(orbit.KitchenWide,ChefMotion.ChoppingView(chop));
            orbit.KitchenWide=Max(orbit.KitchenWide,.56f*ChefMotion.Span(.32f,2.61f,8.33f,10.36f,fence)
                -.35f*ChefMotion.Span(4.21f,5.66f,6.33f,7.76f,fence));
        }
    }
}
