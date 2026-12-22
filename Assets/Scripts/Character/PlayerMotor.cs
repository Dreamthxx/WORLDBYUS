using UnityEngine;
using UnityEngine.InputSystem;

namespace Boxsand
{
    [DefaultExecutionOrder(-10)]
    [RequireComponent(typeof(CharacterController))]
    public sealed class PlayerMotor : MonoBehaviour
    {
        [Header("Controls")]
        [SerializeField] Transform view;
        [SerializeField] InputActionReference move;
        [SerializeField] InputActionReference sprint;
        [SerializeField] InputActionReference jump;

        [Header("Locomotion")]
        [SerializeField, Min(0)] float walkSpeed = 5;
        [SerializeField, Min(0)] float runSpeed = 8.3f;
        [SerializeField, Min(1)] float acceleration = 74;
        [SerializeField, Min(1)] float braking = 98;
        [SerializeField, Min(1)] float turnSpeed = 1260;
        [SerializeField, Min(0)] float jumpHeight = 1.48f;
        [SerializeField, Min(1)] float gravity = 30;
        [SerializeField, Range(0, 1)] float airControl = .75f;
        [SerializeField, Min(0)] float jumpBuffer = .13f;
        [SerializeField, Min(0)] float coyoteTime = .1f;

        [Header("Levitation")]
        [SerializeField] float liftSpeed=5.6f, liftAcceleration=34, fuelSeconds=3.5f;
        public bool LimitedFlight { get; set; }
        public float Fuel { get; private set; }=1;
        public bool Flying { get; private set; }
        float hold, glide;

        [Header("Crouching")]
        [SerializeField] float crouchDepth = .45f;
        [SerializeField] float crouchSpeed = 2.35f;
        public float Crouch { get; private set; }
        public float Drop => Crouch * crouchDepth;
        float standingHeight;
        Vector3 standingCenter;

        [Header("Quick step")]
        [SerializeField, Min(.05f)] float dashTime = .145f;
        [SerializeField, Min(0)] float dashDistance = 3.35f;
        [SerializeField, Min(.2f)] float dashCooldown = .8f;
        public bool DashActive => dashLeft > 0;
        public float DashReady => Mathf.Clamp01(1 - (nextDash - Time.time) / dashCooldown);
        public float Speed { get; private set; }
        public bool Grounded => controller.isGrounded;
        public bool Sprinting { get; private set; }
        public bool OnIce { get; set; }
        public bool Shocked { get; set; }
        public bool Suspended { get; set; }
        internal bool Exploring,WaitingForGround;
        internal void Shift(Vector3 delta)
        {
            controller.enabled=false;transform.position+=delta;controller.enabled=true;
        }
        public float Landing { get; private set; }
        public Vector3 LocalVelocity => transform.InverseTransformDirection(velocity);
        public Vector3 Travel => controller.velocity;
        public bool Aiming => Time.time < faceUntil;
        public Vector3 BurstDirection => dashDirection;
        public event System.Action Dashed;

        CharacterController controller;
        Vector3 velocity, dashDirection, facing;
        float vertical, dashLeft, nextDash, faceUntil;
        float lastGrounded = float.NegativeInfinity;
        float lastJumpPressed = float.NegativeInfinity;
        bool airDash;

        void Awake()
        {
            controller = GetComponent<CharacterController>();
            standingHeight = controller.height;
            standingCenter = controller.center;
            if (!view && Camera.main) view = Camera.main.transform;
        }

        void UpdateStance(float dt)
        {
            bool low = Grounded && Keyboard.current?.cKey.isPressed == true;
            if (!low && Crouch > 0)
            {
                // Sweep only the volume above the current capsule. Ignore the player's layer.
                float radius = controller.radius - .01f;
                Vector3 top = transform.position + standingCenter + Vector3.up*(standingHeight*.5f-controller.radius);
                low = Physics.CheckCapsule(top-Vector3.up*Drop,top,radius,~((1<<gameObject.layer)|(1<<4)),QueryTriggerInteraction.Ignore);
            }
            float next = Mathf.MoveTowards(Crouch,low ? 1 : 0,dt*6.5f);
            if (Crouch == next) return;
            Crouch = next;
            controller.height = standingHeight-Drop;
            controller.center = standingCenter-Vector3.up*(Drop*.5f);
        }

        public void Relocate(Vector3 position)
        {
            controller.enabled=false;
            transform.SetPositionAndRotation(position,Quaternion.identity);
            controller.enabled=true;
            velocity=Vector3.zero;
            lastGrounded=lastJumpPressed=float.NegativeInfinity;
            vertical=dashLeft=faceUntil=nextDash=Landing=Speed=0;
            hold=glide=0; Fuel=1; Flying=airDash=Sprinting=OnIce=Shocked=false;
        }

