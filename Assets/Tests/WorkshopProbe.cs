#if UNITY_EDITOR
using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace Boxsand
{
    public sealed partial class SpellWorkshop
    {
        RenderTexture board;
        internal void CheckResourceDetails(bool visible,Action<bool,string> check)
        {
            check(controls.Readouts==visible&&(coords.style.display.value==DisplayStyle.Flex)==visible&&
                monitor.style.display.value==DisplayStyle.None&&fps.style.display.value==DisplayStyle.None,
                visible?"F3 shows coordinates without diagnostics":"F3 closes coordinate readout");
        }
        internal void PressTool(string name)
        {
            var b=root.Q<Button>(name);
            if(!b.enabledInHierarchy)throw new Exception("Disabled tool "+name);
            var center=b.worldBound.center;
            using(var down=PointerDownEvent.GetPooled(new Event{type=EventType.MouseDown,button=0,mousePosition=center}))
                b.SendEvent(down);
            using(var up=PointerUpEvent.GetPooled(new Event{type=EventType.MouseUp,button=0,mousePosition=center}))
                b.SendEvent(up);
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
                var panel=root.Q("vitals");
                check(healthFill.worldBound.width>0&&healthLine.worldBound.yMin>hud.worldBound.height*.8f&&
                    panel.worldBound.xMax<root.Q("slots").worldBound.xMin&&panel.resolvedStyle.borderTopLeftRadius>0&&
                    Mathf.Abs(panel.resolvedStyle.backgroundColor.a-.38f)<.01f,"translucent lower left resource panel at 720p");
            }
            if(tick==160){
                var vitals=root.Q("vitals").worldBound;
                var slots=root.Q("slots").worldBound;
                check(vitals.xMax<slots.xMin&&vitals.xMin>0&&vitals.xMin<40&&vitals.yMin>hud.worldBound.height*.8f&&
                    !vitals.Overlaps(movement.worldBound)&&staminaFill.worldBound.width>100&&flightFill.worldBound.width>100&&
                    staminaFill.worldBound.xMax<flightFill.worldBound.xMin,"two compact rows left of spells");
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
    }
}
#endif
