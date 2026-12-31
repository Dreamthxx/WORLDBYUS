using System;
using Boxsand.Magic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Boxsand
{
    [DefaultExecutionOrder(80)]
    [RequireComponent(typeof(UIDocument))]
    public sealed partial class SpellWorkshop : MonoBehaviour
    {
        [SerializeField] LabControls controls;
        [SerializeField] SpellBook book;
        [SerializeField] SpellWorld world;
        [SerializeField] SpellCaster caster;
        VisualElement root, hud, editor;
        Font font;

        void Start()
        {
            root = GetComponent<UIDocument>().rootVisualElement;
            font = Font.CreateDynamicFontFromOSFont(new[] { "Malgun Gothic", "Apple SD Gothic Neo", "Noto Sans CJK KR", "Arial" }, 18);
            root.style.unityFontDefinition = FontDefinition.FromFont(font);
            root.style.unityFont = font;
            hud = root.Q("hud");
            editor = root.Q("editor");
            InitHud();
            InitAbilities();
            InitMenu();
            Inputs();
            Show(false);
            if(!Application.isBatchMode)controls.Navigate(LabControls.Menu.Title);
        }

        void OnDestroy()
        {
            ClearPointer();
            if (beam) Destroy(beam);
            CancelWork();
            DisposePreview();
            if (world) { world.Struck -= OnHit; world.Cleared -= ClearHits; }
            if(world&&Ink!=null)world.Warped-=Ink.Warp;
            atlas?.Release();compass?.Release();
            if (font) Destroy(font);
        }

        void Bind(string name, Action action) => root.Q<Button>(name).clicked += action;

        static Label Text(VisualElement parent, string text, string css)
        {
            var l = new Label(text) { enableRichText = false };
            l.AddToClassList(css);
            parent.Add(l);
            return l;
        }

        static Button Btn(VisualElement parent, string text, Action action, bool active = false)
        {
            var b = new Button(action) { text = text, enableRichText = false };
            if (active) b.AddToClassList("selected");
            parent.Add(b);
            return b;
        }

        public void Show(bool open)
        {
            if (root == null) return;
            ClearPointer();
            hud.style.display = open ? DisplayStyle.None : DisplayStyle.Flex;
            forgeMotion.Set(open);
            lastSlot = -1;
            if (!open)
            {
                CancelWork();
                (root.focusController?.focusedElement as VisualElement)?.Blur();
                return;
            }
            OpenAbilities();
        }

        void Update() => AnimateMenus();
    }
}
