using UnityEngine;

namespace Boxsand
{
    // World-space movement intent. A controller may request a velocity instead
    // of a directional input. Collision and permitted actions belong to the body.
    internal struct EntityInput
    {
        internal Vector3 direction,forward;
        internal bool jump,held,sprint,crouch,slide,dash;
        internal Vector3? velocity;
        internal Vector3 Desired(float speed)=>velocity??direction*speed;
    }

    internal interface IEntityController
    {
        EntityInput Read();
    }

    internal sealed class SkillController : IEntityController
    {
        internal Magic.LuaCast owner;
        internal Vector3 velocity;
        public EntityInput Read()=>new EntityInput{velocity=new Vector3(velocity.x,0,velocity.z)};
    }
}
