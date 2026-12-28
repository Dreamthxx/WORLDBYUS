#if UNITY_EDITOR
using System;
using System.Collections;
using System.Linq;
using Boxsand;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

public sealed partial class MotionProbe
{
    IEnumerator review;
    void Press(Key key)=>InputSystem.QueueStateEvent(keyboard,new KeyboardState(key));
    void ReleaseKey()=>InputSystem.QueueStateEvent(keyboard,new KeyboardState());

    // Drive real input and collisions in batch tests without mounting a developer HUD.
    GoblinRig mounted;
    void Mount(GoblinRole? role)
    {
        motor.ClearPreview();
        if(mounted!=null){
            mounted.root.gameObject.SetActive(false);
            Destroy(mounted.root.gameObject);
            mounted.Dispose();
            mounted=null;
        }
        motor.ReviewModel(role.HasValue);
        if(!role.HasValue)return;
        var host=GoblinRig.Spawn(role.Value,motor.transform);
        host.gameObject.layer=motor.gameObject.layer;
        host.localScale=Vector3.one*GoblinRig.Size(role.Value);
        mounted=new GoblinRig(host,role.Value,pooled:true);
        mounted.ResetPose();
    }

    void SampleMounted()
    {
        if(mounted==null||Time.deltaTime<=0)return;
        mounted.Pose(motor.CollapseAge>0?GoblinMove.Dead:GoblinMove.Idle,motor.CollapseAge,Vector3.zero,
            0,Time.deltaTime,tracking:true,grounded:motor.Grounded,verticalSpeed:motor.Travel.y,recoil:motor.HitLean);
    }

