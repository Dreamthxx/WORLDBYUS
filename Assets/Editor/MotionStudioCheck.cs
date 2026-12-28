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
                Click(980,144); // 공통 / 행동
                Click(980,231); // M1003
                if(w.Motion.action!=MotionId.Alert)throw new Exception("Wrong action row");
                Click(980,115); // Only the 고유 branch remains visible.
                if(w.expanded.Contains("공통")||w.Motion.action!=MotionId.Alert)
                    throw new Exception("Fold changed playback");
                Click(980,174); // 고유 / 공격·방어
                Click(980,201);
                if(w.Motion.action!=MotionId.Aim)throw new Exception("Wrong unique clip");
                w.clips="M2001";
                Click(980,172);
                if(w.Motion.action!=MotionId.Walk)throw new Exception("Search did not reveal a hidden clip");
                Click(312,91);
                if(w.preset!=MotionPreset.Fast)throw new Exception("Speed control");
                w.clips="M3004";
                Click(980,172);
                Click(275,91);
                if(w.Motion.action!=MotionId.Land||w.preset!=MotionPreset.Strong)
                    throw new Exception("Strong landing control");
                Click(214,91);
                if(w.preset!=MotionPreset.Normal)throw new Exception("Landing control");
                w.clips="M2001";
                Click(980,172);
                Click(980,144);
                if(w.rows.Any(r=>r.index>=0))throw new Exception("Folded search results");
                w.clips="";
                Click(60,302);
                if(w.expanded.Contains("공통")||!w.expanded.Contains("공통/행동")||w.Motion.action!=MotionId.Walk)
                    throw new Exception("Lost group state or common clip");
                Click(980,115);
                Click(980,172);
                w.SendEvent(new Event{type=EventType.Repaint});
                if(w.failure!=null||w.Motion.action!=MotionId.Idle||!w.preview)
                    throw new Exception("Could not reopen the section: "+w.failure);
                w.searchCollapsed.Clear();
                for(int model=0;model<BodyProfile.Models.Count;model++){
                    w.Select(model,0);
                    w.Outline("마법 시전");
                    if(w.rows.Count(r=>r.index>=0&&r.index<w.Model.commonCount)!=(w.Model.Quadruped?0:5)||w.rows.Any(r=>r.index>=0&&w.Model.clips[r.index].group!="마법 시전"))
                        throw new Exception("Category search "+w.Model.key);
                    foreach(var query in new[]{"M2005","구르기","Roll"}){
                        w.Outline(query);
                        if(w.Model.Quadruped){
                            if(w.rows.Any(r=>r.index>=0))throw new Exception("Unsupported roll");
                            continue;
                        }
                        if(!w.Model.TryMotion(query=="구르기"?"Roll":query,out int handle)||w.rows.Count(r=>r.index>=0)!=1||
                            w.Model.clips[w.rows.Last().index]!=w.Model.Clip(handle))
                            throw new Exception("Roll search "+query);
                    }
                    foreach(var query in new[]{"피격","반응","M7"}){
                        w.Outline(query);
                        if(w.rows.Count(r=>r.depth==1)!=1||w.rows.Count(r=>r.index>=0)!=(w.Model.Quadruped?2:6)||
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
                        if(row.path!=(row.index<w.Model.commonCount?"공통/":"고유/")+clip.group)
                            throw new Exception("Wrong branch "+clip.key);
                    }
                }
                Debug.Log("STUDIO two-level categories, search, playback and model change passed");
            }finally{w.Close();}
        }
    }

    public static class MotionStudioCheck
    {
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
                    const int cell=160;
                    if(model.commonCount!=(model.Quadruped?10:42))throw new Exception("Unexpected common motion count "+model.key);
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
