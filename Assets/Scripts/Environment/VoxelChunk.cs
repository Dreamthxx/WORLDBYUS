using UnityEngine;

namespace Boxsand.Environment
{
    [RequireComponent(typeof(MeshFilter),typeof(MeshRenderer),typeof(MeshCollider))]
    public sealed class VoxelChunk : MonoBehaviour
    {
        [SerializeField] int id;
        public int Id => id;
        MeshFilter surface;
        MeshCollider collision;
        Mesh intact, edited;

        public void Prepare()
        {
            surface=GetComponent<MeshFilter>();
            collision=GetComponent<MeshCollider>();
            intact=surface.sharedMesh;
        }

        public void Rebuild(TerrainVolume volume,SurfaceNets builder)
        {
            if(!edited) edited=new Mesh { name="Excavation "+id };
            collision.sharedMesh=null;
            builder.Build(volume,id,edited);
            surface.sharedMesh=edited;
            if(edited.vertexCount>0) collision.sharedMesh=edited;
        }

        public void Restore()
        {
            if(surface.sharedMesh==intact)return;
            surface.sharedMesh=intact;
            collision.sharedMesh=intact && intact.vertexCount>0 ? intact : null;
        }

        void OnDestroy() { if(edited) Destroy(edited); }
    }
}
