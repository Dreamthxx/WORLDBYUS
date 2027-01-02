using System.Collections.Generic;
using UnityEngine;
using Boxsand.Magic;

namespace Boxsand
{
    // Render-only stage. Playback never calls SpellWorld.Cast, physics, audio, or a Lua VM.
    internal sealed class SpellStage
    {
        const int Layer=31;
        readonly SpellWorld world;
        readonly Transform stage,actor,target,still;
        Transform timber;
        Mesh treeMesh;
        void SetFixture(){
            bool tree=trial?.previewWood!=null;
            target.gameObject.SetActive(!tree);
            if(tree){
                if(!timber){
                    var m=new ConstructMesh();
                    var bark=new Color32(128,97,70,255);
                    m.Band(Vector3.zero,Up*3.6f,.53f,.29f,9,bark);
                    for(int i=0;i<5;i++){
                        var side=Quaternion.Euler(0,i*137,0)*Vector3.forward;
                        m.Band(Up*.54f,side*.72f,.28f,.11f,6,bark);
                        m.Band(Up*(1.8f+i*.22f),side*.85f+Up*(2.8f+i*.2f),.16f,.06f,6,bark);
                    }
                    m.Band(Up*2.42f,Up*3.48f,1.5f,1.23f,9,new Color32(76,108,90,255));
                    m.Band(Up*3.46f,Up*4.83f,1.24f,.17f,9,new Color32(107,135,99,255));
                    treeMesh=m.Bake("Timber sample");
                    timber=Part(stage,treeMesh,stone);
                }
                timber.localPosition=trial.previewWood.Value;
            }
            if(timber)timber.gameObject.SetActive(tree);
        }
        CharacterView caster;
        // Preview objects are active only inside Render, so Unity's Start may
        // never run. Dress each cached actor once, including scripted figures.
        readonly HashSet<ToonEntity> stageInk=new();
        void Dress(CharacterView view){
            if(view==null||!view.root.TryGetComponent<ToonEntity>(out var ink)||!stageInk.Add(ink))return;
            ink.enabled=false;
            ink.Dress();
            ToonEntity.Visible.Remove(ink);
        }
        float poseEnd,poseStart;
        MotionId poseAction;
        bool explicitPose;
        readonly Mesh floor;
        readonly Material stone;
        readonly AbilityRigs models=new();
        readonly AbilityParticles particles=new();
        readonly AbilityShapes shapes=new();
        readonly List<SpellFlash> flashes=new();
        readonly List<SpellBody> shots=new();
        readonly List<Transform> pieces=new();
        readonly List<AbilityTrial.Mark> timeline=new();
        readonly Item[] items=new Item[65];
        sealed class Item
        {
            internal Transform root;
            internal SpellBody shot;
            internal AbilityRigs.Rig rig;
            internal AbilityCommand source;
            internal Vector3 offset;
            internal int anchor;
            internal float born,end,start,stop,rate;
            internal Quaternion facing;
        }
        SpellFlash channel;
        AbilityCommand beam;
        float beamEnd;
        int cursor,flash;
        float last,loop,hidden;
        readonly Bounds[] extents=new Bounds[65];
        readonly Vector3[] positions=new Vector3[65];
        readonly Bounds[] travel=new Bounds[65],unscaled=new Bounds[65];
        readonly bool[] tracked=new bool[65],rotates=new bool[65],yawBound=new bool[65];
        Bounds framing;
        Quaternion view;
        static readonly Vector3 Up=Vector3.up;
        // Bound the whole cast in camera space once. No zoom as a projectile
        // crosses the stage or the effect changes from wind-up to impact.
        void Compose(){
            view=Quaternion.LookRotation(new Vector3(-15,-8,trial?.result.triangles>0?-11:9));
            var inverse=Quaternion.Inverse(view);
            framing=new Bounds(inverse*new Vector3(0,.68f,3.6f),new Vector3(12.8f,6.5f,12));
            void Include(Vector3 at,Vector3 half){
                var q=inverse*at;
                var x=inverse*Vector3.right*half.x;
                var y=inverse*Vector3.up*half.y;
                var z=inverse*Vector3.forward*half.z;
                static Vector3 Abs(Vector3 p)=>new(Mathf.Abs(p.x),Mathf.Abs(p.y),Mathf.Abs(p.z));
                var d=Abs(x)+Abs(y)+Abs(z);
                framing.Encapsulate(q+d);framing.Encapsulate(q-d);
            }
            void ObjectAt(int id,Vector3 point){
                positions[id]=point;
                if(!tracked[id]){tracked[id]=true;travel[id]=new Bounds(point,Vector3.zero);}
                else travel[id].Encapsulate(point);
                var b=extents[id];
                Include(point+b.center,b.extents);
            }
            System.Array.Clear(tracked,0,tracked.Length);
            System.Array.Clear(rotates,0,rotates.Length);
            System.Array.Clear(yawBound,0,yawBound.Length);
            System.Array.Clear(unscaled,0,unscaled.Length);
            System.Array.Clear(extents,0,extents.Length);
            System.Array.Clear(positions,0,positions.Length);
            extents[0]=new Bounds(Up,new Vector3(1.8f,2.3f,1.8f));
            ObjectAt(0,Vector3.zero);
            Include(Goal,new Vector3(.85f,1.15f,.85f));
            var targetBounds=new Bounds(Goal,Vector3.zero);
            if(trial!=null){
                foreach(var pos in trial.path)ObjectAt(0,pos);
                foreach(var pos in trial.targetPath)targetBounds.Encapsulate(pos);
                Include(targetBounds.center,targetBounds.extents+new Vector3(.85f,1.15f,.85f));
            }
            bool attached=false;
            foreach(var mark in timeline){
                var c=mark.cmd;
                int id=c.id;
                var at=c.at;
                switch(c.op){
                    case Op.Figure:case Op.Spawn:
                        var box=c.model>0?spell.blueprints[c.model].bounds:new Bounds(Up*.9f,new Vector3(2,1.8f,2));
                        yawBound[id]=true;
                        float width=new Vector2(Mathf.Abs(box.center.x)+box.extents.x,Mathf.Abs(box.center.z)+box.extents.z).magnitude;
                        unscaled[id]=extents[id]=new Bounds(Up*box.center.y,new Vector3(width*2,box.size.y,width*2));
                        ObjectAt(id,at);break;
                    case Op.Shape:
                        unscaled[id]=new Bounds(Vector3.zero,Vector3.one);
                        extents[id]=new Bounds(Vector3.zero,c.size);ObjectAt(id,at);break;
                    case Op.Follow when id==0:break;
                    case Op.Follow:
                        attached=true;
                        positions[id]=(c.count<0?Goal:positions[c.count])+c.direction;
                        break;
                    case Op.Move:ObjectAt(id,at);break;
                    case Op.Offset:
                        Include(positions[id]+extents[id].center,extents[id].extents+Vector3.one*c.direction.magnitude);
                        break;
                    // The original horizontal bound already includes every yaw.
                    case Op.Rotate when (c.direction.x==0&&c.direction.z==0&&yawBound[id]):break;
                    case Op.Rotate:case Op.Resize:
                        var b=unscaled[id];
                        if(c.op==Op.Resize){
                            yawBound[id]=false;
                            b.center=Vector3.Scale(b.center,c.size);
                            b.size=Vector3.Scale(b.size,c.size);
                        }else{
                            if(rotates[id])break;
                            rotates[id]=true;b=extents[id];
                        }
                        if(rotates[id]){
                            float radius=b.center.magnitude+b.extents.magnitude;
                            b=new Bounds(Vector3.zero,Vector3.one*(2*radius));
                        }
                        extents[id]=b;ObjectAt(id,positions[id]);
                        break;
                    case Op.Bolt:
                        float r=c.motion==PathMode.Orbit?2.1f:c.radius*1.45f;
                        extents[id]=new Bounds(Vector3.zero,Vector3.one*2*r);
                        ObjectAt(id,at);
                        if((trial==null||c.shape=="turretShot")&&c.motion!=PathMode.Orbit)
                            ObjectAt(id,at+c.direction*(c.duration*c.speed));
                        break;
                    case Op.ChannelBeam:case Op.Beam:case Op.Line:
                        Include(at,Vector3.one*c.radius);
                        Include(c.op==Op.Line?c.direction:at+c.direction*8,Vector3.one*c.radius);break;
                    case Op.Ribbon:
                        Include(at,Vector3.one*c.radius);
                        Include(at+c.direction*(c.duration*c.speed+c.power),Vector3.one*c.radius);break;
                    case Op.Emit:Include(at,Vector3.one*Mathf.Min(2,c.duration*c.speed));break;
                    case Op.Warp:ObjectAt(0,at);break;
                    case Op.Blast:case Op.Strike:case Op.Pop:case Op.Force:case Op.Draw:case Op.Field:
                    case Op.Sculpt:case Op.Matter:case Op.Build:case Op.Alter:case Op.Lift:case Op.Time:case Op.Stop:
                        Include(at,new Vector3(c.radius,Mathf.Min(2,c.radius),c.radius));break;
                }
            }
            // A carried model may be wider than its moving anchor. Include the
            // anchor's complete trip even if it starts moving after follow().
            if(attached)foreach(var mark in timeline){
                var c=mark.cmd;
                if(c.op!=Op.Follow||c.id==0)continue;
                if(c.count>=0&&!tracked[c.count])continue;
                var path=c.count<0?targetBounds:travel[c.count];
                if(c.count<0)path.Encapsulate(new Bounds(Goal,new Vector3(3,0,4)));
                var model=extents[c.id];
                Include(path.center+c.direction+model.center,path.extents+model.extents);
            }
        }
        SpellRecipe spell;
        AbilityTrial trial;
        static readonly Vector3 Goal=new(0,1,8);

