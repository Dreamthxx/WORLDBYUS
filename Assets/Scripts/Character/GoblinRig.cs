using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Boxsand
{
    // One palette, one skinned surface. Rig coordinates below are in centimetres,
    // in each joint's rest frame. Only the builder runs when spawning.
    internal sealed partial class GoblinRig
    {
        internal readonly Transform root,hips,chest,head,club;
        internal readonly Transform[] ears=new Transform[2],arms=new Transform[2],
            wrists=new Transform[2],hands=new Transform[2],legs=new Transform[2],
            knees=new Transform[2],feet=new Transform[2];
        readonly Transform knot;
        // Identical bind pose and vertex weights, independent bone transforms and hit tints.
        static readonly Mesh[] meshes=new Mesh[(int)GoblinRole.Chief+1];
        static readonly int[] users=new int[meshes.Length];
        internal static float Size(GoblinRole role)=>role==GoblinRole.Chief?1.52f:role==GoblinRole.Shaman?1.1f:1;
        readonly GoblinRole role;
        readonly Material paint;
        float hitTint;
        static readonly int HitId=Shader.PropertyToID("_HitTint");
        internal void HitTint(float value)
        {
            hitTint=value;
            paint.SetFloat(HitId,value);
        }
        internal void FadeHit(float dt)
        {
            if(hitTint>0)HitTint(Max(0,hitTint-dt*5));
        }
        const int Skin=0x788365, Hair=0x3b3e38, Brass=0xa88753, Hide=0x735444,
            Strap=0x453738, Red=0x854738, Wine=0x633832, Cloth=0x49454a, Wrap=0xa99a80;

        static Vector3 V(float x,float y,float z)=>new Vector3(x,y,z);
        static Quaternion Turn(float x,float y=0,float z=0)=>Quaternion.Euler(x,y,z);
        internal Vector3 Tip=>club.TransformPoint(0,role switch {
            GoblinRole.Scout=>.39f,GoblinRole.Shield=>1.03f,GoblinRole.Slinger=>.49f,
            GoblinRole.Chief=>.76f,GoblinRole.Shaman=>.83f,_=>.55f
        },0);
        internal GoblinRig(Transform actor,GoblinRole role,bool pooled=false)
        {
            root=actor;this.role=role;
            var b=new Sculpt(actor);
            hips=b.Joint("Hips",actor,V(0,46,0));
            chest=b.Joint("Spine",hips,V(0,6,0));
            head=b.Joint("Head",chest,V(0,35,7));
            knot=b.Joint("Scarf",chest,V(-7,29,-9));
            bool chief=role==GoblinRole.Chief;
            for(int i=0;i<2;i++){
                int s=i*2-1;
                string side=i==0?" L":" R";
                ears[i]=b.Joint("Ear"+side,head,V(s*10.8f,12.9f,-1));
                arms[i]=b.Joint("Shoulder"+side,chest,V(s*(chief?25:16),22,0));
                wrists[i]=b.Joint("Elbow"+side,arms[i],V(0,-22,0));
                hands[i]=b.Joint("Grip"+side,wrists[i],V(0,-23,0));
                legs[i]=b.Joint("Hip"+side,hips,V(s*(chief?11:8),0,0));
                knees[i]=b.Joint("Knee"+side,legs[i],V(0,-23,0));
                feet[i]=b.Joint("Ankle"+side,knees[i],V(0,-22,0));
            }
            club=b.Joint(role switch {
                GoblinRole.Scout=>"Knife",GoblinRole.Shield=>"Spear",GoblinRole.Slinger=>"Sling",
                GoblinRole.Chief=>"War hammer",GoblinRole.Shaman=>"Forked willow",_=>"Knotted cudgel"
            },hands[1],Vector3.zero);
            int slot=(int)role;
            if(!meshes[slot]){
                Face(b);Gear(b);Limbs(b);
                meshes[slot]=b.Finish();
            }
            users[slot]++;
            paint=new Material(Resources.Load<Shader>("EntityCel")){name="Briar • cel"};
            paint.SetColor("_BaseColor",Color.white);
            paint.SetFloat("_Palette",1);
            var skin=actor.gameObject.AddComponent<SkinnedMeshRenderer>();
            skin.sharedMesh=meshes[slot];
            skin.bones=b.bones.ToArray();
            skin.rootBone=actor;
            skin.sharedMaterial=paint;
            skin.localBounds=new Bounds(Vector3.up*.7f,new Vector3(3,3,3));
            if(pooled)ToonEntity.Palette(actor).pieces.Add((skin,1,false));
            else actor.gameObject.AddComponent<ToonEntity>();
        }
        internal void Dispose(){
            int slot=(int)role;
            if(--users[slot]==0){Object.Destroy(meshes[slot]);meshes[slot]=null;}
            Object.Destroy(paint);
        }

        void Face(Sculpt b)
        {
            b.Use(head);
            b.Cast(Skin,Resources.Load<Mesh>("GoblinHead"));
            // A low, swept-back knot leaves the cheek and brow unobstructed.
            b.Form(Hair,20,(13,9.7f,6.4f,-7.9f),(19,12.6f,11,-4.6f),
                (23,11.86f,13,-2.3f),(26,10.3f,11.8f,-2.6f),(28,7.4f,9,-3.8f),(29,4,5,-4));
            if(role==GoblinRole.Chief){
                // A notched brass brow, swept dark horns and a red horsehair crest.
                b.Form(0x38363a,16,(16,14,15,-3),(23,15,16,-3),(30,10,12,-4),(33,4,5,-5));
                b.Form(Brass,16,(16,15,16,-3),(19,15.5f,16.5f,-3),(21,14,15,-3));
                b.Oval(0x7a3b31,V(0,21,13),V(3,5,2),0,0,7);
                for(int s=-1;s<=1;s+=2){
                    b.Pole(Brass,V(s*10,24,-4),V(s*15,25,-5),6,5);
                    b.Pole(0xcab287,V(s*15,25,-5),V(s*23,31,-8),5,3.5f);
                    b.Pole(0xe0c99e,V(s*23,31,-8),V(s*25,43,-12),3.6f,.28f);
                }
                b.Pole(Wine,V(0,31,1),V(0,41,-11),5,6);
                b.Pole(Red,V(0,41,-11),V(0,37,-24),6,4);
                b.Pole(Wine,V(0,37,-24),V(0,19,-32),4,.5f);
            }else if(role==GoblinRole.Shaman){
                b.Form(0x3b5455,16,(15,14,16,-4),(24,14,15,-4),(31,11,14,-7),(36,6,9,-10));
                b.Form(0xab854e,16,(16,14.5f,16.7f,-4),(19,14.8f,16.5f,-4));
                b.Oval(0x7eb6a0,V(0,18,13),V(2.8f,4,2));
                for(int k=-2;k<=2;k++){
                    float x=k*8;
                    var stem=V(x*.32f,27,-10);
                    var point=V(x,52-Abs(k)*6,-23);
                    b.Pole(k%2==0?0x47736c:0x75576a,stem,Vector3.Lerp(stem,point,.53f),1.6f,4.1f,6);
                    b.Pole(k%2==0?0x79a18b:0xa68a80,Vector3.Lerp(stem,point,.53f),point,4.1f,.15f,6);
                }
            }else if(role==GoblinRole.Shield){
                b.Form(0x484748,16,(17,14,15,-3),(21,14.5f,15,-3),(28,11,12,-3),(32,5,7,-3),(33,2,3,-3));
                b.Form(0x937553,16,(16,14.6f,15.4f,-3),(19,14.8f,15.6f,-3),(20,14,15,-3));
                b.Pole(0x947650,V(0,18,12),V(0,32,-2),1.4f,1.4f,6);
                b.Pole(Wine,V(0,32,-2),V(0,38,-10),3.8f,2,7);
            }else if(role==GoblinRole.Slinger){
                b.Form(0x9c794b,16,(16,14,14.8f,-3),(21,14,15,-3),(24,12.4f,13.8f,-3));
                b.Pole(0xaa8658,V(-6,20,-13),V(-19,11,-21),4,1.5f,6);
                b.Oval(0xb89a66,V(-9,21,-14),V(5,4,5));
            }else{
                b.Pole(Strap,V(0,25,-9),V(0,29,-14),4.6f,3.8f,9);
                b.Pole(Wine,V(0,27,-12),V(0,30,-15),4.2f,3.9f);
                b.Pole(Hair,V(0,30,-14),V(0,30,-20),3.8f,5);
                b.Pole(Hair,V(0,30,-20),V(0,21,-26),5,.75f);
                if(role==GoblinRole.Scout){
                    b.Pole(0x466260,V(0,27,-13),V(0,30,-16),4.8f,4.6f);
                    b.Pole(0xb1a982,V(0,29,-15),V(-5,42,-24),2,.2f,6);
                    b.Pole(0x55716b,V(0,29,-15),V(3,38,-28),2.2f,.3f,6);
                }
            }
            for(int i=0;i<2;i++){
                int s=i*2-1;
                b.Use(ears[i]);
                b.Ear(s);
                if(i==0){
                    Vector3 Ring(float a)=>V(-5+1.5f*Cos(a),-4.3f+2*Sin(a),-1);
                    for(int k=0;k<10;k++)b.Pole(Brass,Ring(k*PI/5),Ring((k+1)*PI/5),.39f,.39f,5);
                }
            }
        }
        void Gear(Sculpt b)
        {
            b.Use(chest);
            if(role==GoblinRole.Chief){ChiefGear(b);Equipment(b);return;}
            b.Form(Skin,12,(23,12,8,0),(29,8,7,2),(37,7,7,5),(42,7,6,6));
            b.Form(0x594a40,12,(-5,13,11,0),(7,12,10,0),(18,16,12,0),(23,17,11,0),(27,10,9,1));
            b.Pole(Strap,V(-13,26,4),V(9,2,8),3.4f,3);
            b.Pole(Hide,V(-13,24,8),V(9,2,10),2.6f,2.6f);
            b.Pole(Brass,V(-4,16,12),V(-1,13,12),3.2f,3.3f,6);
            int scarf=role switch {
                GoblinRole.Scout=>0x416669,GoblinRole.Slinger=>0x9a754d,GoblinRole.Shaman=>0x598779,_=>Red
            };
            int fold=role==GoblinRole.Shaman?0x334850:role==GoblinRole.Scout?0x344a50:role==GoblinRole.Slinger?0x644636:Wine;
            b.Form(fold,12,(22,13,12,1),(25,17,13,1),(30,12,10,3),(32,9,8,3));
            b.Form(scarf,14,(26,16,13,2),(29,16,13,2),(32,13,12,3),(34,10,10,4));
            b.Oval(scarf,V(-10,25,-9),V(6,5,5));
            b.Use(knot);
            b.Pole(scarf,V(0,0,0),V(-12,-16,-8),5.5f,3,5);
            b.Pole(fold,V(-12,-16,-8),role==GoblinRole.Scout?V(-21,-41,-17):V(-10,-25,-12),3,.3f,5);
            b.Use(hips);
            b.Form(Cloth,12,(-7,16,12,0),(4,14,11,0),(9,12,10,0));
            for(int j=0;j<9;j++){
                var q=Turn(0,j*40);
                b.Oval(j==0?Wine:j%2==0?0x745140:0x5a4037,q*V(0,-3,13),V(6,10+(j%3),1.7f),j*40,-5,7,-16);
            }
            b.Form(Strap,14,(1,15,13,0),(2,16,14,0),(8,15.4f,12.7f,0),(9,14,12,0));
            b.Oval(Brass,V(0,5,14),V(4.8f,4,1.5f),0,0,8);
            b.Oval(Strap,V(0,5,15),V(2.5f,2,1),0,0,8);
            b.Oval(Hide,V(15,1,3),V(6,8,7));
            b.Oval(0x85624d,V(16,4,4),V(6.4f,5,7.2f));
            b.Oval(Brass,V(19,2,10),V(1,1,1),0,0,5);
            if(role!=GoblinRole.Brawler){Equipment(b);return;}
            b.Use(club);
            b.Pole(0x73492e,V(0,-14,0),V(0,54,0),2.3f,4.2f,8);
            b.Form(0x704934,9,(22,3,3,0),(38,6,5,1),(53,8,7,2),(61,7,6,2),(62,5,5,2));
            b.Pole(0x977255,V(0,61,2),V(0,62.5f,2),6,6,9);
            b.Pole(Hide,V(3,41,0),V(10,49,0),3.5f,2,7);
            for(int i=-2;i<4;i++)b.Pole(i%2==0?Wrap:0x977453,V(0,i*4,0),V(0,i*4+4,0),2.85f,2.9f,8);
            b.Pole(Strap,V(0,34,1),V(0,39,1),6,6.6f);
            b.Pole(0x504347,V(0,51,2),V(0,56,2),8.4f,8.2f,9);
            for(int i=0;i<6;i++)b.Oval(Brass,Turn(0,i*60)*V(0,0,8)+V(0,53.5f,2),V(1,1,1),0,0,5);
        }

        void ChiefGear(Sculpt b)
        {
            // Broad back tapering to the belt. Keep the hammer shoulder bare.
            b.Form(Skin,16,(-3,17,14,0),(7,18,15,0),(15,23,17,0),(23,27,16,-1),
                (28,22,13,-2),(33,12,10,1),(40,9,8,4));
            for(int s=-1;s<=1;s+=2){
                b.Oval(Skin,V(11*s,19,11),V(13,9,8),s*16,s*8,12);
                b.Oval(Skin,V(13*s,26,-4),V(16,8,10),0,-s*20);
            }
            b.Form(Wine,14,(24,16,14,1),(29,20,16,1),(34,13,12,3));
            b.Form(Red,14,(28,19,16,1),(32,17,14,2),(35,12,11,3));
            b.Oval(Wine,V(0,10,-16),V(25,28,5),0,0,12,16);
            b.Form(0x49393a,14,(-5,19,15,0),(5,19,16,0),(10,20,16,0));
            b.Form(Hide,14,(6,19.6f,16.3f,0),(9,20.5f,16.8f,0));
            b.Pole(Strap,V(-22,28,8),V(-10,20,17),4.8f,4.6f);
            b.Pole(Strap,V(-10,20,17),V(10,6,13),4.7f,4.1f);
            b.Oval(Brass,V(-9,19,20),V(5,5,2),0,0,8);
            b.Oval(Wine,V(-9,19,21),V(3,3,2),0,0,8);
            b.Oval(0x514b4b,V(-26,26,0),V(16,12,17),0,18,12);
            b.Oval(Brass,V(-26,22,0),V(17,4,18),0,18,12);
            b.Pole(0xc8b58f,V(-30,32,0),V(-39,43,-3),5,.3f);
            b.Oval(Brass,V(-24,26,16),V(3,3,3));
            b.Use(hips);
            b.Form(Cloth,14,(-8,21,15,0),(6,19,15,0),(11,17,14,0));
            for(int j=0;j<10;j++){
                var q=Turn(0,j*36);
                var p=q*V(0,-4,16);
                p.x*=1.26f;
                b.Oval(j==0?Wine:j%2==0?Hide:Strap,p,V(8,j==0?15:11,2),j*36,0,8,-14);
            }
            b.Form(Strap,14,(0,21,16,0),(2,22,17,0),(9,21,17,0),(10,19,16,0));
            b.Oval(Brass,V(0,5,17),V(7,6,2),0,0,8);
            b.Oval(Strap,V(0,5,18),V(4,3,2),0,0,8);
        }

        void Equipment(Sculpt b)
        {
            const int iron=0x515258,edge=0xb6b8ac,wood=0x80583e;
            b.Use(club);
            if(role==GoblinRole.Chief){
                b.Pole(wood,V(0,-22,0),V(0,85,0),2.7f,3.6f);
                b.Pole(Strap,V(0,-14,0),V(0,27,0),3.1f,3);
                b.Pole(Brass,V(0,-23,0),V(0,-17,0),5,4);
                b.Pole(Brass,V(0,56,0),V(0,64,0),4,7);
                b.Pole(0x454148,V(0,76,-19),V(0,76,17),12,13,8);
                b.Pole(0x736968,V(0,76,15),V(0,76,22),14,14.5f,8);
                b.Pole(0x9f8661,V(0,76,-5),V(0,76,5),13.7f,13.7f,8);
                b.Pole(iron,V(0,76,-18),V(0,76,-30),11,2,6);
            }else if(role==GoblinRole.Shaman){
                b.Pole(0x674637,V(0,-49,0),V(0,62,0),2.6f,2.15f);
                b.Pole(Brass,V(0,-50,0),V(0,-45,0),2.5f,3.1f);
                b.Pole(0x3d655d,V(0,40,0),V(0,58,0),3.1f,3.6f);
                b.Pole(Brass,V(0,55,0),V(0,59,0),4.2f,4.2f);
                for(int s=-1;s<=1;s+=2){
                    b.Pole(wood,V(0,59,0),V(13*s,74,0),4.3f,3.2f);
                    b.Pole(wood,V(13*s,74,0),V(11*s,90,0),3.4f,2.1f);
                    b.Pole(Brass,V(11*s,90,0),V(6*s,98,0),2.4f,.3f);
                }
                b.Form(0x75bfa6,6,(68,1,1,0),(81,7,6,0),(91,1,1,0));
                b.Pole(Wrap,V(-12,77,0),V(-21,60,0),.65f,.65f);
                b.Oval(Brass,V(-21,59,0),V(2,3,2));
                b.Use(hips);
                // Leave the knees free during a stride. The long panels hang
                // behind the belt while the shorter front tab sits between them.
                b.Oval(0x344f55,V(0,-11,-13),V(22,21,6),0,0,12,14);
                b.Oval(0x98754e,V(0,-24,-16),V(18,3,5),0,0,12,14);
                b.Form(0x344f55,8,(-22,5,1,15),(-19,8,1,15),(2,7,2,12));
                b.Form(0x98754e,8,(-21,6,1.5f,15),(-19,8.4f,1.5f,15));
                b.Use(chest);
                b.Form(0x426b65,14,(9,23,17,0),(23,23,16,0),(28,15,11,0));
                for(int k=-3;k<=3;k++){
                    var p=V(k*4.7f,13+Abs(k)*2,17-Abs(k)*1.3f);
                    b.Oval(k==0?Brass:0xc2af90,p,V(2,3.1f,2),0,k*7,7);
                }
            }else if(role==GoblinRole.Scout){
                b.Pole(Strap,V(0,-10,0),V(0,8,0),2.1f,2.1f);
                b.Pole(Brass,V(-7,7,0),V(7,7,0),1.5f,1.5f,7);
                b.Form(edge,6,(8,3.3f,1.2f,0),(27,4.4f,1,1),(34,3,1,2),(41,.2f,.2f,5));
                b.Pole(iron,V(0,9,1),V(0,32,3),.95f,.2f,5);
                b.Use(hips);
                b.Pole(Strap,V(-14,4,-4),V(-26,-20,-12),4,2);
                b.Pole(Brass,V(-14,4,-4),V(-15,2,-4.7f),4.2f,4.2f);
            }else if(role==GoblinRole.Shield){
                b.Pole(wood,V(0,-38,0),V(0,84,0),1.8f,1.55f);
                b.Pole(iron,V(0,-41,0),V(0,-34,0),1.4f,2.5f);
                b.Pole(Wine,V(0,72,0),V(0,81,0),2.4f,2.4f);
                b.Form(edge,6,(81,2,1.3f,0),(87,5,2.2f,0),(104,.15f,.15f,0));
                b.Use(hands[0]);
                b.Pole(Strap,V(0,-10,1),V(0,10,1),2,2);
                b.Pole(iron,V(0,0,5),V(0,0,10),33,33,20);
                b.Pole(wood,V(0,0,10),V(0,0,11),30,30,20);
                for(int k=-2;k<=2;k++){
                    float x=k*11,h=Sqrt(29*29-x*x);
                    b.Pole(Strap,V(x,-h,11),V(x,h,11),.65f,.65f,5);
                }
                b.Oval(iron,V(0,0,11),V(12,12,6));
                b.Oval(Brass,V(0,0,16),V(6,6,3));
                for(int k=0;k<8;k++)b.Oval(Brass,Turn(0,0,k*45)*V(0,27,11),V(1.4f,1.4f,1),0,0,6);
                b.Use(chest);
                b.Form(iron,12,(9,14,12,0),(18,17,13,0),(24,19,12,0),(26,13,11,0));
            }else{
                for(int side=-1;side<=1;side+=2){
                    b.Pole(Wrap,V(side*1,0,0),V(side*4,44,0),.77f,.77f,5);
                    b.Pole(Hide,V(side*4,44,0),V(0,52,0),1.4f,2.3f,6);
                }
                b.Oval(Strap,V(0,49,0),V(5.7f,5,2.9f));
                b.Use(hips);
                b.Oval(0x795239,V(-18,3,-2),V(9,12,9));
                b.Pole(Strap,V(-18,9,-2),V(-18,13,-2),9,9.5f);
                b.Oval(0x78716a,V(-22,14,0),V(4,4,4),0,0,7);
                b.Oval(0x8f877c,V(-16,14,-5),V(5,5,5),0,0,7);
            }
        }

        void ChiefLimbs(Sculpt b)
        {
            for(int i=0;i<2;i++){
                int s=i*2-1;
                b.Use(legs[i]);
                b.Form(Cloth,10,(-23,8,8,0),(-14,11,11,1),(-7,12,13,0),(3,10,11,0));
                b.Pole(Hide,V(0,-15,0),V(0,-20,0),11,9.5f);
                b.Use(knees[i]);
                b.Oval(Skin,Vector3.zero,V(8.5f,8.4f,9));
                b.Form(Hide,10,(-23,7,7,0),(-12,9,10,-1),(-5,9,9,0));
                b.Pole(Strap,V(0,-5,0),V(0,-10,0),10,10.5f);
                b.Pole(Brass,V(0,-15,0),V(0,-18,0),9.6f,9);
                b.Use(feet[i]);
                b.Form(Hide,10,(-5,9,14,5),(-2,9,14,5),(3,8,11,3),(6,7,7,0));
                b.Form(0x372d2e,10,(-6,9,14,5),(-3,9.5f,14.5f,5));
                b.Use(arms[i]);
                b.Oval(Skin,V(2*s,-1,0),V(12,12,13),0,0,12);
                b.Form(Skin,12,(-23,7,7,0),(-16,9,10,0),(-10,10,11,-1),(1,9,10,0));
                b.Oval(Skin,V(0,-12,6),V(8,10,6),0,0,10,-12);
                b.Use(wrists[i]);
                b.Oval(Skin,Vector3.zero,V(7.8f,8,8));
                b.Form(Skin,10,(-22,6,6,0),(-13,9,9,0),(-7,10,10,0),(-1,8,8,0));
                b.Form(Strap,10,(-20,7.5f,7.5f,0),(-9,11,11,0));
                b.Form(Hide,10,(-17,9,9,0),(-11,11,11,0));
                b.Pole(Brass,V(0,-18,0),V(0,-20,0),8.9f,8.5f);
                b.Use(hands[i]);
                b.Oval(Skin,Vector3.zero,V(7.7f,8,8));
                for(int j=-1;j<=1;j++)
                    b.Oval(Skin,V(-3*s,j*4,4),V(6,2.9f,4.4f),0,0,7);
                b.Oval(Skin,V(-6*s,3,-1),V(4,6,4),0,-s*23,7);
            }
        }

        void Limbs(Sculpt b)
        {
            if(role==GoblinRole.Chief){ChiefLimbs(b);return;}
            for(int i=0;i<2;i++){
                int s=i*2-1;
                b.Use(legs[i]);
                b.Pole(Cloth,V(0,1,0),V(0,-21,0),8.2f,5.7f);
                b.Pole(Strap,V(0,-14,0),V(0,-19,0),7,6.4f);
                b.Use(knees[i]);
                b.Oval(Skin,Vector3.zero,V(5.8f,6,6));
                b.Pole(Skin,Vector3.zero,V(0,-19,0),5.3f,4);
                b.Pole(Hide,V(0,-7,0),V(0,-23,0),6,5.6f);
                b.Pole(Strap,V(0,-7,0),V(0,-11,0),6.7f,6.4f);
                b.Pole(0x917650,V(0,-16,0),V(0,-18,0),6.1f,6.1f);
                b.Use(feet[i]);
                b.Form(Hide,10,(-6,6,10,4),(-3,6,10,4),(2,5.7f,8,2),(5,5,5,0));
                b.Form(0x372d2e,10,(-6,6,10,4),(-4,6.5f,10.5f,4),(-3,6.4f,10.2f,4));
                b.Use(arms[i]);
                b.Oval(Skin,Vector3.zero,V(7.3f,7,7));
                b.Pole(Skin,Vector3.zero,V(0,-22,0),6.5f,4.6f);
                if(i==0){
                    b.Form(Strap,9,(-8,9,9,0),(-4,10,10,0),(5,9,9,0),(9,3,4,0));
                    b.Form(Hide,9,(-4,10.6f,10.6f,0),(1,10,10,0),(7,7,7,0),(9,4,4,0));
                    b.Oval(Brass,V(-4,-2,9),V(1.5f,1.5f,1.5f),0,0,6);
                }else b.Pole(Wine,V(0,-8,0),V(0,-12,0),6.4f,6.1f);
                b.Use(wrists[i]);
                b.Oval(Skin,Vector3.zero,V(5.55f,5.4f,5.55f));
                b.Pole(Skin,V(0,0,0),V(0,-20,0),4.85f,4.5f);
                for(int j=0;j<4;j++)
                    b.Pole(j==0||j==3?Strap:i==1?Hide:Wrap,V(0,-6-j*3,0),V(0,-9-j*3,0),6.3f-.3f*j,6.1f-.3f*j);
                b.Use(hands[i]);
                b.Oval(Skin,Vector3.zero,V(5.7f,6,6));
                for(int j=-1;j<=1;j++)
                    b.Oval(Skin,V(-2*s,j*3.2f,3.3f),V(4.6f,2.2f,3.4f),0,0,7);
                b.Oval(Skin,V(-4*s,2,-.7f),V(3,4.6f,3),0,-s*23,7);
            }
        }

        sealed class Sculpt
        {
            readonly Transform origin;
            internal readonly List<Transform> bones=new();
            readonly List<Matrix4x4> bind=new();
            readonly List<Vector3> points=new();
            readonly List<Color32> colors=new();
            readonly List<BoneWeight> weights=new();
            readonly List<int> indices=new();
            int joint;
            Matrix4x4 frame;
            internal Sculpt(Transform root)=>origin=root;
            internal Transform Joint(string name,Transform parent,Vector3 offset)
            {
                var t=new GameObject(name).transform;
                t.SetParent(parent,false);
                t.localPosition=offset*.01f;
                bones.Add(t);
                bind.Add(t.worldToLocalMatrix*origin.localToWorldMatrix);
                return t;
            }
            internal void Use(Transform t)
            {
                joint=bones.IndexOf(t);
                frame=origin.worldToLocalMatrix*t.localToWorldMatrix;
            }
            void Add(int c,Vector3 point)
            {
                points.Add(frame.MultiplyPoint3x4(point*.01f));
                Color tone=new Color32((byte)(c>>16),(byte)(c>>8),(byte)c,255);
                var tint=tone.linear;
                // Alpha controls soft modelling of unpainted clay in EntityCel.
                if(c==Skin)tint.a=0;
                colors.Add(tint);
                weights.Add(new BoneWeight{boneIndex0=joint,weight0=1});
            }
            void Tri(int a,int b,int c){indices.Add(a);indices.Add(b);indices.Add(c);}
            // Rings wind from +Z to +X as seen in the local tangent frame.
            void Ring(int color,int n,Vector3 center,float width,float depth,Quaternion q,bool first)
            {
                int k=points.Count;
                for(int j=0;j<n;j++){
                    float t=j*(2*PI/n);
                    Add(color,center+q*V(width*Sin(t),0,depth*Cos(t)));
                    if(first)continue;
                    int u=k+j,v=k+(j+1)%n;
                    Tri(u-n,v-n,u);Tri(v-n,v,u);
                }
            }
            void Cap(int n,int rows)
            {
                int first=points.Count-n*rows,last=points.Count-n;
                for(int j=1;j<n-1;j++){
                    Tri(first,first+j+1,first+j);
                    Tri(last,last+j,last+j+1);
                }
            }
            internal void Form(int c,int n,params (float y,float w,float d,float z)[] rings)
            {
                for(int i=0;i<rings.Length;i++){
                    var r=rings[i];
                    Ring(c,n,V(0,r.y,r.z),r.w,r.d,Quaternion.identity,i==0);
                }
                Cap(n,rings.Length);
            }
            internal void Pole(int c,Vector3 from,Vector3 to,float bottom,float top,int n=9)
            {
                var q=Quaternion.FromToRotation(Vector3.up,to-from);
                Ring(c,n,from,bottom,bottom,q,true);
                Ring(c,n,to,top,top,q,false);
                Cap(n,2);
            }
            internal void Oval(int c,Vector3 o,Vector3 size,float yaw=0,float roll=0,int n=10,float pitch=0)
            {
                var q=Turn(pitch,yaw,roll);
                int m=n<=7?4:6;
                for(int k=0;k<m;k++){
                    float r=PI*(.035f+.93f*k/(m-1));
                    Ring(c,n,o+q*V(0,-size.y*Cos(r),0),size.x*Sin(r),size.z*Sin(r),q,k==0);
                }
                Cap(n,m);
            }
            internal void Cast(int color,Mesh shape)
            {
                int start=points.Count;
                foreach(var p in shape.vertices)Add(color,p*100);
                foreach(var index in shape.triangles)indices.Add(start+index);
            }
            internal void Ear(int side)
            {
                // One pigment from rim to bowl. Sweep the tips back along the skull.
                Vector3[] edge={V(-2,3,1),V(4,5,0),V(10,7,-3),V(16,9.6f,-7),V(17,9.8f,-8),
                    V(16.5f,8,-8),V(14,3,-6),V(10,-2,-4),V(5,-4.75f,-1),V(0,-5,0),V(-2,-2,0)};
                int start=points.Count,n=edge.Length;
                var center=V(5,1,-1);
                void Point(Vector3 p)=>Add(Skin,V(side*p.x,p.y,p.z));
                void Face(int a,int b,int c){if(side>0)Tri(a,c,b);else Tri(a,b,c);}
                foreach(var v in edge)Point(v);
                foreach(var v in edge)Point(Vector3.Lerp(v,center,.25f)+V(0,0,1.3f));
                Point(center-V(0,0,.9f));Point(center-V(0,0,3.2f));
                for(int j=0;j<n;j++){
                    int u=start+j,v=start+(j+1)%n;
                    Face(u,v,u+n);Face(v,v+n,u+n);
                    Face(u+n,v+n,start+2*n);Face(v,u,start+2*n+1);
                }
            }
            internal Mesh Finish()
            {
                var result=new Mesh{name="Briar • goblin scout"};
                result.SetVertices(points);result.SetColors(colors);result.SetTriangles(indices,0);
                result.boneWeights=weights.ToArray();result.bindposes=bind.ToArray();
                result.RecalculateNormals();
                return result;
            }
        }
    }
}
