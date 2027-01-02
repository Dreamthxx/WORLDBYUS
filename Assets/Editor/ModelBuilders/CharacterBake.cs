using System;
using UnityEditor;
using UnityEngine;

namespace Boxsand.EditorTools
{
    public static class CharacterBake
    {
        [MenuItem("Boxsand/Bake character models")]
        public static void Bake()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Bake in Edit Mode");
            Folder("Assets/Art","Goblins");
            Folder("Assets/Resources","Characters");
            Folder("Assets/Resources/Characters","Goblins");
            PlayerBuilder.Bake();
            const string path="Assets/Art/Goblins/Palette.mat";
            var material=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(!material){
                material=new Material(Resources.Load<Shader>("EntityCel"));
                material.SetColor("_BaseColor",Color.white);
                material.SetFloat("_Palette",1);
                AssetDatabase.CreateAsset(material,path);
            }
            foreach(GoblinRole role in Enum.GetValues(typeof(GoblinRole)))
                new GoblinBuilder(role).Bake(material);
            WolfBuilder.Bake();
            GrazerBuilder.Bake();
            AssetDatabase.SaveAssets();
            Debug.Log("CHARACTER_BAKE passed");
        }

        [MenuItem("Boxsand/Bake giant kitchen")]
        public static void BakeKitchen()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Bake in Edit Mode");
            ChefBuilder.Bake();
            GalleyBuilder.Bake();
            AssetDatabase.SaveAssets();
            Debug.Log("KITCHEN_BAKE passed");
        }

        static void Folder(string parent,string name)
        {
            if(!AssetDatabase.IsValidFolder(parent+"/"+name))AssetDatabase.CreateFolder(parent,name);
        }
    }
}
