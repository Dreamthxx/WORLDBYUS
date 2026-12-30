using UnityEngine;
using UnityEngine.InputSystem;

namespace Boxsand
{
    [DefaultExecutionOrder(-50)]
    [RequireComponent(typeof(Camera))]
    public sealed class OrbitCamera : MonoBehaviour
    {
        [SerializeField] Transform target;
        [SerializeField] InputActionReference look;
        [SerializeField] float mouseSensitivity = .12f;
        [SerializeField] float stickSensitivity = 145f;
        [SerializeField] Vector2 pitchLimits = new(-30, 68);
        [SerializeField] float pitch = 2.5f;
        [SerializeField] float yaw = -4.5f;
        [SerializeField] float distance = 6.25f;
        [SerializeField, Range(0, 1.5f)] float shoulderOffset = 1.05f;
        [SerializeField] float pivotLift = .34f;
        [SerializeField, Min(0)] float followTime = .038f;
        [SerializeField] LayerMask obstacles = 1;
        [SerializeField, Min(.05f)] float clearance = .22f;
        [SerializeField, Min(0)] float hidePlayerDistance = 1.3f;

        Camera lens;
        HumanMotor motor;
        Vector3 focus, followVelocity;
        float boomLength, baseFov, zoom;
        int playerMask, ignoreUntil;
        bool captured;
        public bool FreeAim { get; set; }
        public bool Precision { get; private set; }
        internal bool ToolsOpen { get; private set; }
        internal bool PointerBlocked { get; set; }
        public bool CanFire => !PointerBlocked && Time.frameCount > ignoreUntil && (FreeAim || captured || ToolsOpen);
        internal void ToolCursor(bool visible)
        {
            ToolsOpen=visible;
            Capture(!visible&&!FreeAim);
        }
        public float Sensitivity { get; set; } = 1;
        public float Feedback { get; set; } = 1;
        float kick, shock, tilt;

        void Awake()
        {
            lens = GetComponent<Camera>();
            baseFov = lens.fieldOfView;
            playerMask = lens.cullingMask & LayerMask.GetMask("Player");
            if (target) motor = target.GetComponentInParent<HumanMotor>();
        }

        void OnEnable()
        {
            if (!target) return;
            focus = target.position + Vector3.up * (pivotLift - (motor ? motor.Drop : 0));
            followVelocity = Vector3.zero;
            boomLength = distance;
            PositionCamera(0);
            Capture(!FreeAim&&!ToolsOpen);
        }

        // Shift positions only. The follow velocity, orbit and zoom survive world rebasing.
        internal void Shift(Vector3 delta)
        {
            focus+=delta;
            transform.position+=delta;
        }

        public void ResetView(float elevation=2.5f,float heading=-4.5f)
        {
            pitch=elevation;
            yaw=heading;
            focus=target.position+Vector3.up*(pivotLift-motor.Drop);
            followVelocity=Vector3.zero;
            kick=shock=tilt=zoom=0;
            boomLength=distance;
            PositionCamera(0);
        }

        void Capture(bool active)
        {
            captured = active && Application.isFocused;
            Cursor.lockState = captured ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !captured && (ToolsOpen || !FreeAim || !isActiveAndEnabled || !Application.isFocused);
            ignoreUntil = Time.frameCount;
        }

        void Update()
        {
            if(motor&&motor.Vitals.Defeated)return;
            var mouse = Mouse.current;
            if (captured && Cursor.lockState != CursorLockMode.Locked) Capture(false);
            if (Time.frameCount > ignoreUntil && Keyboard.current?.escapeKey.wasPressedThisFrame == true) { Capture(false); return; }
            if (mouse != null)
            {
                if (!PointerBlocked && !captured && (mouse.rightButton.wasPressedThisFrame || (!FreeAim && !ToolsOpen && mouse.leftButton.wasPressedThisFrame)))
                    Capture(true);
                if ((FreeAim || ToolsOpen) && captured && !mouse.rightButton.isPressed) Capture(false);
            }

            var pad = Gamepad.current;
            Precision = (captured && mouse != null && mouse.rightButton.isPressed) || pad?.leftTrigger.isPressed == true;
            bool stick = look.action.activeControl?.device is Gamepad;
            if ((captured && Time.frameCount > ignoreUntil) || stick)
            {
                var delta = look.action.ReadValue<Vector2>() * (Precision ? .62f : 1) * Sensitivity *
                    (stick ? stickSensitivity * Time.unscaledDeltaTime : mouseSensitivity);
                yaw += delta.x;
                pitch = Mathf.Clamp(pitch - delta.y, pitchLimits.x, pitchLimits.y);
            }
            transform.rotation = Quaternion.Euler(pitch, yaw, 0);
            if (Precision && motor) motor.Face(transform.forward, .08f);
        }

