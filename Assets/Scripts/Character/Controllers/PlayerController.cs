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

        internal bool Typing {get;set;}
        OrbitCamera orbit;
        void Awake(){
            if(!view&&Camera.main)view=Camera.main.transform;
            if(view)orbit=view.GetComponent<OrbitCamera>();
        }
        void OnDisable()=>Transfer(null);
        internal void Transfer(EntityMotor next)
        {
            if(Target)Target.Control(null);
            Target=next;
            if(next)next.Control(this);
        }
        internal Vector2 Axes=>!Typing&&move?Vector2.ClampMagnitude(move.action.ReadValue<Vector2>(),1):default;
        internal bool JumpHeld=>!Typing&&jump&&jump.action.IsPressed();
        internal bool SprintHeld=>!Typing&&sprint&&sprint.action.IsPressed();
        public EntityInput Read()
        {
            if(Typing||!isActiveAndEnabled)return default;
            var axes=Axes;
            var yaw=Quaternion.Euler(0,orbit?orbit.MoveYaw:view?view.eulerAngles.y:0,0);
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