        public void Face(Vector3 heading, float duration)
        {
            heading.y = 0;
            if (heading.sqrMagnitude < .001f) return;
            facing = heading.normalized;
            faceUntil = Time.time + duration;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (Suspended || WaitingForGround || dt <= 0f) return;
            if(!Exploring && transform.position.y < -8){Relocate(new Vector3(0,.1f,-5.47f));return;}
            var input = Vector2.ClampMagnitude(move.action.ReadValue<Vector2>(), 1);
            var yaw = Quaternion.Euler(0, view ? view.eulerAngles.y : 0, 0);
            var direction = yaw * new Vector3(input.x, 0, input.y);
            bool grounded = Grounded;
            UpdateStance(dt);
            if (grounded)
            {
                Fuel=Mathf.MoveTowards(Fuel,1,dt*.84f);
                glide=0;
                airDash = false;
                lastGrounded = Time.time;
                vertical = -2;
            }
            bool dash = Keyboard.current?.qKey.wasPressedThisFrame == true ||
                        Gamepad.current?.buttonEast.wasPressedThisFrame == true;
            if (dash && !Shocked && Time.time >= nextDash && (!airDash || Flying))
            {
                dashDirection = input.sqrMagnitude > .01f ? direction.normalized : yaw * Vector3.forward;
                dashLeft = dashTime;
                nextDash = Time.time + dashCooldown;
                airDash = !grounded;
                Dashed?.Invoke();
            }

            bool aiming = Aiming;
            Sprinting = sprint.action.IsPressed() && input.sqrMagnitude > .1f && !aiming && Crouch == 0 && !Shocked;
            var desired = direction * Mathf.Lerp(Sprinting ? runSpeed : walkSpeed,crouchSpeed,Crouch);
            bool stopping = input.sqrMagnitude < .001f || Vector3.Dot(direction, velocity) < 0;
            float response = (stopping ? braking : acceleration) * (grounded ? 1 : airControl);
            if(grounded && OnIce)response=stopping ? 3.2f : 10;
            if(Shocked){desired*=.28f;response=65;}
            velocity = Vector3.MoveTowards(velocity, desired, response * dt);

            var look = aiming ? facing : DashActive ? dashDirection : direction;
            if (look.sqrMagnitude > .001f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(look), turnSpeed * dt);

            if (jump.action.WasPressedThisFrame()) lastJumpPressed = Time.time;
            if (Time.time - lastJumpPressed <= jumpBuffer && Time.time - lastGrounded <= coyoteTime)
            {
                vertical = Mathf.Sqrt(2 * gravity * jumpHeight);
                lastGrounded = lastJumpPressed = float.NegativeInfinity;
            }
            bool thrust=jump.action.IsPressed();
            bool dive=!grounded && Keyboard.current?.cKey.isPressed==true;
            hold=thrust ? hold+dt : 0;
            Flying=!dive && thrust && (hold>.14f || !grounded && vertical<=0)
                && (!LimitedFlight || Fuel>0);
            float old=vertical;
            if(Flying)
            {
                glide=.23f;
                if(LimitedFlight)Fuel=Mathf.Max(0,Fuel-dt/fuelSeconds);
                float lift=liftSpeed*(sprint.action.IsPressed()?1.42f:1);
                vertical=Mathf.MoveTowards(vertical,lift,liftAcceleration*dt*(vertical<0?2:1));
                lastJumpPressed=float.NegativeInfinity;
            }
            else if(dive)
            {
                glide=0;
                vertical=Mathf.MoveTowards(vertical,-14,dt*69);
            }
            else
            {
                float g=gravity*(glide>0?.72f:vertical<0?1.48f:thrust?1:1.85f);
                glide=Mathf.Max(0,glide-dt);
                vertical=Mathf.Max(-26,vertical-g*dt);
            }
            float height=(old+vertical)*.5f*dt;
            // Integrate the dash curve across this frame, including the return to normal movement.
            float burst = Mathf.Min(dashLeft, dt);
            float a = dashLeft / dashTime;
            dashLeft -= burst;
            float b = dashLeft / dashTime;
            float travel = dashDistance * (a - b) * (.45f + .55f * (a + b));
            var delta = velocity * (dt - burst) + dashDirection * travel + Vector3.up * height;
            // Keep aerial dashes inside the circular practice deck.
            var horizontal=Vector3.ProjectOnPlane(transform.position+delta,Vector3.up);
            if(!Exploring && horizontal.sqrMagnitude>13.65f*13.65f)
                delta+=horizontal.normalized*13.65f-horizontal;
            var hits = controller.Move(delta);
            if ((hits & CollisionFlags.Above) != 0) vertical = Mathf.Min(vertical, 0);
            Speed = Vector3.ProjectOnPlane(controller.velocity, Vector3.up).magnitude;
            Landing = !grounded && Grounded ? Mathf.InverseLerp(3, 10, -vertical) : Mathf.MoveTowards(Landing, 0, dt * 6);
        }
    }
}
