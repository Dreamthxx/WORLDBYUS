using UnityEngine;

namespace Boxsand.Magic
{
    // A slot is recycled across one-shot impacts, sustained beams and cue volumes.
    // Tick takes the caller's clock, including the paused workshop replay clock.
    public sealed class SpellFlash : MonoBehaviour
    {
        [SerializeField] LineRenderer line;
        [SerializeField] ParticleSystem sparks;
        float age,width,span,length;
        bool contact;
        // A direct collision often invokes blast/strike synchronously at the
        // same xyz. Keep the surface normal and let the authored burst replace
        // the small automatic one. Explicit pop, line and aura are independent.
        internal bool AtContact(Vector3 p)=>contact&&gameObject.activeSelf&&age<.035f&&(transform.position-p).sqrMagnitude<.04f;
        internal Vector3 ContactNormal=>mantle.transform.forward;
        internal void Contact(Vector3 p,Vector3 normal,Aspect style,float size,EffectStyle look){
            Play(p,p,style,size,false,look,normal);
            contact=true;
        }
        bool beam,volume,release;
        Vector3 initialRay;
        StormArc arc;
        MeshRenderer mantle;
        MaterialPropertyBlock block;
        internal LuaCast Owner {get;set;}
        int anchor;
        Vector3 displacement;
        internal void Bind(LuaCast owner,in AbilityCommand c){
            Owner=owner;
            anchor=c.shape=="track"?c.count:int.MinValue;
            displacement=c.size;
        }
        EffectStyle ink;
        Color core;
        SpellLustre lightFalloff;

