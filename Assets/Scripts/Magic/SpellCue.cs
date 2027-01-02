using UnityEngine;

namespace Boxsand.Magic
{
    // Shared by the live resolver and the stage. These short cues have no
    // authority over the contact, lifetime or radius of the gameplay action.
    internal struct SpellCue
    {
        Vector3 point,axis;
        float radius,span;
        Aspect aspect;
        EffectStyle look;
        internal void Show(SpellFlash slot){
            if(span>0)slot.Area(point,axis,radius,span,aspect,look);
            else slot.Play(point,point,aspect,radius,false,look,axis);
        }
        // Material supplies the fallback ink only. Authors can still paint both tones.
        static Aspect Ink(in AbilityCommand c){
            if(c.op==Op.Matter)return c.medium switch{
                Medium.Water=>Aspect.Water,Medium.Lava=>Aspect.Fire,Medium.Ice or Medium.Glass=>Aspect.Frost,
                Medium.Acid=>Aspect.Wind,Medium.Oil or Medium.Sand=>Aspect.Sun,
                _=>c.aspect==Aspect.Arcane?Aspect.Neutral:c.aspect};
            if(c.op==Op.Alter)return c.process switch{
                Process.Ignite or Process.Heat or Process.Flammable=>Aspect.Fire,
                Process.Shock or Process.Charge=>Aspect.Storm,Process.Cool=>Aspect.Frost,_=>c.aspect};
            return c.aspect;
        }
        internal static void Spray(AbilityParticles pool,Transform root,in AbilityCommand c){
            if(c.skipCue||pool.Count>212)return;
            var at=c.at;
            var axis=Vector3.up;
            var a=Ink(c);
            float speed=2.6f,life=.62f,size=.061f,spread=62,spin=82,gravity=-3;
            int count=16;
            string form,path=null;
            switch(c.op){
                case Op.Heal:case Op.Buff:
                    form="petal:curtain";spin=175;gravity=0;speed=1.68f;life=.86f;break;
                case Op.Guard:
                    form="scale:helix";spin=410;speed=3.6f;life=.72f;break;
                case Op.Dash:
                    form="streak:braid";axis=-c.direction;at.y+=.88f;life=.32f;speed=5;size=.052f;break;
                case Op.Reflect:form="scale:return";speed=2;gravity=0;break;
                case Op.Stop:case Op.Time:form="cross:orbit";gravity=0;spin=15;break;
                case Op.Force:case Op.Draw:case Op.Field:
                    form=c.op==Op.Draw||c.power<0?"quill:inward":c.spin!=0?"curl:vortex":"streak:ring";
                    gravity=0;spin=c.spin!=0?310:34;speed=Mathf.Min(c.radius/life,6);break;
                case Op.Flow:form="streak:braid";axis=c.direction;speed=3;gravity=0;break;
                case Op.Lift:form="quill:curtain";speed=4.3f;break;
                case Op.Sculpt:case Op.Build:
                    a=Aspect.Neutral;form=c.op==Op.Sculpt&&c.shape=="Air"?"chip:scatter":"chip:fountain";
                    gravity=-7;size=.089f;break;
                case Op.Matter:
                    form=c.medium switch{
                        Medium.Water=>"drop:fountain",Medium.Oil=>"scale:ring",Medium.Lava=>"cinder:scatter",
                        Medium.Sand=>"chip:scatter",Medium.Glass=>"prism:burst",Medium.Ice=>"quill:fan",
                        Medium.Gas=>"curl:helix",Medium.Smoke=>"scale:vortex",Medium.Steam=>"streak:curtain",
                        Medium.Acid=>"spark:fountain",Medium.Powder=>"flake:wave",Medium.Metal=>"needle:scatter",
                        Medium.Wood=>"leaf:fan",_=>"shard:cone"};
                    count=32;size=.079f;life=.81f;
                    if(c.medium==Medium.Oil){gravity=0;speed=1.6f;spin=36;spread=18;}
                    if(c.medium is Medium.Gas or Medium.Smoke or Medium.Steam){gravity=.35f;spin=230;speed=1.6f;}
                    if(c.pattern==Pattern.Rain){
                        form=c.medium switch{Medium.Water=>"streak:rain",Medium.Sand=>"chip:rain",
                            Medium.Ice or Medium.Glass=>"prism:rain",Medium.Lava=>"ember:rain",_=>"flake:rain"};
                        at.y+=2.72f;speed=3.45f;gravity=-1;spin=0;life=.87f;
                    }else if(c.pattern==Pattern.Stream){
                        axis=c.direction;path="cone";
                        spread=16;speed=6;gravity=-5;
                    }else if(c.pattern==Pattern.Sphere){path="orbit";spin=218;gravity=0;speed=c.radius*1.74f;}
                    break;
                case Op.Alter:
                    form=c.process switch{
                        Process.Halt=>"cross:orbit",Process.Heat or Process.Ignite=>"ember:flame",
                        Process.Cool=>"shard:fountain",Process.Charge or Process.Shock=>"split:burst",
                        Process.Absorb or Process.Pull=>"chip:inward",Process.Gravity=>"scale:curtain",
                        Process.Push=>"streak:burst",Process.Launch=>"quill:fountain",
                        Process.Invert=>"dart:return",Process.Convert=>"prism:helix",Process.Release=>"leaf:burst",
                        Process.Thicken=>"chip:inward",Process.Thin=>"flake:ring",Process.Reflect=>"scale:return",
                        Process.Accelerate=>"streak:braid",Process.Flammable=>"cinder:ring",Process.Fireproof=>"scale:curtain",
                        _=>"spark:wave"};
                    if(c.process==Process.Halt){gravity=0;spin=22;}
                    if(c.process==Process.Absorb){speed=3.8f;gravity=0;}
                    if(c.process==Process.Charge){size=.089f;speed=4.3f;}
                    break;
                default:return;
            }
            if(axis.sqrMagnitude<.01f)axis=Vector3.up;
            var v=c.look.Resolve(a);
            pool.Burst(root,new AbilityCommand{op=Op.Emit,shape=form,at=at,direction=axis.normalized,
                count=count,radius=size,duration=life,speed=speed,power=spread,spin=spin,
                size=Vector3.up*gravity,startColor=v.Light(a).linear,endColor=v.Dark(a).linear},path);
        }
        internal static bool Describe(in AbilityCommand c,out SpellCue q){
            q=default;
            if(c.skipCue)return false;
            var p=c.at;
            var axis=Vector3.up;
            float r=Mathf.Clamp(c.radius,.33f,3.6f),life=0;
            AreaSkin field=0;
            Bloom burst=0;
            var a=Ink(c);
            switch(c.op){
                case Op.Affect:case Op.Possess:
                    r=.87f;field=c.op==Op.Possess?AreaSkin.Coil:AreaSkin.Cage;life=.47f;break;
                case Op.Kick:
                    axis=c.direction;r=.76f;burst=Bloom.Rise;break;
                case Op.Delta:
                    if(c.shape!="hp"||c.power==0)return false;
                    r=.64f;burst=c.power<0?Bloom.Fracture:Bloom.Rise;break;
                case Op.Harm:case Op.Repair:
                    r=.69f;burst=c.op==Op.Harm?Bloom.Break:Bloom.Rise;break;
                case Op.Aura:axis=c.direction;r=c.radius;life=c.duration;break;
                case Op.Heal:case Op.Buff:
                    p.y+=.18f;r=.89f;burst=Bloom.Rise;break;
                case Op.Guard:
                    p.y+=.92f;r=1.11f;life=.72f;field=AreaSkin.Bastion;break;
                case Op.Dash:
                    axis=c.direction;p.y+=.89f;r=.82f;life=.28f;field=AreaSkin.Halo;break;
                case Op.Lift:burst=Bloom.Rise;break;
                case Op.Reflect:life=.54f;field=AreaSkin.Lens;break;
                case Op.Time:case Op.Stop:life=Mathf.Clamp(c.duration,.4f,2);field=AreaSkin.Dial;break;
                case Op.Draw:burst=Bloom.Fold;break;
                case Op.Force:burst=c.power<0?Bloom.Fold:Bloom.Ripple;break;
                case Op.Field:burst=c.spin!=0?Bloom.Gust:c.power<0?Bloom.Fold:Bloom.Corona;break;
                case Op.Flow:burst=Bloom.Ripple;break;
                case Op.Sculpt:burst=c.shape=="Air"?Bloom.Break:Bloom.Rise;a=Aspect.Neutral;break;
                case Op.Build:burst=Bloom.Break;a=Aspect.Neutral;break;
                case Op.Matter:
                    if(c.pattern==Pattern.Sphere){field=AreaSkin.Coil;life=.79f;}
                    else if(c.pattern==Pattern.Stream){field=AreaSkin.Tide;axis=c.direction;life=.56f;}
                    else if(c.pattern==Pattern.Rain){p.y+=2.7f;field=AreaSkin.Halo;life=1;}
                    else switch(c.medium){
                        case Medium.Oil:field=AreaSkin.Tide;life=.84f;break;
                        case Medium.Gas:case Medium.Smoke:case Medium.Steam:burst=Bloom.Rise;break;
                        case Medium.Glass:case Medium.Ice:burst=Bloom.Splinter;break;
                        case Medium.Lava:burst=Bloom.Flare;break;
                        case Medium.Acid:burst=Bloom.Corona;break;
                        case Medium.Water:case Medium.Powder:burst=Bloom.Ripple;break;
                        default:burst=Bloom.Break;break;
                    }
                    break;
                case Op.Alter:
                    switch(c.process){
                        case Process.Halt:field=AreaSkin.Dial;life=.73f;break;
                        case Process.Accelerate:field=AreaSkin.Coil;life=.43f;break;
                        case Process.Invert:case Process.Reflect:field=AreaSkin.Lens;life=.54f;break;
                        case Process.Release:case Process.Thin:burst=Bloom.Ripple;break;
                        case Process.Thicken:burst=Bloom.Fold;break;
                        case Process.Convert:field=AreaSkin.Bloom;life=.64f;break;
                        case Process.Fireproof:field=AreaSkin.Bastion;life=.71f;break;
                        case Process.Flammable:burst=Bloom.Corona;break;
                        case Process.Pull:case Process.Absorb:burst=Bloom.Fold;break;
                        case Process.Shock:case Process.Charge:burst=Bloom.Fracture;break;
                        case Process.Cool:burst=Bloom.Splinter;break;
                        case Process.Heat:case Process.Ignite:burst=Bloom.Flare;break;
                        case Process.Gravity:case Process.Launch:burst=Bloom.Rise;break;
                        default:burst=Bloom.Gust;break;
                    }
                    break;
                default:return false;
            }
            var v=c.look;
            if(v.area==0)v.area=field;
            if(v.bloom==0)v.bloom=burst;
            if(axis.sqrMagnitude<.01f)axis=Vector3.up;
            q=new SpellCue{point=p,axis=axis.normalized,radius=r,span=life,aspect=a,look=v};
            return true;
        }
    }
}
