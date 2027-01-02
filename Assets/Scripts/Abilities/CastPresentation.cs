using UnityEngine;

namespace Boxsand.Magic
{
    // Select visuals once from the validated trial. No new Lua commands, cooldowns or hit delays.
    internal readonly struct CastPresentation
    {
        internal readonly int index;
        internal readonly float speed;
        internal readonly bool OnPull;
        internal static bool PullContact(in AbilityCommand c)=>c.id<0&&(c.op is Op.Velocity or Op.Kick)&&c.direction.sqrMagnitude>.001f;
        internal MotionClip Clip=>BodyProfile.Human.Clip(index);
        internal float Duration=>Clip.frames/(30f*speed);
        CastPresentation(string key,float rate,bool onPull=false){
            OnPull=onPull;
            if(!BodyProfile.Human.TryMotion(key,out index)||index<0)
                throw new System.ArgumentException("Unknown caster motion "+key);
            speed=rate;
        }
        internal static CastPresentation ForRunes(SpellRecipe s){
            foreach(var n in s.nodes){
                if(n.parent!=s.Root.id)continue;
                switch(n.rune){
                    case Rune.Bolt:return default; // Retain the wrist-timed throw and muzzle.
                    case Rune.Build:case Rune.Matter:case Rune.Flood:return new("GroundCast",1.65f);
                    case Rune.Warp:case Rune.Field:case Rune.Blast:return new("Burst",1.9f);
                    case Rune.Beam:return new("Fire",1.6f);
                }
            }
            return default;
        }
        internal static bool Consumable(SpellRecipe s,out bool drink){
            var text=(s.title+" "+s.description).ToLowerInvariant();
            drink=text.Contains("마시")||text.Contains("마셔")||text.Contains("마십")||text.Contains("drink");
            if(text.Contains("던지")||text.Contains("던져")||text.Contains("던진")||text.Contains("던질")||
               text.Contains("투척")||text.Contains("throw")||text.Contains("마시지"))return false;
            drink|=text.Contains("물약")||text.Contains("포션")||text.Contains("potion");
            return drink||text.Contains("먹는")||text.Contains("먹어")||text.Contains("먹고")||text.Contains("먹습")||text.Contains("섭취");
        }
        internal static CastPresentation FromTrial(SpellRecipe spell,AbilityTrial trial){
            var r=trial.result;
            if(spell.mode=="passive"||r.Ran(Op.CastMotion)||r.Ran(Op.ChannelBeam)||
               r.linked||r.Ran(Op.Possess)||r.Ran(Op.Capture))return default;
            if(Consumable(spell,out bool drink)&&!r.throwsOnCast){
                float at=0;
                foreach(var mark in trial.preview)
                    if(mark.op is Op.Heal or Op.Buff or Op.Guard or Op.State||
                       mark.op==Op.Delta&&mark.id==0&&mark.cmd.power>0){at=mark.time;break;}
                // M1007 raises both hands to the lips by 45% of the clip.
                float rate=at>0?Mathf.Clamp((drink?1.17f:.65f)/at,1,3):1.85f;
                return new(drink?"Drink":"Eat",rate);
            }
            if(r.pullDistance>.1f&&r.Ran(Op.Bolt)&&trial.preview.Exists(m=>PullContact(m.cmd)))
                return new("Pull",1.8f,true);
            if(r.throwsOnCast)return default;
            if(r.Ran(Op.Guard)||r.Ran(Op.Reflect))return new("Block",1.6f);
            if(r.Ran(Op.Dash))return new("Rush",2.2f);
            if(r.Ran(Op.Draw))return new("Pull",1.8f);
            if(r.Ran(Op.Force))return new("Push",1.8f);
            if(r.Ran(Op.Spawn)||r.Ran(Op.Build)||r.Ran(Op.Matter)||r.Ran(Op.Flow))return new("GroundCast",1.65f);
            if(r.Ran(Op.Warp)||r.Ran(Op.Blast)||r.Ran(Op.Field)||r.Ran(Op.Heal))return new("Burst",1.85f);
            return new("Fire",1.5f);
        }

        // Move only the visual pivot. The Lua figure's anchor, queries and lifetime stay intact.
        internal static void Hold(AbilityRigs.Rig rig,IRigJoints joints,MotionId action,float phase,Vector3 forward){
            var part=rig.pivots[0];
            var bounds=rig.data.plan.bounds;
            var right=joints.At(RigSocket.RightHand).position;
            bool sip=action==MotionId.Drink;
            float both=Mathf.SmoothStep(0,.5f,Mathf.InverseLerp(.08f,.32f,phase));
            var center=sip?Vector3.Lerp(right,joints.At(RigSocket.LeftHand).position,both):right;
            float size=Mathf.Max(.01f,Mathf.Max(bounds.size.x,bounds.size.y,bounds.size.z));
            float tilt=sip?Mathf.SmoothStep(0,1,Mathf.InverseLerp(.26f,.48f,phase))*
                Mathf.SmoothStep(1,0,Mathf.InverseLerp(.66f,.88f,phase)):0;
            float fade=Mathf.Clamp01(Mathf.Min(rig.age,rig.duration-rig.age)*15);
            part.localScale=Vector3.one*(Mathf.Min(1,.24f/size)*fade);
            part.rotation=Quaternion.LookRotation(forward)*Quaternion.Euler(-103*tilt,0,0);
            part.position=center-part.TransformVector(bounds.center);
        }
    }
}
