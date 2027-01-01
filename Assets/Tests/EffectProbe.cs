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
        cam.enabled=false;cam.orthographic=true;cam.orthographicSize=4;
        cam.clearFlags=CameraClearFlags.SolidColor;
        cam.cullingMask=1<<31;cam.backgroundColor=new Color32(26,39,47,255);
        var tex=RenderTexture.GetTemporary(1100,440,24,RenderTextureFormat.ARGB32);
        var frame=new Texture2D(tex.width,tex.height,TextureFormat.RGB24,false);
        var before=RenderTexture.active;
        cam.targetTexture=tex;cam.aspect=2.5f;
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
                var at=view*new Vector3((i%5-2)*4,i<5?2:-2,0);
                if(i is 0 or 2 or 3 or 5 or 7 or 9)at-=Vector3.up*.62f;
                samples.Burst(root.transform,new AbilityCommand{op=Op.Emit,at=at,direction=Vector3.up,
                    shape=forms[row]+":"+paths[i],startColor=Pigment.Get("gold").linear,endColor=Pigment.Get("ice").linear,
                    count=18,speed=2.2f,radius=.087f,duration=.78f,power=58,spin=paths[i]=="helix"?720:115});
            }
            for(int i=0;i<18;i++){
                samples.Tick(i==0?.018f:.044f);
                cam.Render();Capture("Motes"+row+"_"+i);
            }
        }
        samples.Clear();samples.Dispose();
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
    IEnumerator EffectTrial(){
        var prefix="Effects-"+System.DateTime.UtcNow.Ticks+"-";
        var world=FindFirstObjectByType<SpellWorld>();
        var actor=FindFirstObjectByType<HumanMotor>();
        actor.Relocate(Vector3.back*6+Vector3.up*.05f);
        var sample=Instantiate(world.PreviewBody);
        var center=new Vector3(0,1.4f,-3);
        var eye=center+new Vector3(.95f,.5f,-3.8f);
        var dir=new Vector3(.9f,.3f,.32f).normalized;
        sample.transform.position=center-dir*3;
        sample.gameObject.SetActive(true);
        sample.Display.Begin(Aspect.Fire,false,.21f);
        for(int i=0;i<28;i++){
            sample.transform.position=center+dir*((i-13)*.22f);
            sample.Display.Animate(i/30f,dir,.21f);
            if(i==13)Shot(prefix+"FireStudy",eye,center,29);
            if(i>=8&&i<20)Shot(prefix+"Flight"+i,eye,center,29);
            yield return null;
        }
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
        Check(combinations==120&&particles.Count==240&&!AbilityParticles.Supports("chip:bad"),"120 particle combinations");
        for(int i=0;i<4;i++)particles.Impact(world.transform,center,Vector3.up,Aspect.Fire);
        particles.Tick(.1f);
        Check(particles.Count==256,"fragment limit");
        particles.Tick(1);
        Check(particles.Count==0,"fragments expire");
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
        var fireball=AbilityExamples.Make("화염구","자유 발사","active",
            @"function on_cast()
 local x,y,z=muzzle()
 local optional=mobile_target(x,y,z,2)
 bolt(x,y,z,0,1,0,14,0.2,0.3,'Fire')
end",Aspect.Fire);
        AbilityTrial.Run(fireball).Approve(fireball);
        int shots=world.Launched;
        Check(world.CastScript(fireball,actor.transform.position+Vector3.up,dir,center,1)&&world.Launched>shots&&
            world.Remaining(fireball)>0&&actor.Vitals.Stamina<prior,"untargeted fireball pays at release");
        for(int i=0;i<11;i++)yield return null;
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
    }
}
#endif
