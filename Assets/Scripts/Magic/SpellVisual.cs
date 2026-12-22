using UnityEngine;

namespace Boxsand.Magic
{
    public sealed class SpellVisual : MonoBehaviour
    {
        [SerializeField] Renderer core;
        [SerializeField] LineRenderer halo, orbit;
        [SerializeField] TrailRenderer trail;
        static readonly Color[] colors = {
            new(.17f,.93f,1), new(1,.18f,.036f), new(.22f,.55f,1), new(.61f,.25f,1),
            new(.67f,.11f,1), new(1,.71f,.16f), new(.15f,1,.47f), new(.04f,.64f,1)
        };
        public static Color Tint(Aspect a) => colors[(int)a];
        public static Aspect First(SpellRecipe recipe)
        {
            foreach (var n in recipe.nodes)
                if (n.IsBody || n.rune == Rune.Beam || n.rune is Rune.Blast or Rune.Flood or Rune.Build or Rune.Matter or Rune.Alter) return n.aspect;
            return Aspect.Arcane;
        }

        MaterialPropertyBlock block;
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
            trail.startColor = c;
            trail.endColor = new Color(c.r,c.g,c.b,0);
            trail.startWidth = radius * 2.4f;
            trail.endWidth = 0;
            halo.startColor = halo.endColor = orbit.startColor = orbit.endColor = c;
            halo.widthMultiplier = field ? .1f : .04f;
            orbit.widthMultiplier = field ? .055f : .024f;
            Circle(halo, field ? 56 : 18);
            Circle(orbit, field ? 64 : 18, field ? 8 : aspect == Aspect.Storm ? 3 : 0);
            Animate(0, Vector3.forward, radius);
        }

        internal void Animate(float age, Vector3 forward, float radius)
        {
            float phase = age * (zone ? 58 : 270) + spin;
            float r = zone ? radius * .19f : radius;
            if (!zone && !Mathf.Approximately(trail.startWidth, radius * 2.4f))
                trail.startWidth = radius * 2.4f;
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
