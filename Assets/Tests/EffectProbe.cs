#if UNITY_EDITOR
using System.Collections;
using UnityEngine;
using Boxsand;
using Boxsand.Magic;

public sealed partial class MatterProbe
{
    void EffectGallery(SpellWorld world,HumanMotor actor){
        var folder=System.IO.Directory.CreateDirectory("Logs/Gallery-"+System.DateTime.UtcNow.Ticks).FullName;
        var root=new GameObject("Particle catalog"){layer=31};
        var cam=new GameObject("Particle catalog camera").AddComponent<Camera>();
        cam.enabled=false;cam.orthographic=true;cam.orthographicSize=8;
        cam.clearFlags=CameraClearFlags.SolidColor;
        cam.cullingMask=1<<31;cam.backgroundColor=new Color32(26,39,47,255);
        var tex=RenderTexture.GetTemporary(880,880,24,RenderTextureFormat.ARGB32);
        var frame=new Texture2D(tex.width,tex.height,TextureFormat.RGB24,false);
        var before=RenderTexture.active;
        cam.targetTexture=tex;cam.aspect=1;
        var view=Quaternion.Euler(25,-20,0);
        cam.transform.SetPositionAndRotation(view*(Vector3.back*22),view);
        void Capture(string name){
            RenderTexture.active=tex;
            frame.ReadPixels(new Rect(0,0,tex.width,tex.height),0,0);
            System.IO.File.WriteAllBytes(System.IO.Path.Combine(folder,name+".png"),frame.EncodeToPNG());
            RenderTexture.active=before;
        }
        var samples=new AbilityParticles();
        string[] forms=AbilityParticles.Forms.Split(' '),paths=AbilityParticles.Paths.Split(' ');
        for(int row=0;row<forms.Length;row++){
            samples.Clear();
            for(int i=0;i<paths.Length;i++){
                var at=view*new Vector3((i%4-1.5f)*4,(1.5f-i/4)*4,0);
                if(i is 0 or 2 or 3 or 5 or 7 or 9 or 12 or 14)at-=Vector3.up*.62f;
                if(i==13)at+=Vector3.up*.6f;
                samples.Burst(root.transform,new AbilityCommand{op=Op.Emit,at=at,direction=Vector3.up,
                    shape=forms[row]+":"+paths[i],startColor=Pigment.Get("gold").linear,endColor=Pigment.Get("ice").linear,
                    count=16,speed=2.2f,radius=.087f,duration=.78f,power=58,spin=paths[i]=="helix"?720:115});
            }
            for(int i=0;i<18;i++){
                samples.Tick(i==0?.018f:.044f);
                cam.Render();Capture("Motes"+row+"_"+i);
            }
        }
        samples.Clear();samples.Dispose();
        // Render every named layer from the same meshes and clocks used in play.
        var pathsFx=new SpellTrails();
        var bodies=new SpellBody[12];
        var flashes=new SpellFlash[12];
        for(int i=0;i<12;i++){
            bodies[i]=Instantiate(world.PreviewBody,root.transform);
            flashes[i]=Instantiate(world.Effects.PreviewFlash,root.transform);
            flashes[i].enabled=false;
            foreach(var obj in new[]{bodies[i].gameObject,flashes[i].gameObject}){
                foreach(var part in obj.GetComponentsInChildren<Transform>(true))part.gameObject.layer=31;
                obj.SetActive(false);
            }
        }
        var direction=view*new Vector3(.95f,.31f,0);
        for(int family=0;family<5;family++){
            var list=System.Enum.GetNames(new[]{typeof(Heart),typeof(Wake),typeof(Bloom),typeof(RaySkin),typeof(AreaSkin)}[family]);
            int n=list.Length-1;
            for(int i=0;i<n;i++){
                var style=EffectStyle.Read(list[i+1]);
                var at=view*new Vector3((i%4-1.5f)*4,6f-(i/4)*4,0);
                var tint=(Aspect)((i+family*2)%9);
                if(family<=1){
                    if(family==0)style.wake=Wake.Bare;
                    else style.heart=Heart.Comet;
                    bodies[i].gameObject.SetActive(true);
                    bodies[i].transform.position=at+direction*(family==0?0:-1.37f);
                    bodies[i].Display.Begin(tint,false,.24f,style,pathsFx);
                }else{
                    var fx=flashes[i];
                    fx.gameObject.SetActive(true);
                    if(family==2)fx.Play(at,at,tint,1.51f,false,style);
                    if(family==3)fx.Sustain(at-direction*1.65f,at+direction*1.65f,tint,.22f,style);
                    if(family==4)fx.Area(at,Vector3.up,1.56f,2,tint,style);
                }
            }
            for(int j=0;j<18;j++){
                pathsFx.Advance(.039f);
                for(int i=0;i<n;i++){
                    if(family<=1){
                        var body=bodies[i];
                        if(family==1)body.transform.position+=direction*.151f;
                        body.Display.Animate(j*.056f,direction,family==0?.48f:.238f);
                    }
                    else if(family==3){
                        var from=flashes[i].transform.position;
                        flashes[i].Sustain(from,from+direction*3.3f,(Aspect)((i+6)%9),.22f,EffectStyle.Read(list[i+1]),j*.052f);
                    }else flashes[i].Tick(family==2?.025f:.053f);
                }
                pathsFx.Render(root.transform);
                cam.Render();Capture("Layer"+family+"_"+j);
            }
            pathsFx.Clear();
            foreach(var b in bodies)b.gameObject.SetActive(false);
            foreach(var fx in flashes)fx.gameObject.SetActive(false);
        }
        pathsFx.Dispose();
        var ribbons=new AbilityParticles();
        string[] profiles={"arc","blade","chain","wave","coil"};
        Vector3 Tile(int i)=>view*new Vector3((i%4-1.5f)*4,6-i/4*4,0);
        for(int i=0;i<profiles.Length;i++){
            ribbons.Burst(root.transform,new AbilityCommand{op=Op.Ribbon,shape=profiles[i],at=Tile(i)-Vector3.up*.48f,
                direction=Vector3.up,radius=1.35f,size=new Vector3(-20,396,.2f),duration=1.15f,
                spin=340,speed=.26f,power=.72f,startColor=Pigment.Get("jade").linear,endColor=Pigment.Get("white").linear});
        }
        for(int j=0;j<18;j++){
            ribbons.Tick(.051f);cam.Render();Capture("Layer5_"+j);
        }
        ribbons.Clear();ribbons.Dispose();
        var shapes=new AbilityShapes();
        string[] solids={"sphere","box","cylinder","cone","ring","blade","gem","lens","spindle","shell"};
        for(int i=0;i<solids.Length;i++){
            var size=solids[i] switch{
                "blade"=>new Vector3(.86f,2.42f,.31f),
                "spindle"=>new Vector3(1.15f,2.46f,1.15f),
                "lens" or "ring"=>new Vector3(2.42f,.42f,2.42f),
                "shell"=>new Vector3(2.36f,1.29f,2.36f),
                _=>Vector3.one*1.84f};
            shapes.Add(null,new AbilityCommand{op=Op.Shape,shape=solids[i],at=Tile(i),id=i+1,
                duration=2,spin=solids[i] is "ring" or "lens"?0:200,size=size,aspect=Aspect.Arcane},root.transform);
        }
        for(int j=0;j<18;j++){
            for(int i=0;i<solids.Length;i++)if(solids[i] is "ring" or "lens")
                shapes.Change(null,new AbilityCommand{op=Op.Rotate,id=i+1,direction=new Vector3(34,0,j*20)});
            shapes.Tick(.05f);cam.Render();Capture("Layer6_"+j);
        }
        shapes.Clear(null);shapes.Dispose();
        var stage=new SpellStage(world,actor.transform);
        var spell=AbilityExamples.TimberBolt();
        var run=AbilityTrial.Run(spell);run.Approve(spell);stage.Select(spell,run);
        for(int i=0;i<26;i++){
            stage.Render(cam,i*.045f);
            Capture("Timber"+i);
        }
        stage.Dispose();cam.targetTexture=null;
        RenderTexture.active=before;RenderTexture.ReleaseTemporary(tex);
        Destroy(frame);Destroy(cam.gameObject);Destroy(root);
    }
    // Capture the workshop itself. The same clock, camera and seed also serve
    // the before/after comparison. Only enabled by the editor test runner.
    void WorkshopStudy(SpellWorld world,HumanMotor actor){
        var book=FindFirstObjectByType<SpellBook>();
        var stage=new SpellStage(world,actor.transform);
        var cam=new GameObject("VFX study").AddComponent<Camera>();
        cam.enabled=false;cam.orthographic=true;cam.cullingMask=1<<31;
        cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=new Color32(37,50,60,255);
        var tex=RenderTexture.GetTemporary(900,360,24,RenderTextureFormat.ARGB32);
        var frame=new Texture2D(tex.width,tex.height,TextureFormat.RGB24,false);
        var before=RenderTexture.active;
        cam.targetTexture=tex;cam.aspect=2.5f;
        var folder=System.IO.Directory.CreateDirectory("Logs/Study").FullName;
        void Save(string name){
            RenderTexture.active=tex;
            frame.ReadPixels(new Rect(0,0,tex.width,tex.height),0,0);
            System.IO.File.WriteAllBytes(System.IO.Path.Combine(folder,name+".png"),frame.EncodeToPNG());
            RenderTexture.active=before;
        }
        var timer=new System.Diagnostics.Stopwatch();
        var costs=new System.Collections.Generic.List<double>();
        foreach(var spell in book.Examples){
            Random.InitState(5319);
            stage.Select(spell,null);
            for(int i=0;i<32;i++){
                timer.Restart();
                stage.Render(cam,i*.05f);
                timer.Stop();
                if(i>2)costs.Add(timer.Elapsed.TotalMilliseconds);
                if(i is 4 or 8 or 15 or 22 or 30||spell.key is "starter-comet" or "starter-orbit" or "starter-branch" or "starter-bounce" or "starter-inject" or "lab-rain" or "starter-time" or "lab-ice")Save(spell.key+"-"+i);
            }
            if(spell.key is "lab-rain" or "lab-glass" or "lab-oil"){
                for(int j=32;j<52;j++){
                    stage.Render(cam,j*.05f);Save(spell.key+"-"+j);
                }
            }
        }
        costs.Sort();
        Debug.Log($"VFX {book.Examples.Count} workshop recipes, render CPU median {costs[costs.Count/2]:F3}ms p95 {costs[costs.Count*95/100]:F3}ms");
        foreach(var art in new[]{AbilityExamples.GuardStudy(),AbilityExamples.CrescentStudy(),AbilityExamples.SurfaceGate(),AbilityExamples.SustainedBeam()}){
            var run=AbilityTrial.Run(art);run.Approve(art);stage.Select(art,run);
            for(int j=0;j<32;j++){
                stage.Render(cam,j*.05f);Save(art.title+"-"+j);
            }
        }
        // Use an identical curved path and contact for motion studies.
        var subject=Instantiate(world.PreviewBody);
        var impact=Instantiate(world.Effects.PreviewFlash);
        impact.enabled=false;
        foreach(var obj in new[]{subject.gameObject,impact.gameObject})
            foreach(var tr in obj.GetComponentsInChildren<Transform>(true))tr.gameObject.layer=31;
        var rig=new GameObject("Flight study"){layer=31};
        var dust=new AbilityParticles();
        var history=new SpellTrails();
        cam.transform.SetPositionAndRotation(new Vector3(0,3,-10),Quaternion.LookRotation(new Vector3(0,-3,10)));
        cam.orthographicSize=1.95f;
        cam.backgroundColor=new Color32(65,83,80,255);
        for(int j=0;j<42;j++){
            float t=Mathf.Min(1,j/23f);
            var pos=new Vector3(-3.5f+t*5.75f,-.66f+1.68f*Mathf.Sin(Mathf.PI*t),0);
            var dir=new Vector3(5.75f,1.68f*Mathf.PI*Mathf.Cos(Mathf.PI*t),0).normalized;
            history.Advance(1f/30);
            subject.transform.position=pos;
            if(j==0){
                subject.gameObject.SetActive(true);impact.gameObject.SetActive(false);
                subject.Display.Begin(Aspect.Fire,false,.22f,default,history);
            }
            if(j<23)subject.Display.Animate(j/30f,dir,.22f);
            else if(j==23){
                subject.Display.LeaveTrail();
                subject.gameObject.SetActive(false);impact.gameObject.SetActive(true);
                impact.Play(pos,pos,Aspect.Fire,1.56f,false);
                dust.Impact(rig.transform,pos,Vector3.up,Aspect.Fire);
            }
            if(impact.gameObject.activeSelf)impact.Tick(1f/30);
            history.Render(rig.transform);
            dust.Tick(1f/30);
            cam.Render();Save("arc-"+j);
        }
        history.Dispose();dust.Dispose();Destroy(subject.gameObject);Destroy(impact.gameObject);Destroy(rig);
        stage.Dispose();cam.targetTexture=null;
        RenderTexture.active=before;RenderTexture.ReleaseTemporary(tex);
        Destroy(frame);Destroy(cam.gameObject);
    }
    // Capture every head/wake combination in motion, after a stop and after despawn.
    void ShoulderStudy(SpellWorld world){
        var root=new GameObject("Flight matrix"){layer=31};
        var cam=new GameObject("Flight camera").AddComponent<Camera>();
        cam.enabled=false;cam.orthographic=true;cam.orthographicSize=6;
        cam.clearFlags=CameraClearFlags.SolidColor;cam.cullingMask=1<<31;
        cam.backgroundColor=new Color32(68,89,99,255);
        var tex=RenderTexture.GetTemporary(960,720,24);
        var frame=new Texture2D(960,720,TextureFormat.RGB24,false);
        var previous=RenderTexture.active;
        cam.targetTexture=tex;cam.aspect=4f/3;cam.transform.position=Vector3.back*20;
        var pool=new SpellTrails();
        var bodies=new SpellBody[12];
        for(int i=0;i<bodies.Length;i++){
            var b=bodies[i]=Instantiate(world.PreviewBody,root.transform);
            foreach(var child in b.GetComponentsInChildren<Transform>(true))child.gameObject.layer=31;
        }
        for(int angle=0;angle<2;angle++)
        for(int k=1;k<=8;k++){
            var dir=Quaternion.Euler(-5,angle==0?9:82,0)*Vector3.forward;
            for(int step=0;step<24;step++){
                pool.Advance(1/30f);
                for(int i=0;i<12;i++){
                    var body=bodies[i];
                    body.transform.position=new Vector3((i%4-1.5f)*4,(1-i/4)*4,0)+dir*((Mathf.Min(step,13)-10)*.27f);
                    if(step==0){
                        body.gameObject.SetActive(true);
                        body.Display.Begin(Aspect.Wind,false,.235f,new EffectStyle{heart=(Heart)(i+1),wake=(Wake)k},pool,dir);
                    }
                    if(step<14)body.Display.Animate(step/30f,dir,.235f);
                    if(step==15){body.Display.LeaveTrail();body.gameObject.SetActive(false);}
                }
                pool.Render(root.transform);
                if(step is not (10 or 13 or 15 or 18 or 23))continue;
                cam.Render();RenderTexture.active=tex;
                frame.ReadPixels(new Rect(0,0,960,720),0,0);
                System.IO.File.WriteAllBytes($"Logs/Matrix-{angle}-{k}-{step}.png",frame.EncodeToPNG());
                RenderTexture.active=previous;
            }
            pool.Clear();
        }
        pool.Dispose();cam.targetTexture=null;RenderTexture.ReleaseTemporary(tex);
        Destroy(frame);Destroy(cam.gameObject);Destroy(root);
    }
    IEnumerator ReleaseStudy(SpellWorld world,HumanMotor actor,SpellCaster caster){
        var book=FindFirstObjectByType<SpellBook>();
        var fan=new SpellRecipe("fan");
        var spread=fan.Add(Rune.Fan);spread.count=2;fan.Add(Rune.Bolt,spread);
        var lua=AbilityExamples.Make("test","beam","active",
            "function on_cast() local x,y,z=muzzle() local a,b,c=forward() beam(x,y,z,a,b,c,.15,'Frost') end",Aspect.Frost);
        AbilityTrial.Run(lua).Approve(lua);
        var lens=caster.View.GetComponent<OrbitCamera>();
        var mode=lens.Perspective;
        foreach(var item in book.Examples){
            var direct=item.key is "lab-ice" or "lab-storm" or "starter-branch" or "starter-comet" or "starter-bounce";
            Check(SpellCaster.ThrowsFromHand(item)==direct,"origin policy "+item.key);
        }
        var fixedRay=AbilityExamples.Make("ground","fixed","active",
            "function on_cast() beam(0,1,0,0,0,1,.15,'Wind') end",Aspect.Wind);
        Check(!AbilityTrial.Run(fixedRay).result.throwsOnCast,"remote ray preserves explicit origin");
        var manual=AbilityExamples.Make("direct","bolt","active",
            "function on_cast() local x,y,z=muzzle() local a,b,c=aim_from(x,y,z) bolt(x,y,z,a,b,c,15,.15,1,'Wind') end",Aspect.Wind);
        AbilityTrial.Run(manual).Approve(manual);
        foreach(var perspective in new[]{OrbitCamera.Mode.Shoulder,OrbitCamera.Mode.First}){
            while(lens.Perspective!=perspective)lens.Cycle();
            if(perspective==OrbitCamera.Mode.First)lens.ResetView(-24,0);
            foreach(var skill in new[]{book.Lookup("lab-ice"),book.Lookup("lab-storm"),book.Lookup("starter-branch"),
                book.Lookup("starter-comet"),book.Lookup("starter-bounce"),fan,lua,manual}){
                world.Clear();actor.Vitals.Refill();
                for(int i=0;i<17;i++)yield return null;
                int calls=0;
                Vector3 source=default,hand=default;
                bool aligned=false;
                void Read(Vector3 p){calls++;source=p;hand=caster.Muzzle;}
                world.CastSound+=Read;
                var foot=actor.transform.position;
                var eye=foot+new Vector3(2.4f,1.75f,-1.1f);
                caster.Aim();caster.Shoot(skill);
                int instant=calls;
                for(int i=0;i<12;i++){
                    yield return null;
                    if(calls==1&&!aligned){
                        if(skill==lua||!skill.Scripted&&skill.nodes[1].rune==Rune.Beam){
                            var slot=Member<SpellFlash[]>(world.Effects,"flashes")[Member<int>(world.Effects,"cursor")];
                            aligned=Member<LineRenderer>(slot,"line").enabled&&(slot.transform.position-source).sqrMagnitude<.00001f;
                        }else{
                            var live=Member<System.Collections.Generic.List<SpellBody>>(world,"active");
                            aligned=live.Count>0&&live.TrueForAll(b=>(b.Position-source).sqrMagnitude<.00001f);
                        }
                    }
                    if(skill.key=="lab-ice"&&perspective==OrbitCamera.Mode.Shoulder)Shot("Wrist"+i,eye,foot+new Vector3(0,1.3f,.52f),39);
                }
                world.CastSound-=Read;
                Check(instant==0&&calls==1&&aligned&&(source-hand).sqrMagnitude<.00001f&&caster.ShowHands==(perspective==OrbitCamera.Mode.First),
                    $"wrist {perspective} {skill.title} immediate={instant} calls={calls} aligned={aligned} height={source.y-foot.y:F3}");
            }
        }
        while(lens.Perspective!=mode)lens.Cycle();
        lens.ResetView();
        world.Clear();
    }
    void CheckFlight(SpellWorld world){
        var tracks=new SpellTrails();
        var view=EffectStyle.Read("spiral").Resolve(Aspect.Wind);
        var start=Vector3.up;
        Check(tracks.Begin(start,.2f,EffectStyle.Read("bare"))==null,"bare skips history");
        var path=tracks.Begin(start,.2f,view);
        tracks.Advance(.05f);tracks.Sample(path,start+Vector3.forward);
        tracks.Advance(.05f);tracks.Sample(path,start+Vector3.forward+Vector3.right);
        tracks.Render(world.transform);
        Check(path.Count>=6&&path.Oldest==start,"turn keeps launch position in the world");
        var shift=new Vector3(-100,50,0);
        tracks.Shift(shift);tracks.Render(world.transform);
        Check(path.Oldest==start+shift,"world rebase preserves paths");
        path.active=false;
        var second=tracks.Begin(start,.2f,view);
        Check(second!=path&&path.Count>1,"retired projectile leaves a separate afterimage");
        tracks.Advance(.04f);tracks.Sample(second,start+Vector3.right*32);
        Check(second.Count==0,"teleport never draws a long straight segment");
        tracks.Advance(.45f);tracks.Render(world.transform);
        Check(path.Count==0,"detached path expires on the scene clock");
        tracks.Clear();
        var pool=new SpellTrails.Path[128];
        for(int i=0;i<pool.Length;i++)pool[i]=tracks.Begin(start,.2f,view);
        for(int t=1;t<=24;t++){
            tracks.Advance(1f/60);
            foreach(var p in pool)tracks.Sample(p,start+Vector3.forward*(t*.23f));
        }
        tracks.Render(world.transform);
        var mesh=Member<Mesh>(tracks,"mesh");
        Check(mesh.vertexCount>1000&&mesh.vertexCount<65535&&tracks.Begin(start,.2f,view)==null,"bounded shared trail mesh");
        tracks.Clear();tracks.Dispose();
        var fx=world.Effects;
        var release=fx.Next();
        release.Release(start,Aspect.Fire,default);
        Check(!Member<MeshRenderer>(release,"mantle").enabled,"release reserves geometry for authored effects");
        release.Contact(start,Vector3.up,Aspect.Fire,.82f,default);
        Check(Member<MeshRenderer>(release,"mantle").enabled,"pooled flash restores contact geometry");
        fx.Contact(start,Vector3.right,Aspect.Fire,default);
        var feedback=Member<SpellFlash>(fx,"lastContact");
        int cursor=Member<int>(fx,"cursor");
        Check(fx.Explosion(start,Aspect.Fire,1.8f)&&cursor==Member<int>(fx,"cursor")
            &&Vector3.Dot(feedback.ContactNormal,Vector3.right)>.999f,"same impact retains surface normal and one flash");
        Check(!fx.Explosion(start,Aspect.Fire,1.4f),"later bursts remain independent");
        fx.Clear();
    }
    IEnumerator EffectTrial(){
        var prefix="Effects-"+System.DateTime.UtcNow.Ticks+"-";
        var world=FindFirstObjectByType<SpellWorld>();
        var actor=FindFirstObjectByType<HumanMotor>();
        CheckFlight(world);
        actor.Relocate(Vector3.back*6+Vector3.up*.05f);
        if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-vfxStudy")>=0)WorkshopStudy(world,actor);
        var sample=Instantiate(world.PreviewBody);
        var center=new Vector3(0,1.4f,-3);
        var eye=center+new Vector3(.95f,.5f,-3.8f);
        var dir=new Vector3(.9f,.3f,.32f).normalized;
        sample.transform.position=center-dir*3;
        sample.gameObject.SetActive(true);
        var flight=new SpellTrails();
        sample.Display.Begin(Aspect.Fire,false,.21f,default,flight);
        for(int i=0;i<28;i++){
            sample.transform.position=center+dir*((i-13)*.22f);
            flight.Advance(1f/30);
            sample.Display.Animate(i/30f,dir,.21f);
            flight.Render(world.transform);
            if(i==13)Shot(prefix+"FireStudy",eye,center,29);
            if(i>=8&&i<20)Shot(prefix+"Flight"+i,eye,center,29);
            yield return null;
        }
        sample.Display.LeaveTrail();flight.Clear();flight.Dispose();
        sample.transform.position=center;
        sample.Display.Animate(.48f,Vector3.forward,.21f);
        Shot(prefix+"FireBack",eye,center,29);
        Shot(prefix+"FireFront",center+new Vector3(.12f,.5f,3.8f),center,29);
        sample.Display.Begin(Aspect.Void,true,1.2f);
        for(int i=0;i<25;i++){
            sample.Display.Stored(i<10?0:9);
            sample.Display.Animate(i/30f,dir,1.2f);
            Shot(prefix+"Well"+i,eye+Vector3.up*1.7f,center,34);
            yield return null;
        }
        Destroy(sample.gameObject);
        yield return null;
        var stormBase=new Vector3(0,.15f,-2);
        var stormEye=new Vector3(3,2,-9);
        var stormFocus=stormBase+Vector3.up*2.6f;
        world.Effects.Line(stormBase+new Vector3(-.65f,6.5f,0),stormBase,Aspect.Storm,.13f);
        world.Effects.Explosion(stormBase,Aspect.Storm,1.35f);
        var contact=new AbilityParticles();
        contact.Impact(world.transform,stormBase,Vector3.up,Aspect.Storm);
        for(int t=0;t<15;t++){
            contact.Tick(1/30f);
            if(t==1)Shot(prefix+"StormStudy",stormEye,stormFocus,45);
            Shot(prefix+"Spark"+t,stormEye,stormFocus,45);
            yield return null;
        }
        contact.Clear();contact.Dispose();
        if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-gallery")>=0)EffectGallery(world,actor);
        var particles=new AbilityParticles();
        int combinations=0;
        foreach(string form in AbilityParticles.Forms.Split(' '))
            foreach(string path in AbilityParticles.Paths.Split(' ')){
                var shape=form+":"+path;
                if(!AbilityParticles.Supports(shape))throw new System.Exception(shape);
                particles.Burst(world.transform,new AbilityCommand{op=Op.Emit,shape=shape,at=center,
                    direction=Vector3.up,speed=3,radius=.04f,power=40,duration=.5f,spin=130,count=2});
                combinations++;
            }
        particles.Tick(.1f);
        Check(combinations==320&&particles.Count==256&&!AbilityParticles.Supports("chip:bad"),"320 particle combinations");
        for(int i=0;i<4;i++)particles.Impact(world.transform,center,Vector3.up,Aspect.Fire);
        particles.Tick(.1f);
        Check(particles.Count==256,"fragment limit");
        particles.Tick(1);
        Check(particles.Count==0,"fragments expire");
        int environmental=0;
        void CheckCue(AbilityCommand cmd){
            particles.Clear();
            SpellCue.Spray(particles,world.transform,cmd);
            if(particles.Count==0||!SpellCue.Describe(cmd,out _))
                throw new System.Exception("missing cue "+cmd.op+"/"+cmd.medium+"/"+cmd.process+"/"+cmd.pattern);
            environmental++;
        }
        foreach(Medium medium in System.Enum.GetValues(typeof(Medium)))
            foreach(Pattern pattern in System.Enum.GetValues(typeof(Pattern)))
                CheckCue(new AbilityCommand{op=Op.Matter,medium=medium,pattern=pattern,radius=1,direction=Vector3.forward});
        foreach(Process process in System.Enum.GetValues(typeof(Process)))
            CheckCue(new AbilityCommand{op=Op.Alter,process=process,radius=1});
        Check(environmental==76,"56 material patterns and 20 processes");
        particles.Dispose();
        var ui=FindFirstObjectByType<SpellWorkshop>();
        actor.Vitals.Refill();
        int scorches=0;
        actor.Scorched+=Count;
        void Count()=>scorches++;
        for(int i=0;i<24;i++){
            actor.TouchFire();yield return null;
            if(i==3)Check(actor.HitLean.sqrMagnitude>.001f&&ui.Ink.Active,"heat recoil and border");
        }
        actor.Scorched-=Count;
        Check(scorches==2&&Mathf.Abs(actor.Vitals.Health-84)<.2f,"continuous burn, two pulses");
        for(int i=0;i<20;i++)yield return null;
        Check(!ui.Ink.Active,"heat fades after leaving");
        var key=AbilityExamples.Make("대상 시험","대상이 있을 때만 시전","active",
            @"function on_cast()
 cast_motion('Fire')
 local x,y,z=player()
 vfx('halo')
 aura(x,y+.1,z,0,1,0,1,.4,'Neutral',0)
 local h=mobile_target(x,y,z,9)
 if not h then finish() return end
 kick(h,0,9,0)
end",Aspect.Neutral);
        var report=AbilityTrial.Run(key);
        report.Approve(key);
        Check(report.result.liftHeight>1,"vertical kick in simulation");
        float prior=actor.Vitals.Stamina;
        for(int i=0;i<10;i++)Check(!world.CastScript(key,actor.transform.position,dir,center,1),"no target rejected");
        Check(world.Remaining(key)==0&&prior==actor.Vitals.Stamina&&!actor.CastFrame(out _),"no cooldown, stamina or gesture");
        var slots=Member<SpellFlash[]>(world.Effects,"flashes");
        Check(!System.Array.Exists(slots,f=>f&&f.Owner!=null),"rejected opening leaves no volume");
        var fireball=AbilityExamples.Make("화염구","자유 발사","active",
            @"function on_cast()
 local x,y,z=muzzle()
 local optional=mobile_target(x,y,z,2)
 vfx('comet spiral fracture cage')
 local id=bolt(x,y,z,0,1,0,14,0.2,0.3,'Fire')
 aura(x,y,z,0,1,0,.5,1,'Neutral',id)
 vfx()
end",Aspect.Fire);
        AbilityTrial.Run(fireball).Approve(fireball);
        int shots=world.Launched;
        Check(world.CastScript(fireball,actor.transform.position+Vector3.up,dir,center,1)&&world.Launched>shots&&
            world.Remaining(fireball)>0&&actor.Vitals.Stamina<prior,"untargeted fireball pays at release");
        var body=Member<System.Collections.Generic.List<SpellBody>>(world,"active").Find(b=>b.node.look.heart==Heart.Comet);
        var halo=System.Array.Find(slots,f=>f&&f.Owner!=null);
        Check(body&&body.node.look.bloom==Bloom.Fracture&&halo,"shot snapshots style and attaches volume");
        yield return null;
        yield return null;
        Check(halo&&halo.gameObject.activeSelf&&Vector3.Distance(body.transform.position,halo.transform.position)<1.1f,"volume follows live shot");
        for(int i=2;i<16;i++)yield return null;
        Check(!System.Array.Exists(slots,f=>f&&f.Owner!=null),"lost anchor removes volume early");

        Check(world.Remaining(fireball)>0,"missed bolt retains cooldown");
        var possession=AbilityExamples.Make("조종","적을 잠시 조종","active",
            @"function on_cast()
 local x,y,z=player()
 local h=mobile_target(x,y,z,3)
 if h then possess(h,0.35) end
end
function on_signal() finish() end",Aspect.Neutral);
        AbilityTrial.Run(possession).Approve(possession);
        actor.Vitals.Refill();
        float available=actor.Vitals.Stamina;
        Check(!world.CastScript(possession,actor.transform.position,dir,center,1)&&world.Remaining(possession)==0&&
            !actor.Piloting&&actor.Vitals.Stamina==available,"no enemy, no possession cost");
        var steering=AbilityExamples.Make("시야 이동","조종","active",AbilityGenerator.ControlExample,Aspect.Neutral);
        AbilityTrial.Run(steering).Approve(steering);
        Check(!world.CastScript(steering,actor.transform.position,dir,center,1)&&world.Remaining(steering)==0&&
            actor.Vitals.Stamina==available,"no target for captured movement");
        var pet=AbilityExamples.Make("동행","조준한 적","active",
            @"function on_cast()
 local x,y,z=player()
 local dx,dy,dz=aim_from(x,y+1,z)
 local a,b,c,nx,ny,nz,h,kind=ray(x,y+1,z,dx,dy,dz,30)
 if h==nil or kind~='actor' then finish() return end
 affect(h,'damage',0,2)
end
function on_tick(dt,t) if t>2 then finish() end end",Aspect.Frost);
        var caster=FindFirstObjectByType<SpellCaster>();
        var view=caster.View.transform;
        void AimAt(Vector3 to){
            caster.View.GetComponent<OrbitCamera>().FreeAim=false;
            view.SetPositionAndRotation(actor.transform.position+Vector3.up*1.45f,Quaternion.LookRotation(to-actor.transform.position-Vector3.up*1.45f));
            caster.Aim();
        }
        if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-reviewSkills")>=0){
            var book=FindFirstObjectByType<SpellBook>();
            foreach(var saved in book.Saved){
                if(saved.title=="서리 펫 동행"&&saved.lua.Contains("release_pet()"))pet=book.Playable(saved).Clone();
                if(saved.title=="코끼리 타기"&&saved.lua.Contains("local elephant=nil")){
                    var copy=book.Playable(saved);
                    var before=AbilityTrial.Run(saved).result;
                    var after=AbilityTrial.Run(copy).result;
                    Check(before.worldLocked&&!after.worldLocked&&after.driven&&copy.key==saved.key,$"saved steering catches world axis drift (before={before.worldLocked}, after={after.worldLocked}, driven={after.driven}, copy={saved!=copy})");
                }
            }
        }
        AbilityTrial.Run(pet).Approve(pet);
        AimAt(actor.transform.position+Vector3.forward*2);
        Check(Physics.Raycast(caster.Muzzle,(caster.AbilityAim-caster.Muzzle).normalized,out var surface,30,world.SpellMask)&&
            !surface.collider.GetComponentInParent<TrainingTarget>(),"aim on ground with no actor");
        Check(!world.CastScript(pet,caster.Muzzle,dir,caster.AbilityAim,1)&&world.Remaining(pet)==0&&
            actor.Vitals.Stamina==available,"pet rejects surface without cooldown "+pet.title);
        var gate=FindFirstObjectByType<Boxsand.Environment.RangeGate>();
        gate.ToggleDuel();
        yield return null;
        var enemy=gate.Opponent;
        actor.Relocate(enemy.transform.position+Vector3.back*4);
        yield return null;
        Check(!world.CastScript(possession,actor.transform.position,dir,center,1)&&world.Remaining(possession)==0&&
            actor.Vitals.Stamina==available,"enemy outside possession range, no cost");
        var start=enemy.transform.position;
        Check(world.CastScript(key,actor.transform.position,dir,start,1)&&world.Remaining(key)>0&&actor.Vitals.Stamina<prior,"immediate successful retry charges once");
        float apex=0;bool landed=false;
        for(int i=0;i<49;i++){
            yield return null;
            if(apex>1&&enemy.Grounded)landed=true;
            apex=Mathf.Max(apex,enemy.transform.position.y-start.y);
        }
        Check(apex>1&&landed,"kick rises and lands "+apex);
        actor.Relocate(enemy.transform.position+Vector3.back*2);
        actor.Vitals.Refill();
        Check(world.CastScript(possession,actor.transform.position,dir,center,1)&&actor.Piloting&&
            world.Remaining(possession)>0&&actor.Vitals.Stamina<available,"valid possession commits");
        for(int i=0;i<19;i++)yield return null;
        Check(!actor.Piloting,"control returns");
        var launch=AbilityExamples.Make("충격","근접 발사","active",
            "function on_cast() local x,y,z=player() lift(x,y+1,z,3,10) end",Aspect.Neutral);
        var close=AbilityTrial.Run(launch);
        Check(close.result.scenarios==9&&close.targetPath.Exists(p=>p.y>3),"near target preview");
        close.Approve(launch);
        start=enemy.transform.position;
        actor.Relocate(start+Vector3.back*2);
        actor.Vitals.Refill();
        Check(world.CastScript(launch,actor.transform.position,dir,start,1),"cast area lift");
        apex=0;landed=false;
        for(int i=0;i<44;i++){
            yield return null;
            if(apex>1&&enemy.Grounded)landed=true;
            apex=Mathf.Max(apex,enemy.transform.position.y-start.y);
        }
        Check(apex>2&&landed,"lift rises and lands "+apex);
        actor.Vitals.Refill();
        AimAt(enemy.GetComponent<TrainingTarget>().Point);
        Check(world.CastScript(pet,caster.Muzzle,dir,caster.AbilityAim,1)&&world.Remaining(pet)>0&&actor.Vitals.Stamina<available,"pet accepts actor "+pet.title);
        world.Clear();
        gate.ToggleDuel();
        actor.Relocate(Vector3.back*6+Vector3.up*.05f);
        // Run all three quadruped controllers on the same flat floor and impulse.
        var wolf=new WolfPack{watching=true}.members[0];
        wolf.home=wolf.position=new Vector3(-3,.06f,-2);
        wolf.actor=new GameObject("wolf").AddComponent<WolfAgent>();
        wolf.actor.Setup(actor,world,wolf,Vector3.zero);
        HerbivoreAgent Grazer(bool rabbit,float x){
            var m=new GrazerHerd(default,rabbit){watching=true}.members[0];
            m.home=m.position=new Vector3(x,.06f,-2);
            m.actor=new GameObject(rabbit?"rabbit":"deer").AddComponent<HerbivoreAgent>();
            m.actor.Setup(actor,world,m,Vector3.zero);
            return m.actor;
        }
        var group=new EnemyMotor[]{wolf.actor,Grazer(true,0),Grazer(false,3)};
        for(int i=0;i<5;i++)yield return null;
        var heights=new float[group.Length];
        var peaks=new float[group.Length];
        for(int i=0;i<group.Length;i++){
            heights[i]=group[i].transform.position.y;
            group[i].Launch(8);
        }
        for(int t=0;t<36;t++){
            yield return null;
            for(int i=0;i<group.Length;i++)peaks[i]=Mathf.Max(peaks[i],group[i].transform.position.y-heights[i]);
        }
        for(int i=0;i<group.Length;i++){
            Check(peaks[i]>1&&group[i].Grounded,group[i].name+" rises and lands "+peaks[i]);
            Destroy(group[i].gameObject);
        }
        // The default target deck has no material grid. Enter the destructible range.
        BeginMatter();
        actor.Relocate(Vector3.back*6+Vector3.up*.05f);
        actor.Vitals.Refill();
        for(int i=0;i<6;i++)yield return null;
        available=actor.Vitals.Stamina;
        AimAt(actor.transform.position+Vector3.forward*2);
        var timber=AbilityExamples.TimberBolt();
        AbilityTrial.Run(timber).Approve(timber);
        Check(!world.CastScript(timber,caster.Muzzle,dir,caster.AbilityAim,1)&&world.Remaining(timber)==0&&
            actor.Vitals.Stamina==available,"timber rejects stone without cost");
        AimAt(new Vector3(4,1.7f,-.5f));
        int removed=gate.Ground.Removed;
        Check(world.CastScript(timber,caster.Muzzle,dir,caster.AbilityAim,1)&&world.Remaining(timber)>0,
            "timber accepts real practice wall");
        for(int i=0;i<18;i++)yield return null;
        Check(gate.Ground.Removed>removed,"timber strike removes practice wall voxels");
        actor.Vitals.Refill();
        if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-aimStudy")>=0){
            ShoulderStudy(world);
            var checks=ReleaseStudy(world,actor,caster);
            while(checks.MoveNext())yield return null;
        }
        if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-worldFlight")<0)yield break;
        var folder=System.IO.Directory.CreateDirectory("Logs/Flight-"+System.Guid.NewGuid().ToString("N")).FullName;
        gate.ToggleWild(folder);
        for(int i=0;i<2400&&(i<36||actor.WaitingForGround||gate.expedition.stream.Pending>0);i++)yield return null;
        Check(actor.Exploring&&actor.Grounded,"outdoor flight scene ready");
        var foot=actor.transform.position;
        var fire=new SpellRecipe("접촉 검사");
        var bolt=fire.Add(Rune.Bolt);bolt.aspect=Aspect.Fire;bolt.radius=.22f;bolt.speed=10;bolt.time=2;
        var hitEvent=fire.Add(Rune.Hit,bolt);
        var explosion=fire.Add(Rune.Blast,hitEvent);explosion.radius=1.55f;explosion.aspect=Aspect.Fire;
        var muzzle=foot+new Vector3(.65f,1.68f,.4f);
        Check(Physics.Raycast(foot+new Vector3(2.6f,4,2.2f),Vector3.down,out var ground,15,world.SolidMask),"outdoor ground sample");
        var end=ground.point-Vector3.up*.12f;
        var fieldEye=foot+new Vector3(2.9f,2.82f,-4.15f);
        var focus=(foot+end)*.5f+Vector3.up*.95f;
        int strikes=0;
        void Landed(Vector3 point,float radius,Aspect aspect){if(aspect==Aspect.Fire)strikes++;}
        world.Exploded+=Landed;
        world.Cast(fire,muzzle,(end-muzzle).normalized,end);
        Check(world.TrySpellLight(foot,out _,out _),"outdoor spell lights terrain");
        for(int i=0;i<42;i++){
            yield return null;
            Shot("FieldFlight"+i,fieldEye,focus,47);
        }
        world.Exploded-=Landed;
        Check(strikes==1&&!world.TrySpellLight(foot,out _,out _),"single outdoor surface explosion and light fades "+strikes+" at "+(end-foot));
        gate.ToggleWild(folder);
    }
}
#endif
