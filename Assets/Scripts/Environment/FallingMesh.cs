using System.Collections.Generic;
using UnityEngine;

namespace Boxsand.Environment
{
    // One reusable mesh per airborne island, in terrain coordinates. Only
    // exposed faces are cooked. Movement does not rebuild collision geometry.
    internal sealed class FallingMesh
    {
        readonly Mesh mesh=new(){name="Detached terrain"};
        readonly GameObject root;
        readonly MeshCollider collider;
        readonly List<Vector3> points=new(512);
        readonly List<Color32> colors=new(512);
        readonly List<int> triangles=new(768);

        public FallingMesh(Transform parent,Material material)
        {
            root=new GameObject("Falling masonry",typeof(MeshFilter),typeof(MeshRenderer),typeof(MeshCollider));
            root.transform.SetParent(parent,true);
            root.GetComponent<MeshRenderer>().sharedMaterial=material;
            root.GetComponent<MeshFilter>().sharedMesh=mesh;
            collider=root.GetComponent<MeshCollider>();
        }

        public void Begin()
        {
            points.Clear();colors.Clear();triangles.Clear();
            collider.sharedMesh=null;
            mesh.Clear();
        }

        public void Face(Vector3 center,Cell cell,int axis,int sign)
        {
            const float half=TerrainVolume.Size*.5f;
            var u=Vector3.zero;var v=Vector3.zero;
            center[axis]+=sign*half;
            u[(axis+1)%3]=half*sign;
            v[(axis+2)%3]=half;
            int start=points.Count;
            points.Add(center-u-v);points.Add(center+u-v);
            points.Add(center+u+v);points.Add(center-u+v);
            var tint=new Color32(0,(byte)(cell.kind==Substance.Timber?255:0),
                (byte)(cell.kind==Substance.Soil?255:0),(byte)(cell.built?0:255));
            for(int i=0;i<4;i++)colors.Add(tint);
            triangles.Add(start);triangles.Add(start+1);triangles.Add(start+2);
            triangles.Add(start);triangles.Add(start+2);triangles.Add(start+3);
        }

        public void Show()
        {
            if(points.Count>65535)mesh.indexFormat=UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(points);mesh.SetColors(colors);mesh.SetTriangles(triangles,0);
            mesh.RecalculateNormals();
            collider.sharedMesh=mesh;
            Move(Vector3.zero);
            root.SetActive(true);
        }
        public void Hide()=>root.SetActive(false);
        public void Move(Vector3 offset)=>root.transform.position=offset;
        public void Dispose()=>Object.Destroy(mesh);
    }
}
