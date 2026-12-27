using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;

namespace Boxsand.Magic
{
    public sealed class SpellBook : MonoBehaviour
    {
        internal const int SlotCount = 5;
        [SerializeField] SpellCollection examples;
        readonly SpellRecipe[] equipped = new SpellRecipe[SlotCount];
        [Serializable]
        class Library
        {
            public List<SpellRecipe> saved = new();
            public string[] slots = new string[SlotCount];
        }

        Library library;
        readonly Dictionary<SpellRecipe,SpellRecipe> adapted=new();
        internal SpellRecipe Playable(SpellRecipe source)
        {
            if(source==null||!source.Scripted)return source;
            if(!adapted.TryGetValue(source,out var copy))adapted[source]=copy=AbilityCompatibility.Adapt(source);
            return copy;
        }
        string path;
        static readonly string[] Experiments={"lab-water","lab-storm","lab-ice","lab-wall","starter-comet"};
        public bool Experimenting {get;private set;}
        int originalSlot;
        public void Experiment(bool enabled)
        {
            if(enabled==Experimenting)return;
            if(enabled){ originalSlot=Slot;Slot=0; }
            else Slot=originalSlot;
            Experimenting=enabled;
            Array.Clear(equipped,0,equipped.Length);
        }
        int trialSlot = -1;
        SpellRecipe trial;
        public bool Testing => !Experimenting && Slot == trialSlot;

        public void Preview(SpellRecipe recipe)
        {
            Experiment(false);
            trial = recipe.Approved ? recipe : SpellCompiler.Practice(recipe);
            if(trial==null){EndPreview();return;}
            trialSlot = Slot;
        }

        public void EndPreview()
        {
            trialSlot = -1;
            trial = null;
        }
        public IReadOnlyList<SpellRecipe> Examples => examples.recipes;
        public IReadOnlyList<SpellRecipe> Saved => library.saved;
        public int Slot { get; set; }
        public SpellRecipe Equipped(int i)
        {
            // A preview overlays the real slot without changing its saved binding.
            if (!Experimenting && i == trialSlot) return trial;
            return equipped[i] ??= Lookup(Experimenting ? Experiments[i] : library.slots[i]) ?? Examples[i];
        }
        public SpellRecipe Current => Equipped(Slot);
        public string Status { get; private set; }
        public static string FilePath => Path.Combine(Application.persistentDataPath, "boxsand-spells-v1.json");

        void Awake()
        {
            library = new Library();
            path ??= FilePath;
            if (!File.Exists(path)) return;
            try
            {
                var data = JsonUtility.FromJson<Library>(File.ReadAllText(path));
                if (data?.slots?.Length != SlotCount || data.saved == null || data.saved.Exists(x => x == null || !x.Valid()))
                    throw new InvalidDataException();
                library = data;
                Recheck(library);
            }
            catch (Exception ex)
            {
                Status = "저장 파일 오류 · 기본 마법으로 시작";
                Debug.LogWarning(ex.Message);
            }
        }

        async void Recheck(Library snapshot)
        {
            // Validate equipped scripts sequentially. Other saved items are checked on selection.
            var seen=new HashSet<string>();
            foreach(string id in snapshot.slots){
                if(!this)return;
                if(string.IsNullOrEmpty(id)||!seen.Add(id))continue;
                var recipe=Lookup(id);
                if(recipe==null||!recipe.Scripted||recipe.Approved)continue;
                try{
                    var trial=await System.Threading.Tasks.Task.Run(()=>AbilityTrial.Run(recipe));
                    if(this){trial.Approve(recipe);trial.Warm(FindFirstObjectByType<SpellWorld>());}
                }catch(Exception){if(this)Status="저장된 능력 재검증 실패 · 공방에서 수정하세요";}
            }
        }
        public SpellRecipe Lookup(string key)
        {
            if (string.IsNullOrEmpty(key)) return null;
            foreach (var item in library.saved) if (item.key == key) return Playable(item);
            foreach (var item in examples.recipes) if (item.key == key) return item;
            return null;
        }

        public bool Save(SpellRecipe recipe, bool copy)
        {
            if(recipe.Scripted&&!recipe.Approved){Status="검증이 필요합니다";return false;}
            if(!recipe.Scripted)recipe=SpellCompiler.Practice(recipe);
            if(recipe==null){Status="룬 연결을 확인하세요";return false;}
            var next = new Library { saved = new List<SpellRecipe>(library.saved), slots = (string[])library.slots.Clone() };
            var index = next.saved.FindIndex(x => x.key == recipe.key);
            if (copy || index == -1)
            {
                recipe.key = Guid.NewGuid().ToString("N");
                next.saved.Add(recipe);
            }
            else next.saved[index] = recipe;
            next.slots[Slot] = recipe.key;
            return Commit(next);
        }

        public bool Equip(SpellRecipe recipe)
        {
            var next = new Library { saved = library.saved, slots = (string[])library.slots.Clone() };
            next.slots[Slot] = recipe.key;
            return Commit(next);
        }

        public bool IsCustom(string key) => library.saved.Exists(s => s.key == key);

        public bool Remove(string key)
        {
            if (!IsCustom(key)) return false;
            foreach (var spell in library.saved)
            {
                if (spell.key == key || !spell.nodes.Exists(n => n.rune == Rune.Invoke && n.link == key)) continue;
                Status = $"먼저 ‘{spell.title}’에서 이 마법의 호출을 해제하세요.";
                return false;
            }
            var next = new Library { slots = (string[])library.slots.Clone() };
            foreach (var spell in library.saved) if (spell.key != key) next.saved.Add(spell);
            for (int i = 0; i < next.slots.Length; i++)
                if (next.slots[i] == key) next.slots[i] = null;
            return Commit(next);
        }

        bool Commit(Library next)
        {
            try
            {
                string tmp = path + ".tmp";
                File.WriteAllText(tmp, JsonUtility.ToJson(next, true));
                if (File.Exists(path)) File.Replace(tmp, path, path + ".bak");
                else File.Move(tmp, path);
                library = next;
                Array.Clear(equipped,0,equipped.Length);
                EndPreview();
                Status = $"{Slot + 1}번 장착 완료";
                return true;
            }
            catch (Exception e)
            {
                Status = "저장 실패 · 저장 경로 확인";
                Debug.LogWarning(e.Message);
                return false;
            }
        }
    }
}
