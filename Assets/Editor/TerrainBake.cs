using Boxsand.Environment;
using UnityEditor;
using UnityEngine;

namespace Boxsand.EditorTools
{
    // Keep intact surfaces as sub-assets. Entering sector 02 only enables the
    // renderers and colliders, and a reset can reuse exactly the same meshes.
    public static class TerrainBake
    {
        const string File="Assets/Art/Studio/Intact terrain.asset";

        [MenuItem("Boxsand/Rebuild intact terrain")]
        public static void Rebuild()
        {
            var volume=new TerrainVolume();
            var builder=new SurfaceNets();
            var cached=AssetDatabase.LoadAllAssetsAtPath(File);
            int total=TerrainVolume.Across*TerrainVolume.Across*TerrainVolume.Height;
            for(int id=0;id<total;id++)
            {
                string name=id==0 ? "Intact terrain" : "Section "+id;
                var current=System.Array.Find(cached,t=>t && t.name==name) as Mesh;
                Mesh mesh=current ? current : new Mesh {name=name};
                builder.Build(volume,id,mesh);
                if(!current)
                {
                    if(id!=0)AssetDatabase.AddObjectToAsset(mesh,File);
                    else AssetDatabase.CreateAsset(mesh,File);
                }
                EditorUtility.SetDirty(mesh);
            }
            AssetDatabase.SaveAssets();
            AssetDatabase.ImportAsset(File);
        }
    }
}
