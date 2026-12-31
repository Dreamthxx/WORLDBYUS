using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using static UnityEngine.Mathf;
using Object=UnityEngine.Object;

namespace Boxsand.EditorTools
{
    // The scene owns only the selected prefab, a floor and an offscreen camera.
    internal sealed partial class MotionStage : System.IDisposable
    {
        readonly Scene scene;
        readonly Camera lens;
        readonly Frontier.ContourPass contour;
        readonly Transform floor;
        readonly Material ground;
        RenderTexture texture;
        BodyProfile model;
        MotionClip clip;
        CharacterView view;
        SkinnedMeshRenderer skin;
        Mesh posed;
        Transform actor=>view.root;
        readonly Transform anchor;
        Vector3 hit;
        MotionPreset preset;
        int frame;
        float height;
        internal float yaw=155,pitch=12,zoom=1;
        internal Vector2 pan;
        internal bool orthographic,grid=true;
        internal Transform Actor=>actor;
        internal Transform Joint(RigSocket joint)=>view.At(joint);

        GameObject Create(string name)
        {
            var item=new GameObject(name){hideFlags=HideFlags.HideAndDontSave};
            SceneManager.MoveGameObjectToScene(item,scene);
            return item;
        }

        internal MotionStage()
        {
            scene=EditorSceneManager.NewPreviewScene();
            try{
                anchor=Create("Model").transform;
                lens=Create("Study camera").AddComponent<Camera>();
                lens.enabled=false;
                lens.scene=scene;
                lens.cameraType=CameraType.Preview;
                lens.clearFlags=CameraClearFlags.SolidColor;
                lens.backgroundColor=new Color(.56f,.61f,.62f);
                lens.nearClipPlane=.01f;lens.farClipPlane=80;lens.fieldOfView=30;
                lens.allowHDR=false;
                contour=new Frontier.ContourPass(lens);
                floor=Create("Reference grid").transform;
                var plane=Resources.GetBuiltinResource<Mesh>("Plane.fbx");
                floor.localScale=Vector3.one*(40/plane.bounds.size.x);
                floor.gameObject.AddComponent<MeshFilter>().sharedMesh=plane;
                ground=new Material(AssetDatabase.LoadAssetAtPath<Shader>("Assets/Editor/StudioGrid.shader"));
                floor.gameObject.AddComponent<MeshRenderer>().sharedMaterial=ground;
            }catch{Dispose();throw;}
        }

        void Unload()
        {
            if(posed)Object.DestroyImmediate(posed);
            skin=null;
            if(view!=null){
                view.Dispose();
                if(view.root)Object.DestroyImmediate(view.root.gameObject);
            }
            view=null;model=null;clip=null;
        }
        internal void Seek(BodyProfile next,MotionClip motion,int target,Vector3 direction,
            MotionPreset input=MotionPreset.Normal)
        {
            if(model!=next){
                Unload();
                view=next.CreateView(null,anchor);
                // Multiple seeks can render in one editor frame. Unity otherwise
                // reuses the first skinned vertex buffer even when the bones changed.
                skin=actor.GetComponent<SkinnedMeshRenderer>();
                if(skin){
                    posed=new Mesh{hideFlags=HideFlags.HideAndDontSave};
                    posed.MarkDynamic();
                    var snapshot=Create("Posed mesh");
                    snapshot.transform.SetParent(actor,false);
                    snapshot.AddComponent<MeshFilter>().sharedMesh=posed;
                    var renderer=snapshot.AddComponent<MeshRenderer>();
                    renderer.sharedMaterials=skin.sharedMaterials;
                    skin.enabled=false;
                    var ink=actor.GetComponent<ToonEntity>();
                    ink.pieces.Clear();
                    ink.pieces.Add((renderer,skin.sharedMesh.subMeshCount,false));
                }
                height=next.Height;
                model=next;
            }
            target=Clamp(target,0,motion.frames);
            if(clip!=motion||frame>target||hit!=direction||preset!=input){
                clip=motion;hit=direction;preset=input;
                actor.SetPositionAndRotation(Vector3.zero,Quaternion.identity);
                view.ResetPose();
                frame=-1;
            }
            while(frame<target){
                view.Evaluate(clip,++frame/30f,1f/30,view.NominalVelocity(clip),0,hit,true,preset);
                SampleProp();
            }
        }

        internal Texture Render(int width,int rows)
        {
            if(skin){
                // The snapshot is parented to the actor, so bake at unit scale. Otherwise
                // scaled rigs can draw a second scale above the real grip and ledge.
                var scale=actor.localScale;
                actor.localScale=Vector3.one;
                try{skin.BakeMesh(posed,false);}
                finally{actor.localScale=scale;}
            }
            if(!texture||texture.width!=width||texture.height!=rows){
                if(texture)Object.DestroyImmediate(texture);
                texture=new RenderTexture(width,rows,24){hideFlags=HideFlags.HideAndDontSave};
            }
            float aspect=(float)width/rows;
            float fit=height*.66f*zoom/Min(1,aspect);
            fit*=Max(model.Framing,clip.framing);
            if(clip.action==MotionId.Jump&&preset==MotionPreset.Strong)fit*=1.45f;
            if(clip.action==MotionId.Stun)fit*=1.15f;
            var rotation=Quaternion.Euler(pitch,yaw,0);
            var origin=Vector3.ProjectOnPlane(actor.position,Vector3.up);
            var center=origin+Vector3.up*(height*.5f+actor.position.y*.48f);
            if(model.Quadruped&&clip.action is MotionId.Push or MotionId.Pull or MotionId.Eat or MotionId.Drink)
                center+=Vector3.forward*(height*.15f);
            if(clip.action==MotionId.Slam)center+=Vector3.forward*(height*.13f);
            center+=rotation*(Vector3)pan*height;
            lens.orthographic=orthographic;
            lens.orthographicSize=fit;
            lens.transform.SetPositionAndRotation(center-rotation*Vector3.forward*(orthographic?12:fit/Tan(15*Deg2Rad)),rotation);
            floor.position=origin;
            ground.SetFloat("_Grid",grid?1:0);
            ground.SetFloat("_Radius",height*.22f);
            ground.SetFloat("_Lift",actor.position.y);
            var previous=RenderTexture.active;
            try{
                lens.targetTexture=texture;
                lens.aspect=aspect;
                lens.Render();
                return texture;
            }finally{lens.targetTexture=null;RenderTexture.active=previous;}
        }

        public void Dispose()
        {
            Unload();
            contour?.Dispose();
            if(texture)Object.DestroyImmediate(texture);
            if(ground)Object.DestroyImmediate(ground);
            if(propPaint)Object.DestroyImmediate(propPaint);
            if(scene.IsValid())EditorSceneManager.ClosePreviewScene(scene);
        }
    }
}
