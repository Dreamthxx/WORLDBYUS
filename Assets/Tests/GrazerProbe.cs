#if UNITY_EDITOR
using System.Collections;
using Boxsand;
using Boxsand.Environment;
using Boxsand.Magic;
using UnityEngine;
using static UnityEngine.Vector3;

public sealed partial class MatterProbe
{
    sealed class GrazerInput : IEntityController
    {
        internal Vector3 velocity,face;
        public EntityInput Read()=>new EntityInput{velocity=velocity,forward=face};
    }

    IEnumerator GrazerTrial()
    {
        portal=FindFirstObjectByType<RangeGate>();
        walker=FindFirstObjectByType<HumanMotor>();
        spells=FindFirstObjectByType<SpellWorld>();
        FindFirstObjectByType<LabControls>().HitPause=false;
        walker.Relocate(new Vector3(0,.05f,-6));
        yield return null;
        foreach(bool rabbit in new[]{false,true}){
            string id=rabbit?"rabbit":"deer";
            int count=walker.Neighbors.Count;
            portal.SummonGrazers(new Ray(new Vector3(0,4,1),down),rabbit,true);
            var roster=portal.Grazers;
            Check(roster.Alive==2&&portal.Practicing&&walker.Neighbors.Count==count+2,id+" practice registration");
            if(roster.Alive!=2)yield break;
            var a=roster.Active[0];
            var b=roster.Active[1];
            var model=Member<HerbivoreView>(a,"view");
            var root=model.root;
            var skin=root.GetComponentsInChildren<SkinnedMeshRenderer>();
            Check(skin.Length==1&&skin[0].bones.Length==23&&a.Profile==BodyProfile.Find(id)&&
                a.Profile.clips.Count==10&&a.Profile.commonCount==10,id+" prefab, rig and motion count");
            var group=a.PackIdentity;
            walker.InputDriver.Transfer(a);
            Check(walker.Pilot==a&&a.Directed&&a.PackIdentity==group,id+" transfer");
            walker.InputDriver.Transfer(null);
            Check(!a.Directed&&a.PackIdentity==group&&a.Health==a.MaxHealth,id+" return control");
            var control=new GrazerInput();
            a.Control(control);b.Control(new Stationary());
            for(int t=0;t<12;t++)yield return null;
            Check(a.Grounded&&Member<MotionClip>(a,"clip").action==MotionId.Idle,id+" grounded idle");
            control.face=right;
            for(int t=0;t<8;t++)yield return null;
            Check(Dot(a.transform.forward,right)>.98f,id+" live pivot");
            control.velocity=right*(rabbit?.7f:1.4f);
            var start=a.transform.position;
            for(int t=0;t<10;t++)yield return null;
            Check(Distance(start,a.transform.position)>.1f&&Member<MotionClip>(a,"clip").action==MotionId.Walk,id+" directed walk");
            a.ReceiveBlow(1,left,true);
            yield return null;
            Check(a.Health==a.MaxHealth-1&&Member<MotionClip>(a,"clip").action==MotionId.Hit&&
                Member<Vector3>(a,"hit").magnitude>1.1f,id+" heavy impact interrupts locomotion");
            for(int t=0;t<24;t++)yield return null;
            Check(Member<MotionClip>(a,"clip").action==MotionId.Walk,id+" return after hit");
            control.velocity=zero;
            control.face=forward;
            var hill=GameObject.CreatePrimitive(PrimitiveType.Cube);
            var center=new Vector3(0,4,0);
            hill.transform.rotation=Quaternion.Euler(-14,0,0);
            var normal=hill.transform.up;
            hill.transform.position=center-normal*.25f;
            hill.transform.localScale=new Vector3(12,.5f,12);
            a.Shift(center+up*1.8f-a.transform.position);
            Physics.SyncTransforms();
            float minHeight=10;
            int air=0;
            bool falling=false;
            float Hip()=>model.At(RigSocket.Hips).localPosition.y;
            void Capture(string phase){
                var aim=a.transform.position+up*(rabbit?.25f:1.08f);
                Shot("Grazer-"+id+phase,aim+new Vector3(2.7f,.62f,1.2f)*(rabbit?.4f:1.32f),aim,40);
            }
            for(int t=0;t<48;t++){
                yield return null;
                if(!a.Grounded){
                    air++;
                    if(a.Travel.y< -4)falling=true;
                }else{
                    if(minHeight==10)Capture("Landing");
                    minHeight=Mathf.Min(minHeight,Hip());
                }
            }
            Check(air>5&&falling&&a.Grounded&&Hip()-minHeight>(rabbit?.018f:.08f),id+" 1.8m fall, landing compression and recovery "+(Hip()-minHeight));
            float worst=0;
            foreach(var socket in new[]{RigSocket.LeftFoot,RigSocket.RightFoot,RigSocket.LeftHand,RigSocket.RightHand}){
                float height=Dot(model.At(socket).position-center,normal);
                worst=Mathf.Max(worst,Mathf.Abs(height-(rabbit?.021f:.05f)));
            }
            Check(Angle(root.up,normal)<2&&worst<.035f,id+" 14 degree resting ground contact error "+worst);
            Capture("Rest");
            a.Control(null);
            b.Control(null);
            if(a.Member.herd.watching)a.TogglePatrol();
            b.Shift(a.transform.position+right*10.1f-b.transform.position);
            a.Hear(a.transform.position,5);
            Check(a.Fleeing&&!b.Fleeing,id+" no alarm beyond 10m");
            b.Shift(a.transform.position+right*10-b.transform.position);
            a.Hear(a.transform.position,5);
            Check(b.Fleeing,id+" alarm includes 10m");
            for(int t=0;t<5;t++)yield return null;
            Check(a.Fleeing&&a.Travel.sqrMagnitude>.01f,id+" escape on slope");
            Capture("Escape");
            a.ReceiveBlow(200,right,false);
            for(int t=0;t<32;t++)yield return null;
            Check(a.Vitals.Defeated&&Member<MotionClip>(a,"clip").action==MotionId.Death&&walker.Neighbors.Count==count+1,id+" death while fleeing");
            for(int t=0;t<29;t++)yield return null;
            float restY=a.transform.position.y;
            for(int t=0;t<22;t++)yield return null;
            Check(a&&restY-a.transform.position.y>.21f&&!a.body.enabled,id+" settles and sinks before removal");
            hill.SetActive(false);Object.Destroy(hill);
            spells.Clear();
            yield return null;
            Check(roster.Alive==2&&roster.Active[0].Health==roster.Active[0].MaxHealth&&walker.Neighbors.Count==count+2,id+" practice reset");
            a=roster.Active[0];b=roster.Active[1];
            b.Control(new Stationary());
            a.transform.rotation=Quaternion.Euler(0,144,0);
            walker.Relocate(new Vector3(0,.05f,-7.6f));
            for(int t=0;t<18;t++)yield return null;
            Check(a.Sees&&!a.Fleeing&&Member<MotionClip>(a,"clip").action==MotionId.Look,id+" looks at approaching human");
            walker.Relocate(new Vector3(0,.05f,-3));
            for(int t=0;t<10;t++)yield return null;
            Check(a.Fleeing,id+" close human starts escape");
            portal.Dismiss();
            Check(!portal.Practicing&&walker.Neighbors.Count==count&&roster.Alive==0,id+" practice cleanup");
            walker.Relocate(new Vector3(0,.05f,-6));
            yield return null;
        }
    }
}
#endif
