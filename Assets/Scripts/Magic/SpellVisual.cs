using UnityEngine;

namespace Boxsand.Magic
{
    public sealed class SpellVisual : MonoBehaviour
    {
        [SerializeField] Renderer core;
        internal Material CoreMaterial=>core.sharedMaterial;
        [SerializeField] LineRenderer halo, orbit;
        [SerializeField] TrailRenderer trail;
        static readonly Color[] colors = {
            new(.43f,.74f,.70f), new(.91f,.48f,.29f), new(.52f,.78f,.87f), new(.71f,.59f,.88f),
            new(.49f,.39f,.62f), new(.92f,.75f,.43f), new(.58f,.79f,.56f), new(.29f,.62f,.77f), new(.72f,.70f,.64f)
        };
        public static Color Tint(Aspect a) => colors[(int)a];
        public static Aspect First(SpellRecipe recipe)
        {
            foreach (var n in recipe.nodes)
                if (n.IsBody || n.rune == Rune.Beam || n.rune is Rune.Blast or Rune.Flood or Rune.Build or Rune.Matter or Rune.Alter) return n.aspect;
            return Aspect.Arcane;
        }

        MeshRenderer mantle;
        MaterialPropertyBlock block;
        SpellLustre lightFalloff;
        bool zone,well,obscure;
        float surge,priorAge;
        int stored;
        internal void Stored(int count){
            if(stored!=count)surge=1;
            stored=count;
        }
        SpellTrails trails;
        SpellTrails.Path path;
        internal void LeaveTrail(){
            if(path==null)return;
            trails.Sample(path,transform.position);
            path.active=false;path=null;
        }
        internal void Begin(Aspect aspect,bool field,float radius,EffectStyle look=default,SpellTrails history=null,Vector3 direction=default){
            if(path!=null)path.active=false;
            trails=history;
            zone=field;
            priorAge=surge=stored=0;
            trail.Clear();
            core.enabled=trail.enabled=halo.enabled=orbit.enabled=false;
            if(!mantle)mantle=SpellWeave.Create(transform);
            block??=new MaterialPropertyBlock();
            block.Clear();
            var v=look.Resolve(aspect);
            path=zone?null:trails?.Begin(transform.position,radius,v);
            obscure=zone?v.area==AreaSkin.Well:v.heart==Heart.Husk;
            lightFalloff??=new SpellLustre(transform);
            lightFalloff.Set(Color.Lerp(v.Dark(aspect),v.Light(aspect),.61f));
            well=zone&&aspect==Aspect.Void&&v.area==AreaSkin.Well&&!look.Painted;
            if(well||!zone&&aspect==Aspect.Fire&&v.heart==Heart.Flame&&v.wake==Wake.Plume&&!look.Painted){
                SpellMantle.Attach(mantle,zone);
                block.SetFloat("_Style",well?4:1);
            }else{
                SpellWeave.Attach(mantle,v,zone);
                v.Paint(block,aspect);
            }
            Animate(0,direction,radius);
        }
        internal void Animate(float age,Vector3 forward,float radius){
            if(path!=null)trails.Sample(path,transform.position);
            var tr=mantle.transform;
            tr.rotation=zone?(well?Quaternion.identity:Quaternion.Euler(-90,0,0)):
                forward.sqrMagnitude<.001f?Quaternion.identity:Quaternion.LookRotation(forward);
            tr.localScale=Vector3.one*radius;
            block.SetFloat("_Phase",age);
            if(well){
                surge=Mathf.MoveTowards(surge,0,Mathf.Max(0,age-priorAge)*3.3f);
                block.SetFloat("_Charge",stored/24f);
                block.SetFloat("_Pulse",surge);
            }
            lightFalloff.Draw(zone?Mathf.Min(2.4f,radius*1.06f):Mathf.Min(radius*2.33f,1.16f),
                obscure?0:zone?.14f+.033f*Mathf.Sin(age*3):.42f+.06f*Mathf.Sin(age*11));
            priorAge=age;
            mantle.SetPropertyBlock(block);
        }
    }
}