        void LateUpdate()
        {
            if (!target) return;
            float dt = Time.unscaledDeltaTime;
            Vector3 desired = target.position + Vector3.up * (pivotLift - (motor ? motor.Drop : 0));
            if(motor&&motor.Piloting)desired=motor.Pilot.transform.position+Vector3.up*1.05f;
            if(motor&&motor.ViewAnchor.HasValue)desired=motor.ViewAnchor.Value;
            if(motor&&motor.Vitals.Defeated)
                desired=Vector3.Lerp(desired,motor.transform.position+Vector3.up*.65f,CollapseView);
            if ((desired - focus).sqrMagnitude > 25) { focus = desired; followVelocity = Vector3.zero; }
            focus = Vector3.SmoothDamp(focus, desired, ref followVelocity, followTime, Mathf.Infinity, dt);
            PositionCamera(dt);
        }

        float CollapseView=>motor ? Mathf.SmoothStep(0,1,Mathf.InverseLerp(.08f,1.15f,motor.FallAge)):0;
        void PositionCamera(float dt)
        {
            float fall=CollapseView;
            transform.rotation = Quaternion.Euler(Mathf.Lerp(pitch,28,fall), yaw, 0);
            Vector3 offset = -transform.forward * Mathf.Lerp(distance,4.7f,fall) + transform.right * shoulderOffset*(1-fall);
            float limit = offset.magnitude;
            Vector3 back = offset.normalized;
            if (Physics.SphereCast(focus, clearance, back, out RaycastHit hit, limit, obstacles, QueryTriggerInteraction.Ignore))
                limit = Mathf.Max(.05f, hit.distance - .05f);
            boomLength = Mathf.Min(limit, Mathf.Lerp(boomLength, limit, 1 - Mathf.Exp(-14 * dt)));
            transform.position = focus + back * boomLength;
            bool tooClose = (transform.position - target.position).sqrMagnitude < hidePlayerDistance * hidePlayerDistance;
            int mask = tooClose ? lens.cullingMask & ~playerMask : lens.cullingMask | playerMask;
            if (lens.cullingMask != mask) lens.cullingMask = mask;
            float desired = Precision ? -10 : motor && motor.DashActive ? 7 : motor && motor.Sprinting ? 3 : 0;
            zoom = Mathf.Lerp(zoom, desired, 1 - Mathf.Exp(-14 * dt));
            lens.fieldOfView = baseFov + zoom;
        }

        // The input ray is sampled before this short, non-accumulating visual impulse.
        public void Recoil() => kick = Precision ? .32f : .5f;
        public void Impact(float power)
        {
            shock = Mathf.Max(shock, power);
            tilt = -Mathf.Sign(tilt + .00001f) * shock;
        }
        public void ApplyFeedback()
        {
            float dt = Time.unscaledDeltaTime;
            float weight = Feedback * (Precision ? .55f : 1);
            float landing = motor ? motor.Landing : 0;
            transform.localRotation *= Quaternion.Euler(new Vector3(-kick - .27f*shock + .65f*landing, .16f*tilt, .46f*tilt) * weight);
            transform.position -= transform.forward * (weight * (.13f*kick + .06f*shock));
            lens.fieldOfView += weight * shock * .9f;
            kick *= Mathf.Exp(-dt*19);
            shock *= Mathf.Exp(-dt*20);
            tilt *= Mathf.Exp(-dt*15);
        }

        void OnApplicationFocus(bool focused)
        {
            if (!focused) Capture(false);
            else if (enabled) Capture(!FreeAim&&!ToolsOpen);
        }

        void OnDisable()
        {
            captured = Precision = false;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            if (lens) lens.cullingMask |= playerMask;
        }
    }
}
