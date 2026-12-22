using UnityEngine;
using UnityEngine.InputSystem;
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
        public bool HelpOpen { get; private set; }
        public bool Inspecting { get; private set; }
        public OrbitCamera CameraRig => orbit;
        public bool HitPause { get; set; } = true;
        public bool Paused => paused;
        float rate = 1, resumeAt, lastFreeze = -1;
        bool paused;
        int step = -1, previousSlot = 1;

        void Awake()
        {
            orbit.Sensitivity = PlayerPrefs.GetFloat("Lab.Sensitivity",1);
            orbit.Feedback = PlayerPrefs.GetFloat("Lab.Feedback",.78f);
            orbit.FreeAim = PlayerPrefs.GetInt("Lab.FreeAim",0) == 1;
            HitPause = PlayerPrefs.GetInt("Lab.HitPause",1) == 1;
            world.Struck += OnStrike;
        }

        void Start()
        {
            world.Effects.Gain = PlayerPrefs.GetFloat("Lab.Volume", 1);
            caster.Motor.LimitedFlight=PlayerPrefs.GetInt("Lab.LimitedFlight",0)==1;
            caster.Motor.Dashed += OnDash;
        }

        void OnDash() => world.Effects.Dash(caster.Motor.transform.position + Vector3.up*.25f);

        void OnStrike(TrainingTarget target, bool direct)
        {
            orbit.Impact(direct ? 1 : .42f);
            if (!HitPause || !direct || paused || rate != 1 || Time.unscaledTime - lastFreeze < .28f) return;
            lastFreeze = Time.unscaledTime;
            resumeAt = lastFreeze + .034f;
            Time.timeScale = .1f;
        }

        void OnDestroy()
        {
            if (world) world.Struck -= OnStrike;
            if (caster && caster.Motor) caster.Motor.Dashed -= OnDash;
        }

        void OnDisable()
        {
            Time.timeScale = 1;
            if (orbit) orbit.enabled = true;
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
                PlayerPrefs.SetInt("Lab.FreeAim",orbit.FreeAim ? 1 : 0);
                PlayerPrefs.SetInt("Lab.LimitedFlight",caster.Motor.LimitedFlight?1:0);
                PlayerPrefs.SetInt("Lab.HitPause",HitPause ? 1 : 0);
                PlayerPrefs.SetFloat("Lab.Volume", world.Effects.Gain);
                PlayerPrefs.Save();
            }
            SyncMenu();
        }

        void SyncMenu()
        {
            bool menu = Editing || HelpOpen;
            caster.Cancel();
            caster.Motor.Suspended = menu;
            orbit.enabled = !menu;
            workshop.Show(Editing);
            workshop.ShowHelp(HelpOpen);
            Time.timeScale = menu || paused ? 0 : rate;
        }

        void Update()
        {
            var k = Keyboard.current;
            var pad = Gamepad.current;
            if (k != null && (k.f1Key.wasPressedThisFrame || HelpOpen && k.escapeKey.wasPressedThisFrame))
            {
                Help(!HelpOpen);
                return;
            }
            if (HelpOpen) return;
            if (k != null && (k.tabKey.wasPressedThisFrame || Editing && k.escapeKey.wasPressedThisFrame))
            {
                if(Editing && workshop.CloseLink())return;
                Edit(!Editing);
                return;
            }
            if (Editing) return;

            int slot = book.Slot;
            float wheel = Mouse.current?.scroll.ReadValue().y ?? 0;
            if (wheel != 0) slot = (slot + (wheel < 0 ? 1 : 4)) % 5;
            if (k != null)
            {
                for (int i = 0; i < 5; i++)
                    if (k[(Key)((int)Key.Digit1 + i)].wasPressedThisFrame) slot = i;
                if (k.eKey.wasPressedThisFrame) slot = previousSlot;
                if (k.rKey.wasPressedThisFrame) { caster.Cancel(); world.Clear(); }
                if (k.fKey.wasPressedThisFrame) world.Signal(Rune.Signal);
                if (k.hKey.wasPressedThisFrame) Inspecting = !Inspecting;
                if (k.tKey.wasPressedThisFrame) rate = rate > .9f ? .25f : rate > .15f ? .1f : 1;
                if (k.pKey.wasPressedThisFrame) { paused = !paused; caster.Cancel(); }
                if (paused && k.periodKey.wasPressedThisFrame) step = Time.frameCount;
            }
            if (pad?.rightShoulder.wasPressedThisFrame == true) slot = (slot+1)%5;
            if (pad?.leftShoulder.wasPressedThisFrame == true) slot = (slot+4)%5;
            if (slot != book.Slot)
            {
                caster.Cancel();
                previousSlot = book.Slot;
                book.Slot = slot;
            }
            Time.timeScale = paused ? (step == Time.frameCount ? 1 : 0) :
                Time.unscaledTime < resumeAt ? .1f : rate;
            if (paused || !Application.isFocused) return;
            var mouse = Mouse.current;
            bool press = mouse != null && orbit.CanFire && mouse.leftButton.wasPressedThisFrame;
            bool held = mouse != null && orbit.CanFire && mouse.leftButton.isPressed;
            press |= pad?.rightTrigger.wasPressedThisFrame == true;
            held |= pad?.rightTrigger.isPressed == true;
            if (press || held) caster.Queue(book.Current,press);
        }
    }
}
