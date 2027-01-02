using System;
using UnityEngine;

namespace Boxsand.Magic
{
    public sealed partial class SpellWorld
    {
        LuaCast beamOwner;
        Inscription beamNode;
        float beamStarted;
        int beamHits;
        internal bool Channeling=>beamOwner!=null;
        internal bool HoldingBeam=>Held&&(Application.isBatchMode||Application.isFocused);

        void StartBeam(LuaCast owner,in AbilityCommand c)
        {
            if(Channeling||PrimaryCaptured||wizard.Linked||wizard.Piloting)
                throw new InvalidOperationException("다른 조작과 빔을 함께 유지할 수 없습니다");
            beamOwner=owner;
            beamStarted=Time.time;
            beamHits=0;
            beamNode=c.Spec(Rune.Beam);
            if(!owner.metrics.Ran(Op.CastMotion)&&BodyProfile.Human.TryMotion("Channel",out int index))
                wizard.BeginCastPose(owner,BodyProfile.Human.Clip(index),1);
        }

        internal void CancelBeam()
        {
            if(beamOwner==null)return;
            beamOwner.Close();
        }

        void StopBeam()
        {
            beamOwner=null;beamNode=null;
            if(effects)effects.StopBeam();
        }

        // Check release and cancellation before advancing the ability clock.
        void CheckBeam()
        {
            var owner=beamOwner;
            if(owner==null)return;
            if(Time.deltaTime<=0||!HoldingBeam||owner.Done||Time.time-beamStarted>=owner.beamLimit||
               owner.recipe!=book.Current||wizard.Suspended||wizard.WaitingForGround||wizard.Busy||wizard.Piloting||
               wizard.Linked||wizard.Shocked||wizard.DashActive||wizard.Vitals.Defeated||PrimaryCaptured||!controller.isActiveAndEnabled)
                CancelBeam();
        }

        // CastingPose has finished both the model and the first-person sleeves. One sweep supplies the visible
        // endpoint and the first blocking surface. Never replay missed hits after a stall.
        internal void TrackBeam()
        {
            var owner=beamOwner;
            if(owner==null)return;
            float age=Time.time-beamStarted;
            var from=controller.Muzzle;
            var dir=(controller.AbilityAim-from).normalized;
            if(dir.sqrMagnitude<.5f){CancelBeam();return;}
            if(!controller.Observing)wizard.Face(dir,.1f);
            float radius=beamNode.radius;
            bool hit=Physics.SphereCast(from,radius*.5f,dir,out var surface,60,SpellMask,QueryTriggerInteraction.Ignore);
            var end=from+dir*(hit?surface.distance:60);
            effects.TrackBeam(from,end,beamNode.aspect,radius,beamNode.look,age);
            if(age+.0001f<beamHits*LuaCast.BeamPeriod)return;
            beamHits=1+Mathf.FloorToInt((age+.0001f)/LuaCast.BeamPeriod);
            if(hit){
                var point=surface.point;
                if(motes.Count<160)motes.Impact(transform,point,surface.normal,beamNode.aspect,beamNode.look);
                if(surface.collider.TryGetComponent<Construct>(out var placed))placed.Damage(14);
                Contact?.Invoke(point,dir,beamNode);
                var target=surface.collider.GetComponentInParent<TrainingTarget>();
                if(target)Strike(target,true,beamNode.aspect,point,dir,beamHits>1,beamNode.look);
            }
            // Observers may echo one damage interval, never acquire the player's input.
            if(casts.Count>1)Publish(owner.recipe,owner.eventId,owner.eventSlot,from,dir,owner.charge,owner,
                new AbilityCommand{op=Op.Beam,look=beamNode.look,at=from,direction=dir,radius=radius,aspect=beamNode.aspect});
        }
    }
}
