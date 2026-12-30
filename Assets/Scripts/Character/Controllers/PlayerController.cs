using UnityEngine;
using UnityEngine.InputSystem;

namespace Boxsand
{
    [DisallowMultipleComponent]
    internal sealed class PlayerController : MonoBehaviour,IEntityController
    {
        [SerializeField] InputActionReference move,jump,sprint;
        [SerializeField] Transform view;
        internal EntityMotor Target {get;private set;}

        void Awake(){if(!view&&Camera.main)view=Camera.main.transform;}
        void OnDisable()=>Transfer(null);
        internal void Transfer(EntityMotor next)
        {
            if(Target)Target.Control(null);
            Target=next;
            if(next)next.Control(this);
        }
        internal Vector2 Axes=>move?Vector2.ClampMagnitude(move.action.ReadValue<Vector2>(),1):default;
        internal bool JumpHeld=>jump&&jump.action.IsPressed();
        internal bool SprintHeld=>sprint&&sprint.action.IsPressed();
        public EntityInput Read()
        {
            if(!isActiveAndEnabled)return default;
            var axes=Axes;
            var yaw=Quaternion.Euler(0,view?view.eulerAngles.y:0,0);
            return new EntityInput {
                direction=yaw*new Vector3(axes.x,0,axes.y),forward=yaw*Vector3.forward,
                jump=jump&&jump.action.WasPressedThisFrame(),held=JumpHeld,sprint=SprintHeld,
                crouch=Keyboard.current?.cKey.isPressed==true,
                slide=Keyboard.current?.cKey.wasPressedThisFrame==true,
                dash=Keyboard.current?.qKey.wasPressedThisFrame==true||Gamepad.current?.buttonEast.wasPressedThisFrame==true
            };
        }
    }
}
