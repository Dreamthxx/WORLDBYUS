using System;
using System.Collections.Generic;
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
        VisualElement root, hud, editor, shelf, tree, details;
        Label feedback;
        TextField title, search;
        VisualElement inventory;
        bool browsing;
        readonly List<SpellRecipe> redo = new();
        Font font;
        SpellRecipe draft;
        Inscription selected;
        readonly List<SpellRecipe> undo = new();
        bool dirty;
        string pending;

        void Start()
        {
            root = GetComponent<UIDocument>().rootVisualElement;
            font = Font.CreateDynamicFontFromOSFont(new[] { "Malgun Gothic", "Apple SD Gothic Neo", "Noto Sans CJK KR", "Arial" }, 18);
            root.style.unityFontDefinition = FontDefinition.FromFont(font);
            root.style.unityFont = font;
            hud = root.Q("hud");
            editor = root.Q("editor");
            InitHud();
            InitAbilities();Inputs();
            Show(false);
        }

        // Retain the graph importer and historical editor probes without building the
        // inventory, graph, gestures or tooltips in ordinary sessions.
        void InitLegacy()
        {
            search = root.Q<TextField>("search");
            search.textEdition.placeholder = "마법 이름 검색";
            search.RegisterValueChangedCallback(e => { if (draft!=null) DrawShelf(); });
            feedback = root.Q<Label>("feedback");
            title = root.Q<TextField>("title");
            bool typing = false;
            title.RegisterCallback<FocusOutEvent>(_ => typing = false);
            title.RegisterValueChangedCallback(e => {
                if (!typing) { Remember(); typing=true; }
                draft.title = e.newValue;
                Dirty();
            });
            shelf = root.Q<ScrollView>("library");
            tree = root.Q("tree");
            inventory=root.Q<ScrollView>("inventory");
            details = root.Q<ScrollView>("properties");
            InitGraph();
            InitPouch();
            RuneEtching.Frame(root.Q("bench"));
            RuneEtching.Frame(root.Q("sheet"));
            Bind("close", () => controls.Edit(false));
            Bind("new", () => Load(new SpellRecipe("새 마법"), "new"));
            Bind("undo", Undo);
            Bind("redo", Redo);

            Bind("delete", () => {
                if (pending != "delete")
                {
                    pending = "delete";
                    feedback.text = "이 설계도를 삭제하고 장착을 해제하려면 한 번 더 누르세요.";
                    return;
                }
                pending = null;
                if (!book.Remove(draft.key)) { feedback.text = book.Status; return; }
                Load(book.Current,book.Current.key);
            });
            Bind("use", () => {
                var recipe = book.Lookup(draft.key);
                if (recipe != null && book.Equip(recipe)) controls.Edit(false);
                else feedback.text = book.Status;
            });
            Bind("copy", () => Save(true));
            Bind("save", () => Save(false));
            Bind("test", TestDraft);
            Bind("export", () => {
                GUIUtility.systemCopyBuffer = JsonUtility.ToJson(draft);
                feedback.text = "설계도 복사 완료 · 호출하는 다른 마법은 별도로 필요합니다.";
            });
            Bind("import", Import);
        }

        void OnDestroy()
        {
            ClearPointer();if(beam)Destroy(beam);
            CancelWork();DisposePreview();
            if (world) { world.Struck -= OnHit; world.Cleared -= ClearHits; }
            if(world&&Ink!=null)world.Warped-=Ink.Warp;
            atlas?.Release();compass?.Release();
            pixels.Dispose();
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
                CancelWork();CloseLink();CancelGesture();StopTrace();HideTip();
                (root.focusController?.focusedElement as VisualElement)?.Blur();
                return;
            }
            OpenAbilities();
        }

        void Update()
        {
            AnimateMenus();
            if (forge!=null || !controls.Editing || controls.HelpOpen || root == null || linkShade!=null) return;
            AnimateTrace();
            UpdateTip();
            var k = UnityEngine.InputSystem.Keyboard.current;
            if (k == null) return;
            if(pointer>=0)return;
            var focus = root.focusController?.focusedElement as VisualElement;
            bool typing=focus is TextField || focus?.GetFirstAncestorOfType<TextField>()!=null;
            if(typing && k.ctrlKey.isPressed && (k.sKey.wasPressedThisFrame || k.enterKey.wasPressedThisFrame))focus.Blur();
            if (k.ctrlKey.isPressed && k.enterKey.wasPressedThisFrame) { TestDraft(); return; }
            if (k.ctrlKey.isPressed && k.sKey.wasPressedThisFrame) { Save(false); return; }
            if (typing) return;
            if (k.ctrlKey.isPressed && k.vKey.wasPressedThisFrame) Paste();
            else if (k.deleteKey.wasPressedThisFrame) Remove();
            else if (k.ctrlKey.isPressed && k.dKey.wasPressedThisFrame) Duplicate();
            else if (k.ctrlKey.isPressed && k.zKey.wasPressedThisFrame) Undo();
            else if (k.ctrlKey.isPressed && k.yKey.wasPressedThisFrame) Redo();
        }

        void TestDraft()
        {
            if (!Ready()) return;
            book.Preview(draft);
            controls.Edit(false);
        }

        void Dirty()
        {
            dirty = true;
            pending = null;
            StopTrace();
            root.Q<Button>("trace").SetEnabled(false);
            feedback.text = "편집 중    ·    Ctrl + Enter   시험 장착      Ctrl + S   저장";
            Display(root.Q("use"),false);
            root.Q<Button>("delete").SetEnabled(false);
        }

        void Remember()
        {
            if (undo.Count == 32) undo.RemoveAt(0);
            undo.Add(draft.Clone());
            redo.Clear();
            Dirty();
            root.Q<Button>("undo").SetEnabled(true);
            root.Q<Button>("redo").SetEnabled(false);
        }

        void Undo() => Restore(undo,redo);
        void Redo() => Restore(redo,undo);
        void Restore(List<SpellRecipe> from, List<SpellRecipe> to)
        {
            if (from.Count == 0) return;
            to.Add(draft);
            draft = from[^1];
            from.RemoveAt(from.Count-1);
            selected = draft.Find(selected.id) ?? draft.Root;
            Dirty();
            Rebuild();
            ScrollToSelected();
        }

        void Remove()
        {
            if (selected == draft.Root) return;
            Remember();
            var parent = draft.Find(selected.parent);
            var branch = draft.nodes.FindAll(n => draft.Within(n,selected));
            foreach (var n in branch) draft.nodes.Remove(n);
            if(Seal(parent) && !draft.nodes.Exists(n=>n.parent==parent.id))
            {
                draft.nodes.Remove(parent);offsets.Remove(parent.id);
                parent=draft.Find(parent.parent);
            }
            selected = parent;
            foreach (var n in branch) offsets.Remove(n.id);
            Rebuild();
        }

        void Load(SpellRecipe recipe, string token)
        {
            if(tree==null)InitLegacy();
            if (dirty && pending != token)
            {
                feedback.text = "저장하지 않은 변경을 버리려면 한 번 더 선택하세요.";
                pending = token;
                return;
            }
            pending = null;
            dirty = false;
            book.EndPreview();
            draft = recipe.Clone();
            ResetLayout();
            selected = draft.Root;
            activeGem=-1;
            undo.Clear();
            redo.Clear();
            StopTrace();
            Browse(false);
            selected=draft.nodes.Find(n=>HasParameters(n.rune)) ?? draft.Root;
            feedback.text = Guide;
            Rebuild();
        }

        void Import()
        {
            try
            {
                string text = GUIUtility.systemCopyBuffer;
                if (text.Length > 100000) throw new FormatException();
                var recipe = JsonUtility.FromJson<SpellRecipe>(text);
                if (recipe == null || !SpellCompiler.Valid(recipe) || recipe.title.Length > 24) throw new FormatException();
                recipe.key = Guid.NewGuid().ToString("N");
                Load(recipe, "import");
                if (pending == null) Dirty();
            }
            catch (Exception) { feedback.text = "유효한 설계도 코드를 복사한 뒤 다시 시도하세요."; }
        }

        bool Ready()
        {
            if (draft.nodes.Count < 2 || !SpellCompiler.Valid(draft) ||
                draft.nodes.Exists(n => n.rune == Rune.Invoke && book.Lookup(n.link) == null))
            {
                feedback.text = "이름, 시전할 부품, 호출할 마법을 확인하세요.";
                return false;
            }
            foreach (var n in draft.nodes)
            {
                if (n.IsLeaf || n.IsBody || draft.nodes.Exists(child => child.parent == n.id)) continue;
                feedback.text = $"‘{Name(n.rune)}’ 아래에 실행할 부품을 추가하세요.";
                return false;
            }
            return true;
        }

        void Save(bool copy)
        {
            if (!Ready()) return;
            if (!book.Save(draft,copy)) { feedback.text = book.Status; return; }
            dirty = false;
            controls.Edit(false);
        }

        void Rebuild()
        {
            var equip = root.Q("equip");
            equip.Clear();
            for (int i = 0; i < 5; i++)
            {
                int index = i;
                var spell = book.Equipped(i);
                var slot = Btn(equip,"",() => {
                    book.Slot=index;
                    feedback.text=$"{index+1}번에 장착할 준비가 됐습니다";
                    Rebuild();
                },book.Slot == i);
                Tip(slot,()=>new TipData(spell.title,$"{index+1}번 슬롯","이 위치에 조립 중인 마법을 장착합니다.",Hint(spell),RuneEtching.Gold));

                Text(slot,(i+1).ToString(),"equipIndex");
                slot.Add(new SpellGlyph(SpellGlyph.Shape(spell),Accent(spell),26));
            }
            bool custom = book.IsCustom(draft.key);
            Display(root.Q("use"), !dirty && book.Lookup(draft.key) != null);
            Display(root.Q("copy"), custom);
            Display(root.Q("delete"), custom);
            root.Q<Button>("delete").SetEnabled(!dirty);
            root.Q<Button>("undo").SetEnabled(undo.Count>0);
            root.Q<Button>("redo").SetEnabled(redo.Count>0);
            root.Q<Button>("save").text = custom ? "변경 저장 후 장착" : "저장 후 장착";
            title.SetValueWithoutNotify(draft.title);
            if(browsing)DrawShelf();
            TraceButton();
            DrawTree();
            DrawProperties();
        }

        void DrawShelf()
        {
            shelf.Clear();
            string filter = search.value?.Trim() ?? "";
            int shown = 0;
            void Entry(SpellRecipe skill)
            {
                if (skill.title.IndexOf(filter,StringComparison.OrdinalIgnoreCase) < 0) return;
                var b = Btn(shelf, "", () => Load(skill,skill.key), skill.key == draft.key);
                b.AddToClassList("pill");
                b.Add(new SpellGlyph(SpellGlyph.Shape(skill), Accent(skill), 22));
                Text(b,skill.title,"name");
                for (int i=0;i<5;i++)
                    if (book.Equipped(i).key == skill.key)
                    {
                        Text(b,(i+1).ToString("D2"),"slotNumber");
                        break;
                    }
                shown++;
            }
            if (book.Saved.Count > 0)
            {
                Text(shelf,"내 마법   "+book.Saved.Count,"section");
                foreach (var skill in book.Saved) Entry(skill);
            }
            Text(shelf,"월드 실험","section");
            foreach(var skill in book.Examples) if(skill.key.StartsWith("lab-"))Entry(skill);
            Text(shelf,"기본 설계도","section");
            foreach(var skill in book.Examples) if(!skill.key.StartsWith("lab-"))Entry(skill);
            if (shown==0) Text(shelf,"검색 결과가 없습니다.","section");
        }

        void Select(Inscription node)
        {
            selected = node;
            activeGem=-1;
            feedback.text=Guide;
            ((ScrollView)details).scrollOffset = Vector2.zero;
            DrawTree();
            DrawProperties();
        }

        void Duplicate()
        {
            if (selected == draft.Root) return;
            var branch = draft.nodes.FindAll(n => draft.Within(n,selected));
            if (branch.Count+draft.nodes.Count>SpellRecipe.MaxNodes)
            {
                feedback.text = "복제하면 64개 제한을 넘습니다.";
                return;
            }
            Remember();
            int next = 0;
            foreach (var n in draft.nodes) next = Math.Max(next,n.id);
            var ids = new Dictionary<int,int>();
            foreach (var n in branch) ids.Add(n.id,++next);
            int index = draft.nodes.IndexOf(selected)+1;
            foreach (var n in branch)
            {
                var copy = JsonUtility.FromJson<Inscription>(JsonUtility.ToJson(n));
                copy.id = ids[n.id];
                if (ids.TryGetValue(n.parent,out int parent)) copy.parent=parent;
                draft.nodes.Insert(index++,copy);
            }
            selected = draft.Find(ids[selected.id]);
            Rebuild();
            ScrollToSelected();
        }

        void Move(Inscription n, int direction)
        {
            int i = draft.nodes.IndexOf(n);
            for (int j = i + direction; j > 0 && j < draft.nodes.Count; j += direction)
            {
                if (draft.nodes[j].parent != n.parent) continue;
                Remember();
                (draft.nodes[i],draft.nodes[j]) = (draft.nodes[j],draft.nodes[i]);
                ResetLayout();
                Rebuild();
                break;
            }
        }
    }
}
