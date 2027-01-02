using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Boxsand.Magic;

namespace Boxsand
{
    [DefaultExecutionOrder(-100)]
    public sealed class LabControls : MonoBehaviour
    {
        [SerializeField] OrbitCamera orbit;
        [SerializeField] SpellWorld world;
        [SerializeField] SpellBook book;
        [SerializeField] SpellCaster caster;
        [SerializeField] SpellWorkshop workshop;
        public bool Editing { get; private set; }
        public bool Mapping { get; private set; }
        internal bool ChoosingWorld { get; private set; }
        internal bool Readouts { get; private set; }
        internal void ToggleReadouts()=>Readouts=!Readouts;
        internal bool Diagnostics {get;set;}
        internal bool Outlines {get=>outlines.Enabled;set=>outlines.Enabled=value;}
        internal float Rate=>rate;
        internal void SetRate(float value)
        {
            rate=value;
            paused=false;
            resumeAt=0;
            if(!HelpOpen)Time.timeScale=rate;
            RefreshLimit();
        }
        internal void PauseSimulation()
        {
            paused=true;
            step=-1;
            caster.Cancel();
            Time.timeScale=0;
            RefreshLimit();
        }
        internal void StepSimulation()
        {
            if(paused)step=Time.frameCount+1;
        }
        internal void EndPractice()
        {
            if(workshop.EndDuel()&&DeathOpen)ResumePlay();
        }
        internal void Worlds(bool open)
        {
            ChoosingWorld=open;
            SyncMenu();
        }
        internal enum Menu { Play, Title, Pause }
        internal Menu ScreenMenu { get; private set; }
        internal bool InMenu => ScreenMenu!=Menu.Play;
        internal void Navigate(Menu next)
        {
            ScreenMenu=next;
            ChoosingWorld=false;
            if(DeathOpen){
                DeathOpen=false;
                downTime=resumeAt=0;
                workshop.ShowDeath(false);
            }
            if(next==Menu.Title){
                paused=false;
                rate=1;
                resumeAt=0;
            }
            SyncMenu();
        }
        bool Modal => InMenu||Editing||HelpOpen||Mapping||ChoosingWorld||DeathOpen;
        public bool HelpOpen { get; private set; }
        internal bool DeathOpen {get;private set;}
        float downTime;
        public OrbitCamera CameraRig => orbit;
        public bool HitPause { get; set; } = true;
        public bool Paused => paused;
        float rate = 1, resumeAt, lastFreeze = -1;
        bool paused,panelPress;
        int step = -1;

        internal bool LowPower {get;private set;}
        int originalLimit,scaledHeight;
        UniversalRenderPipelineAsset pipeline;
        float originalScale;
        internal static float PowerScale(float original,int height)=>
            Mathf.Min(original,720f/Mathf.Max(1,height));

        void RefreshScale()
        {
            if(!pipeline)return;
            scaledHeight=Screen.height;
            // Only reduce the 3D render target. Never change the display mode.
            pipeline.renderScale=LowPower?PowerScale(originalScale,scaledHeight):originalScale;
        }
        Frontier.ContourPass outlines;
        WaterView waterView;
        internal static int FrameLimit(bool focused,bool menu,bool lowPower)=>
            !focused?15:menu||lowPower?30:60;
        void RefreshLimit(bool? focused=null)
        {
            if(Application.isBatchMode)return;
            int target=FrameLimit(focused??Application.isFocused,Modal||paused,LowPower);
            if(Application.targetFrameRate!=target)Application.targetFrameRate=target;
        }
        internal void SetLowPower(bool value){LowPower=value;RefreshLimit();RefreshScale();}
        void OnEnable()
        {
            originalLimit=Application.targetFrameRate;
            pipeline=GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if(pipeline){
                originalScale=pipeline.renderScale;
                RefreshScale();
            }
            RefreshLimit();
            outlines=new Frontier.ContourPass(caster.View);
            waterView=new WaterView(caster.View,caster);
        }
        void OnApplicationFocus(bool focused){if(isActiveAndEnabled)RefreshLimit(focused);}
        void Awake()
        {
            LowPower=!Application.isBatchMode&&PlayerPrefs.GetInt("Lab.LowPower",0)==1;
            orbit.Sensitivity = PlayerPrefs.GetFloat("Lab.Sensitivity",1);
            orbit.Feedback = PlayerPrefs.GetFloat("Lab.Feedback",.78f);
            orbit.FreeAim = PlayerPrefs.GetInt("Lab.FreeAim",0) == 1;
            HitPause = PlayerPrefs.GetInt("Lab.HitPause",1) == 1;
            world.Struck += OnStrike;
        }

        void Start()
        {
            world.Effects.Gain = PlayerPrefs.GetFloat("Lab.Volume", 1);
            caster.Motor.LimitPracticeFlight=PlayerPrefs.GetInt("Lab.LimitedFlight",1)==1;
            caster.Motor.Effects=world.Effects;
            caster.Motor.Dashed += OnDash;
            caster.Motor.Struck += OnHurt;
            caster.Motor.Scorched += OnBurn;
        }

