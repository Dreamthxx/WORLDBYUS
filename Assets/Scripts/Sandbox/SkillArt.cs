using UnityEngine;
using UnityEngine.UIElements;

namespace Boxsand
{
    // Shared 40-unit drawing space. Thin inlaid edges over broad, muted planes.
    struct SkillArt
    {
        readonly Painter2D p;
        readonly float scale;
        readonly Color body,shadow,light;
        static readonly Color Edge=new Color32(31,45,50,255),Gold=new Color32(201,176,125,255);
        Vector2 point;
        internal SkillArt(Painter2D painter,float size,Color pigment){
            p=painter;scale=size/40;point=default;
            body=Color.Lerp(pigment,new Color32(158,165,161,255),.36f);
            shadow=Color.Lerp(body,Edge,.63f);
            light=Color.Lerp(body,new Color32(230,232,212,255),.51f);
            p.lineJoin=LineJoin.Round;p.lineCap=LineCap.Round;
        }
        Vector2 V(float x,float y)=>new Vector2(x,y)*scale;
        void Start(float x,float y){p.BeginPath();point=V(x,y);p.MoveTo(point);}
        void L(float x,float y){point=V(x,y);p.LineTo(point);}
        // Short, uniformly sampled curves also keep closed contours stable at 21px.
        void Q(float x,float y,float a,float b){
            var s=point;var c=V(x,y);var end=V(a,b);
            for(int i=1;i<=8;i++){
                float t=i/8f,d=1-t;
                point=d*d*s+2*t*d*c+t*t*end;p.LineTo(point);
            }
        }
        void Stroke(Color c,float w=1.7f){p.lineWidth=w*scale;p.strokeColor=c;p.Stroke();}
        void Fill(Color c,bool rim=false){
            p.ClosePath();p.fillColor=c;p.Fill();
            if(rim)Stroke(light,1.45f);
        }
        void Dot(float x,float y,float r,Color c){
            p.BeginPath();p.Arc(V(x,y),r*scale,0,360);p.fillColor=c;p.Fill();
        }
        void Facet(float x,float y,float w,float h){
            Start(x,y-h);L(x+w,y);L(x,y+h);L(x-w,y);Fill(body);
            Start(x,y-h);L(x,y+h);L(x-w,y);Fill(light);
        }
        void Potion(){
            Start(16,8);L(24,8);L(24,13);
            Q(24,15,28,17);Q(33,20,33,26);Q(33,38,20,38);
            Q(7,38,7,26);Q(7,20,12,17);Q(16,15,16,13);Fill(shadow,true);
            Start(9,23);Q(19,26,30,21);Q(34,36,20,36);Q(7,36,9,23);Fill(body);
            Start(28,22);Q(30,31,18,36);Q(33,36,30,21);Fill(shadow);
            Start(9,23);Q(18,26,30,21);Stroke(light);
            Start(15,3);Q(20,2,25,3);L(24,8);L(16,8);Fill(Gold);
            Start(14,9);Q(20,10,26,9);Stroke(light,2.5f);
            Start(11,26);Q(11,32,17,33);Stroke(light);
        }
        void Tank(){
            Start(7,21);L(30,18);Q(38,18,38,25);Q(38,32,32,33);L(13,37);
            Q(2,37,2,28);Q(2,22,7,21);Fill(shadow,true);
            Start(13,25);L(31,22);Q(38,21,38,27);Q(38,32,32,33);
            L(14,37);Q(8,38,8,31);Q(8,26,13,25);Fill(Edge,true);
            for(int i=0;i<3;i++){Dot(14+i*8.6f,31-i*1.7f,3.7f,body);Dot(14+i*8.6f,31-i*1.7f,1.65f,Edge);}
            Start(2,23);L(9,17);L(28,14);L(37,21);L(11,26);Fill(shadow,true);
            Start(2,23);L(9,17);L(15,22);L(11,26);Fill(body);
            Start(8,19);Q(8,9,17,9);Q(24,9,25,16);L(14,21);Fill(body,true);
            Start(14,21);L(16,15);L(24,13);L(25,17);Fill(shadow);
            Start(20,14);L(37,5);Stroke(Edge,5.5f);Stroke(Gold,3.3f);
            Start(32,5);L(35,11);Stroke(light,2);
        }
        void Comet(){
            Start(37,2);Q(30,11,29,21);L(35,17);Q(27,40,12,37);Q(0,34,5,22);Q(10,12,24,6);L(17,15);Fill(shadow,true);
            Start(9,25);Q(13,20,33,7);L(20,29);L(13,35);Fill(body);
            Facet(14,27,7,8);
            Start(2,16);L(13,6);Stroke(body,2);Start(26,35);L(37,23);Stroke(Gold);
        }
        void Vortex(){
            Dot(20,20,13,Edge);
            for(int i=0;i<2;i++){
                float f=i==0?1:-1;
                Start(20-18*f,20+11*f);Q(20-15*f,20-24*f,20+13*f,20-14*f);
                Q(20-5*f,20-15*f,20-8*f,20+4*f);L(20-10*f,20-2*f);Fill(body);
                Start(20-17*f,20+6*f);Q(20-11*f,20-16*f,20+5*f,20-15*f);Stroke(light);
                Start(20-14*f,20+9*f);Q(20-4*f,20+13*f,20+6*f,20+4*f);Stroke(shadow,2.5f);
            }
            Facet(20,20,4,7);Dot(35,10,2,Gold);Dot(5,30,2,Gold);
        }
        void Leap(){
            Start(2,32);Q(19,25,23,12);L(18,10);L(38,4);L(31,24);L(29,19);Q(20,32,2,32);Fill(body);
            Start(3,32);Q(20,24,38,4);L(26,10);Fill(light);
            Start(10,37);Q(24,34,31,26);Stroke(light);
            Start(3,24);L(12,14);L(17,15);Fill(body);Facet(11,9,2.5f,5);
        }
        void Ray(){
            Start(2,34);L(21,5);L(19,17);L(38,5);L(10,34);L(16,21);Fill(body);
            Start(2,34);L(18,19);L(21,5);Fill(light);
            Start(10,34);L(23,18);L(38,5);Fill(light);
            Start(5,19);L(15,4);Stroke(Gold);
        }
        void Hammer(){
            Start(6,35);L(25,12);Stroke(Edge,6);Stroke(Gold,3.8f);
            Start(6,29);L(12,34);Stroke(light,2);
            Start(12,9);L(18,2);L(36,16);L(30,25);L(23,20);L(21,16);Fill(shadow,true);
            Start(18,2);L(36,16);L(32,18);L(15,5);Fill(light);
            Start(30,11);L(36,16);L(30,25);L(25,21);Fill(body);
        }
        void Gauntlet(){
            // Segmented knuckles and a short jet distinguish a fired fist from a tether.
            Start(4,34);Q(4,25,13,21);L(18,26);L(10,37);L(12,30);Fill(Gold);
            Start(8,19);L(12,10);L(23,3);Q(26,1,29,5);L(37,15);
            Q(38,18,34,21);L(26,29);L(20,30);Fill(shadow,true);
            for(int i=0;i<3;i++){
                float x=13+i*5,y=10-i*3;
                Start(x,y);L(x+4,y-2);L(x+10,y+5);L(x+6,y+10);Fill(body);
            }
            Start(8,19);L(21,31);Stroke(Edge,6);Stroke(Gold,4);
            Start(14,15);L(22,13);L(26,17);L(18,23);Fill(light);
        }
        void Hook(){
            Start(8,37);Q(1,29,9,22);L(26,5);Q(35,1,37,10);Q(40,23,24,26);
            L(21,30);L(20,20);L(30,16);L(27,20);Q(37,14,31,9);L(27,10);L(12,25);Q(6,31,14,33);Fill(body);
            Start(5,32);Q(3,27,11,20);L(26,5);Q(33,1,36,8);Stroke(light);
            Start(11,15);L(20,24);Stroke(Gold,3);
            Start(16,27);L(22,33);L(29,35);Stroke(shadow,3);
        }
        void Shield(float x,float y,float r){
            Start(x,y-16*r);L(x+13*r,y-10*r);Q(x+13*r,y+6*r,x,y+17*r);
            Q(x-13*r,y+6*r,x-13*r,y-10*r);Fill(shadow,true);
            Start(x,y-13*r);L(x-10*r,y-8*r);Q(x-9*r,y+3*r,x,y+14*r);Fill(body);
            Start(x,y-13*r);L(x-10*r,y-8*r);L(x,y-5*r);Fill(light);
        }
        void Tower(){
            Start(4,35);L(10,27);L(12,15);L(7,11);L(7,6);L(14,6);L(14,10);
            L(26,10);L(26,6);L(33,6);L(33,11);L(28,15);L(30,27);L(36,35);Fill(shadow,true);
            Start(7,33);L(12,25);L(13,16);L(20,16);L(18,33);Fill(body);
            Start(10,15);L(30,15);Stroke(Gold,2);Facet(20,8,4,7);
        }
        void Wave(){
            Start(3,33);Q(9,7,25,7);Q(38,7,36,21);Q(29,14,24,19);Q(16,28,38,29);
            Q(26,40,3,33);Fill(shadow,true);
            Start(4,32);Q(18,0,35,15);Q(24,10,18,23);Q(14,34,4,32);Fill(body);
            Start(7,27);Q(20,1,34,13);Stroke(light,2.5f);Facet(10,10,2.4f,5);
        }
        void Eye(){
            Start(2,20);Q(19,-3,38,20);Q(21,43,2,20);Fill(shadow,true);
            Dot(20,20,9,body);Dot(20,20,5,Edge);Facet(19,17,2,4);
            Start(10,9);L(20,3);L(30,9);Stroke(Gold);
        }
        void Helix(){
            Start(10,4);L(30,4);Q(29,15,23,20);Q(29,25,30,36);L(10,36);
            Q(11,25,17,20);Q(11,15,10,4);Fill(shadow,true);
            Start(13,10);L(27,10);L(20,20);Fill(body);Start(11,35);L(20,25);L(29,35);Fill(Gold);
            Start(6,4);L(34,4);Stroke(light,2);Start(6,36);L(34,36);Stroke(light,2);
        }
        void Burst(){
            Facet(20,18,6,17);Facet(10,23,5,10);Facet(30,23,5,10);
            Start(2,33);Q(19,39,38,33);Stroke(Gold,2);
        }
        void Bow(){
            Start(2,26);Q(29,29,25,2);Q(40,34,2,26);Fill(body,true);
            Start(7,35);L(33,8);Stroke(Gold,2.5f);
            Start(24,8);L(37,3);L(33,16);Fill(light);
        }
        internal void Paint(VectorMark drawing){
            foreach(var layer in drawing.layers){
                Color tone=layer.paint switch{
                    "dark"=>shadow,"edge"=>Edge,"light"=>light,"gold"=>Gold,
                    "stone"=>new Color32(156,158,150,255),"metal"=>new Color32(129,146,155,255),
                    "glow"=>Color.Lerp(light,Color.white,.32f),_=>body};
                for(int i=0;i<=(layer.mirror?1:0);i++){
                    p.BeginPath();
                    for(int k=0;k<layer.points.Length;k++){
                        var point=layer.points[k];
                        var v=V(i==0?point.x:40-point.x,point.y);
                        if(k==0)p.MoveTo(v);else p.LineTo(v);
                    }
                    Fill(tone);
                }
            }
        }
        internal void Paint(string kind,string detail=null){
            switch(kind){
                case "potion":Potion();break;
                case "tank":Tank();break;
                case "comet":Comet();break;
                case "vortex":Vortex();break;
                case "leap":Leap();break;
                case "beam":Ray();break;
                case "hammer":Hammer();break;
                case "hook":Hook();break;
                case "gauntlet":Gauntlet();break;
                case "shield":Shield(20,19,1);Facet(20,19,3,8);break;
                case "mirror":Shield(13,18,.8f);Shield(26,22,.8f);break;
                case "tower":Tower();break;
                case "wave":Wave();break;
                case "eye":Eye();break;
                case "time":Helix();break;
                case "crystal":Burst();break;
                case "bolt":Bow();break;
                case "orbit":
                    Dot(20,20,11,shadow);Facet(20,20,5,10);
                    Start(7,20);Q(0,34,22,25);Q(45,11,30,12);Stroke(light,2.6f);
                    Dot(6,26,3,Gold);Dot(34,15,3,body);break;
                case "paw":
                    Start(7,32);Q(19,4,33,32);Q(32,38,20,33);Q(7,38,7,32);Fill(body,true);
                    Facet(6,18,4,6);Facet(15,10,4,7);Facet(25,10,4,7);Facet(34,18,4,6);break;
                case "heal":
                    Start(17,5);L(23,5);L(24,16);L(35,17);L(35,23);L(24,24);
                    L(23,35);L(17,35);L(16,24);L(5,23);L(5,17);L(16,16);Fill(body,true);break;
            }
            switch(detail){
                case "frost":Facet(5,7,3,6);break;
                case "ember":Start(4,13);L(6,2);L(10,10);Fill(Gold);break;
                case "echo":Dot(4,11,2,light);Dot(9,5,2,Gold);break;
                case "wind":Start(3,13);Q(4,6,13,3);Stroke(light,2);break;
            }
        }
    }
}
