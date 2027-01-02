using System.Collections.Generic;
using UnityEngine;

namespace Boxsand.Magic
{
    // A placement owns its collider and fire control after the script has finished.
    // No reference to a pooled interpreter is retained.
    internal sealed class Construct : MonoBehaviour
    {
        internal int serial,id;
        internal Dynamics dynamics;
        internal string form;
        internal float hp,maxHp,life,threat,flash;
        internal Transform head;
        internal AbilityRigs.Rig rig;
        internal MeshRenderer hull,crown;
        internal BoxCollider box;
        internal AbilityCommand weapon;
        internal SpellRecipe projectile;
        internal float next,showUntil,supportCheck,scan;
        internal TrainingTarget tracked;
        internal Aspect aspect;
        internal Vector3 Center=>box.bounds.center;
        internal Vector3 Pivot=>rig?.view?.CastPoint??head.position;
        internal bool Alive=>hp>0&&gameObject.activeSelf;
        internal void Arm(in AbilityCommand command)
        {
            weapon=command;next=.2f;
            projectile=new SpellRecipe("설치물 발사");
            var n=projectile.Add(Rune.Bolt);
            n.look=command.look;n.aspect=command.aspect;n.radius=.118f;n.speed=command.speed;
            n.time=(command.radius+1)/command.speed;
        }
        internal void Damage(float amount)
        {
            if(!Alive)return;
            hp=Mathf.Max(0,hp-amount);flash=.14f;showUntil=Time.time+1.6f;
            if(hp==0)box.enabled=false;
        }
    }

