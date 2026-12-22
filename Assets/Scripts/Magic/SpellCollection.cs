using System.Collections.Generic;
using UnityEngine;

namespace Boxsand.Magic
{
    [CreateAssetMenu(menuName = "Boxsand/Spell Collection")]
    public class SpellCollection : ScriptableObject
    {
        public List<SpellRecipe> recipes = new();
    }
}
