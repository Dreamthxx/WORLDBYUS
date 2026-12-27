namespace Boxsand.Magic
{
    public static class SpellCompiler
    {
        public static bool Valid(SpellRecipe recipe)=>recipe!=null && recipe.Valid() && RuneDefinition.ConnectionsValid(recipe);
        public static SpellRecipe Practice(SpellRecipe recipe)
        {
            return Valid(recipe)?recipe.Clone():null;
        }
    }
}
