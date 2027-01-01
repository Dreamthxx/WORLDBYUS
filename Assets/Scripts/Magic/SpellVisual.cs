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
        void PrepareMantle(){
            if(!mantle){
                var child=new GameObject("Spell volume"){layer=gameObject.layer};
                child.transform.SetParent(transform,false);
                child.AddComponent<MeshFilter>();
                mantle=child.AddComponent<MeshRenderer>();
                mantle.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                mantle.receiveShadows=false;
            }
            SpellMantle.Attach(mantle,zone);
        }
        float surge;
        int stored;
        internal void Stored(int count){
            if(stored!=count)surge=1;
            stored=count;
        }
        bool zone;
        Aspect style;
        float spin;

        public static void Circle(LineRenderer line, int steps, int teeth = 0)
        {
            line.loop = true;
            line.useWorldSpace = false;
            line.positionCount = steps;
            for (int i = 0; i < steps; i++)
            {
                float a = Mathf.PI * 2 * i / steps;
                float r = teeth > 0 && i % teeth == 0 ? .79f : 1;
                line.SetPosition(i, new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r));
            }
        }

        internal void ClearTrail()=>trail.Clear();
        internal void Begin(Aspect aspect, bool field, float radius)
        {
            zone = field;
            style = aspect;
            spin = Random.value * 360;
            var c = Tint(style);
            block ??= new MaterialPropertyBlock();
            block.SetColor("_Tint", c);
            block.SetFloat("_Style", (float)style);
            core.SetPropertyBlock(block);
            trail.Clear();
            trail.emitting = !field;
            trail.time = style == Aspect.Fire ? .28f : .18f;
            trail.startColor = new Color(c.r,c.g,c.b,.66f);
            trail.endColor = new Color(c.r,c.g,c.b,0);
            trail.startWidth = radius * 1.33f;
            trail.endWidth = 0;
            halo.startColor = halo.endColor = orbit.startColor = orbit.endColor = c;
            halo.enabled=field||radius>.26f;
            orbit.enabled=field;
            halo.widthMultiplier = field ? .064f : .026f;
            orbit.widthMultiplier = field ? .035f : .018f;
            Circle(halo, field ? 56 : 18);
            Circle(orbit, field ? 64 : 18, field ? 8 : aspect == Aspect.Storm ? 3 : 0);
            surge=0;stored=0;
            bool custom=field?aspect==Aspect.Void:aspect==Aspect.Fire;
            if(custom){
                PrepareMantle();
                halo.enabled=field;orbit.enabled=false;
                trail.emitting=false;
            }
            core.enabled=!custom;
            if(mantle)mantle.enabled=custom;
            Animate(0, Vector3.forward, radius);
        }

        internal void Animate(float age, Vector3 forward, float radius)
        {
            if(mantle&&mantle.enabled){
                mantle.transform.rotation=zone||forward.sqrMagnitude<.001f?Quaternion.identity:Quaternion.LookRotation(forward);
                mantle.transform.localScale=Vector3.one*radius;
                block.SetFloat("_Phase",age);
                if(zone){
                    halo.transform.localRotation=Quaternion.identity;
                    halo.transform.localScale=Vector3.one*radius;
                    halo.widthMultiplier=.014f+.021f*surge;
                    surge=Mathf.MoveTowards(surge,0,Time.deltaTime*3.3f);
                }
                block.SetFloat("_Charge",stored/24f);
                block.SetFloat("_Pulse",surge);
                mantle.SetPropertyBlock(block);
                return;
            }
            float phase = age * (zone ? 58 : 270) + spin;
            float r = zone ? radius * .19f : radius;
            if (!zone && !Mathf.Approximately(trail.startWidth, radius * 1.33f))
                trail.startWidth = radius * 1.33f;
            Vector3 size = style switch
            {
                Aspect.Frost => new Vector3(.68f,.68f,2.6f),
                Aspect.Sun => new Vector3(.57f,.57f,3.3f),
                Aspect.Fire => new Vector3(1,1,1.43f),
                Aspect.Wind => new Vector3(2.1f,.25f,.8f),
                _ => Vector3.one
            };
            core.transform.localScale = size * (2*r);
            if (forward.sqrMagnitude > .01f) core.transform.rotation = Quaternion.LookRotation(forward);
            halo.transform.localScale = Vector3.one * radius * (zone ? 1 : 1.36f);
            orbit.transform.localScale = Vector3.one * radius * (zone ? .85f : 1.19f);
            halo.transform.localRotation = Quaternion.Euler(zone ? 12 : phase, phase, zone ? 9 : 34);
            orbit.transform.localRotation = Quaternion.Euler(zone ? 81 : -phase, -phase, 56);
        }
    }
}
