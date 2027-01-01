using Boxsand.Magic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Boxsand
{
    // Vector glyphs stay crisp when the panel scale changes.
    sealed partial class SpellGlyph : VisualElement
    {
        string key;
        Color ink;
        public SpellGlyph(string shape, Color tint, float size = 32)
        {
            style.width = style.height = size;
            style.flexShrink = 0;
            pickingMode = PickingMode.Ignore;
            generateVisualContent += Paint;
            Set(shape,tint);
        }

        public void Set(string shape, Color tint)
        {
            art=detail=lastSource=lastTitle=null;
            paths = null;drawing=null;
            key = shape;
            ink = tint;
            MarkDirtyRepaint();
        }

        public static string Shape(SpellRecipe skill)
        {
            if (skill.key=="lab-ice" || skill.nodes.Exists(n=>n.rune==Rune.Beam && n.aspect==Aspect.Frost))return "time";
            if (skill.key=="lab-rain")return "rain";
            if (skill.key=="lab-spring")return "water";
            if (skill.key=="lab-shatter")return "impact";
            if (skill.key=="lab-eater")return "gravity";
            if (skill.key.StartsWith("starter-")) return skill.key.Substring(8);
            foreach (var n in skill.nodes)
                if (n.rune != Rune.Cast) return Symbol(n.rune);
            return "spark";
        }

        public static string Symbol(Rune r) => r switch
        {
            Rune.Observe => "eye",
            Rune.Alter => "atom",
            Rune.Matter => "gem",
            Rune.Flood => "water",
            Rune.Build => "wall",
            Rune.Field => "vault", Rune.Capture => "catch", Rune.Pull => "gravity", Rune.Release => "release",
            Rune.Bolt => "comet",
            Rune.Hit => "impact", Rune.Blast => "spark",
            Rune.Beam => "orbit", Rune.OnCast => "cast",
            Rune.Copy => "copy", Rune.Reflect => "mirror", Rune.Fan => "fan",
            Rune.Warp => "blink",
            Rune.Track => "target", Rune.Near => "near",
            Rune.Echo => "echo",
            Rune.OnMove => "dash",
            Rune.Signal => "signal",
            Rune.Chance => "dice",
            Rune.Every => "tally",
            Rune.Repeat => "loop", Rune.Recur => "recur",
            Rune.Bounce => "bounce",
            Rune.Amplify => "amplify",
            Rune.Erase => "erase",
            Rune.Freeze => "time",
            Rune.Pulse => "pulse", Rune.Expire => "end", Rune.After => "timer", Rune.Delay => "delay",
            Rune.Cast => "play",
            Rune.Invoke => "book", Rune.Infuse => "inject", Rune.Enter => "enter",
            _ => "branch"
        };

        void Paint(MeshGenerationContext ctx)
        {
            float u = contentRect.width/40;
            if (u <= 0) return;
            var p = ctx.painter2D;
            if(drawing!=null){new SkillArt(p,contentRect.width,ink).Paint(drawing);return;}
            if(art!=null){new SkillArt(p,contentRect.width,ink).Paint(art,detail);return;}
            if(paths!=null){PaintMark(p,contentRect.width);return;}
            p.strokeColor = p.fillColor = ink;
            p.lineWidth = 2.6f*u;
            p.lineJoin = LineJoin.Round;
            p.lineCap = LineCap.Round;
            Vector2 P(float x,float y) => new Vector2(x,y)*u;
            void Path(bool fill, params float[] a)
            {
                p.BeginPath();
                p.MoveTo(P(a[0],a[1]));
                for (int i=2; i<a.Length; i+=2) p.LineTo(P(a[i],a[i+1]));
                if (fill) { p.ClosePath(); p.Fill(); } else p.Stroke();
            }
            void Arc(float x,float y,float radius,float start=0,float end=360)
            {
                p.BeginPath();
                p.Arc(P(x,y),radius*u,start,end);
                p.Stroke();
            }
            void Star(float x,float y,float s) => Path(true,x,y-s,x+s*.29f,y-s*.28f,x+s,y,x+s*.29f,y+s*.28f,
                x,y+s,x-s*.29f,y+s*.28f,x-s,y,x-s*.29f,y-s*.28f);
            switch (key)
            {
                case "copy": Path(false,6,24,6,6,24,6);Path(false,14,14,34,14,34,34,14,34,14,14);Star(24,24,7);break;
                case "rain": Path(false,5,11,13,5,23,5,35,12,23,12,18,21,25,21,14,35);Path(false,10,18,6,26);Path(false,33,18,29,26);break;
                case "near": Arc(20,20,14,30,150);Arc(20,20,14,210,330);Star(20,20,7);break;
                case "enter": Path(false,25,5,35,5,35,35,25,35);Path(false,4,20,27,20,17,10,27,20,17,30);break;
                case "cast": Star(20,20,14);Star(31,7,6);Star(8,30,5);break;
                case "delay": Path(true,10,6,16,6,16,34,10,34);Path(true,24,6,30,6,30,34,24,34);break;
                case "recur": Arc(20,20,14,45,325);Arc(20,20,8,225,510);Star(20,20,4);break;
                case "gem": Path(false,5,14,13,6,27,6,35,14,20,35,5,14,35,14);Path(false,13,6,20,35,27,6);break;
                case "eye": Path(false,3,20,11,12,20,9,29,12,37,20,29,28,20,31,11,28,3,20);Arc(20,20,6);break;
                case "atom": Arc(20,20,12);Star(20,20,8);Arc(10,8,3);Arc(29,31,3);break;
                case "catch": Path(false,5,21,10,33,30,33,35,21);Path(false,20,4,20,25,13,17,20,25,27,17);break;
                case "gravity": Arc(20,20,15,10,260);Arc(20,20,10,140,410);Star(20,20,6);break;
                case "release": Path(false,5,21,10,33,30,33,35,21);Path(false,20,24,20,4,13,12,20,4,27,12);break;
                case "impact": Arc(20,20,11);Path(false,5,35,35,5,25,6,35,5,34,15);break;
                case "book": Path(false,4,7,20,10,36,7,36,30,20,33,4,30,4,7);Path(false,20,10,20,33);Star(12,19,6);break;
                case "fan": Path(false,5,10,20,33,35,10);Path(false,20,33,20,4);Star(6,10,5);Star(34,10,5);Star(20,6,5);break;
                case "pulse": Path(false,3,20,11,20,16,7,23,33,28,20,37,20);break;
                case "end": Path(false,8,5,32,5,8,35,32,35,8,5);break;
                case "water":
                    Path(false,20,3,9,19,8,26,12,33,20,36,28,33,32,26,31,19,20,3);
                    Path(false,14,24,16,28,20,30);break;
                case "wall":
                    Path(false,4,8,36,8,36,32,4,32,4,8,4,20,36,20);Path(false,20,8,20,20);Path(false,12,20,12,32);Path(false,28,20,28,32);break;
                case "comet":
                    Arc(15,25,10,345,590);
                    Path(false,8,18,27,5,23,13,36,6,25,26);
                    Star(15,25,7);
                    break;
                case "mirror":
                    Path(false,16,5,6,20,16,35,26,20,16,5);
                    Path(false,24,5,34,20,24,35);
                    Star(16,20,6);
                    break;
                case "vault":
                    Arc(20,20,13,113,345); Arc(20,20,8,295,555);
                    Path(false,3,29,37,11);Star(31,30,6);
                    break;
                case "time":
                    for (int i=0;i<6;i++)
                    {
                        float a = Mathf.PI*i/3;
                        Vector2 dir = new Vector2(Mathf.Sin(a),Mathf.Cos(a));
                        Vector2 cross = new Vector2(dir.y,-dir.x);
                        Vector2 c = new Vector2(20,20),tip=c+dir*16;
                        Vector2 l = c+dir*10+cross*4,r=l-cross*8;
                        Path(false,20,20,tip.x,tip.y);
                        Path(false,l.x,l.y,tip.x,tip.y,r.x,r.y);
                    }
                    break;
                case "orbit":
                    Path(true,22,2,6,23,18,22,14,38,34,14,22,16,28,2);
                    Arc(20,20,16,148,245); Arc(20,20,16,330,421);
                    break;
                case "dice":
                    Path(false,5,5,35,5,35,35,5,35,5,5); Star(12,12,4); Star(20,20,4); Star(28,28,4); break;
                case "tally":
                    for (int x=9;x<34;x+=8) Path(false,x,8,x-3,32);
                    Path(false,4,28,37,12);break;
                case "loop":
                    Arc(20,20,13,32,335);Path(false,22,14,33,15,33,4);break;
                case "signal":
                    Star(20,20,6);Arc(20,20,11,130,230);Arc(20,20,11,-50,50);
                    Arc(20,20,17,130,230);Arc(20,20,17,-50,50);break;
                case "bounce": Path(false,4,8,17,31,34,6,23,10);Path(false,6,35,34,35);break;
                case "amplify": Path(false,7,25,20,12,33,25);Path(false,7,34,20,21,33,34);break;
                case "erase": Arc(20,20,14);Path(false,10,30,30,10);break;
                case "timer": Arc(20,21,14);Path(false,20,12,20,21,27,24);Path(false,17,3,23,3);break;
                case "branch": Path(false,8,33,8,20,30,20,30,8);Path(false,19,20,19,6);Arc(8,33,3);Arc(30,7,3);break;
                case "inject": Path(false,9,31,29,11,36,4,33,14,14,33,9,31,7,37); Star(11,11,8);break;
                case "turret": Path(false,4,34,12,21,18,28,24,21,36,34,4,34); Star(20,12,10);break;
                case "play": Path(true,10,5,35,20,10,35);break;
                case "dash": Path(false,6,9,16,20,6,31);Path(false,20,9,30,20,20,31);break;
                case "valley":
                    Path(false,3,31,15,10,27,31,3,31);
                    Path(false,21,20,26,13,37,31,27,31);
                    Path(false,10,19,15,22,20,19);
                    Arc(30,7,3);break;
                case "descent":
                    Path(false,5,8,20,17,35,8);Path(false,5,17,20,26,35,17);
                    Path(false,10,28,20,34,30,28);break;
                case "target": Arc(20,20,14);Arc(20,20,7);Star(20,20,3);break;
                case "echo": Arc(16,20,12);Arc(24,20,12);break;
                case "blink": Path(false,4,24,16,5,12,16); Path(false,36,16,24,35,28,24);Star(20,20,12);break;
                case "duplicate":Path(false,15,10,15,4,35,4,35,25,30,25);Path(false,5,13,25,13,25,35,5,35,5,13);break;
                case "delete":Path(false,5,10,35,10);Path(false,10,15,12,35,28,35,30,15);Path(false,16,5,24,5);break;
                default: Star(19,21,16);Star(32,8,6);Star(31,32,5);break;
            }
        }
    }
}
