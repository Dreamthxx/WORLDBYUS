using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using Boxsand.Magic;

namespace Boxsand
{
    public sealed partial class SpellWorkshop
    {
        readonly HashSet<Inscription> moving=new();
        Vector2 deltaGraph;
        Rune supply;
        Inscription insert;
        bool dragged,copyBranch;
        VisualElement ghost;
        SpellRecipe cut;
        int cutRoot;

        void BeginGesture(PointerDownEvent e)
        {
            StopTrace();HideTip();
            world.Effects.Audio.Pick();
            title.Blur();search.Blur();
            pointer=e.pointerId;
            start=e.position;
            before=pan;
            copyBranch=e.shiftKey;
            editor.CapturePointer(pointer);
        }
        void Grab(PointerDownEvent e)
        {
            if(pointer>=0)return;
            Inscription node=null;
            for(var t=e.target as VisualElement;t!=null&&t!=tree;t=t.parent)
            {
                if(t is Button)return;
                if(t.userData is Inscription n){node=n;break;}
            }
            if(e.button==1 && node!=null){Cut(node);e.StopPropagation();return;}
            if(e.button!=0)return;
            BeginGesture(e);
            held=node;
            if(node!=null)
                foreach(var child in draft.nodes)if(draft.Within(child,node))moving.Add(child);
            e.StopPropagation();
        }

        void Drag(PointerMoveEvent e)
        {
            if(pointer<0||pointer!=e.pointerId)return;
            Vector2 pos=e.position;
            if(!dragged && (pos-start).sqrMagnitude<20)return;
            dragged=true;
            AimDrop(pos);
            e.StopPropagation();
        }

        void AimDrop(Vector2 pos)
        {
            if(carry!=Boost.Empty){AimSocket(pos);return;}
            bool stock=supply!=Rune.Cast;
            if(!stock && held==null)
            {
                fit=false;pan=before+pos-start;PositionCards();return;
            }
            Rune kind=stock?supply:held.rune;
            if(stock || copyBranch)
            {
                if(ghost==null)
                {
                    ghost=Box(editor,"dragGhost");ghost.pickingMode=PickingMode.Ignore;
                    ghost.Add(pixels.Sign(kind,32));
                    Text(ghost,Name(kind),"bold");
                }
                Vector2 at=editor.WorldToLocal(pos);
                ghost.style.left=at.x+15;ghost.style.top=at.y+12;
            }
            else
            {
                fit=false;
                deltaGraph=(pos-start)/zoom;
                PositionCards();
            }
            hover=insert=null;
            bool inside=tree.worldBound.Contains(pos);
            foreach(var pair in cards)
            {
                var n=pair.Key;
                if(!inside||moving.Contains(n))continue;
                Rect bounds=pair.Value.worldBound;
                if(vertical)bounds.yMax+=10*zoom;
                else bounds.xMax+=10*zoom;
                if(bounds.Contains(pos)){hover=n;break;}
            }
            if(inside && hover==null && kind!=Rune.Cast)
            {
                float best=14*14;
                var local=tree.WorldToLocal(pos);
                foreach(var n in draft.nodes)
                {
                    if(n==draft.Root || moving.Contains(n))continue;
                    Wire(n,out var a,out var b,out var bend);
                    for(int j=1;j<16;j++)
                    {
                        float dist=(local-Along(a,b,bend,j/16f)).sqrMagnitude;
                        if(dist<best){best=dist;insert=n;hover=draft.Find(n.parent);}
                    }
                }
            }
            if(stock && (Trigger(kind)||kind==Rune.Delay) && Seal(insert) && hover.IsBody)
            {hover=insert;insert=null;}
            if(stock && (Trigger(kind)||kind==Rune.Delay) && Replaceable(hover,kind))insert=null;
            bool valid=Allowed(hover,kind,insert);
            foreach(var pair in cards)
            {
                bool targeted=hover==pair.Key;
                bool available=!moving.Contains(pair.Key) && Allowed(pair.Key,kind,null);
                var card=pair.Value;
                card.EnableInClassList("validDrop",targeted ? valid : available);
                card.EnableInClassList("badDrop",targeted && !valid);
                card.MarkDirtyRepaint();
            }
            tree.MarkDirtyRepaint();
            feedback.text=hover==null ? stock?"빛나는 룬이나 연결선 위에 놓으세요":copyBranch?"가지 복제":"가지 이동"
                : !valid?insert!=null?"이 연결선에는 삽입할 수 없습니다":Reason(hover,kind)
                : stock && Replaceable(hover,kind)?$"{Caption(hover)}  →  {Name(kind)}   ·   조건 교체"
                : RuneDefinition.Bridge(hover,kind)!=Rune.Cast?$"{Name(hover.rune)}  →  발동 조건 선택  →  {Name(kind)}":insert!=null?$"{Name(hover.rune)} → {Name(kind)} → {Name(insert.rune)}"
                : $"{Name(hover.rune)}  →  {Name(kind)}";
        }