    public sealed partial class SpellWorld
    {
        internal const int PlacementLimit=4;
        readonly List<Construct> placements=new(PlacementLimit);
        readonly Dictionary<(string,Aspect),Mesh> baked=new();
        int nextOwner;
        Material constructMaterial;
        MaterialPropertyBlock hurtBlock;
        Mesh Piece(string form,Aspect color)
        {
            var key=(form,form=="turret"?Aspect.Arcane:color);
            if(!baked.TryGetValue(key,out var mesh))baked[key]=mesh=ConstructMesh.Make(key.Item1,key.Item2);
            return mesh;
        }
        internal IReadOnlyList<Construct> Placements=>placements;
        Construct CreatePlacement()
        {
            if(!constructMaterial){
                constructMaterial=new Material(Resources.Load<Shader>("EntityCel")){name="Construct palette"};
                constructMaterial.SetFloat("_Palette",1);
                hurtBlock=new MaterialPropertyBlock();
            }
            var root=new GameObject("Construct");
            root.transform.SetParent(transform,false);
            var c=root.AddComponent<Construct>();
            c.box=root.AddComponent<BoxCollider>();
            MeshRenderer Part(string title,out Transform t){
                t=new GameObject(title).transform;t.SetParent(root.transform,false);
                t.gameObject.AddComponent<MeshFilter>();
                var r=t.gameObject.AddComponent<MeshRenderer>();r.sharedMaterial=constructMaterial;return r;
            }
            c.hull=Part("Foundation",out _);
            c.crown=Part("Pivot",out c.head);
            var group=ToonEntity.Palette(root.transform);
            group.pieces.Add((c.hull,1,false));group.pieces.Add((c.crown,1,false));
            placements.Add(c);return c;
        }
        Construct OwnedPlacement(LuaCast owner,int id)
        {
            foreach(var p in placements)if(p&&p.Alive&&p.serial==owner.serialId&&p.id==id)return p;
            return null;
        }
        float IAbilityWorld.Durability(LuaCast owner,int id)=>OwnedPlacement(owner,id)?.hp??0;
        void Place(LuaCast owner,in AbilityCommand spec)
        {
            var at=spec.at;
            // Look near the requested elevation first, then allow for rising ground
            // when the script projected the player's position several metres ahead.
            bool surface=Physics.Raycast(at+Vector3.up*1.2f,Vector3.down,out var hit,9,1,QueryTriggerInteraction.Ignore);
            if(!surface)surface=Physics.Raycast(at+Vector3.up*3,Vector3.down,out hit,3,1,QueryTriggerInteraction.Ignore);
            if(!surface||hit.normal.y<.62f||hit.collider.GetComponent<Construct>()||hit.collider.GetComponent<TrainingTarget>())
                throw new System.InvalidOperationException("설치할 지면을 찾지 못했습니다");
            at=hit.point;
            var d=Vector3.ProjectOnPlane(owner.forward,Vector3.up);
            var rot=d.sqrMagnitude<.001f?Quaternion.identity:Quaternion.LookRotation(d);
            bool custom=spec.shape=="custom";
            var size=spec.shape switch {
                "wall"=>new Vector3(1.88f,1.42f,.38f),"turret"=>new Vector3(.84f,1.46f,.84f),
                "decoy"=>new Vector3(.5f,1.65f,.5f),_=>new Vector3(.65f,1.32f,.65f)};
            if(custom){
                var bounds=owner.Plan(spec.model).bounds;
                float span=Mathf.Max(Mathf.Abs(bounds.min.x),Mathf.Abs(bounds.max.x),Mathf.Abs(bounds.min.z),Mathf.Abs(bounds.max.z));
                size=new Vector3(Mathf.Max(.3f,span*2),Mathf.Max(.3f,bounds.max.y),Mathf.Max(.3f,span*2));
            }
            if(custom&&owner.Plan(spec.model).collision.y>0)size=owner.Plan(spec.model).collision;
            // All foundations must clear the uphill corner. Limit the correction
            // by footprint so a small pillar cannot climb onto an adjacent wall.
            var footprint=new Vector3(size.x*.49f,.025f,size.z*.49f);
            float rise=Mathf.Clamp(footprint.magnitude*.85f,.38f,1.55f);
            if(Physics.BoxCast(at+Vector3.up*(rise+footprint.y),footprint,Vector3.down,out var support,rot,
                rise+.05f,1,QueryTriggerInteraction.Ignore)&&support.distance>0&&support.normal.y>=.62f&&
                !support.collider.GetComponent<Construct>()&&!support.collider.GetComponent<TrainingTarget>())
                at.y+=Mathf.Max(0,rise-support.distance);
            if(spec.shape!="decoy"&&Physics.CheckBox(at+Vector3.up*(size.y*.5f+.13f),
                size*.49f,rot,1|(1<<6),QueryTriggerInteraction.Ignore))
                throw new System.InvalidOperationException("설치 공간이 막혀 있습니다");
            Construct obj=null;
            foreach(var item in placements)if(!item.gameObject.activeSelf){obj=item;break;}
            if(!obj){
                if(placements.Count>=PlacementLimit)throw new System.InvalidOperationException($"설치물 한도 {PlacementLimit}개");
                obj=CreatePlacement();
            }
            obj.dynamics=default;obj.serial=owner.serialId;obj.id=spec.id;obj.form=spec.shape;obj.aspect=spec.aspect;
            obj.dynamics.grounded=true;
            obj.transform.SetPositionAndRotation(at,rot);
            rigs.Release(obj.rig);obj.rig=null;
            obj.hull.enabled=!custom;obj.hull.transform.localRotation=Quaternion.identity;
            if(custom)obj.rig=rigs.Add(this,owner,spec,obj);
            else obj.hull.GetComponent<MeshFilter>().sharedMesh=Piece(spec.shape,spec.aspect);
            obj.crown.enabled=spec.shape=="turret";
            obj.head.localPosition=Vector3.up*(spec.shape=="turret"?1.15f:size.y*.72f);
            if(custom&&owner.Plan(spec.model).muzzle>0)obj.head.localPosition=Vector3.up*owner.Plan(spec.model).muzzle;
            obj.head.localRotation=Quaternion.identity;
            if(obj.crown.enabled)obj.crown.GetComponent<MeshFilter>().sharedMesh=Piece("head",spec.aspect);
            obj.box.center=Vector3.up*(size.y*.5f);obj.box.size=size;obj.box.enabled=true;
            obj.box.isTrigger=spec.shape=="decoy";
            obj.hp=obj.maxHp=spec.power;obj.threat=spec.spin;obj.life=spec.duration;obj.projectile=null;obj.flash=0;obj.showUntil=0;obj.supportCheck=.5f;obj.scan=0;obj.tracked=null;
            obj.hull.SetPropertyBlock(null);obj.crown.SetPropertyBlock(null);
            obj.gameObject.SetActive(true);
            effects.Pop(at+Vector3.up*.15f,spec.aspect,.48f,false,spec.look);
        }
        internal Construct Lure(Vector3 eye,float range)
        {
            Construct best=null;float score=range;
            foreach(var p in placements){
                if(!p.Alive||p.threat<=0)continue;
                float distance=Vector3.Distance(eye,p.Center);
                if(distance>15||distance/p.threat>=score)continue;
                if(Physics.Linecast(eye,p.Center,out var hit,1,QueryTriggerInteraction.Ignore)&&hit.collider!=p.box)continue;
                score=distance/p.threat;best=p;
            }
            return best;
        }
        internal bool ClubHit(Vector3 a,Vector3 b,float r,float damage)
        {
            foreach(var p in placements)if(p.Alive){
                var bounds=p.box.bounds;bounds.Expand(r*2);
                if(!bounds.Contains(a)&&(!bounds.IntersectRay(new Ray(a,b-a),out float dist)||dist>(a-b).magnitude))continue;
                p.Damage(damage);return true;
            }
            return false;
        }
        void ImpactPlacements(Vector3 at,float radius)
        {
            foreach(var p in placements)if(p.Alive){
                float d=Vector3.Distance(p.box.ClosestPoint(at),at);
                if(d<radius)p.Damage(Mathf.Lerp(28,8,d/radius));
            }
        }
        void UpdatePlacements(float dt)
        {
            foreach(var p in placements){
                if(!p.gameObject.activeSelf)continue;
                if(p.Alive)Integrate(p,dt);
                if(!p.dynamics.free&&!p.dynamics.mobile&&(p.supportCheck-=dt)<=0){
                    p.supportCheck=.45f;
                    // A toppled foundation cannot leave an airborne turret firing forever.
                    if(!Floor(p,p.transform.position,p.transform.rotation,.2f,.62f,out _))
                        p.Damage(p.hp);
                }
                if(!p.Alive||p.life>0&&(p.life-=dt)<=0||(player.position-p.transform.position).sqrMagnitude>3600){
                    effects.Pop(p.Pivot,p.aspect,.65f);Retire(p);continue;
                }
                if(p.flash>0){
                    p.flash-=dt;
                    hurtBlock.SetFloat("_HitTint",Mathf.Max(0,p.flash*4));
                    p.hull.SetPropertyBlock(hurtBlock);p.crown.SetPropertyBlock(hurtBlock);
                }
                if(p.projectile==null)continue;
                var pivot=p.Pivot;
                p.next-=dt;
                if((p.scan-=dt)<=0){
                    p.scan=.15f;
                    p.tracked=Closest(pivot,p.weapon.radius);
                }
                var target=p.tracked;
                if(!target||!target.isActiveAndEnabled||target.Defeated||(target.Point-pivot).sqrMagnitude>p.weapon.radius*p.weapon.radius)continue;
                var axis=(target.Point-pivot).normalized;
                if(axis.sqrMagnitude<.5f)continue;
                p.head.rotation=Quaternion.RotateTowards(p.head.rotation,Quaternion.LookRotation(axis),270*dt);
                if(p.next>0||Vector3.Dot(axis,p.head.forward)<.998f)continue;
                p.next=p.weapon.duration;
                var at=p.rig?.view!=null?pivot:pivot+axis*Mathf.Min(.97f,Vector3.Distance(target.Point,pivot)*.65f);
                if(Physics.Linecast(pivot,target.Point,out var cover,SpellMask,QueryTriggerInteraction.Ignore)
                    &&cover.collider.GetComponentInParent<TrainingTarget>()!=target)continue;
                if(!Allow(1))continue;
                var n=p.projectile.nodes[1];
                var shot=Launch(p.projectile,n,new CastFrame{at=at,forward=axis,aim=target.Point});
                if(shot){Sounds.Play(SoundEvent.Bolt,at,n,shot);effects.Pop(at,n.aspect,.23f,false,n.look);}
            }
        }
        void Retire(Construct p){
            if(anchor==p&&linkOwner!=null)Unlink();
            rigs.Release(p.rig);p.rig=null;p.tracked=null;p.gameObject.SetActive(false);
        }
        void ClearPlacements()
        {
            foreach(var p in placements)if(p)Retire(p);
        }
        void DisposePlacements()
        {
            foreach(var part in baked.Values)Destroy(part);
            if(constructMaterial)Destroy(constructMaterial);
        }
    }
}
