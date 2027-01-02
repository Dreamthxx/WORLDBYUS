using UnityEngine;
using Boxsand.Environment;

namespace Boxsand.Magic
{
    internal sealed partial class AbilityTrial
    {
        readonly Vector3[] drift=new Vector3[6];
        readonly float[] hurt=new float[6],rise=new float[6],floor=new float[6];
        readonly int[] order=new int[6];
        readonly System.Collections.Generic.Dictionary<(int,string),(float value,float end)> effects=new();
        Vector3 travel;
        float Factor(int index,string name)=>effects.TryGetValue((index,name),out var e)&&clock<e.end?e.value:1;
        public int Target(LuaCast cast,Vector3 at,float range,int nth,bool mobile=false){
            queriedEnemy=true;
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
                return velocity?drift[-id-1]+Vector3.up*rise[-id-1]+Vector3.right*strafeSpeed:enemies[-id-1];
            }
            if(bodies[id].left<=0)return null;
            return velocity?(bodies[id].spec.op==Op.Spawn?bodies[id].motion.Travel:bodies[id].v):bodies[id].spec.at;
        }
        public bool CanLift(LuaCast cast,int target)=>target<0&&-target<=targets;
        public float Measure(LuaCast cast,int id,string key){
            if(id==0)return key switch{
                "hp"=>Health,"alive"=>1,"mana"=>scenario==7?12:90,"stamina"=>stamina,"flight"=>stamina/EntityStats.Default.flightCostPerSecond,
                "grounded"=>scenario==2&&clock<.55f||Player.y>.1f?0:1,"dash"=>scenario==2&&clock>=1&&clock<1.15f?1:0,
                "ice"=>scenario==7?1:0,"shock"=>scenario==5?1:0,_=>0};
            if(id>0)return key=="hp"?Durability(cast,id):key=="alive"?(bodies[id].left>0?1:0):bodies[id].motion.Read(key);
            if(-id>targets)return 0;
            return key switch{"hp"=>Mathf.Max(0,100-hurt[-id-1]),"alive"=>1,"grounded"=>enemies[-id-1].y<=floor[-id-1]+.001f?1:0,
                "sees"=>State("visibility")*Factor(-id-1,"sight")>0?1:0,_=>0};
        }
        public bool Trace(LuaCast cast,Vector3 at,Vector3 dir,float range,float radius,out Vector3 hit,out Vector3 normal,out int target,out string kind){
            sawRay=true;
            bool found=TraceSurface(at,dir,range,radius,out hit,out normal,out target,out kind);
            if(found){sawActor|=target<0;sawSurface|=target==0;}
            return found;
        }
        // Rendering a trial must not count as a ray query by the ability.
        bool TraceSurface(Vector3 at,Vector3 dir,float range,float radius,out Vector3 hit,out Vector3 normal,out int target,out string kind){
            target=0;kind="world";
            normal=Vector3.up;hit=default;bool found=false;
            if(scenario==11&&Mathf.Abs(dir.y)>.0001f){
                float t=((dir.y>0?4-radius:10+radius)-at.y)/dir.y;
                if(t>=0&&t<=range){
                    normal=dir.y>0?Vector3.down:Vector3.up;
                    range=t;hit=at+dir*t-normal*radius;found=true;
                }
            }
            if(dir.y<-.0001f&&at.y>=radius&&(radius-at.y)/dir.y<=range){range=(radius-at.y)/dir.y;hit=at+dir*range-normal*radius;found=true;}
            for(int i=0;i<targets;i++){
                var d=enemies[i]-at;float front=Vector3.Dot(d,dir);
                float det=(.5f+radius)*(.5f+radius)-(d.sqrMagnitude-front*front);if(det<0)continue;
                float t=front-Mathf.Sqrt(det);if(t<0||t>range)continue;
                target=-i-1;kind="actor";range=t;hit=at+dir*t;normal=(hit-enemies[i]).normalized;hit-=normal*radius;found=true;
            }
            // Solid fixtures stand upright at the reticle, sharing
            // the same cells as sample(), sense(), blast() and alter().
            for(int i=GroundCells;i<cellCount;i++){
                ref var cell=ref cells[i];
                if(cell.gone)continue;
                var box=new Bounds(cell.at,Vector3.one*(1+radius*2));
                if(!box.IntersectRay(new Ray(at,dir),out float t)||t<0||t>range)continue;
                var p=at+dir*t;
                var delta=p-cell.at;
                float x=Mathf.Abs(delta.x),y=Mathf.Abs(delta.y),z=Mathf.Abs(delta.z);
                normal=x>y&&x>z?Vector3.right*Mathf.Sign(delta.x):y>z?Vector3.up*Mathf.Sign(delta.y):Vector3.forward*Mathf.Sign(delta.z);
                target=0;kind="world";range=t;hit=p-normal*radius;found=true;
            }
            if(found&&kind=="world"&&scenario==9&&fixture.medium==Medium.Water)kind="water";
            return found;
        }
        public MatterSample? Sample(Vector3 at){
            readMaterial=true;
            if(terrainEdits.TryGetValue(Frontier.Grid.Cell(at),out var material))
                return material.HasValue?new MatterSample(material.Value,18,Vector3.zero):null;
            if(scenario==11&&at.y>=4&&at.y<10)return new MatterSample(Medium.Rock,18,Vector3.zero);
            for(int i=GroundCells;i<cellCount;i++){
                ref var cell=ref cells[i];
                if(!cell.gone&&new Bounds(cell.at,Vector3.one*1.001f).Contains(at))
                    return new MatterSample(cell.kind,cell.temperature,cell.v,cell.chargedUntil>clock,cell.hot);
            }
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
                var step=drift[i]*t;
                if(rise[i]!=0||enemies[i].y>floor[i]&&drift[i].y==0){
                    step.y+=(rise[i]-9*t)*t;
                    rise[i]-=18*t;
                }
                Displace(i,step);
                if(enemies[i].y<=floor[i])rise[i]=0;
                r.liftHeight=Mathf.Max(r.liftHeight,enemies[i].y-floor[i]);
                if(enemies[i].y<floor[i]){enemies[i].y=floor[i];drift[i].y=0;}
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
                int i=-id-1;
                rise[i]=Mathf.Clamp(rise[i]+delta.y*Factor(i,"impact"),-18,18);
                r.control+=Mathf.Abs(delta.y)*.25f;delta.y=0;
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
