using UnityEngine;
using UnityEngine.Rendering;
using static Boxsand.Frontier.Grid;

namespace Boxsand.Frontier
{
    internal sealed partial class CavernStream
    {
        // The sun is stationary. Store the highest surface along each ray,
        // including roof timbers and crowns, until a mesh changes or we travel.
        RenderTexture canopy;
        CommandBuffer sunlight;
        Material projection;
        bool sunDirty=true;
        float sunAt;
        internal void Sunlight(Vector3 actor)
        {
            float y=actor.y+data.anchor.y*Step;
            if(y< -12||y>110){
                if(canopy)ReleaseSun();
                return;
            }
            if(!canopy){
                if(!SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.RHalf))return;
                canopy=new RenderTexture(1024,1024,0,RenderTextureFormat.RHalf,RenderTextureReadWrite.Linear){
                    name="Sun height",filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};
                projection=new Material(Resources.Load<Shader>("Canopy"));
                sunlight=new CommandBuffer{name="Forest shadows"};
                sunDirty=true;sunAt=0;
            }
            if(!sunDirty&&canopy.IsCreated())return;
            if(Time.unscaledTime<sunAt&&Pending>0&&canopy.IsCreated())return;
            sunAt=Time.unscaledTime+.24f;sunDirty=false;
            var map=new Vector4((focus.x*N+N/2-data.anchor.x)*Step,
                (focus.z*N+N/2-data.anchor.z)*Step,20-data.anchor.y*Step,1);
            projection.SetVector("_SunMap",map);
            sunlight.Clear();
            sunlight.SetRenderTarget(canopy);
            sunlight.ClearRenderTarget(false,true,new Color(-100,0,0,0));
            void Draw(Tile tile){
                if(tile!=null&&tile.obj&&tile.obj.activeSelf)
                    sunlight.DrawMesh(tile.mesh,tile.obj.transform.localToWorldMatrix,projection,0,0);
            }
            foreach(var s in order){
                if(s.id.y<0)continue;
                Draw(s.ground);
                if(s.canopy)Draw(s.cover);
            }
            Graphics.ExecuteCommandBuffer(sunlight);
            BindSun(map);
        }
        void BindSun(Vector4 map)
        {
            void Bind(Material m){m.SetTexture("_Canopy",canopy);m.SetVector("_SunMap",map);}
            Bind(stone);Bind(water);Bind(plants);
        }
        void ReleaseSun()
        {
            if(!canopy)return;
            sunlight.Release();canopy.Release();
            Object.Destroy(canopy);Object.Destroy(projection);canopy=null;
            BindSun(default);
        }
    }
}
