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
        internal void CheckResourceDetails(bool visible,Action<bool,string> check)
        {
            check(controls.Readouts==visible&&(resourceDetails.style.display.value==DisplayStyle.Flex)==visible&&
                (history.style.display.value==DisplayStyle.Flex)==visible&&(fps.style.display.value==DisplayStyle.Flex)==visible&&
                resourceDetails.text.Contains("체력 100/100")&&resourceDetails.text.Contains("기력")&&resourceDetails.text.Contains("비행"),
                visible?"F3 shows precise resources, history and FPS":"F3 closes resource readout");
        }
        internal void DefeatBoard(int tick,Action<bool,string> check)
        {
            if(tick==153){
                board=RenderTexture.GetTemporary(1440,900,24,RenderTextureFormat.ARGB32);
                GetComponent<UIDocument>().panelSettings.targetTexture=board;
            }
            if(tick==164){
                var previous=RenderTexture.active;
                RenderTexture.active=board;
                GL.Clear(true,true,Color.clear);
                RenderTexture.active=previous;
            }
            if(tick!=165)return;
            var retry=root.Q<Button>("retry");
            check(controls.DeathOpen&&caster.Motor.Suspended&&!controls.CameraRig.enabled&&Time.timeScale==0&&
                deathScreen.resolvedStyle.display==DisplayStyle.Flex&&hud.resolvedStyle.display==DisplayStyle.None&&
                root.Q<Label>("deathReason").text.Contains("도약")&&retry.enabledInHierarchy&&
                !root.Q<Button>("mainMenu").enabledInHierarchy,"death screen pauses combat and reports leap");
            SaveBoard("DeathBoard",true);
            var center=retry.worldBound.center;
            using(var down=PointerDownEvent.GetPooled(new Event {type=EventType.MouseDown,button=0,mousePosition=center}))
                retry.SendEvent(down);
            using(var up=PointerUpEvent.GetPooled(new Event {type=EventType.MouseUp,button=0,mousePosition=center}))
                retry.SendEvent(up);
            GetComponent<UIDocument>().panelSettings.targetTexture=null;
            RenderTexture.ReleaseTemporary(board);
            check(!controls.DeathOpen&&Time.timeScale==1&&controls.CameraRig.enabled&&!caster.Motor.Suspended,"retry resumes movement and camera");
        }
        internal void DuelBoard(int tick,Action<bool,string> check)
        {
            if(tick==58)check(Ink.Focused&&hud[0]==Ink&&Ink.pickingMode==PickingMode.Ignore,"heavy hit ink under HUD");
            if(tick==77)check(!Ink.Active,"hit wash clears");
            if(tick==216)check(Ink.Danger>0,"low health warning");
            if(tick==375)check(!Ink.Focused,"plain beam skips accents");
            if(tick==391)check(Ink.Focused,"blast hit draws focus lines");
            if(tick==348)check(!bars[0].visible&&!gate.Opponent.BarVisibleFrom(caster.View.transform.position),"cover occludes goblin health");
            if(tick==430)check(bars[0].visible&&bars[0].plate.style.opacity.value is >0 and <.76f,
                $"enemy bar fades after last hit, shown={bars[0].visible}, alpha={bars[0].plate.style.opacity.value:F2}");
            if(tick==440)check(!bars[0].visible&&gate.Opponent.Health>0,"wounded goblin bar expires");
            if(tick==492)check(!bars[0].visible,"dead goblin has no floating health");
            if(tick is 30 or 360 or 198){
                board=RenderTexture.GetTemporary(tick==198?1280:1440,tick==198?720:900,24,RenderTextureFormat.ARGB32);
                GetComponent<UIDocument>().panelSettings.targetTexture=board;
            }
            if(tick is 48 or 57 or 159 or 167 or 374 or 215){
                var previous=RenderTexture.active;
                RenderTexture.active=board;
                GL.Clear(true,true,Color.clear);
                RenderTexture.active=previous;
            }
            if(tick is 49 or 58 or 160 or 168 or 375)SaveBoard("DuelBoard"+tick,true);
            if(tick==216){
                SaveBoard("Duel720",true);
                check(healthFill.worldBound.width>0&&healthLine.worldBound.yMin>hud.worldBound.height*.65f&&
                    flightLine.worldBound.yMax<root.Q("slots").worldBound.yMin,"compact combat HUD at 720p");
            }
            if(tick==160){
                var vitals=root.Q("vitals").worldBound;
                var slots=root.Q("slots").worldBound;
                check(Mathf.Abs(vitals.center.x-slots.center.x)<1&&vitals.yMax<slots.yMin&&vitals.height<=44&&
                    vitals.width<=slots.width&&staminaFill.worldBound.width>100&&flightFill.worldBound.width>100&&
                    staminaFill.worldBound.xMax<flightFill.worldBound.xMin,"two compact rows above spells");
                check(!bars[0].visible&&bars[0].life.value==100,"no idle overhead health");
            }
            if(tick==168)check(life.Fresh&&life.value==40&&root.Q("healthLoss").worldBound.width>healthFill.worldBound.width,"damage holds lost health");
            if(tick==49)check(!equipped.worldBound.Overlaps(root.Q("vitals").worldBound),"spell title clears resource bars");
            if(tick==375)check(bars[0].visible&&bars[0].life.Fresh&&bars[0].life.value==86&&
                bars[0].plate.worldBound.width<=70&&bars[0].plate.worldBound.height<=7&&bars[0].plate.style.opacity.value<1&&
                root.Q("enemyLoss").worldBound.width>root.Q("enemyFill").worldBound.width&&
                bars[0].plate.resolvedStyle.borderTopWidth==0&&healthFill.parent.resolvedStyle.borderLeftWidth==0,
                "borderless bars and yellow damage trail");
            if(tick is 170 or 441 or 218){
                GetComponent<UIDocument>().panelSettings.targetTexture=null;
                RenderTexture.ReleaseTemporary(board);
            }
        }
        void SaveBoard(string name,bool alpha=false)
        {
            var previous=RenderTexture.active;
            var panel=root.panel;
            var flags=System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Public|System.Reflection.BindingFlags.Instance;
            var paint=panel.GetType().GetMethod("Repaint",flags,null,new[]{typeof(Event)},null);
            paint?.Invoke(panel,new object[]{new Event{type=EventType.Repaint}});
            RenderTexture.active=board;
            var snap=new Texture2D(board.width,board.height,alpha?TextureFormat.RGBA32:TextureFormat.RGB24,false);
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
                // Tab now opens the ability forge. Mount the legacy graph only
                // for its pointer and layout tests, then restore the normal view.
                Display(forge,false);
                Display(root.Q("bench"),true);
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
                Display(root.Q("bench"),false);
                Display(forge,true);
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