        void StartSlot(Vector3 at,Aspect style,EffectStyle look){
            contact=release=false;Owner=null;
            transform.position=at;
            age=0;
            line.enabled=false;
            arc?.Hide();
            if(!mantle){
                mantle=SpellWeave.Create(transform);
                block=new MaterialPropertyBlock();
                lightFalloff=new SpellLustre(transform);
                sparks.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            }
            mantle.enabled=true;
            ink=look.Resolve(style);
            ink.Paint(block,style);
            core=ink.Light(style);
        }
        // The release is a short pulse at the source. Reserve the chosen
        // impact shape for contact, and the particle budget for authored events.
        internal void Release(Vector3 at,Aspect style,EffectStyle look){
            StartSlot(at,style,look);
            release=true;volume=beam=false;span=.18f;
            mantle.enabled=false;
            lightFalloff.Set(Color.Lerp(ink.dark,core,.68f));
            Tick(0);
        }
        internal void Area(Vector3 at,Vector3 axis,float radius,float seconds,Aspect style,EffectStyle look){
            StartSlot(at,style,look);
            volume=true;beam=false;span=seconds;width=radius;
            SpellWeave.Attach(mantle,ink,zone:true);
            mantle.transform.rotation=Quaternion.FromToRotation(Vector3.forward,axis);
            Tick(0);
        }
        internal void Sustain(Vector3 from,Vector3 to,Aspect style,float size,EffectStyle look=default,float elapsed=0){
            if(!beam||!mantle||!line.enabled||ink.ray!=look.Resolve(style).ray){
                Play(from,to,style,size,true,look);
            }else{
                transform.position=from;
                ink=look.Resolve(style);
                ink.Paint(block,style);
                core=ink.Light(style);
                width=size;
                Aim(to-from);
            }
            age=elapsed;
            DrawBeam(1,Mathf.Repeat(age*1.93f,.38f));
        }
        void Aim(Vector3 delta){
            length=delta.magnitude;
            line.SetPosition(1,delta);
            if(length<.001f){line.enabled=mantle.enabled=false;arc?.Hide();lightFalloff.Draw(0,0);return;}
            mantle.enabled=true;
            mantle.transform.rotation=Quaternion.LookRotation(delta);
            if(ink.ray==RaySkin.Forked){
                arc??=new StormArc(transform);
                arc.Show(delta,width,ink);
            }
        }
        void DrawBeam(float fade,float pulse){
            if(!mantle.enabled)return;
            if(ink.ray==RaySkin.Forked)arc?.Tick(pulse);
            line.widthMultiplier=width*fade*(ink.ray==RaySkin.Forked?.14f:.31f);
            var c=core;c.a=(.8f+.08f*Mathf.Cos(age*12))*fade;line.startColor=line.endColor=c;
            float r=Mathf.Min(length*.24f,width*.98f)*fade;
            mantle.transform.localScale=new Vector3(r,r,length);
            lightFalloff.Set(core);
            lightFalloff.Draw(Mathf.Min(1.25f,width*5),fade*.59f,line.GetPosition(1));
            Apply(fade);
        }
        internal void Play(Vector3 at,Vector3 end,Aspect style,float size,bool laser,EffectStyle look=default,Vector3 axis=default){
            StartSlot(at,style,look);
            beam=laser;volume=false;width=size;
            if(laser){
                span=ink.ray==RaySkin.Forked?.36f:.32f;
                line.enabled=true;line.loop=false;line.numCapVertices=4;
                line.transform.rotation=Quaternion.identity;
                line.transform.localScale=Vector3.one;
                line.positionCount=2;
                line.SetPosition(0,Vector3.zero);
                SpellWeave.Attach(mantle,ink,ray:true);
                initialRay=end-at;
                Aim(initialRay);
            }else{
                span=.38f+Mathf.Min(size,3)*.066f;
                SpellWeave.Attach(mantle,ink,hit:true);
                mantle.transform.rotation=Quaternion.FromToRotation(Vector3.forward,axis.sqrMagnitude>.01f?axis:Vector3.up);
            }
            Tick(0);
        }
        internal void Strike(Vector3 point,Aspect style,bool direct,EffectStyle look=default){
            var camera=Camera.main;
            Vector3 normal=camera?(camera.transform.position-point).normalized:Vector3.back;
            Play(point+normal*.38f,point,style,direct?1.12f:.81f,false,look,normal);
        }
        void Apply(float thickness){
            block.SetFloat("_Phase",age);
            block.SetFloat("_Thin",thickness);
            block.SetFloat("_Progress",beam?0:age/span);
            mantle.SetPropertyBlock(block);
        }
        void OnDisable()=>Owner=null;
        void Update()=>Tick(Time.deltaTime);
        internal void Tick(float dt){
            age+=dt;
            if(age>=span){gameObject.SetActive(false);return;}
            if(Owner!=null&&anchor!=int.MinValue){
                if(Owner.Anchor(anchor) is not Vector3 at){gameObject.SetActive(false);return;}
                transform.position=at+displacement;
            }
            float t=age/span,fade=1-t*t;
            if(release){
                lightFalloff.Draw(.47f+.17f*t,.69f*(1-t)*(1-t));
                return;
            }
            if(beam){
                // Single rays leave the launch point after the first flash.
                // Keep the original impact fixed even across a world shift.
                float tail=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.17f,1,t));
                Vector3 next=initialRay*(1-tail);
                transform.position+=line.GetPosition(1)-next;
                if(tail>0)Aim(next);
                DrawBeam(fade,t);return;
            }
            float scale;
            if(volume){
                scale=.91f+.09f*Mathf.SmoothStep(0,1,t*5);
                fade=Mathf.Min(1,(1-t)*5)*(.82f+.18f*Mathf.Cos(7*age));
            }else{
                scale=1;
                fade=1-.44f*t;
            }
            mantle.transform.localScale=Vector3.one*(width*scale);
            lightFalloff.Set(Color.Lerp(ink.dark,core,.73f),!volume&&ink.bloom is Bloom.Ripple or Bloom.Corona);
            float flash=1-Mathf.SmoothStep(0,1,t*3.35f);
            lightFalloff.Draw(Mathf.Min(width*scale*(volume?1.1f:1.12f),volume?3.5f:1.73f),volume?.12f*fade:flash*.76f+.082f*(1-t));
            Apply(fade);
        }
    }
}
