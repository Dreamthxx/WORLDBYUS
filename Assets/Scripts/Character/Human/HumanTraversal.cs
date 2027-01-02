using UnityEngine;
using static UnityEngine.Mathf;
using static UnityEngine.Vector3;

namespace Boxsand
{
    public sealed partial class HumanMotor
    {
        internal Environment.RangeGate Gate;
        internal bool Swimming {get;private set;}
        internal bool OnWaterbed {get;private set;}
        internal bool Diving {get;private set;}
        [SerializeField,Min(0)] float drowningDamagePerSecond=9;
        internal bool Climbing {get;private set;}
        internal bool Busy=>GroundAction||Climbing||Swimming||reaction!=default;
        internal float Immersion {get;private set;}
        float swimTime,splashAt,grabLeft,probeAt,climbTime,ledgeHeight,ledgeDepth;
        Vector3 ledgeBase,ledgeTop,ledgeForward;
        const float MantleTime=1.05f;
        const int Solid=1;

        internal MotionFrame LiveFrame(float phase,float turn)
        {
            var f=new MotionFrame{phase=phase,yaw=turn,age=FlightAge,time=swimTime};
            if(Climbing){
                f.ledgeHeight=ledgeHeight;
                f.ledgeDepth=ledgeDepth;
                f.climbOffset=transform.InverseTransformDirection(transform.position-ledgeBase);
            }else if(reaction!=default){
                f.hit=transform.InverseTransformDirection(launchDirection);
                f.time=reactionTime;
            }
            return f;
        }
        void ResetEnvironment()
        {
            ClearCastPose();
            OnWaterbed=Diving=Swimming=Climbing=shockHeld=false;
            reaction=default;
            Immersion=swimTime=splashAt=grabLeft=probeAt=climbTime=reactionTime=0;
        }

        void Water(float dt,bool descend,bool ascend)
        {
            Immersion=Gate&&Gate.isActiveAndEnabled?Gate.WaterDepth(transform.position):0;
            bool deep=Immersion>=1.27f||(Swimming||OnWaterbed)&&Immersion>.56f&&(!Grounded||Immersion>1.15f);
            // Touching down during a dive plants the feet. Space releases the stance.
            OnWaterbed=deep&&Grounded&&!ascend&&(OnWaterbed||descend)&&!Vitals.Defeated;
            // A splash on entry must not interrupt recovery. Once diving, keep charging
            // through the ascent until the head clears the surface.
            bool submerged=Immersion>(OnWaterbed?1.6f:1.18f);
            Diving=deep&&!Vitals.Defeated&&(OnWaterbed?submerged:descend||Diving&&submerged);
            if(Diving)Vitals.Dive(dt,drowningDamagePerSecond);
            if(!deep||OnWaterbed||Vitals.Defeated||Piloting||reaction!=default||Climbing){
                Swimming=false;swimTime=0;return;
            }
            if(!Swimming){
                ClearAction();
                dashLeft=hold=glide=grabLeft=0;
                lastJumpPressed=lastGrounded=float.NegativeInfinity;
                vertical=Clamp(vertical,-2,2);
            }
            Swimming=true;
            swimTime+=dt;
        }
        void WaterContact(bool entering)
        {
            if(!Gate||Immersion<=.035f||Immersion>1.75f||Time.time<splashAt||
                (!entering&&Speed<.45f))return;
            splashAt=Time.time+(Swimming?.52f:.31f);
            Gate.WaterStep(transform.position+up*(Immersion+.02f));
        }

        Vector3 FloorNormal()
        {
            var origin=transform.position+up*(controller.radius+.48f);
            return Physics.SphereCast(origin,controller.radius-.015f,down,out var hit,.66f,Solid,QueryTriggerInteraction.Ignore)
                &&hit.normal.y>.32f?hit.normal:up;
        }

        // Project a grounded step onto the hillside. Check for support ahead before
        // following a drop, so walking over a cliff still turns into a real fall.
        void FollowSlope(ref Vector3 delta,Vector3 normal)
        {
            var planar=ProjectOnPlane(delta,up);
            if(planar.sqrMagnitude<.000001f)return;
            float grade=Dot(planar,normal);
            if(grade<0&&normal.y<Cos(controller.slopeLimit*Deg2Rad)){
                var across=ProjectOnPlane(normal,up).normalized;
                delta-=across*Dot(planar,across);
                return;
            }
            if(grade<-.001f)return;
            float reach=Min(1.35f,planar.magnitude*2.1f+.08f);
            var origin=transform.position+planar+up*(controller.radius+.42f);
            if(!Physics.SphereCast(origin,controller.radius,down,out var floor,.42f+reach,Solid,QueryTriggerInteraction.Ignore)
                ||floor.normal.y<.32f)return;
            float gap=floor.distance-.42f;
            if(gap>.001f)delta.y=Min(delta.y,-gap-controller.skinWidth);
        }