        static Transform Child(Transform parent,string name){
            var t=new GameObject(name).transform;t.SetParent(parent,false);t.gameObject.layer=Layer;return t;
        }
        static void Isolate(Transform t){
            t.gameObject.layer=Layer;
            foreach(Transform child in t)Isolate(child);
        }
        static Transform Part(Transform parent,Mesh mesh,Material material){
            var t=Child(parent,"Surface");t.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
            var rend=t.gameObject.AddComponent<MeshRenderer>();rend.sharedMaterial=material;
            rend.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            return t;
        }
        internal SpellStage(SpellWorld world,Transform player){
            this.world=world;
            stage=Child(null,"Workshop theatre");stage.gameObject.SetActive(false);
            for(int i=0;i<items.Length;i++)items[i]=new Item();
            stone=new Material(Resources.Load<Shader>("EntityCel"));stone.SetFloat("_Palette",1);
            floor=Platform();Part(stage,floor,stone);
            actor=Child(stage,"Caster");
            still=Child(actor,"Snapshot");
            foreach(var filter in player.GetComponentsInChildren<MeshFilter>()){
                if(!filter.sharedMesh||!filter.TryGetComponent<MeshRenderer>(out var r)||!r.sharedMaterial)continue;
                var p=Part(still,filter.sharedMesh,r.sharedMaterial);
                p.localPosition=player.InverseTransformPoint(filter.transform.position);
                p.localRotation=Quaternion.Inverse(player.rotation)*filter.transform.rotation;
                p.localScale=filter.transform.lossyScale;
            }
            target=Part(stage,world.PreviewPiece("decoy",Aspect.Wind),stone);
        }
        static Mesh Platform(){
            var vertices=new List<Vector3>();var indices=new List<int>();var colors=new List<Color>();
            void Ring(Vector3 pos,float inner,float outer,float y,float top,Color32 color,int step=1,int every=1){
                int n=128;
                Vector3 At(int i,float r,float h){
                    float a=i*Mathf.PI*2/n;
                    return pos+new Vector3(r*Mathf.Cos(a),h,r*Mathf.Sin(a));
                }
                for(int i=0;i<n;i+=every){
                    int j=vertices.Count;
                    vertices.Add(At(i,inner,y));vertices.Add(At(i+step,inner,y));
                    vertices.Add(At(i+step,outer,top));vertices.Add(At(i,outer,top));
                    for(int k=0;k<4;k++)colors.Add(((Color)color).linear);
                    indices.Add(j);indices.Add(j+1);indices.Add(j+2);indices.Add(j);indices.Add(j+2);indices.Add(j+3);
                }
            }
            Vector3 mid=Vector3.forward*3.6f;
            Color32 gold=new(210,183,129,255),edge=new(120,142,146,255);
            Ring(mid,0,6.15f,-.04f,-.04f,new Color32(67,86,91,255));
            Ring(mid,6.15f,6.24f,-.04f,-.15f,edge);
            Ring(mid,6.24f,6.24f,-.15f,-.42f,new Color32(47,57,66,255));
            Ring(mid,6.24f,6.24f,-.34f,-.37f,gold);
            Ring(mid,5.81f,5.84f,-.03f,-.03f,gold);
            Ring(mid,5.45f,5.48f,-.03f,-.03f,edge,1,2);
            Ring(mid,4.94f,5.04f,-.028f,-.028f,gold,1,8);
            Ring(mid,5.2f,5.25f,-.026f,-.026f,edge,1,4);
            Ring(mid,3.2f,3.22f,-.03f,-.03f,edge);
            foreach(float z in new[]{0f,8f}){
                Vector3 pos=Vector3.forward*z;
                Ring(pos,0,.55f,-.018f,-.018f,new Color32(47,60,67,255));
                Ring(pos,.84f,.87f,-.02f,-.02f,gold);
            }
            var mesh=new Mesh{name="Stone dais"};
            mesh.SetVertices(vertices);mesh.SetColors(colors);mesh.SetTriangles(indices,0);mesh.RecalculateNormals();return mesh;
        }
        internal void Select(SpellRecipe recipe,AbilityTrial run){
            Reset();spell=recipe;trial=run;SetFixture();timeline.Clear();
            if(run!=null)timeline.AddRange(run.preview);
            else if(recipe!=null&&!recipe.Scripted)Runes(recipe);
            var plan=run!=null?run.result.presentation:
                recipe!=null&&!recipe.Scripted?CastPresentation.ForRunes(recipe):default;
            if(plan.speed>0){
                int start=plan.OnPull?timeline.FindIndex(m=>CastPresentation.PullContact(m.cmd)):0;
                if(start>=0)timeline.Insert(start,new AbilityTrial.Mark{
                    time=plan.OnPull?timeline[start].time:0,
                    cmd=new AbilityCommand{op=Op.CastMotion,count=plan.index,speed=plan.speed,duration=plan.Duration}
                });
            }
            Compose();
            float duration=0;
            foreach(var mark in timeline){
                var c=mark.cmd;
                float stay=c.op is Op.Shape or Op.Spawn or Op.CastMotion or Op.ChannelBeam or Op.Figure or Op.Emit or Op.Spin or Op.Ribbon or Op.State or Op.Possess or Op.Pose or Op.Offset?c.duration:0;
                duration=Mathf.Max(duration,mark.time+stay);
            }
            if(run!=null){
                // A cancellation or explicit remove may end a long-lived model
                // before its advertised lifetime. Keep a short impact tail.
                float end=Mathf.Max(run.previewSeconds,timeline.Count>0?timeline[^1].time:0);
                duration=Mathf.Min(duration,end+.25f);
                if(run.path.Count>1&&run.result.distance>.05f)duration=Mathf.Max(duration,end);
            }
            loop=Mathf.Clamp(duration+(duration>3?.38f:.85f),2.25f,16);
        }
        void Reset(){
            foreach(var item in items)Retire(item);
            shapes.Clear(null);particles.Clear();
            foreach(var f in flashes)f.gameObject.SetActive(false);
            if(channel)channel.gameObject.SetActive(false);
            beamEnd=poseEnd=0;explicitPose=false;
            if(caster!=null)caster.root.gameObject.SetActive(false);
            still.gameObject.SetActive(true);
            cursor=0;last=hidden=controlEnd=0;
            actor.gameObject.SetActive(true);actor.localPosition=Vector3.zero;actor.localRotation=Quaternion.identity;
            target.localPosition=Vector3.forward*8;target.localRotation=Quaternion.Euler(0,180,0);
            items[0].root=actor;items[0].end=100;items[0].facing=Quaternion.identity;
        }
        void Retire(Item i){
            if(i.anchor>0&&items[i.anchor].root&&items[i.anchor].source.shape=="decoy")
                items[i.anchor].root.GetComponent<MeshRenderer>().enabled=true;
            if(i.rig!=null)models.Release(i.rig);
            if(i.root)i.root.gameObject.SetActive(false);
            i.rig=null;i.root=null;i.shot=null;i.anchor=int.MinValue;i.start=i.stop=0;
        }
        void Flash(Vector3 at,Vector3 end,Aspect color,float width,bool line=false){
            if(flash==flashes.Count){
                var f=Object.Instantiate(world.Effects.PreviewFlash,stage);
                Isolate(f.transform);f.enabled=false;flashes.Add(f);
            }
            var fx=flashes[flash];flash=(flash+1)%16;
            fx.gameObject.SetActive(true);fx.Play(at,end,color,Mathf.Max(.06f,width),line);
        }
        void Spawn(Item item,AbilityCommand c){
            Retire(item);
            if(c.op==Op.Bolt){
                SpellBody body=null;
                foreach(var b in shots)if(!b.gameObject.activeSelf){body=b;break;}
                if(!body){
                    body=Object.Instantiate(world.PreviewBody,stage);Isolate(body.transform);shots.Add(body);
                }
                body.gameObject.SetActive(true);item.root=body.transform;item.shot=body;
                item.root.position=c.at;
                body.Display.Begin(c.aspect,c.shape=="zone",c.radius);
            }else if(c.model>0){
                var r=models.Add(world,null,c,null,spell.blueprints[c.model]);
                Dress(r.view);
                item.rig=r;item.root=r.root;r.root.SetParent(stage,true);Isolate(r.root);
                if(c.op==Op.Spawn)item.root.rotation=Quaternion.identity;
            }else{
                Transform obj=null;
                foreach(var p in pieces)if(!p.gameObject.activeSelf){obj=p;break;}
                if(!obj){
                    obj=Part(stage,null,stone);pieces.Add(obj);
                    var top=Part(obj,null,stone);top.localPosition=Vector3.up*1.15f;
                    var ink=ToonEntity.Palette(obj);
                    ink.pieces.Add((obj.GetComponent<MeshRenderer>(),1,false));
                    ink.pieces.Add((top.GetComponent<MeshRenderer>(),1,false));
                }
                obj.GetComponent<MeshFilter>().sharedMesh=world.PreviewPiece(c.shape,c.aspect);
                obj.GetChild(0).gameObject.SetActive(c.shape=="turret");
                if(c.shape=="turret")obj.GetChild(0).GetComponent<MeshFilter>().sharedMesh=world.PreviewPiece("head",c.aspect);
                obj.GetComponent<MeshRenderer>().enabled=true;obj.position=c.at;obj.rotation=Quaternion.identity;obj.gameObject.SetActive(true);item.root=obj;
            }
            if(!item.shot)item.root.localScale=Vector3.one;
            item.facing=item.root.rotation;item.source=c;item.born=last;item.end=c.duration>0?last+c.duration:100;
        }
        void PlayCaster(int clip,float speed,float duration,Vector3 grip=default){
            if(still.gameObject.activeSelf){
                still.gameObject.SetActive(false);
                if(caster==null){
                    caster=BodyProfile.Human.CreateView(null,actor);
                    Dress(caster);
                }
                caster.Begin(false,false,actor.position);
            }
            caster.Play(clip,speed,0,0);
            caster.Grip=grip;
            poseAction=BodyProfile.Human.Clip(clip).action;poseStart=last;poseEnd=last+duration;
        }
        void Apply(AbilityCommand c){
            var item=items[Mathf.Max(c.id,0)];
            switch(c.op){
                case Op.Bolt:
                    if(c.speed<0){if(item.root)item.root.position=c.at;}
                    else Spawn(item,c);break;
                case Op.Figure:case Op.Spawn:Spawn(item,c);break;
                case Op.Motion:item.rig?.Animate(c);break;
                case Op.Bone:item.rig?.Bend(c);break;
                case Op.Offset:item.rig?.SlideTo(c.count,c.direction,c.duration);break;
                case Op.Pose:item.rig?.TurnTo(c.count,c.power,c.duration,c.speed,c.spin);break;
                case Op.Follow when c.id==0:break;
                case Op.Follow:
                    item.anchor=c.count;item.offset=c.direction;
                    if(c.count>0&&items[c.count].source.shape=="decoy"&&c.direction.sqrMagnitude<.01f&&items[c.count].root)
                        items[c.count].root.GetComponent<MeshRenderer>().enabled=false;
                    break;
                case Op.Move:if(item.root){item.root.position=c.at;item.anchor=int.MinValue;}else shapes.Change(null,c);break;
                case Op.Rotate:if(item.root)item.facing=Quaternion.Euler(c.direction);else shapes.Change(null,c);break;
                case Op.Resize:if(item.root)item.root.localScale=c.size;else shapes.Change(null,c);break;
                case Op.Shade:if(item.rig!=null)item.rig.Tint(c.direction);else shapes.Change(null,c);break;
                case Op.Shape:shapes.Add(null,c,stage);break;
                case Op.Remove:
                    if(c.power>0){particles.Impact(stage,c.at,Vector3.up,c.aspect);Flash(c.at,c.at,c.aspect,.85f);}
                    if(item.root)Retire(item);else shapes.Change(null,c);break;
                case Op.Spin:item.start=last;item.stop=last+c.duration;item.rate=c.spin;break;
                case Op.Ribbon:case Op.Emit:particles.Burst(stage,c);break;
                case Op.CastMotion:
                    explicitPose=true;
                    PlayCaster(c.count,c.speed,c.duration,c.size);
                    if(BodyProfile.Human.Clip(c.count).action is MotionId.Gather or MotionId.Channel)
                        poseEnd=trial.result.seconds;
                    break;
                case Op.ChannelBeam:
                    if(!channel){
                        channel=Object.Instantiate(world.Effects.PreviewFlash,stage);
                        Isolate(channel.transform);channel.enabled=false;
                    }
                    beam=c;beamEnd=last+c.duration;channel.gameObject.SetActive(true);
                    if(!explicitPose&&BodyProfile.Human.TryMotion("Channel",out int hold))PlayCaster(hold,1,c.duration);
                    break;
                case Op.Line:case Op.Beam:
                    Flash(c.at,c.op==Op.Line?c.direction:c.at+c.direction*8,c.aspect,c.radius,true);break;
                case Op.Possess:target.localPosition=Vector3.forward*8;controlEnd=last+c.duration;break;
                case Op.State:if(c.shape is "visibility" or "render")hidden=c.power==0?last+c.duration:0;break;
                case Op.Warp:actor.position=c.at;Flash(c.at,c.at,c.aspect,1);break;
                case Op.Sculpt:
                    if(c.shape=="Air")particles.Impact(stage,c.at,Vector3.up,c.aspect);
                    Flash(c.at,c.at,c.aspect,Mathf.Max(.25f,c.radius));break;
                case Op.Build:case Op.Matter:case Op.Alter:
                    EnvironmentEffect(c);break;
                case Op.Strike:case Op.Blast:case Op.Pop:case Op.Field:case Op.Draw:case Op.Force:
                case Op.Heal:case Op.Guard:case Op.Dash:case Op.Reflect:case Op.Stop:case Op.Time:
                    if(c.op is Op.Strike or Op.Blast)particles.Impact(stage,c.at,Vector3.up,c.aspect);
                    Flash(c.at,c.at,c.aspect,Mathf.Clamp(c.radius,.65f,4));break;
            }
        }
        static Vector3 SamplePath(List<Vector3> path,float time){
            float frame=time/LuaCast.Step;
            int a=Mathf.Min(path.Count-1,Mathf.FloorToInt(frame));
            return Vector3.Lerp(path[a],path[Mathf.Min(path.Count-1,a+1)],frame-a);
        }
        float controlEnd;
        void Step(float dt){
            last+=dt;
            if(timber)timber.gameObject.SetActive(trial?.previewWood!=null&&last<trial.timberBrokenAt);
            if(trial!=null&&trial.path.Count>0)actor.position=SamplePath(trial.path,last);
            if(trial!=null&&trial.targetPath.Count>0)
                target.position=SamplePath(trial.targetPath,last)-Up;
            if(last<controlEnd)target.position=new Vector3(1.4f*Mathf.Sin(last*2),0,7+Mathf.Cos(last*2));
            actor.gameObject.SetActive(last>=hidden);
            if(caster!=null&&caster.root.gameObject.activeSelf){
                if(poseEnd>0&&last>=poseEnd){caster.Play(0,1,0,0);poseEnd=0;}
                caster.Sample(dt,actor.position);
            }
            if(channel&&channel.gameObject.activeSelf){
                if(last>=beamEnd)channel.gameObject.SetActive(false);
                else channel.Sustain(caster.CastPoint,Goal,beam.aspect,beam.radius);
            }
            foreach(var f in flashes)if(f.gameObject.activeSelf)f.Tick(dt);
            bool handFree=poseEnd>last&&poseAction is MotionId.Drink or MotionId.Eat;
            foreach(var i in items){
                if(!i.root)continue;
                if(last>=i.end){
                    if(i.source.shape=="turretShot")Flash(Goal,Goal,i.source.aspect,.8f);
                    Retire(i);continue;
                }
                var anchor=i.anchor>=0?items[i.anchor]:null;
                if(i.anchor<0&&i.anchor!=int.MinValue)i.root.position=target.position+Vector3.up+i.offset;
                if(anchor!=null){
                    if(!anchor.root){Retire(i);continue;}
                    i.root.position=anchor.root.position+i.offset;
                }
                var spin=last<i.stop?i:anchor;
                i.root.rotation=spin!=null&&last<spin.stop?Quaternion.Euler(0,spin.rate*(last-spin.start),0)*i.facing:i.facing;
                if(i.shot){
                    var c=i.source;
                    if((trial==null||c.shape=="turretShot")&&c.shape!="zone"){
                        if(c.motion==PathMode.Orbit){
                            float angle=last*3+c.spin;
                            i.root.position=c.at+new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle))*1.7f;
                        }else i.root.position+=dt*c.direction*c.speed;
                    }
                    if(c.shape=="zone"&&spell.key=="starter-vault")i.shot.Display.Stored(last>=.7f&&last<2.35f?1:0);
                    i.shot.Display.Animate(last-i.born,c.direction,c.radius);
                }
                if(i.rig==null)continue;
                i.rig.Tick(dt);
                if(handFree&&i.anchor==0&&i.rig.CanHold){
                    CastPresentation.Hold(i.rig,caster,poseAction,Mathf.InverseLerp(poseStart,poseEnd,last),actor.forward);
                    i.rig.held=true;handFree=false;
                }else i.rig.ReleaseGrip();
            }
            shapes.Tick(dt);particles.Tick(dt);
        }
        internal float Progress(float elapsed)=>Mathf.Repeat(elapsed,loop)/loop;
        internal void Render(Camera camera,float elapsed){
            var rng=Random.state;
            try{
                stage.gameObject.SetActive(true);
                float t=Mathf.Repeat(elapsed,loop);
                if(t<last)Reset();
                while(cursor<timeline.Count&&timeline[cursor].time<=t){
                    var mark=timeline[cursor++];
                    if(mark.time>last)Step(mark.time-last);
                    Apply(mark.cmd);
                }
                Step(t-last);
                float distance=Mathf.Max(100,framing.extents.z+10);
                camera.transform.SetPositionAndRotation(view*(framing.center-Vector3.forward*distance),view);
                camera.farClipPlane=distance*2+20;
                float span=Mathf.Max(framing.extents.y,framing.extents.x/camera.aspect)*1.12f;
                camera.orthographicSize=span;
                camera.Render();
            }finally{stage.gameObject.SetActive(false);Random.state=rng;}
        }
        internal void Dispose(){
            foreach(var ink in stageInk)if(ink)ink.Release();
            stageInk.Clear();
            caster?.Dispose();models.Dispose();particles.Dispose();shapes.Dispose();
            if(treeMesh)Object.Destroy(treeMesh);
            Object.Destroy(stone);Object.Destroy(floor);if(stage)Object.Destroy(stage.gameObject);
        }
        void EnvironmentEffect(AbilityCommand c){
            if(c.op==Op.Build){
                var wall=new AbilityCommand{op=Op.Spawn,shape=c.structure==Structure.Pillar?"pillar":"wall",at=c.at,id=60,duration=2,aspect=c.aspect};
                Spawn(items[60],wall);return;
            }
            var tint=SpellVisual.Tint(c.aspect).linear;
            bool rain=c.pattern==Pattern.Rain;
            particles.Burst(stage,new AbilityCommand{op=Op.Emit,at=c.at+(rain?Vector3.up*3:Vector3.up*.15f),
                direction=rain?Vector3.down:Vector3.up,startColor=tint,endColor=Color.Lerp(tint,Color.gray,.4f),
                shape=rain?"streak":c.op==Op.Alter?"shard":"flake",count=40,speed=rain?4:2.5f,power=rain?32:73,
                duration=1.35f,radius=.085f,size=Vector3.down*4});
            Flash(c.at,c.at,c.aspect,Mathf.Max(1,c.radius));
        }

        // Rune graphs have no Lua trace. Stage representative inputs (an incoming
        // projectile for fields, a previous shot for echo) using their own visuals.
        void Runes(SpellRecipe recipe){
            int id=1;
            Vector3 start=Vector3.up,mid=Vector3.up+Vector3.forward*4;
            void Add(float time,AbilityCommand cmd)=>timeline.Add(new AbilityTrial.Mark{time=time,cmd=cmd});
            void Burst(float t,Vector3 at,Aspect tint,float radius)=>Add(t,new AbilityCommand{op=Op.Blast,at=at,radius=radius,aspect=tint});
            void Shot(float t,Vector3 a,Vector3 b,float duration,Aspect color,float radius=.16f){
                Add(t,new AbilityCommand{op=Op.Bolt,id=id++,at=a,direction=(b-a).normalized,speed=(b-a).magnitude/duration,
                    radius=radius,aspect=color,duration=duration});
            }
            Inscription field=null,bolt=null,fan=null;
            foreach(var n in recipe.nodes){
                if(n.rune==Rune.Field)field=n;
                if(n.rune==Rune.Bolt)bolt??=n;
                if(n.rune==Rune.Fan)fan=n;
            }
            if(field!=null){
                Add(0,new AbilityCommand{op=Op.Bolt,shape="zone",id=id++,at=mid,radius=field.Radius,aspect=field.aspect,duration=4});
                switch(recipe.key){
                    case "starter-turret":
                        for(int i=0;i<4;i++){Shot(i*.8f,mid,Goal,.42f,Aspect.Sun);Burst(i*.8f+.42f,Goal,Aspect.Sun,.9f);}break;
                    case "lab-shatter":
                        Add(.2f,new AbilityCommand{op=Op.Alter,at=mid,aspect=Aspect.Frost});Burst(1.2f,mid,Aspect.Frost,2);break;
                    default:
                        Shot(0,start,mid,.7f,Aspect.Fire);
                        float delay=recipe.key=="starter-time"?3:recipe.key=="starter-vault"?1.65f:0;
                        if(delay>0&&recipe.key!="starter-vault")Shot(.7f,mid,mid,delay,Aspect.Fire);
                        Shot(.7f+delay,mid,Goal,.7f,Aspect.Fire);
                        if(recipe.key=="starter-mirror"){
                            foreach(int side in new[]{-1,1})Shot(.7f,mid,Goal+Vector3.right*side*2,.7f,Aspect.Sun);
                        }
                        if(recipe.key=="starter-inject")for(int i=-2;i<=2;i++)Shot(1.4f,Goal,Goal+Vector3.right*i+Vector3.back*3,.55f,Aspect.Frost);
                        Burst(1.4f+delay,Goal,Aspect.Fire,1);break;
                }
            }else if(bolt!=null&&bolt.motion==PathMode.Orbit){
                int count=Mathf.Clamp(fan?.count??4,1,12);
                for(int i=0;i<count;i++)Add(0,new AbilityCommand{op=Op.Bolt,id=id++,at=start,radius=bolt.Radius,
                    motion=PathMode.Orbit,spin=i*Mathf.PI*2/count,aspect=bolt.aspect,duration=3});
                for(int i=1;i<=5;i++){
                    float t=i*.5f;
                    Add(t,new AbilityCommand{op=Op.Line,at=start+new Vector3(Mathf.Cos(t*3),0,Mathf.Sin(t*3))*1.7f,
                        direction=Goal,aspect=Aspect.Storm,radius=.09f});
                }
            }else if(bolt!=null||recipe.key=="starter-echo"){
                var tint=bolt?.aspect??Aspect.Arcane;
                float travel=Mathf.Clamp(8/Mathf.Max(1,bolt?.Speed??20),.35f,1.4f);
                Shot(0,start,Goal,travel,tint,bolt?.Radius??.22f);
                Burst(travel,Goal,tint,1.25f);
                if(recipe.key=="starter-echo")Shot(.75f,start,Goal,travel,tint);
                else if(recipe.key=="starter-bounce")Shot(travel,Goal,mid+Vector3.right*2,.45f,tint);
                else if(recipe.key=="starter-branch"){
                    for(int j=-1;j<=1;j+=2)Shot(travel*.5f,mid,Goal+Vector3.right*2*j,travel*.6f,tint);
                }else if(fan!=null)for(int i=0;i<fan.count;i++){
                    float a=i*2*Mathf.PI/fan.count;
                    Shot(travel,Goal,Goal+new Vector3(Mathf.Cos(a),.14f,Mathf.Sin(a))*2.3f,.38f,Aspect.Sun,.11f);
                }
            }else{
                float time=.1f;
                foreach(var n in recipe.nodes){
                    if(n.rune==Rune.Delay){time+=n.time;continue;}
                    var c=new AbilityCommand{at=Goal-Vector3.up*.96f,radius=n.Radius,aspect=n.aspect,structure=n.structure,pattern=n.pattern};
                    switch(n.rune){
                        case Rune.Beam:c.op=Op.Line;c.at=start;c.direction=Goal;break;
                        case Rune.Build:c.op=Op.Build;break;
                        case Rune.Matter:case Rune.Flood:c.op=Op.Matter;c.aspect=n.medium==Medium.Water?Aspect.Water:n.aspect;break;
                        case Rune.Warp:c.op=Op.Warp;break;
                        case Rune.Blast:c.op=Op.Blast;break;
                        case Rune.Alter:c.op=Op.Alter;break;
                        default:continue;
                    }
                    Add(time,c);
                }
            }
            timeline.Sort((a,b)=>a.time.CompareTo(b.time));
        }
    }
}
