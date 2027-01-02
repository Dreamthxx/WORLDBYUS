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
        [SerializeField] Vector2 pitchLimits = new(-89, 89);
        [SerializeField] float pitch = 2.5f;
        [SerializeField] float yaw = -4.5f;
        [SerializeField] float distance = 6.25f;
        [SerializeField] Vector2 zoomLimits = new(3.4f,9);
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
        internal enum Mode { Shoulder, Center, First }
        internal Mode Perspective { get; private set; }
        internal bool Observing { get; private set; }
        internal float KitchenWide {get;set;}
        bool kitchen;
        float savedPitch,savedYaw,savedFar,boardImpulse,boardSpeed;
        internal void KitchenView(bool active)
        {
            kitchen=active;
            boardImpulse=boardSpeed=0;
            if(active){
                StopObserving();savedPitch=pitch;savedYaw=yaw;
                savedFar=lens.farClipPlane;
                lens.farClipPlane=Mathf.Max(savedFar,245);
            }else{
                lens.farClipPlane=savedFar;
                ResetView(savedPitch,savedYaw);
            }
        }
        internal bool FirstPerson=>Perspective==Mode.First&&!External&&!kitchen;
        internal bool ShowHands=>FirstPerson&&first>.8f&&isActiveAndEnabled;
        bool External=>motor&&(motor.Piloting||motor.ViewAnchor.HasValue||motor.Vitals.Defeated);
        float shoulder,first,swim,returnYaw,returnPitch;
        float FocusLift=>pivotLift*(1-first)-(motor?motor.Drop:0)-swim*first*.64f;
        static float ViewDelta=>Time.captureDeltaTime>0?Time.captureDeltaTime:Time.unscaledDeltaTime;
        internal float MoveYaw=>Observing?returnYaw:yaw;
        internal string ViewLabel=>Perspective switch {
            Mode.First=>"1인칭",Mode.Center=>"3인칭 중앙",_=>"3인칭 어깨"
        };
        internal void Cycle(){
            if(kitchen)return;
            StopObserving();
            Perspective=(Mode)(((int)Perspective+1)%3);
            if(!Application.isBatchMode)PlayerPrefs.SetInt("Lab.Perspective",(int)Perspective);
        }
        internal void Zoom(float wheel){
            distance=Mathf.Clamp(distance-Mathf.Sign(wheel)*.55f,zoomLimits.x,zoomLimits.y);
            if(!Application.isBatchMode)PlayerPrefs.SetFloat("Lab.Distance",distance);
        }
        void StopObserving(){
            if(!Observing)return;
            yaw=returnYaw;pitch=returnPitch;Observing=false;
        }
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
            if(!Application.isBatchMode){
                Perspective=(Mode)Mathf.Clamp(PlayerPrefs.GetInt("Lab.Perspective",0),0,2);
                distance=Mathf.Clamp(PlayerPrefs.GetFloat("Lab.Distance",distance),zoomLimits.x,zoomLimits.y);
            }
        }

        void OnEnable()
        {
            if (!target) return;
            first=FirstPerson?1:0;
            shoulder=Perspective==Mode.Shoulder?1:0;
            swim=motor&&motor.Swimming?1:0;
            focus = target.position + Vector3.up*FocusLift;
            followVelocity = Vector3.zero;
            if(kitchen)focus+=Vector3.up*(5.6f-KitchenWide*.43f);
            boomLength = kitchen?distance+10.2f+KitchenWide*12.1f:distance;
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
            StopObserving();
            pitch=Mathf.Clamp(elevation,pitchLimits.x,pitchLimits.y);
            yaw=heading;
            focus=target.position+Vector3.up*FocusLift;
            followVelocity=Vector3.zero;
            kick=shock=tilt=zoom=boardImpulse=boardSpeed=0;
            if(kitchen){first=0;focus+=Vector3.up*5.6f;}
            boomLength=kitchen?distance+10.2f:distance;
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
            if(kitchen&&motor.Gate.Kitchen?.InIntro==true){
                Precision=false;motor.EyeHeading=null;return;
            }
            if(motor&&motor.Vitals.Defeated){StopObserving();return;}
            var keyboard=Keyboard.current;
            if(keyboard?.vKey.wasPressedThisFrame==true&&!External&&!kitchen)Cycle();
            bool observe=!FirstPerson&&!External&&keyboard?.altKey.isPressed==true;
            if(observe&&!Observing){
                returnYaw=yaw;returnPitch=pitch;Observing=true;
                motor.StopFacing();
            }else if(!observe)StopObserving();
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
            Precision = !Observing&&((captured && mouse != null && mouse.rightButton.isPressed) || pad?.leftTrigger.isPressed == true);
            bool stick = look.action.activeControl?.device is Gamepad;
            if ((captured && Time.frameCount > ignoreUntil) || stick)
            {
                var delta = look.action.ReadValue<Vector2>() * (Precision ? .62f : 1) * Sensitivity *
                    (stick ? stickSensitivity * ViewDelta : mouseSensitivity);
                yaw += delta.x;
                pitch = Mathf.Clamp(pitch - delta.y, pitchLimits.x, pitchLimits.y);
            }
            transform.rotation = Quaternion.Euler(pitch, yaw, 0);
            if (Precision && motor) motor.Face(Quaternion.Euler(0,yaw,0)*Vector3.forward, .08f);
            if(motor)motor.EyeHeading=FirstPerson?Quaternion.Euler(0,yaw,0)*Vector3.forward:null;
        }

        void LateUpdate()
        {
            if (!target) return;
            float dt = ViewDelta;
            first=Mathf.MoveTowards(first,FirstPerson?1:0,dt*5);
            shoulder=Mathf.MoveTowards(shoulder,Perspective==Mode.Shoulder?1:0,dt*5);
            swim=Mathf.MoveTowards(swim,motor&&motor.Swimming?1:0,dt*4);
            Vector3 desired = target.position + Vector3.up*FocusLift;
            if(kitchen)desired+=Vector3.up*(5.6f-KitchenWide*.43f+Mathf.Min(0,zoom)*.125f);
            if(motor&&motor.Piloting)desired=motor.Pilot.transform.position+Vector3.up*1.05f;
            if(motor&&motor.ViewAnchor.HasValue)desired=motor.ViewAnchor.Value;
            if(motor&&motor.Vitals.Defeated)
                desired=Vector3.Lerp(desired,motor.transform.position+Vector3.up*.65f,CollapseView);
            if (first>=1||(desired - focus).sqrMagnitude > 25) { focus = desired; followVelocity = Vector3.zero; }
            focus = Vector3.SmoothDamp(focus, desired, ref followVelocity, followTime, Mathf.Infinity, dt);
            PositionCamera(dt);
            if(kitchen&&motor.Gate.Kitchen is {InIntro:true} scene)scene.FrameIntro(lens,Feedback);
        }

        float CollapseView=>motor ? Mathf.SmoothStep(0,1,Mathf.InverseLerp(.08f,1.15f,motor.FallAge)):0;
        void PositionCamera(float dt)
        {
            float fall=CollapseView;
            float wide=kitchen?KitchenWide:0;
            float elevation=Mathf.Clamp(pitch+wide*42.35f,-89,89);
            transform.rotation = Quaternion.Euler(Mathf.Lerp(elevation,28,fall), yaw, 0);
            float reach=kitchen?distance+10.2f+wide*12.1f:distance;
            Vector3 offset = -transform.forward * Mathf.Lerp(reach,4.7f,fall) + transform.right * shoulderOffset*shoulder*(1-fall);
            float limit = offset.magnitude;
            Vector3 back = offset.normalized;
            if (first<1&&Physics.SphereCast(focus, clearance, back, out RaycastHit hit, limit, obstacles, QueryTriggerInteraction.Ignore))
                limit = Mathf.Max(.05f, hit.distance - .05f);
            boomLength = Mathf.Min(limit, Mathf.Lerp(boomLength, limit, 1 - Mathf.Exp(-14 * dt)));
            transform.position = focus + back * (boomLength*(1-Mathf.SmoothStep(0,1,first)));
            bool tooClose = first>.8f||(transform.position - target.position).sqrMagnitude < hidePlayerDistance * hidePlayerDistance;
            int mask = tooClose ? lens.cullingMask & ~playerMask : lens.cullingMask | playerMask;
            if (lens.cullingMask != mask) lens.cullingMask = mask;
            float desired = Precision ? -10 : motor && motor.DashActive ? 7 : motor && motor.Sprinting ? 3 : 0;
            zoom = Mathf.Lerp(zoom, desired, 1 - Mathf.Exp(-14 * dt));
            lens.fieldOfView = baseFov + zoom + (kitchen ? 17 : 0);
        }

        // The input ray is sampled before this short, non-accumulating visual impulse.
        public void Recoil() => kick = Precision ? .32f : .5f;
        public void Impact(float power)
        {
            if(kitchen)boardSpeed-=power*1.55f;
            shock = Mathf.Max(shock, power);
            tilt = -Mathf.Sign(tilt + .00001f) * shock;
        }
        public void ApplyFeedback()
        {
            float dt = ViewDelta;
            float weight = Feedback * (Precision ? .55f : 1);
            float landing = motor ? motor.Landing : 0;
            if(kitchen){
                // Damped recoil in metres. Apply only after sampling the aim ray.
                float decay=Mathf.Exp(-6*dt),s=Mathf.Sin(19*dt),c=Mathf.Cos(19*dt);
                float next=decay*(boardImpulse*c+(boardSpeed+6*boardImpulse)*s/19);
                boardSpeed=decay*(boardSpeed*c-(6*boardSpeed+397*boardImpulse)*s/19);
                boardImpulse=next;
                transform.position+=Vector3.up*(weight*boardImpulse);
            }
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
            StopObserving();
            if(motor)motor.EyeHeading=null;
            captured = Precision = false;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            if (lens&&!FirstPerson) lens.cullingMask |= playerMask;
        }
    }
}
