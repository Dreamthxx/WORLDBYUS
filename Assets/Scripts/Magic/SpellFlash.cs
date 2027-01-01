using UnityEngine;

namespace Boxsand.Magic
{
    public sealed class SpellFlash : MonoBehaviour
    {
        [SerializeField] LineRenderer line;
        [SerializeField] ParticleSystem sparks;
        Color tint;
        float age, width, span;
        bool beam, strike,discharge;
        StormArc arc;

        // Reserved, disabled component for a continuous beam. No flash lifetime or emitter restart.
        internal void Sustain(Vector3 from,Vector3 to,Aspect style,float width)
        {
            transform.position=from;
            line.transform.rotation=Quaternion.identity;
            line.transform.localScale=Vector3.one;
            line.loop=false;line.numCapVertices=5;
            line.positionCount=2;
            line.SetPosition(0,Vector3.zero);
            line.SetPosition(1,to-from);
            line.startColor=line.endColor=SpellVisual.Tint(style);
            line.widthMultiplier=width;
        }

        public void Play(Vector3 at, Vector3 end, Aspect style, float size, bool laser)
        {
            transform.position = at;
            tint = SpellVisual.Tint(style);
            age = 0;
            beam = laser;
            strike = false;
            width = size;
            discharge=laser&&style==Aspect.Storm&&(end-at).sqrMagnitude>.0025f;
            line.enabled=!discharge;
            if(discharge){
                arc??=new StormArc(transform);
                arc.Show(end-at,size);
            }else arc?.Hide();
            span=discharge?.34f:laser?.24f:.39f;
            line.startColor = line.endColor = tint;
            line.transform.localScale = Vector3.one;
            if (laser&&!discharge)
            {
                line.transform.rotation = Quaternion.identity;
                line.loop = false;
                line.positionCount = 10;
                for (int i = 0; i < 10; i++)
                {
                    Vector3 p = (end-at) * (i / 9f);
                    line.SetPosition(i, p);
                }
            }
            else if(!laser)
            {
                line.transform.rotation = Quaternion.Euler(Random.Range(-19,19),0,Random.Range(-22,22));
                SpellVisual.Circle(line, 40);
            }
            sparks.Clear();
            var main = sparks.main;
            main.startColor = tint;
            main.startSpeed = new ParticleSystem.MinMaxCurve(2, Mathf.Max(3, size*5));
            main.startLifetime=new ParticleSystem.MinMaxCurve(.09f,.24f);
            main.startSize=new ParticleSystem.MinMaxCurve(.028f,.092f);
            sparks.Emit(laser ? 4 : size<.45f ? 4 : 12);
            Update();
        }

        public void Strike(Vector3 point, Aspect style, bool direct)
        {
            var camera = Camera.main;
            Vector3 normal = camera ? (camera.transform.position-point).normalized : Vector3.back;
            var at = point + normal*.38f;
            Play(at, at, style, direct ? 1.42f : 1.08f, false);
            strike = true;
            span = .24f;
            var ring = line.transform;
            ring.rotation = Quaternion.LookRotation(Vector3.Cross(normal,Vector3.right),normal);
            line.positionCount = 48;
            for (int i=0; i<48; i++)
            {
                float a = i*Mathf.PI/24f;
                float r = i%4==0 ? (i%12==0 ? 1.19f : .87f) : .49f;
                line.SetPosition(i,new Vector3(Mathf.Sin(a)*r,0,Mathf.Cos(a)*r));
            }
        }

        void Update()=>Tick(Time.deltaTime);
        internal void Tick(float dt)
        {
            if(!enabled&&dt>0)sparks.Simulate(dt,true,false,false);
            age += dt;
            float t = Mathf.Clamp01(age / span);
            if(discharge)arc.Tick(t);
            if (strike)
            {
                var c = Color.Lerp(Color.white, tint, Mathf.Clamp01(t*4));
                c.a = 1-t;
                line.startColor = line.endColor = c;
            }
            if (!beam) line.transform.localScale = Vector3.one * width * (1-(1-t)*(1-t));
            line.widthMultiplier = (beam ? width*1.24f : strike ? .085f : Mathf.Min(.105f,width*.12f)) * (1-t);
            if (t >= 1) gameObject.SetActive(false);
        }
    }
}
