using UnityEngine;
using Boxsand.Environment;

namespace Boxsand.Magic
{
    internal sealed partial class AbilityTrial
    {
        readonly Vector3[] drift=new Vector3[6];
        readonly float[] hurt=new float[6];
        readonly int[] order=new int[6];
        readonly System.Collections.Generic.Dictionary<(int,string),(float value,float end)> effects=new();
        Vector3 travel;
        float Factor(int index,string name)=>effects.TryGetValue((index,name),out var e)&&clock<e.end?e.value:1;
        public int Target(LuaCast cast,Vector3 at,float range,int nth,bool mobile=false){
            int count=0;
            for(int i=0;i<targets;i++){
                float d=(enemies[i]-at).sqrMagnitude;
                if(d>range*range||(enemies[i]-Player).sqrMagnitude>3600)continue;
                int k=count;
                while(k>0&&(enemies[order[k-1]]-at).sqrMagnitude>d){order[k]=order[k-1];k--;}
                order[k]=i;count++;
            }
            return count<nth?0:-1-order[nth-1];
        }
        public Vector3? Location(LuaCast cast,int id,bool velocity){
            if(id==0)return velocity?travel:Player;
            if(id<0){
                if(-id>targets)return null;
                return velocity?drift[-id-1]:enemies[-id-1];
            }
            if(bodies[id].left<=0)return null;
            return velocity?(bodies[id].spec.op==Op.Spawn?bodies[id].motion.velocity:bodies[id].v):bodies[id].spec.at;
        }
        public bool CanLift(LuaCast cast,int target)=>false;
        public float Measure(LuaCast cast,int id,string key){
            if(id==0)return key switch{
                "hp"=>Health,"alive"=>1,"stamina"=>stamina,"flight"=>2,
                "grounded"=>scenario==2&&clock<.55f||Player.y>.1f?0:1,"dash"=>scenario==2&&clock>=1&&clock<1.15f?1:0,
                "ice"=>scenario==7?1:0,"shock"=>scenario==5?1:0,_=>0};
            if(id>0)return key=="hp"?Durability(cast,id):key=="alive"?(bodies[id].left>0?1:0):bodies[id].motion.Read(key);
            if(-id>targets)return 0;
            return key switch{"hp"=>Mathf.Max(0,100-hurt[-id-1]),"alive"=>1,"grounded"=>enemies[-id-1].y<=1.001f?1:0,
                "sees"=>State("visibility")*Factor(-id-1,"sight")>0?1:0,_=>0};
        }
        public bool Trace(LuaCast cast,Vector3 at,Vector3 dir,float range,out Vector3 hit,out Vector3 normal,out int target,out string kind){
            target=0;kind="world";
            normal=Vector3.up;hit=default;bool found=false;
            if(dir.y<-.0001f&&at.y>=0&&-at.y/dir.y<=range){range=-at.y/dir.y;hit=at+dir*range;found=true;}
            for(int i=0;i<targets;i++){
                var d=enemies[i]-at;float front=Vector3.Dot(d,dir);
                float det=.25f-(d.sqrMagnitude-front*front);if(det<0)continue;
                float t=front-Mathf.Sqrt(det);if(t<0||t>range)continue;
                target=-i-1;kind="actor";range=t;hit=at+dir*t;normal=(hit-enemies[i]).normalized;found=true;
            }
            return found;
        }
        public MatterSample? Sample(Vector3 at){
            int x=Mathf.RoundToInt(at.x)+5,y=Mathf.RoundToInt(at.y)+1,z=Mathf.RoundToInt(at.z)+5;
            if(x<0||x>=GridWidth||z<0||z>=GridDepth||y<0||y>1)return null;
            var s=cells[x+GridWidth*z+Slice*y];
            return s.gone?null:new MatterSample(s.kind,s.temperature,s.v,s.chargedUntil>clock,s.hot);
        }
        void StepActors(){
            float dt=LuaCast.Step;
            Player+=travel*(dt*State("pace"));
            travel=Vector3.MoveTowards(travel,Vector3.zero,20*dt);
            if(Player.y>0||travel.y>0)travel.y-=30*dt*State("gravity");
            if(Player.y<0){var foot=Player;foot.y=0;Player=foot;travel.y=Mathf.Max(0,travel.y);}
            for(int i=0;i<targets;i++){
                float t=dt*Factor(i,"time");
                Displace(i,drift[i]*t);
                if(enemies[i].y<1){enemies[i].y=1;drift[i].y=0;}
                drift[i]=Vector3.MoveTowards(drift[i],Vector3.zero,16*t*Factor(i,"grip"));
            }
        }
        void Displace(int index,Vector3 step){
            // Only count the target's own horizontal approach. Exclude scripted
            // strafing, moving the caster, and changes in elevation.
            if(targets==1&&scenario is 0 or 6){
                var delta=Vector3.ProjectOnPlane(Player-enemies[index],Vector3.up);
                var after=delta-Vector3.ProjectOnPlane(step,Vector3.up);
                r.pullDistance+=Mathf.Max(0,delta.magnitude-after.magnitude);
            }
            enemies[index]+=step;
        }
        void HitSample(int i,float baseDamage){
            float amount=baseDamage*Factor(i,"damage");
            r.damage+=amount;r.targets++;hurt[i]+=amount;
        }
        void Impart(int id,Vector3 delta){
            if(id==0){
                travel=Vector3.ClampMagnitude(travel+delta,20);r.distance+=delta.sqrMagnitude/40;
            }else if(id<0&&-id<=targets){
                int i=-id-1;delta.y=0;
                drift[i]=Vector3.ClampMagnitude(drift[i]+delta*Factor(i,"impact"),16);r.control+=delta.magnitude*.25f;
            }else if(id>0&&bodies[id].spec.op==Op.Bolt){
                ref var b=ref bodies[id];b.v=Vector3.ClampMagnitude(b.v+delta/(b.settings.power>0?b.settings.power:1),65);
            }
        }
        void Field(in AbilityCommand c){
            if((c.count&1)!=0)Impart(0,FieldMath.Delta(c,Player,travel));
            if((c.count&2)!=0)for(int i=0;i<targets;i++)Impart(-1-i,FieldMath.Delta(c,enemies[i],drift[i]));
            if((c.count&4)!=0)for(int i=1;i<bodies.Length;i++){
                ref var b=ref bodies[i];
                if(b.left>0&&b.spec.op==Op.Bolt)Impart(i,FieldMath.Delta(c,b.spec.at,b.v));
            }
        }
    }
}
