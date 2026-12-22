using UnityEngine;
using Boxsand.Magic;

namespace Boxsand.Environment
{
    // Shared game-scale material properties. Density is relative to water.
    // Instance state (fill, heat, charge and remaining fuel) travels separately.
    internal readonly struct MatterRule
    {
        public readonly float density, friction, rebound, conductivity;
        public readonly int ignition, fuel, melt, strength, resistance;
        public readonly bool conductor;
        public MatterRule(float density,float friction,float rebound,float conductivity,
            int strength=0,int resistance=0,int ignition=32767,int fuel=0,int melt=32767,bool conductor=false)
        {
            this.density=density;this.friction=friction;this.rebound=rebound;this.conductivity=conductivity;
            this.strength=strength;this.resistance=resistance;this.ignition=ignition;
            this.fuel=fuel;this.melt=melt;this.conductor=conductor;
        }
    }

    internal static class MatterRules
    {
        static readonly MatterRule[] rules={
            new(1,.12f,.04f,.35f,conductor:true),                  // water
            new(.78f,.33f,.03f,.14f,ignition:160,fuel:68),         // oil
            new(2.8f,.78f,.01f,.6f),                              // lava
            new(1.18f,.17f,.05f,.37f,conductor:true),             // acid
            new(1.6f,.76f,.07f,.12f,38,8,melt:900),              // sand / soil
            new(2.4f,.28f,.26f,.22f,24,5,melt:1400),             // glass
            new(7.8f,.25f,.41f,.92f,165,62,melt:1500,conductor:true),
            new(.85f,.67f,.06f,.09f,ignition:160,fuel:3),        // powder
            new(.003f,.05f,0,.07f,ignition:160,fuel:2),           // fuel gas
            new(.001f,.02f,0,.13f),                               // steam
            new(.002f,.05f,0,.06f),                               // smoke
            new(.92f,.04f,.23f,.48f,37,8,melt:0),                // ice
            new(2.6f,.52f,.24f,.29f,95,35,melt:1300),            // stone
            new(.62f,.42f,.33f,.13f,55,12,200,57)                 // timber
        };
        internal static ref readonly MatterRule Get(Medium m)=>ref rules[(int)m];
        internal static Medium Kind(Substance s)=>s switch{
            Substance.Timber=>Medium.Wood,Substance.Soil=>Medium.Sand,_=>Medium.Rock
        };

        internal static bool Motion(Process p)=>p is Process.Push or Process.Pull or Process.Invert
            or Process.Halt or Process.Accelerate or Process.Reflect or Process.Launch or Process.Gravity;

        internal static Vector3 Adjust(Vector3 velocity,Vector3 offset,Vector3 forward,Process p,float strength,float density)
        {
            float impulse=Mathf.Clamp(strength,0,16)/Mathf.Sqrt(Mathf.Clamp(density,.42f,4f));
            Vector3 radial=offset.sqrMagnitude>.001f?offset.normalized:forward.normalized;
            var v=p switch {
                Process.Push=>velocity+radial*impulse,
                Process.Pull=>velocity-radial*impulse,
                Process.Launch=>forward.normalized*impulse,
                Process.Accelerate=>velocity*Mathf.Clamp(strength,.1f,5),
                Process.Reflect=>-velocity,
                _=>velocity
            };
            return Vector3.ClampMagnitude(v,15);
        }
    }
}