        bool Replaceable(Inscription n,Rune r)=>Seal(n) && (Trigger(r)||r==Rune.Delay)
            && draft.Find(n.parent) is {IsBody:true} p && CanConnect(p,r);

        bool Allowed(Inscription parent,Rune child,Inscription between)
        {
            if(parent==null || child==Rune.Cast)return false;
            if(held!=null && between!=null && held.parent==between.id)return false;
            if(held==null && between==null && Replaceable(parent,child))return RuneDefinition.CanReplace(draft,parent,child);
            if(!CanConnect(parent,child) && RuneDefinition.Bridge(parent,child)==Rune.Cast)return false;
            if(between==null)return true;
            var middle=new Inscription(child);
            return middle.Accepts(between.rune) || RuneDefinition.Bridge(middle,between.rune)!=Rune.Cast;
        }

        void Drop(PointerUpEvent e)
        {
            if(pointer<0||pointer!=e.pointerId||e.button!=0)return;
            e.StopPropagation();
            if(!dragged && ((Vector2)e.position-start).sqrMagnitude>20)dragged=true;
            if(dragged)AimDrop(e.position);
            if(carry!=Boost.Empty){DropSocket();return;}
            var node=held;var kind=supply;
            var target=hover;var between=insert;
            bool click=!dragged,duplicate=copyBranch;
            bool inTree=tree.worldBound.Contains(e.position);
            if(held!=null && !copyBranch && dragged && inTree && target==null)
                foreach(var child in moving)offsets[child.id]=offsets.GetValueOrDefault(child.id)+deltaGraph;
            CancelGesture();
            if(kind!=Rune.Cast)
            {
                if(click)target=selected;
                if(target==null){feedback.text=Guide;return;}
                Attach(kind,target,between);
            }
            else if(node!=null)
            {
                if(click || node==draft.Root){EditSeal(node);return;}
                if(duplicate && target==null && inTree){selected=node;Duplicate();return;}
                if(target==null){Select(node);return;}
                Attach(node.rune,target,between,draft,node,duplicate);
            }
        }

        void CancelGesture()
        {
            if(pointer<0)return;
            int id=pointer;pointer=-1;
            if(editor.HasPointerCapture(id))editor.ReleasePointer(id);
            ghost?.RemoveFromHierarchy();ghost=null;
            ClearSocketDrag();
            held=hover=insert=null;
            moving.Clear();deltaGraph=Vector2.zero;
            supply=Rune.Cast;dragged=copyBranch=false;
            foreach(var card in cards.Values)
            {
                card.RemoveFromClassList("validDrop");card.RemoveFromClassList("badDrop");
                card.MarkDirtyRepaint();
            }
            PositionCards();
        }

        void Cut(Inscription node)
        {
            if(node==draft.Root)return;
            selected=node;
            cut=draft.Clone();cutRoot=node.id;
            Remove();
            feedback.text=$"{Name(node.rune)} 가지 분리    ·    붙일 곳을 선택한 뒤 Ctrl + V";
        }
        void Paste()
        {
            if(cut==null)return;
            var node=cut.Find(cutRoot);
            Attach(node.rune,selected,null,cut,node,true);
        }

