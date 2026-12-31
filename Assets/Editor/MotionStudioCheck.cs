using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Boxsand.EditorTools
{
    public sealed partial class MotionStudio
    {
        internal static void CheckSections()
        {
            var w=CreateInstance<MotionStudio>();
            w.position=new Rect(100,100,1100,720);
            w.ShowUtility();
            try{
                void Click(float x,float y){
                    w.SendEvent(new Event{type=EventType.MouseDown,button=0,mousePosition=new Vector2(x,y)});
                    w.SendEvent(new Event{type=EventType.MouseUp,button=0,mousePosition=new Vector2(x,y)});
                }
                w.SendEvent(new Event{type=EventType.Layout});
                // ShowUtility can clamp the requested size on high-DPI displays.
                float listX=w.position.width-100;
                float optionX=Mathf.Clamp(w.position.width*.165f,148,226)+34;
                Click(listX,144); // 공통 / 행동
                Click(listX,231); // M1003
                if(w.Motion.action!=MotionId.Alert)throw new Exception("Wrong action row");
                Click(listX,115); // 공통 선택 remains folded.
                if(w.expanded.Contains("공통")||w.Motion.action!=MotionId.Alert)
                    throw new Exception("Fold changed playback");
                Click(listX,203); // 고유 / 공격·방어
                Click(listX,230);
                if(w.Motion.action!=MotionId.Aim)throw new Exception("Wrong unique clip");
                w.clips="M2001";
                Click(listX,172);
                if(w.Motion.action!=MotionId.Walk)throw new Exception("Search did not reveal a hidden clip");
                Click(optionX+100,91);
                if(w.preset!=MotionPreset.Fast)throw new Exception("Speed control");
                w.clips="M3002";
                Click(listX,172);
                Click(optionX+50,91);
                if(w.Motion.action!=MotionId.Jump||w.preset!=MotionPreset.Strong)
                    throw new Exception("Strong landing control");
                Click(optionX,91);
                if(w.preset!=MotionPreset.Normal)throw new Exception("Landing control");
                w.clips="M2001";
                Click(listX,172);
                Click(listX,144);
                if(w.rows.Any(r=>r.index>=0))throw new Exception("Folded search results");
                w.clips="";
                Click(60,302);
                if(w.expanded.Contains("공통")||!w.expanded.Contains("공통/행동")||w.Motion.action!=MotionId.Walk)
                    throw new Exception("Lost group state or common clip");
                Click(listX,115);
                Click(listX,172);
                w.SendEvent(new Event{type=EventType.Repaint});
                if(w.failure!=null||w.Motion.action!=MotionId.Idle||!w.preview)
                    throw new Exception("Could not reopen the section: "+w.failure);
                w.searchCollapsed.Clear();
                w.expanded.Add("공통 선택");
                for(int model=0;model<BodyProfile.Models.Count;model++){
                    w.Select(model,0);
                    w.Outline("마법 시전");
                    if(w.rows.Count(r=>r.index>=0&&r.index<w.Model.commonCount)!=5||w.rows.Any(r=>r.index>=0&&w.Model.clips[r.index].group!="마법 시전"))
                        throw new Exception("Category search "+w.Model.key);
                    foreach(var query in new[]{"M2005","구르기","Roll"}){
                        w.Outline(query);
                        if(!w.Model.TryMotion(query=="구르기"?"Roll":query,out int handle)||w.rows.Count(r=>r.index>=0)!=1||
                            w.Model.clips[w.rows.Last().index]!=w.Model.Clip(handle))
                            throw new Exception("Roll search "+query);
                    }
                    foreach(var query in new[]{"피격","반응","M7"}){
                        w.Outline(query);
                        if(w.rows.Count(r=>r.depth==1)!=1||w.rows.Count(r=>r.index>=0)!=6||
                            w.rows.Any(r=>r.depth==1&&r.path!="공통/피격·반응"))
                            throw new Exception("Merged reaction group "+query);
                    }
                    foreach(var clip in w.Model.clips){
                        w.Outline(clip.number);
                        if(w.rows.Count(r=>r.index>=0)!=1||w.Model.Clip(w.rows.Last().index)!=clip)
                            throw new Exception("Number search "+clip.number);
                    }
                    w.Outline("고유");
                    if(w.rows.Count(r=>r.index>=0)!=w.Model.clips.Count-w.Model.commonCount)
                        throw new Exception("Unique filter "+w.Model.key);
                    w.Outline("");
                    foreach(var row in w.rows.Where(r=>r.depth==1&&!r.open))w.expanded.Add(row.path);
                    w.listedModel=null;
                    w.Outline("");
                    var ids=w.rows.Where(r=>r.index>=0).Select(r=>r.index).OrderBy(i=>i);
                    if(!ids.SequenceEqual(Enumerable.Range(0,w.Model.clips.Count))||
                        w.rows.Where(r=>r.index<0).GroupBy(r=>r.path).Any(g=>g.Count()!=1))
                        throw new Exception("Missing or repeated group or clip "+w.Model.key);
                    foreach(var row in w.rows.Where(r=>r.index>=0)){
                        var clip=w.Model.clips[row.index];
                        if(row.path!=(row.index<w.Model.requiredCount?"공통/":row.index<w.Model.commonCount?"공통 선택/":"고유/")+clip.group)
                            throw new Exception("Wrong branch "+clip.key);
                    }
                }
                Debug.Log("STUDIO two-level categories, search, playback and model change passed");
            }finally{w.Close();}
        }
    }

    public static class MotionStudioCheck
    {
        // A catalogue entry alone must not pass. Compare local joints at equal times,
        // so a moving root, idle breathing or a prop cannot masquerade as an action.
        static void CheckActions(MotionStage stage,BodyProfile model)
        {
            MotionClip Find(MotionId action)=>model.clips.Single(c=>c.action==action);
            var idle=Find(MotionId.Idle);
            var joints=Enum.GetValues(typeof(RigSocket)).Cast<RigSocket>()
                .Where(j=>j!=RigSocket.Count&&j!=RigSocket.Club&&model.Supports(j)).ToArray();
            var reference=new Quaternion[model.clips.Take(model.commonCount).Max(c=>c.frames)+1,joints.Length];
            for(int frame=0;frame<reference.GetLength(0);frame++){
                stage.Seek(model,idle,frame,Vector3.right);
                for(int j=0;j<joints.Length;j++)reference[frame,j]=stage.Joint(joints[j]).localRotation;
            }
            foreach(var clip in model.clips.Skip(1).Take(model.commonCount-1)){
                float peak=0;
                for(int frame=1;frame<=clip.frames;frame+=3){
                    stage.Seek(model,clip,frame,Vector3.right);
                    for(int j=0;j<joints.Length;j++)
                        peak=Mathf.Max(peak,Quaternion.Angle(reference[frame,j],stage.Joint(joints[j]).localRotation));
                }
                if(!(peak>3))throw new Exception($"{model.key} {clip.key} matches idle ({peak})");
            }
            foreach(var dir in new[]{Vector3.left,Vector3.right,Vector3.forward,Vector3.back}){
                foreach(var id in new[]{MotionId.Death,MotionId.StandUp}){
                    var clip=Find(id);
                    stage.Seek(model,clip,id==MotionId.Death?clip.frames:0,dir);
                    if(Vector3.Dot(stage.Joint(RigSocket.Chest).up,dir)<.75f)
                        throw new Exception($"{model.key} {id} did not follow impact {dir}");
                }
            }
            if(!model.HasHands)return;
            float Span(MotionId id,MotionPreset preset){
                var clip=Find(id);
                stage.Seek(model,clip,Mathf.RoundToInt(clip.frames*.38f),Vector3.right,preset);
                return Vector3.Distance(stage.Joint(RigSocket.LeftHand).position,stage.Joint(RigSocket.RightHand).position)/model.Scale;
            }
            foreach(var id in new[]{MotionId.Lift,MotionId.Push}){
                if(Span(id,MotionPreset.Large)<Span(id,MotionPreset.Small)+.10f)
                    throw new Exception(model.key+" grip width "+id);
                float low=stage.Joint(RigSocket.RightHand).position.y;
                Span(id,MotionPreset.Raised);
                if(id==MotionId.Lift&&stage.Joint(RigSocket.RightHand).position.y<low+.1f)
                    throw new Exception(model.key+" table height");
            }
            if(Span(MotionId.Channel,MotionPreset.Normal)>.16f)
                throw new Exception(model.key+" separated channel hands");
            if(model==BodyProfile.For(GoblinRole.Chief)){
                var clip=Find(MotionId.Slam);
                stage.Seek(model,clip,Mathf.RoundToInt(clip.frames*.61f),Vector3.right);
                if(stage.Joint(RigSocket.Club).forward.y>-.95f)throw new Exception("Hammer face");
            }
        }

        static void CapturePoses(MotionStage stage,BodyProfile model)
        {
            const int size=240;
            var sheet=new Texture2D(5*size,4*size,TextureFormat.RGB24,false);
            var previous=RenderTexture.active;
            int index=0;
            void Shot(MotionId id,float phase,float angle=104,MotionPreset preset=MotionPreset.Normal){
                var clip=model.clips.Single(c=>c.action==id);
                stage.Seek(model,clip,Mathf.RoundToInt(phase*clip.frames),Vector3.back,preset);
                stage.yaw=angle;
                stage.zoom=id==MotionId.Climb?.85f:.97f;
                RenderTexture.active=(RenderTexture)stage.Render(size,size);
                sheet.ReadPixels(new Rect(0,0,size,size),index%5*size,(3-index/5)*size,false);
                index++;
            }
            try{
                Shot(MotionId.Eat,.28f);Shot(MotionId.Drink,.52f);Shot(MotionId.LieDown,.92f);
                Shot(MotionId.Prone,.92f);Shot(MotionId.Crouch,.5f);
                Shot(MotionId.Roll,.32f);Shot(MotionId.Roll,.47f);Shot(MotionId.Climb,.4f);
                Shot(MotionId.Climb,.63f);Shot(MotionId.Stun,.5f,145);
                if(model.Quadruped){
                    Shot(MotionId.Swim,.38f);Shot(MotionId.Push,.56f);Shot(MotionId.Pull,.56f);
                    Shot(MotionId.Stomp,.25f);Shot(MotionId.Block,.45f);
                    Shot(MotionId.Fear,.32f);Shot(MotionId.Cheer,.42f);Shot(MotionId.Intimidate,.35f);
                    Shot(MotionId.Dejected,.5f);Shot(MotionId.Fire,.53f);
                }else{
                    Shot(MotionId.Lift,.38f,130,MotionPreset.Small);Shot(MotionId.Lift,.38f,140,MotionPreset.Large);
                    Shot(MotionId.Lift,.38f,102,MotionPreset.Raised);Shot(MotionId.Push,.47f,115);
                    Shot(MotionId.Toss,.4f,-115);Shot(MotionId.Slam,.61f);Shot(MotionId.Punch,.3f);
                    Shot(MotionId.Pierce,.35f);Shot(MotionId.GroundCast,.57f,143);Shot(MotionId.Channel,.45f,158);
                }
                File.WriteAllBytes("Logs/Poses-"+model.key+".png",sheet.EncodeToPNG());
            }finally{
                stage.yaw=155;stage.zoom=1;
                RenderTexture.active=previous;
                UnityEngine.Object.DestroyImmediate(sheet);
            }
        }

        public static void Run()
        {
            if(!Application.isBatchMode)throw new InvalidOperationException("Batch mode only");
            if(Array.IndexOf(System.Environment.GetCommandLineArgs(),"-bakeWolf")>=0)WolfBuilder.Bake();
            var registered=BodyProfile.Models.SelectMany(m=>m.clips).Select(c=>c.action).Distinct().OrderBy(id=>id);
            var declared=Enum.GetValues(typeof(MotionId)).Cast<MotionId>()
                .Where(id=>id is not (MotionId.Hold or MotionId.Mirror)).OrderBy(id=>id);
            if(!registered.SequenceEqual(declared)||registered.Any(id=>(int)id%1000==0))
                throw new Exception("Duplicate, missing or invalid motion number");
            MotionStudio.CheckSections();
            int count=0,visible=ToonEntity.Visible.Count;
            var scene=SceneManager.GetActiveScene();
            int objects=scene.rootCount;
            bool dirty=scene.isDirty;
            using(var stage=new MotionStage()){
                foreach(var model in BodyProfile.Models){
                    CheckActions(stage,model);
                    if(Array.IndexOf(System.Environment.GetCommandLineArgs(),"-poseSheets")>=0)CapturePoses(stage,model);
                    const int cell=160;
                    if(model.requiredCount!=38||model.commonCount!=(model.HasHands?44:38))throw new Exception("Unexpected common motion count "+model.key);
                    const int columns=8;
                    int rows=(model.commonCount+columns-1)/columns;
                    var sheet=new Texture2D(cell*columns,cell*rows,TextureFormat.RGB24,false);
                    foreach(var clip in model.clips){
                        if(!model.TryMotion(clip.key,out int id)||model.Clip(id)!=clip)
                            throw new Exception("Unregistered motion "+model.key+"/"+clip.key);
                        if(!model.TryMotion(clip.number,out int numberId)||numberId!=id||
                            clip.number.Length!=5||clip.number!=$"M{(int)clip.action}")
                            throw new Exception("Wrong motion number "+clip.key);
                        if(id<model.commonCount){
                            if(!BodyProfile.Human.TryMotion(clip.number,out int common)||common>=BodyProfile.Human.commonCount||BodyProfile.Human.Clip(common).action!=clip.action||clip.native.HasValue)
                                throw new Exception("Unexpected common clip "+clip.key);
                        }else if(model==BodyProfile.Wolf?clip.action!=MotionId.Pounce:model==BodyProfile.Human?clip.action!=MotionId.Aim:clip.native?.ToString()!=clip.key)
                            throw new Exception("Unexpected unique clip "+clip.key);
                        int frame=clip.frames/2;
                        stage.Seek(model,clip,frame,Vector3.right);
                        var skin=stage.Actor.GetComponent<SkinnedMeshRenderer>();
                        if(skin&&skin.sharedMesh.bindposes.Length!=skin.bones.Length)
                            throw new Exception("Bone count mismatch "+model.key);
                        var bones=stage.Actor.GetComponentsInChildren<Transform>();
                        var pose=bones.Select(b=>b.localToWorldMatrix).ToArray();
                        var cloth=stage.Actor.GetComponentInChildren<MantleMotion>()?.GetComponent<MeshFilter>().sharedMesh;
                        var points=cloth?cloth.vertices:null;
                        stage.Seek(model,clip,clip.frames,Vector3.right);
                        stage.Seek(model,clip,frame,Vector3.right);
                        for(int i=0;i<bones.Length;i++){
                            if(!float.IsFinite(bones[i].position.x)||pose[i]!=bones[i].localToWorldMatrix)
                                throw new Exception(model.name+" "+clip.title+" rewind "+bones[i].name);
                        }
                        if(cloth&&!points.SequenceEqual(cloth.vertices))throw new Exception("Mantle rewind "+clip.title);
                        if(id<model.commonCount){
                            int n=model.clips.Take(model.commonCount).Count(c=>c.action<clip.action);
                            var previous=RenderTexture.active;
                            RenderTexture.active=(RenderTexture)stage.Render(cell,cell);
                            sheet.ReadPixels(new Rect(0,0,cell,cell),n%columns*cell,(rows-1-n/columns)*cell,false);
                            RenderTexture.active=previous;
                        }
                        if(clip.action==MotionId.Idle||clip.key=="Maul"||clip.action==MotionId.Pounce||
                            clip.action==MotionId.Fire||clip.action==MotionId.Death){
                            if(model==BodyProfile.Wolf){stage.yaw=clip.action==MotionId.Pounce?108:142;stage.zoom=.88f;}
                            if(model==BodyProfile.Deer||model==BodyProfile.Rabbit){
                                stage.yaw=128;stage.zoom=.96f;
                            }
                            var target=(RenderTexture)stage.Render(620,560);
                            stage.yaw=155;stage.zoom=1;
                            var previous=RenderTexture.active;
                            RenderTexture.active=target;
                            var image=new Texture2D(target.width,target.height,TextureFormat.RGB24,false);
                            image.ReadPixels(new Rect(0,0,target.width,target.height),0,0);
                            image.Apply();
                            File.WriteAllBytes("Logs/Studio"+model.key+clip.action+".png",image.EncodeToPNG());
                            UnityEngine.Object.DestroyImmediate(image);
                            RenderTexture.active=previous;
                        }
                        count++;
                    }
                    File.WriteAllBytes("Logs/Common-"+model.key+".png",sheet.EncodeToPNG());
                    UnityEngine.Object.DestroyImmediate(sheet);
                    Debug.Log("STUDIO "+model.name+" "+model.clips.Count);
                }
            }
            if(visible!=ToonEntity.Visible.Count||scene!=SceneManager.GetActiveScene()||objects!=scene.rootCount||dirty!=scene.isDirty)
                throw new Exception("Studio scene leak");
            Debug.Log($"STUDIO passed {BodyProfile.Human.commonCount} common motions, {count} playback checks including extras");
        }
    }
}