    IEnumerator ReviewSequence()
    {
        var controls=FindFirstObjectByType<LabControls>();
        var robe=motor.GetComponentInChildren<ToonEntity>();
        var body=motor.GetComponent<CharacterController>();
        float height=body.height;
        float health=motor.Vitals.Health;
        var bones=motor.GetComponentsInChildren<Transform>();
        var playerFeet=new[]{bones.First(b=>b.name=="Ankle L"),bones.First(b=>b.name=="Ankle R")};
        var playerHips=bones.First(b=>b.name=="Hips");
        motor.Relocate(new Vector3(0,.05f,-5.47f));
        orbit.ResetView(0,0);
        for(int i=0;i<10;i++)yield return null;
        Press(Key.F3);yield return null;ReleaseKey();yield return null;
        if(!controls.Readouts)throw new Exception("F3 failed");
        Press(Key.Enter);yield return null;ReleaseKey();yield return null;
        if(motor.Suspended||Time.timeScale==0)throw new Exception("Unexpected review menu");
        var roles=(GoblinRole[])Enum.GetValues(typeof(GoblinRole));
        for(int model=0;model<=roles.Length;model++){
            Mount(model==0?null:roles[model-1]);
            var rig=mounted;
            string label=model==0?"Player":roles[model-1].ToString();
            if((rig!=null)!=(model!=0)||motor.Suspended||!body.enabled||
                body.height!=height||motor.Vitals.Health!=health||robe.pieces.Any(p=>p.source.forceRenderingOff!=(model!=0)))
                throw new Exception("Review state "+label);
            if(rig!=null&&(rig.root.GetComponentInChildren<Collider>()||rig.root.GetComponent<GoblinAgent>()||
                rig.root.localScale.x!=GoblinRig.Size(roles[model-1])))throw new Exception("Review identity "+label);
            for(int i=0;i<12;i++)yield return null;
            var feet=rig?.feet??playerFeet;
            var hips=rig?.hips??playerHips;
            float size=rig?.root.localScale.x??1;
            float Y(Transform bone)=>(bone.position.y-motor.transform.position.y)/size;
            float rest=Y(hips),floor=Y(feet[0]);
            float left=0,right=0,spread=10,offset=0;
            Vector3 origin=motor.transform.position;
            for(int i=0;i<40;i++){
                float angle=6*(i<20?i+1:39-i);
                motor.Face(Quaternion.Euler(0,angle,0)*Vector3.forward,.07f);
                yield return null;
                left=Mathf.Max(left,Y(feet[0])-floor);right=Mathf.Max(right,Y(feet[1])-floor);
                var separation=motor.transform.InverseTransformDirection(feet[1].position-feet[0].position);
                spread=Mathf.Min(spread,separation.x/size);
                offset=Mathf.Max(offset,Mathf.Abs(Y(hips)-rest));
                if(model<=1)Shot("Ground"+label,i,origin,model==0?1.92f:1.35f);
            }
            string turn=$"M2002 {label} lift={left:F3}/{right:F3} width={spread:F3} pelvis={offset:F3}";
            if(!(left>.025f&&right>.025f&&spread>.12f&&offset<.055f&&Vector3.Distance(origin,motor.transform.position)<.03f))
                throw new Exception(turn);
            Debug.Log("MOTION_CHECK "+turn);
            for(int i=0;i<7;i++)yield return null;
            float tuck=0,extend=10,bend=0;
            bool jumped=false,landed=false;
            Press(Key.Space);
            for(int i=0;i<40;i++){
                yield return null;
                if(i==0)ReleaseKey();
                float raised=Y(feet[0])-floor;
                if(!motor.Grounded){
                    jumped=true;
                    if(motor.Travel.y>=0)tuck=Mathf.Max(tuck,raised);
                    if(motor.Travel.y< -5)extend=Mathf.Min(extend,raised);
                }else if(jumped){
                    landed=true;
                    bend=Mathf.Max(bend,rest-Y(hips));
                }
                if(model<=1)Shot("Ground"+label,40+i,origin,model==0?2.96f:2.50f);
            }
            string flight=$"M3002 M3003 M3004 {label} tuck={tuck:F3} descent={extend:F3} landing={bend:F3}";
            if(!(landed&&tuck>.10f&&extend>=0&&extend<tuck-.055f&&bend>.04f&&Mathf.Abs(Y(hips)-rest)<.02f))
                throw new Exception(flight);
            Debug.Log("MOTION_CHECK "+flight);
            // Lose support without pressing jump. A fresh drop must still absorb the landing.
            motor.Relocate(origin+Vector3.up*1.8f);
            float falling=0,compression=0;
            for(int i=0;i<25;i++){
                yield return null;
                if(!motor.Grounded)falling=Mathf.Max(falling,Y(feet[0])-floor);
                else compression=Mathf.Max(compression,rest-Y(hips));
            }
            if(!motor.Grounded||falling<.02f||compression<.05f||Mathf.Abs(Y(hips)-rest)>.02f)
                throw new Exception($"Drop {label} extension={falling} landing={compression}");
            var chest=rig?.chest??bones.First(b=>b.name=="Spine");
            var head=rig?.head??bones.First(b=>b.name=="Hood");
            int tick=0;
            foreach(var dir in new[]{Vector3.left,Vector3.right,Vector3.back,Vector3.forward}){
                Vector3 neutral=chest.up;
                float response=0;
                motor.PreviewHit(dir*.85f);
                for(int i=0;i<14;i++){
                    yield return null;
                    if(i==0)ReleaseKey();
                    response=Mathf.Max(response,Vector3.Dot(chest.up-neutral,dir));
                    if(model<=1)Shot("Reaction"+label,tick++,origin,model==0?1.92f:1.5f);
                }
                if(response<.16f||Vector3.Distance(neutral,chest.up)>.09f||motor.HitLean!=Vector3.zero)
                    throw new Exception($"M7001 {label} direction={dir} response={response}");
            }
            Debug.Log("MOTION_CHECK M7001 "+label+" four directions and recovery");
            motor.PreviewDeath();
            Vector3 settled=default;
            Quaternion restHead=default;
            for(int i=0;i<48;i++){
                yield return null;
                if(i==0)ReleaseKey();
                if(i==36){settled=hips.position;restHead=head.rotation;}
                if(model<=1)Shot("Reaction"+label,tick++,origin,model==0?2.14f:1.75f);
            }
            if(rest-Y(hips)<.16f||Mathf.Abs(chest.up.y)>.25f||Vector3.Distance(hips.position,settled)>.001f||
                Quaternion.Angle(head.rotation,restHead)>.1f||controls.DeathOpen||motor.Vitals.Health!=health||motor.FallAge!=0)
                throw new Exception($"M7003 {label} drop={rest-Y(hips)} up={chest.up.y} head drift={Quaternion.Angle(head.rotation,restHead)}");
            motor.PreviewDeath();yield return null;ReleaseKey();
            for(int i=0;i<6;i++)yield return null;
            if(Mathf.Abs(rest-Y(hips))>.022f||chest.up.y<.7f)throw new Exception("M7003 recovery "+label);
            Debug.Log("MOTION_CHECK M7003 "+label+" collapse, rest and recovery");
        }
        var selected=mounted;
        controls.HitPause=false;
        motor.ReceiveHit(3,Vector3.right*3,body.bounds.center,Vector3.right,DamageCause.GoblinSwing);
        for(int i=0;i<3;i++)yield return null;
        if(motor.Vitals.Health!=health-3||selected.chest.up.x<.12f)throw new Exception("Live review hit");
        motor.ReceiveHit(health,Vector3.back*2,body.bounds.center,Vector3.back,DamageCause.GoblinSwing);
        for(int i=0;i<65&&!controls.DeathOpen;i++)yield return null;
        if(!controls.DeathOpen||mounted!=selected||Mathf.Abs(selected.chest.up.y)>.2f)
            throw new Exception("Lost review model during real defeat");
        Press(Key.R);yield return null;ReleaseKey();
        for(int i=0;i<7;i++)yield return null;
        if(controls.DeathOpen||motor.Vitals.Health!=health||mounted!=selected||selected.chest.up.y<.7f)
            throw new Exception("Real retry did not restore review pose");
        Debug.Log("MOTION_CHECK live hit, defeat and retry passed");
        Mount(null);
        Press(Key.F3);yield return null;ReleaseKey();yield return null;
        if(controls.Readouts||mounted!=null||robe.pieces.Any(p=>p.source.forceRenderingOff))
            throw new Exception("F3 did not restore the original model");
        Debug.Log("MOTION_CHECK review restored");
    }
}
#endif