        // Build on a separate graph so an invalid splice (including its
        // descendants) cannot corrupt the live draft or its undo history.
        void Attach(Rune kind,Inscription parent,Inscription between,SpellRecipe from=null,
            Inscription source=null,bool copy=false)
        {
            if(source==null && Replaceable(parent,kind))
            {
                if(!RuneDefinition.CanReplace(draft,parent,kind))
                {
                    world.Effects.Audio.Deny();feedback.text=Reason(parent,kind);return;
                }
                var edit=draft.Clone();
                var seal=edit.Find(parent.id);
                OpenLink(edit,seal,seal);
                ChooseCondition(kind);
                return;
            }
            if(!Allowed(parent,kind,between) || source!=null && Replaceable(parent,kind) && Trigger(kind))
            {
                world.Effects.Audio.Deny();
                feedback.text=between==null?Reason(parent,kind):"이 연결선에 끼울 수 없습니다";
                return;
            }
            var next=draft.Clone();
            var dest=next.Find(parent.id);
            Inscription link=null;
            var bridge=RuneDefinition.Bridge(dest,kind);
            if(bridge!=Rune.Cast)
            {
                link=dest=next.Add(bridge,dest);
                if(bridge==Rune.Delay)link.time=1;
            }
            Inscription node;
            if(source==null)
            {
                node=next.Add(kind,dest);
                if(kind is Rune.Matter or Rune.Alter or Rune.Build or Rune.Flood)
                    for(var p=dest;p!=null;p=next.Find(p.parent))
                        if(Seal(p)){node.origin=Origin.Here;break;}
            }
            else if(copy)
            {
                var ids=new Dictionary<int,int>();
                int max=0;
                foreach(var item in next.nodes)max=Mathf.Max(max,item.id);
                var branch=from.nodes.FindAll(n=>from.Within(n,source));
                foreach(var n in branch)ids.Add(n.id,++max);
                foreach(var item in branch)
                {
                    var c=JsonUtility.FromJson<Inscription>(JsonUtility.ToJson(item));
                    c.id=ids[item.id];
                    c.parent=item==source?dest.id:ids[item.parent];
                    next.nodes.Add(c);
                }
                node=next.Find(ids[source.id]);
            }
            else
            {
                node=next.Find(source.id);
                if(next.Within(dest,node)){feedback.text="자기 가지 안에는 연결할 수 없습니다";return;}
                var old=next.Find(node.parent);
                node.parent=dest.id;
                if(Seal(old) && old.id!=between?.id && !next.nodes.Exists(c=>c.parent==old.id))next.nodes.Remove(old);
            }
            if(kind==Rune.Bolt && node.origin==Origin.Here && dest.rune==Rune.Delay && next.Find(dest.parent)?.IsBody==true)
                node.origin=Origin.Player;
            if(between!=null)
            {
                var child=next.Find(between.id);
                var second=RuneDefinition.Bridge(node,child.rune);
                if(second!=Rune.Cast)
                {
                    if(link!=null){feedback.text="먼저 한쪽 조건을 연결하세요";return;}
                    link=next.Add(second,node);
                    if(second==Rune.Delay){link.time=1;if(child.origin==Origin.Here)child.origin=Origin.Player;}
                }
                child.parent=second==Rune.Cast?node.id:link.id;
                next.nodes.Remove(node);
                next.nodes.Insert(next.nodes.IndexOf(child),node);
            }
            if(next.nodes.Count>SpellRecipe.MaxNodes){feedback.text="발동 조건을 포함해 64개까지 연결할 수 있습니다";return;}
            if(!RuneDefinition.ConnectionsValid(next))
            {
                feedback.text="하위 룬의 발동 조건과 맞지 않습니다";return;
            }
            if(link!=null){OpenLink(next,link,node);return;}
            CommitBranch(next,node,$"{Name(parent.rune)}  →  {Name(node.rune)}    ·    "+(between!=null?"사이에 삽입됨":"연결됨"));
        }

        void CommitBranch(SpellRecipe next,Inscription node,string message)
        {
            Remember();draft=next;selected=node;
            ResetLayout();Browse(false);activeGem=-1;
            ((ScrollView)details).scrollOffset=Vector2.zero;
            Rebuild();ScrollToSelected();Click();
            feedback.text=message;
        }
    }
}
