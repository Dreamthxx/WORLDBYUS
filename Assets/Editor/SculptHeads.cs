using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using static UnityEngine.Mathf;

// Both heads share one unpainted surface profile. Dimensions are in centimetres.
// Bake once in the editor, never while animating a character.
public static class SculptHeads
{
    [MenuItem("Boxsand/Rebuild clay heads")]
    public static void Bake()
    {
        var player=new Head();
        player.Hood();
        player.Face(false);
        player.Save("Assets/Art/Wayfarer/Pilgrim head.asset","Pilgrim head");
        var goblin=new Head();
        goblin.Face(true);
        goblin.Save("Assets/Resources/GoblinHead.asset","GoblinHead");
        AssetDatabase.SaveAssets();
    }

    sealed class Head
    {
        readonly List<Vector3> points=new();
        readonly List<List<int>> surfaces=new();
        List<int> tris;
        void Surface(){tris=new List<int>();surfaces.Add(tris);}
        void Tri(int a,int b,int c){tris.Add(a);tris.Add(b);tris.Add(c);}
        void Join(int n)
        {
            int k=points.Count-n;
            for(int j=0;j<n;j++){
                int i=k+j,h=k+(j+1)%n;
                Tri(i-n,h-n,i);Tri(h-n,h,i);
            }
        }
        void Cap(int n,bool bottom)
        {
            int k=points.Count-n;
            for(int j=1;j<n-1;j++){
                if(bottom)Tri(k,k+j+1,k+j);
                else Tri(k,k+j,k+j+1);
            }
        }
        public void Hood()
        {
            // Travel from the back of the cowl over the rolled opening and
            // into its lining. The brow projects further than the chin.
            const int n=32;
            void Band(float width,float top,float baseY,float depth,float slope,float folds)
            {
                for(int i=0;i<n;i++){
                    float a=2*PI*i/n,x=-Sin(a),v=Cos(a);
                    float pleat=(.48f*Sin(7*a+.08f*depth)+.26f*Cos(11*a-.23f)+.19f*Sin(4*a))*folds;
                    float w=width*(1-.115f*v)+pleat;
                    float y=Lerp(baseY,top,(v+1)*.5f)+pleat*v;
                    float z=depth+v*slope+.32f*pleat;
                    points.Add(new Vector3(w*x,y,z)*.01f);
                }
                if(points.Count==n)Cap(n,true);else Join(n);
            }
            Surface();
            Band(3,14,4,-17,-.8f,.12f);
            Band(10,24,-2,-14,-.6f,.48f);
            Band(14,29,-4,-8,.3f,.8f);
            Band(15,31,-5,-1,.4f,.93f);
            Band(14.2f,30,-4,6,1.8f,1.1f);
            Band(13,27,-2,11,3.8f,1.05f);
            Band(11.7f,24,.2f,14,4.6f,.78f);
            Band(10.8f,23.2f,1.3f,15.8f,5,.55f);
            Band(9.85f,22,2.2f,16.5f,5.1f,.35f);
            Band(9.28f,21.3f,2.8f,16.25f,5,.26f);
            Surface();
            Band(9.05f,21,3,15.6f,4.9f,.22f);
            Band(8.8f,21,2.8f,13.3f,3.8f,.25f);
            Band(9.5f,22,1.5f,7,1.8f,.3f);
            Band(8.4f,22,1,2,0,0);
            Cap(n,false);
        }

        public void Face(bool goblin)
        {
            // Broad continuous planes from chin to crown. Only the goblin
            // has a projecting bridge, built into the same surface.
            Surface();
            int n=goblin?36:24;
            int first=points.Count;
            void Row(float y,float width,float front,float back,float nose=0,float brow=0)
            {
                for(int j=0;j<n;j++){
                    float a=2*PI*j/n;
                    if(goblin)a-=.42f*Sin(a); // concentrate vertices around the bridge
                    float x=Sin(a),v=Cos(a);
                    float ridge=SmoothStep(0,1,InverseLerp(.902f,1,v));
                    float z=Lerp(back,front,(v+1)*.5f)+nose*ridge;
                    float h=y+brow*(x*x-.2f)-nose*.14f*ridge;
                    points.Add(.01f*new Vector3(width*x,h,z));
                }
                if(points.Count==first+n)Cap(n,true);else Join(n);
            }
            if(goblin){
                Row(-.8f,3,7.4f,-3);
                Row(.05f,5.5f,9.7f,-5.5f);
                Row(2.3f,8.25f,11.75f,-8.4f);
                Row(4.9f,10.36f,12.46f,-10.5f);
                Row(7.68f,11.33f,12.22f,-11.5f,.28f);
                Row(8.92f,11.8f,12.3f,-12,2.66f);
                Row(10.24f,12.14f,12.59f,-12.5f,5.47f,.27f);
                Row(11.72f,12.39f,12.48f,-13,5.82f,.65f);
                Row(12.95f,12.51f,11.95f,-13.5f,4.24f,1.65f);
                Row(14.1f,12.55f,11.58f,-13.8f,2.78f,1.94f);
                Row(15.5f,12.67f,13.05f,-14,1.21f,2.2f);
                Row(17,12.65f,13.41f,-14.3f,.27f,1.82f);
                Row(19.8f,12.2f,12.86f,-14.5f);
                Row(23.5f,10.52f,10.21f,-13);
                Row(26.5f,7.28f,6.82f,-10.5f);
                Row(27.8f,4.1f,3.4f,-7);
                Row(28.2f,1.7f,0,-4);
            }else{
                Row(.5f,4.5f,8.25f,-1);
                Row(3.2f,4.63f,10.7f,.4f);
                Row(4.3f,5.1f,11.95f,.4f);
                Row(6.3f,6.2f,13.26f,.16f);
                Row(9.3f,7.14f,14,-1.4f);
                Row(13.45f,7.53f,14.11f,-2.28f);
                Row(17.3f,7.37f,13.36f,-3.4f);
                Row(20.9f,6.66f,12.12f,-3.8f);
                Row(23.6f,5.39f,9.46f,-2.7f);
                Row(25.4f,2.6f,6,-1.1f);
            }
            Cap(n,false);
        }
        public void Save(string path,string name)
        {
            var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(path);
            bool create=!mesh;
            if(create)mesh=new Mesh();
            mesh.Clear(false);mesh.name=name;
            mesh.SetVertices(points);
            mesh.subMeshCount=surfaces.Count;
            for(int s=0;s<surfaces.Count;s++)mesh.SetTriangles(surfaces[s],s);
            mesh.RecalculateNormals();
            if(create)AssetDatabase.CreateAsset(mesh,path);
            else EditorUtility.SetDirty(mesh);
        }
    }
}