        bool LedgeClear(Vector3 foot)
        {
            // Ignore the player layer when rechecking clearance during the pull-up.
            var half=up*(standingHeight*.5f-controller.radius);
            return !Physics.CheckCapsule(foot+standingCenter-half,foot+standingCenter+half,
                controller.radius,Solid,QueryTriggerInteraction.Ignore);
        }
        bool TryLedge(Vector3 dir)
        {
            if(grabLeft<=0||Time.time<probeAt||dir.sqrMagnitude<.16f||Crouch>.02f||Busy||
                Grounded||DashActive||Shocked||Piloting||Vitals.Defeated)return false;
            probeAt=Time.time+.06f;
            dir.Normalize();
            var feet=transform.position;
            if(!Physics.Raycast(feet+up*.67f,dir,out var wall,.78f,Solid,QueryTriggerInteraction.Ignore)||
                wall.collider is CharacterController||Abs(wall.normal.y)>.45f||Dot(dir,-wall.normal)<.76f)return false;
            var forward=ProjectOnPlane(-wall.normal,up).normalized;
            float depth=Dot(wall.point-feet,forward);
            var probe=feet+forward*(depth+controller.radius+.12f);
            if(!Physics.Raycast(probe+up*1.91f,down,out var top,.88f,Solid,QueryTriggerInteraction.Ignore)||
                top.normal.y<.75f||top.collider is CharacterController)return false;
            float height=top.point.y-feet.y;
            var dest=top.point+up*.06f;
            float r=controller.radius-.025f;
            var crown=feet+up*(standingHeight-controller.radius);
            if(Physics.SphereCast(crown,r,up,out _,height+.12f,Solid,QueryTriggerInteraction.Ignore)||
                !LedgeClear(dest))return false;
            Climbing=true;
            ledgeForward=forward;ledgeBase=feet;ledgeHeight=height;ledgeDepth=depth;ledgeTop=dest;
            transform.rotation=Quaternion.LookRotation(forward);
            velocity=shove=zero;
            climbTime=vertical=grabLeft=hold=glide=0;
            Sprinting=Flying=false;
            lastJumpPressed=float.NegativeInfinity;
            return true;
        }
        bool Mantle(float dt,bool cancel)
        {
            if(!Climbing)return false;
            // Destruction or a new obstruction invalidates the grip immediately.
            if(cancel||!Physics.Raycast(ledgeTop+up*.08f,down,out var support,.27f,Solid,QueryTriggerInteraction.Ignore)||
                support.collider is CharacterController||support.normal.y<.7f||!LedgeClear(ledgeTop)){
                Climbing=false;return false;
            }
            climbTime+=dt;
            float p=Clamp01(climbTime/MantleTime);
            // Clear the lip vertically before transferring the hips over the rim.
            float rise=MotionPath.ClimbHeight(Clamp01(p*1.36f));
            float advance=MotionPath.Ease(.61f,.97f,p);
            var target=ledgeBase+up*((ledgeHeight+.09f)*rise)+
                ledgeForward*((ledgeDepth+controller.radius+.12f)*advance);
            target.y-=.17f*MotionPath.Ease(.94f,1,p);
            var flags=controller.Move(target-transform.position);
            Moved();
            Speed=0;Landing=0;
            Vitals.Run(false,dt,false);
            if((flags&CollisionFlags.Above)!=0||p>=1){
                Climbing=false;vertical=-2;
            }
            return true;
        }

        MotionId reaction;
        float reactionTime,reactionLength;
        Vector3 launchDirection;
        bool shockHeld;
        void React(MotionId id,float duration)
        {
            if(Vitals.Defeated||Linked||Piloting)return;
            ClearAction();
            reaction=id;reactionLength=duration;reactionTime=0;
            Climbing=Swimming=Flying=Sprinting=false;
            dashLeft=grabLeft=hold=glide=0;
            velocity=zero;
            lastJumpPressed=float.NegativeInfinity;
        }
        internal void Blast(Vector3 source,float radius)
        {
            if(radius<2.4f||reaction!=default||Evading||Piloting||Linked||WaitingForGround||Suspended||Vitals.Defeated)return;
            var center=transform.position+up*.86f;
            var offset=center-source;
            if(offset.sqrMagnitude>radius*radius*.64f||
                Physics.Linecast(center,source,Solid,QueryTriggerInteraction.Ignore))return;
            float power=Clamp((radius-offset.magnitude*.72f)*Factor("impact"),0,6);
            if(power<1.8f)return;
            launchDirection=ProjectOnPlane(offset,up).normalized;
            if(launchDirection==zero)launchDirection=-transform.forward;
            React(MotionId.Launch,.85f);
            vertical=Min(9,4+power);
            shove=launchDirection*Min(14,5+2*power);
        }
        void UpdateReaction(float dt)
        {
            if(Vitals.Defeated||Piloting){
                if(Vitals.Defeated)fallOffset=Mathf.Max(fallOffset,KnockdownAge);
                reaction=default;
                return;
            }
            if(Shocked&&!shockHeld&&reaction==default&&!Swimming)React(MotionId.Stun,.68f);
            shockHeld=Shocked;
            if(reaction==default)return;
            reactionTime+=dt;
            if(reaction==MotionId.Launch){
                if(Grounded&&vertical<=0&&reactionTime>.06f)React(MotionId.Death,.97f);
                else if(reactionTime>2.5f)reaction=default;
            }else if(reactionTime>=reactionLength){
                if(reaction==MotionId.Death)React(MotionId.StandUp,.78f);
                else reaction=default;
            }
        }
    }
}
