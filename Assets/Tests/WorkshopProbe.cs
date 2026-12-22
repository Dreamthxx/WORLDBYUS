#if UNITY_EDITOR
using System;
using UnityEngine;
using UnityEngine.UIElements;
using Boxsand.Magic;

namespace Boxsand
{
    public sealed partial class SpellWorkshop
    {
        int launchedBefore;
        RenderTexture board;
        void SaveBoard(string name)
        {
            var previous=RenderTexture.active;
            var panel=root.panel;
            var flags=System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Public|System.Reflection.BindingFlags.Instance;
            var paint=panel.GetType().GetMethod("Repaint",flags,null,new[]{typeof(Event)},null);
            paint?.Invoke(panel,new object[]{new Event{type=EventType.Repaint}});
            RenderTexture.active=board;
            var snap=new Texture2D(board.width,board.height,TextureFormat.RGB24,false);
            snap.ReadPixels(new Rect(0,0,board.width,board.height),0,0);
            snap.Apply();
            System.IO.File.WriteAllBytes("Logs/"+name+".png",snap.EncodeToPNG());
            Destroy(snap);
            RenderTexture.active=previous;
        }
        void DragForProbe(VisualElement startElement,VisualElement destination)
        {
            var point=destination.worldBound.center;
            using(var down=PointerDownEvent.GetPooled(new Event {type=EventType.MouseDown,button=0,mousePosition=startElement.worldBound.center}))
                startElement.SendEvent(down);
            using(var move=PointerMoveEvent.GetPooled(new Event {type=EventType.MouseDrag,button=0,mousePosition=point}))
                editor.SendEvent(move);
            using(var up=PointerUpEvent.GetPooled(new Event {type=EventType.MouseUp,button=0,mousePosition=point}))
                editor.SendEvent(up);
        }

        internal void ProbeLinks(int tick,Action<bool,string> check)
        {
            if(tick==0)
            {
                board=RenderTexture.GetTemporary(1600,900,24);
                GetComponent<UIDocument>().panelSettings.targetTexture=board;
                controls.Edit(true);
                Load(new SpellRecipe("연쇄 사격"),"new");
                Attach(Rune.Bolt,draft.Root,null);
                check(Allowed(selected,Rune.Bolt,null) && !Allowed(selected,Rune.Capture,null),"bolt choices");
                Attach(Rune.Bolt,selected,null);
                check(edge.rune==Rune.Delay && edge.time==1 && focusAfter.origin==Origin.Player,"linked delay defaults");
                CloseLink();
                check(draft.nodes.Count==2,"cancel draft");
                Attach(Rune.Bolt,draft.Root,null);
            }
            if(tick==2)
            {
                DragForProbe(cards[selected],cards[draft.nodes[1]]);
                check(edge?.rune==Rune.Delay && focusAfter.origin==Origin.Player,"move sibling by pointer");
                CloseLink();
                Undo();
            }
            if(tick==4)
            {
                DragForProbe(pieces[(int)Rune.Bolt],cards[draft.nodes[1]]);
                check(edge?.rune==Rune.Delay && focusAfter.origin==Origin.Player,"drag bolt from tray");
                if(edge==null)Attach(Rune.Bolt,draft.nodes[1],null);
            }
            if(tick==6)
            {
                check(linkPanel.worldBound.height>100 && editor.worldBound.Contains(linkPanel.worldBound.center),"condition panel "+linkPanel.worldBound);
                SaveBoard("WorkshopLink");
            }
            if(tick==9)
            {
                ChooseCondition(Rune.Hit);
                check(focusAfter.origin==Origin.Here && !Permitted(Rune.Enter),"hit and invalid enter");
                ChooseCondition(Rune.Delay);
                ApplyLink();
                check(SpellCompiler.Valid(draft) && selected.origin==Origin.Player,"apply and validate");
                Undo();check(draft.nodes.Count==2,"undo link");
                Redo();check(draft.nodes.Count==4,"redo link");
                Select(draft.nodes[1]);
                Attach(Rune.Blast,selected,null);
                ApplyLink();
                Select(draft.nodes[1]);
            }
            if(tick==15)
            {
                SaveBoard("WorkshopChain");
                foreach(var pair in cards)
                    check(pair.Value.worldBound.width>10 && tree.worldBound.Contains(pair.Value.worldBound.center),"visible "+pair.Key.rune+" "+pair.Value.worldBound);
            }
            if(tick==16)
            {
                DragForProbe(pieces[(int)Rune.Expire],cards[draft.nodes[2]]);
                check(edge?.rune==Rune.Expire && proposal.nodes.Count==6,"replace seal by pointer");
                CloseLink();
                var area=new SpellRecipe("진입");
                var enter=area.Add(Rune.Enter,area.Add(Rune.Field));
                area.Add(Rune.Capture,area.Add(Rune.Chance,enter));
                check(!RuneDefinition.CanReplace(area,enter,Rune.Pulse) && SpellCompiler.Valid(area),"retain nested capture dependency");
            }
            if(tick==18)
            {
                Undo();
                var shot=SpellCompiler.Practice(draft);
                shot.nodes[1].time=.1f;
                var portal=shot.nodes[2];
                EditSeal(draft.nodes[2]);
                ChooseCondition(Rune.Delay,true);ApplyLink();
                check(SpellCompiler.Valid(draft),"instant valid");
                controls.Edit(false);
                GetComponent<UIDocument>().panelSettings.targetTexture=null;
                RenderTexture.ReleaseTemporary(board);
                world.Clear();
                Vector3 muzzle=Vector3.up*1.55f;
                launchedBefore=world.Launched;
                world.Cast(draft,muzzle,Vector3.forward,Vector3.forward*2);
                check(world.Launched==launchedBefore+2,"immediate two shots");
                world.Clear();launchedBefore=world.Launched;
                world.Cast(shot,muzzle,Vector3.forward,Vector3.forward*2);
                check(portal.time==1 && world.Launched==launchedBefore+1,"first shot");
            }
            if(tick==39)check(world.Launched==launchedBefore+1 && world.Active==0,"wait after expiry");
            if(tick==52)
            {
                check(world.Launched==launchedBefore+2 && world.Trace.Count==4,"second shot after expiry");
                world.Clear();
            }
        }
    }
}
#endif
