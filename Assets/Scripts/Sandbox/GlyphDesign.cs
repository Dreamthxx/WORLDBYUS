using Boxsand.Magic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Boxsand
{
    sealed partial class SpellGlyph
    {
        Vector2[][] paths;
        string lastSource;
        Color accent,shade;
        Aspect lastAspect;
        void Palette(SpellRecipe s,Color fallback){
            string code=s.lua;
            bool Uses(string kind)=>code.Contains("'"+kind+"'")||code.Contains("\""+kind+"\"");
            // Prefer the output material over the generator's generic header tint.
            (Color32 main,Color32 edge)=
                Uses("Fire")||Uses("ember")?(new Color32(236,141,95,255),new Color32(251,211,133,255)):
                Uses("Storm")||Uses("Charge")?(new Color32(191,160,225,255),new Color32(250,216,148,255)):
                Uses("Void")||Uses("decoy")?(new Color32(190,156,206,255),new Color32(141,213,194,255)):
                Uses("jade")||Uses("Wind")?(new Color32(127,197,174,255),new Color32(231,200,128,255)):
                Uses("Water")||Uses("Ice")||Uses("Frost")||Uses("Cool")?(new Color32(131,192,220,255),new Color32(209,240,232,255)):
                code.Contains("heal(")?(new Color32(158,201,133,255),new Color32(236,215,168,255)):
                ((Color32)fallback,(Color32)RuneEtching.Gold);
            ink=main;accent=edge;shade=Color.Lerp(ink,new Color(.06f,.11f,.14f),.55f);
        }
        internal void Set(SpellRecipe recipe,Color tint){
            if(recipe.Scripted&&lastSource==recipe.lua&&paths!=null){
                if(SpellVisual.First(recipe)!=lastAspect){Palette(recipe,tint);lastAspect=SpellVisual.First(recipe);MarkDirtyRepaint();}
                return;
            }
            Set(Shape(recipe),tint);
            if(recipe.Scripted){Palette(recipe,tint);lastAspect=SpellVisual.First(recipe);paths=Design(recipe);lastSource=recipe.lua;}
        }
        // Inline Lua metadata, retained by the ordinary save/clone/export path.
        // A point is two hex digits (x,y). Never evaluate the drawing as code.
        internal static Vector2[][] ReadMark(string code){
            int from=code.IndexOf("-- icon:",System.StringComparison.Ordinal);
            if(from<0||from!=0&&code[from-1]!='\n')return null;
            from+=8;
            int end=code.IndexOf('\n',from);
            int length=(end<0?code.Length:end)-from;
            if(length<5||length>128)return null;
            string[] strokes=code.Substring(from,length).Trim().Split('/');
            if(strokes.Length>4)return null;
            var result=new Vector2[strokes.Length][];
            int count=0;
            Vector2 min=Vector2.one*16,max=Vector2.zero;
            const string digits="0123456789abcdef";
            for(int i=0;i<strokes.Length;i++){
                string[] points=strokes[i].ToLowerInvariant().Split(new[]{' '},System.StringSplitOptions.RemoveEmptyEntries);
                if(points.Length<2||(count+=points.Length)>32)return null;
                var line=result[i]=new Vector2[points.Length];
                for(int j=0;j<points.Length;j++){
                    string pair=points[j];
                    if(pair.Length!=2)return null;
                    int x=digits.IndexOf(pair[0]),y=digits.IndexOf(pair[1]);
                    if(x<0||y<0)return null;
                    line[j]=new Vector2(x,y);
                    if(j>0&&line[j-1]==line[j])return null;
                    max=Vector2.Max(max,line[j]);min=Vector2.Min(min,line[j]);
                }
            }
            return count>=4&&max.x-min.x>=5&&max.y-min.y>=5?result:null;
        }

        internal static Vector2[][] Design(SpellRecipe s){
            var original=ReadMark(s.lua);
            if(original!=null)return original;
            // Whitespace between a function and '(' is valid Lua. Ignore notes
            // that happen to mention operations the spell does not use.
            string code=System.Text.RegularExpressions.Regex.Replace(s.lua,@"--[^\n]*|\s+(?=\()","");
            bool Uses(string token){
                int at=0;
                while((at=code.IndexOf(token,at,System.StringComparison.Ordinal))>=0){
                    if(at==0||!char.IsLetterOrDigit(code[at-1])&&code[at-1]!='_')return true;
                    at+=token.Length;
                }
                return false;
            }
            // Choose a silhouette by action. Secondary strokes encode an extra
            // mechanic or repeated fire. The same source always gives the same seal.
            string primary=
                Uses("capture(")&&Uses("follow(")?"19 3d cd e9 b7 47 19 / 46 63 a3 b6 46 / 94 e2":
                Uses("possess(")?"23 83 d3 / 35 59 8d ba d5 / 86 88":
                Uses("decoy")?"17 53 78 5c 17 / 99 b4 e8 bc 99":
                Uses("arm(")&&Uses("custom")?"2d 59 b9 dd 2d / 69 47 63 a3 c7 a9 / 95 e2 f4 b7":
                Uses("arm(")?"2d 59 b9 dd 2d / 69 55 92 a6 99 / 95 e3":
                Uses("figure(")&&Uses("post(")&&Uses("rail(")?"23 b3 d5 b7 27 23 / 67 6e 8e 87":
                Uses("figure(")&&Uses("symmetry(")?"72 15 68 7d / 92 e5 a8 9d":
                Uses("heal(")?"62 92 96 d6 d9 99 9d 6d 69 29 26 66 62":
                Uses("guard(")?"23 81 d3 cb 8e 4b 23 / 85 8a":
                Uses("draw(")||Uses("field(")?"d6 93 53 28 5c 9d c9 a6 76 68":
                Uses("figure(")&&Uses("joint(")?"17 43 79 88 b3 e7 b6 8d 56 17":
                Uses("warp(")||Uses("dash(")?"13 63 b8 6d 1d 68 13 / 93 e8 9d":
                Uses("visibility")?"16 53 b3 e6 b9 59 16 / 32 cd":
                Uses("timescale(")||Uses("stop(")?"22 d2 4c 2e de 22 / 6b 9b":
                Uses("repair(")?"2e 18 54 84 56 89 b5 d6 da 9d 6c 2e":
                Uses("kick(")||Uses("lift(")?"1b 85 eb / 7e 75 / 51 b1":
                Uses("Fire")&&Uses("bolt(")?"52 96 b4 d9 bd 6e 2b 36 59 52":
                Uses("Frost")&&Uses("bolt(")?"81 3a 8e da 81 / 3a da":
                Uses("reflect(")?"17 a7 / 65 96 8a 4b / c2 ed":
                Uses("ribbon(")?"16 41 83 a9 d8 e5 / 1a 5d 99 b6 e9":
                Uses("spawn(")&&Uses("blast(")?"2a 45 95 c9 ad 4e 2a / 77 83 b2 / d1 b4 e4":
                Uses("spawn(")||Uses("build(")?"23 53 55 a5 a3 d3 d7 b9 bd 4d 49 27 23":
                Uses("matter(")||Uses("flow(")?"81 38 3b 6e ae db c8 81":
                Uses("beam(")?"a1 38 78 5e d6 96 a1":
                Uses("blast(")?"82 95 d4 b7 e9 ab bd 89 5d 5a 19 57 34 75 82":
                Uses("bolt(")?"2c 36 94 e1 c7 9c 4d 2c / 4b 88":
                "81 c8 8e 48 81";
            uint hash=2166136261;
            foreach(char letter in code)hash=unchecked((hash^letter)*16777619);
            string accent=Uses("spin(")?" / 18 55 95 / e8 bb 7b":
                Uses("visibility")&&Uses("bolt(")?" / 74 97 88 68 74":
                Uses("every(")?" / 32 51 / be dd":Uses("lift(")?" / 5a 87 ba":
                Uses("draw(")?" / 88 99 8a 79 88":
                (hash%4) switch{0=>" / 24 42",1=>" / b2 d4",2=>" / 2b 4d",_=>" / bc de"};
            var strokes=ReadMark("-- icon: "+primary+accent)??ReadMark("-- icon: "+primary);
            if(strokes==null)return null;
            // Vary the proportions without mirroring directional spells.
            float shear=((int)((hash>>5)%7)-3)*.22f;
            foreach(var stroke in strokes)for(int j=0;j<stroke.Length;j++){
                var v=stroke[j];
                stroke[j]=new Vector2(Mathf.Clamp(v.x+shear*(v.y-8)/6,0,15),v.y);
            }
            return strokes;
        }
        void PaintMark(Painter2D pen,float size){
            pen.lineCap=LineCap.Round;pen.lineJoin=LineJoin.Round;
            Vector2 Point(Vector2 v)=>(v+Vector2.one*.5f)*(size/16);
            for(int j=0;j<paths.Length;j++){
                var line=paths[j];
                bool closed=line.Length>3&&line[0]==line[^1];
                bool detail=j==paths.Length-1&&j>0;
                pen.BeginPath();pen.MoveTo(Point(line[0]));
                for(int i=1;i<line.Length;i++){
                    var v=Point(line[i]);
                    if(i+1==line.Length){pen.LineTo(v);continue;}
                    var a=Point(line[i-1]);var b=Point(line[i+1]);
                    float k=Vector2.Dot((v-a).normalized,(b-v).normalized)>.15f?.3f:.08f;
                    pen.LineTo(Vector2.Lerp(v,a,k));
                    pen.QuadraticCurveTo(v,Vector2.Lerp(v,b,k));
                }
                if(closed){
                    pen.ClosePath();pen.fillColor=detail?accent:shade;pen.Fill();
                }
                pen.lineWidth=size*(detail?.068f:.078f);
                pen.strokeColor=detail?accent:ink;pen.Stroke();
                if(closed&&!detail){
                    pen.lineWidth=size*.049f;pen.strokeColor=accent;pen.BeginPath();
                    int top=0;
                    for(int k=1;k<line.Length-1;k++)if(line[k].y<line[top].y)top=k;
                    pen.MoveTo(Point(line[top]));pen.LineTo(Point(line[top+1]));pen.Stroke();
                }
            }
        }
    }
}