        void OnDash() => world.Effects.Dash(caster.Motor.transform.position + Vector3.up*.25f);

        void OnStrike(TrainingTarget target, bool direct)
        {
            orbit.Impact(direct ? 1 : .42f);
            if(direct)HitStop(.034f);
        }
        void OnBurn(){
            workshop.Ink.Burn();
            world.Effects.Scorch();
        }
        void OnHurt(Vector3 point,Vector3 stroke,float power,Vector3 source)
        {
            workshop.Ink.Hurt(source,point,power,caster.View);
            orbit.Impact(.82f+.78f*power);
            world.Effects.BodyHit(point,stroke,power);
            HitStop(.037f+.031f*power);
        }
        void HitStop(float seconds)
        {
            if (!HitPause || paused || rate != 1 || Time.unscaledTime - lastFreeze < .28f) return;
            lastFreeze = Time.unscaledTime;
            resumeAt = lastFreeze + seconds;
            Time.timeScale = .1f;
        }

        void OnDestroy()
        {
            if (world) world.Struck -= OnStrike;
            if (caster && caster.Motor){
                caster.Motor.Dashed -= OnDash;
                caster.Motor.Struck -= OnHurt;
                caster.Motor.Scorched -= OnBurn;
            }
        }

        void OnDisable()
        {
            outlines?.Dispose();outlines=null;
            waterView?.Dispose();waterView=null;
            if(!Application.isBatchMode)Application.targetFrameRate=originalLimit;
            if(pipeline)pipeline.renderScale=originalScale;
            Time.timeScale = 1;
            if(orbit){orbit.Typing=false;orbit.enabled=true;}
            if(caster&&caster.Motor&&caster.Motor.InputDriver)caster.Motor.InputDriver.Typing=false;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        public void Edit(bool value)
        {
            HelpOpen = false;
            Editing = value;
            SyncMenu();
        }

        public void Help(bool value)
        {
            HelpOpen = value;
            if (!value)
            {
                PlayerPrefs.SetFloat("Lab.Sensitivity",orbit.Sensitivity);
                PlayerPrefs.SetFloat("Lab.Feedback",orbit.Feedback);
                PlayerPrefs.SetFloat("Lab.ScreenInk",workshop.Ink.Gain);
                PlayerPrefs.SetInt("Lab.FreeAim",orbit.FreeAim ? 1 : 0);
                PlayerPrefs.SetInt("Lab.LimitedFlight",caster.Motor.LimitPracticeFlight?1:0);
                PlayerPrefs.SetInt("Lab.HitPause",HitPause ? 1 : 0);
                PlayerPrefs.SetFloat("Lab.Volume", world.Effects.Gain);
                PlayerPrefs.SetInt("Lab.LowPower",LowPower?1:0);
                PlayerPrefs.Save();
            }
            SyncMenu();
        }

        internal void Map(bool open)
        {
            if(open&&(!workshop.CanMap||Editing||HelpOpen))return;
            Mapping=open;SyncMenu();
        }

        void SyncMenu()
        {
            bool menu = Modal;
            caster.Cancel();
            caster.Motor.Suspended = menu;
            orbit.enabled = !menu;
            workshop.Show(Editing);
            workshop.ShowHelp(HelpOpen);
            workshop.ShowAtlas(Mapping);
            workshop.ShowWorlds(ChoosingWorld);
            workshop.ShowMenu(ScreenMenu,HelpOpen||ChoosingWorld);
            Time.timeScale = menu || paused ? 0 : rate;
            RefreshLimit();
        }

        internal void Retry()
        {
            if(!DeathOpen)return;
            world.Clear();
            workshop.ReturnToSpawn();
            ResumePlay();
        }

        void ResumePlay()
        {
            DeathOpen=false;
            downTime=resumeAt=0;
            workshop.ShowDeath(false);
            SyncMenu();
        }

        void Defeat(Keyboard keyboard)
        {
            if(DeathOpen){
                if(keyboard?.rKey.wasPressedThisFrame==true)Retry();
                return;
            }
            caster.Cancel();
            paused=false;
            rate=1;
            Time.timeScale=Time.unscaledTime<resumeAt?.1f:1;
            downTime+=Time.unscaledDeltaTime;
            // Airborne deaths land before the collapse. Never trap a falling player.
            if(caster.Motor.FallAge<1.18f&&downTime<6)return;
            DeathOpen=true;
            SyncMenu();
            workshop.ShowDeath(true);
        }

        void Update()
        {
            if(LowPower&&Screen.height!=scaledHeight)RefreshScale();
            bool typing=!Modal&&workshop.EnteringPosition;
            orbit.Typing=typing;
            if(caster.Motor.InputDriver)caster.Motor.InputDriver.Typing=typing;
            var k = Keyboard.current;
            var pad = Gamepad.current;
            if(ChoosingWorld){
                if(k?.escapeKey.wasPressedThisFrame==true)workshop.CancelWorlds();
                return;
            }
            if(InMenu){
                bool back=k?.escapeKey.wasPressedThisFrame==true;
                if(HelpOpen){
                    if(back||k?.f1Key.wasPressedThisFrame==true)Help(false);
                }else if(back)workshop.MenuBack();
                else if(k?.f1Key.wasPressedThisFrame==true)Help(true);
                return;
            }
            if(caster.Motor.Vitals.Defeated){Defeat(k);return;}
            if(typing){
                if(k?.escapeKey.wasPressedThisFrame==true)workshop.EndPositionInput();
                k=null;
            }
            if(!Editing&&!HelpOpen&&k?.f3Key.wasPressedThisFrame==true)ToggleReadouts();
            if(Mapping){
                if(!workshop.CanMap||k!=null&&(k.escapeKey.wasPressedThisFrame||k.mKey.wasPressedThisFrame))Map(false);
                else if(k?.spaceKey.wasPressedThisFrame==true)workshop.MapHome();
                return;
            }
            if(!Editing&&!HelpOpen&&workshop.CanMap&&k?.mKey.wasPressedThisFrame==true){Map(true);return;}
            if (k != null && (k.f1Key.wasPressedThisFrame || HelpOpen && k.escapeKey.wasPressedThisFrame))
            {
                Help(!HelpOpen);
                return;
            }
            if (HelpOpen) return;
            if (k != null && (k.tabKey.wasPressedThisFrame || Editing && k.escapeKey.wasPressedThisFrame))
            {
                Edit(!Editing);
                return;
            }
            if (Editing) return;
            if(k?.escapeKey.wasPressedThisFrame==true){
                if(!orbit.ReleaseToolLook())Navigate(Menu.Pause);
                return;
            }

            const int slots = SpellBook.SlotCount;
            int slot = book.Slot;
            var mouse=Mouse.current;
            // UI callbacks run after this Update. Latch a press through release
            // so dragging off the panel cannot start a spell or capture the view.
            bool over=orbit.ToolsOpen&&!orbit.LookingWithTools&&mouse!=null&&Cursor.lockState!=CursorLockMode.Locked&&
                workshop.OverTools(mouse.position.ReadValue());
            if(!over&&mouse?.rightButton.wasPressedThisFrame==true&&typing)workshop.EndPositionInput();
            if(mouse==null||!mouse.leftButton.isPressed&&!mouse.rightButton.isPressed)panelPress=false;
            else if(over&&(mouse.leftButton.wasPressedThisFrame||mouse.rightButton.wasPressedThisFrame))panelPress=true;
            orbit.PointerBlocked=world.PointerBlocked=over||panelPress;
            float wheel = orbit.PointerBlocked?0:mouse?.scroll.ReadValue().y??0;
            if(wheel!=0&&k?.altKey.isPressed==true){
                if(!orbit.FirstPerson)orbit.Zoom(wheel);
                wheel=0;
            }
            if (wheel != 0) slot = (slot + (wheel < 0 ? 1 : slots-1)) % slots;
            if (k != null)
            {
                for (int i = 0; i < slots; i++)
                    if (k[(Key)((int)Key.Digit1 + i)].wasPressedThisFrame) slot = i;
                if(!paused&&!caster.Motor.Piloting&&!caster.Motor.Vitals.Defeated){
                    for(int i=0;i<PlayerInventory.Capacity;i++)
                        if(k[(Key)((int)Key.Digit6+i)].wasPressedThisFrame)caster.Motor.Inventory.Select(i);
                    if(k.eKey.wasPressedThisFrame)workshop.Interact();
                }
                if (k.rKey.wasPressedThisFrame) { caster.Cancel(); world.Clear(); }
                if (k.fKey.wasPressedThisFrame&&!caster.Motor.Vitals.Defeated){
                    if(caster.Motor.Piloting)world.ReleaseControl();else world.Signal(Rune.Signal);
                }
            }
            if (pad?.rightShoulder.wasPressedThisFrame == true) slot = (slot+1)%slots;
            if (pad?.leftShoulder.wasPressedThisFrame == true) slot = (slot+slots-1)%slots;
            if (slot != book.Slot)
            {
                caster.Cancel();
                book.Slot = slot;
            }
            Time.timeScale = paused ? (step == Time.frameCount ? 1 : 0) :
                Time.unscaledTime < resumeAt ? .1f : rate;
            if(caster.Motor.Piloting){caster.Cancel();if(pad?.buttonEast.wasPressedThisFrame==true)world.ReleaseControl();return;}
            if(world.PrimaryCaptured){caster.Cancel();return;}
            if (paused || !Application.isFocused || caster.Motor.Vitals.Defeated) return;
            bool press = mouse != null && orbit.CanFire && mouse.leftButton.wasPressedThisFrame;
            bool held = mouse != null && orbit.CanFire && mouse.leftButton.isPressed;
            press |= pad?.rightTrigger.wasPressedThisFrame == true;
            held |= pad?.rightTrigger.isPressed == true;
            if (press || held) caster.Queue(book.Current,press);
            else caster.ReleaseCharge();
        }
    }
}
