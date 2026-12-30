using UnityEngine;
using static UnityEngine.Vector3;

namespace Boxsand
{
    internal enum GoblinRole : byte { Brawler,Shield,Scout,Slinger,Shaman,Chief }

    // Positions stay relative to the pack's original frame, even across recenters.
    internal sealed class GoblinMember
    {
        internal readonly GoblinPack pack;
        internal readonly int slot;
        internal GoblinMember(GoblinPack pack,int slot){this.pack=pack;this.slot=slot;}
        internal GoblinRole role;
        internal Vector3 home,position;
        internal float yaw,initialYaw;
        internal int hp;
        internal bool watching;
        internal GoblinAgent actor;

        internal void Capture(Vector3 origin)
        {
            if(!actor)return;
            position=actor.transform.position+(origin-pack.origin);
            yaw=actor.transform.eulerAngles.y;
            hp=actor.Health;
            watching=actor.Watching;
        }

        internal void Release()
        {
            if(!actor)return;
            actor.gameObject.SetActive(false);
            Object.Destroy(actor.gameObject);
            actor=null;pack.sight.Clear();
        }
    }

    internal sealed class GoblinPack
    {
        internal PackSight sight;
        internal Frontier.Habitats.Den den;
        internal readonly GoblinMember[] members;
        internal readonly Vector3 origin;
        internal int rosterIndex;
        internal GoblinPack(int count,Vector3 origin)
        {
            this.origin=origin;
            members=new GoblinMember[count];
            for(int i=0;i<count;i++)members[i]=new GoblinMember(this,i);
        }

        GoblinAgent lead,last;
        float nextStrike,rotateAt,callAt;
        float lossAt=float.NegativeInfinity,shock;
        int turn;
        internal void Reset()
        {
            lead=last=null;
            nextStrike=rotateAt=callAt=0;
            turn=0;
            lossAt=float.NegativeInfinity;
            shock=0;
        }

        // The shock belongs to this fight. Missing members still count after
        // streaming or loading a save, even after their bodies disappear.
        float Shock(float now)=>Mathf.Max(0,shock-4*Mathf.Max(0,now-lossAt-3));
        internal void Casualty(GoblinAgent fallen,float now)
        {
            fallen.Member.hp=0;
            if(members.Length==1)return;
            float loss=fallen.Role==GoblinRole.Chief?36:16;
            if(now-lossAt<2)loss+=28;
            shock=Mathf.Min(100,Shock(now)+loss);
            lossAt=now;
            if(fallen==lead)lead=null;
            foreach(var m in members){
                var ally=m.actor;
                if(!ally||ally.Health<=0)continue;
                if(fallen.Role==GoblinRole.Chief)ally.EndRally();
                if((ally.transform.position-fallen.transform.position).sqrMagnitude<144)
                    ally.Investigate(fallen.transform.position,now);
            }
        }

        internal bool Reeling(float now)=>now-lossAt<.85f;

        internal int Resolve(GoblinAgent self,float now,int courage)
        {
            if(members.Length==1)return 60;
            int losses=0,nearby=0;
            foreach(var m in members){
                var ally=m.actor;
                if((ally?ally.Health:m.hp)<=0){losses++;continue;}
                if(!ally||ally==self||ally.Watching||ally.Directed||
                    (ally.transform.position-self.transform.position).sqrMagnitude>81)continue;
                nearby++;
                if(m.role==GoblinRole.Chief)courage+=12;
            }
            if(losses==members.Length-1&&self.Role!=GoblinRole.Chief)return 5;
            courage+=5*Mathf.Min(2,nearby)-6*losses;
            return Mathf.Clamp(courage-Mathf.RoundToInt(Shock(now)),0,100);
        }

        internal GoblinAgent Living(GoblinRole role)
        {
            foreach(var member in members)
                if(member.role==role&&member.actor&&member.actor.Health>0)return member.actor;
            return null;
        }

        internal void Relay(GoblinAgent scout,Vector3 point,float now)
        {
            if(members.Length==1||now<callAt)return;
            callAt=now+.35f;
            foreach(var m in members){
                var ally=m.actor;
                if(ally&&ally!=scout&&(ally.transform.position-scout.transform.position).sqrMagnitude<144)
                    ally.Investigate(point,now);
            }
        }

        // One approach at a time. Hand off after commitment or a blocked approach.
        // A scout without sight can search, but cannot reserve an attack.
        internal bool Approach(GoblinAgent self,float now)
        {
            if(members.Length==1)return true;
            if(!lead||!lead.CanApproach||now>=rotateAt){
                var previous=lead;
                lead=null;
                float best=float.NegativeInfinity;
                for(int i=0;i<members.Length;i++){
                    int index=(turn+i)%members.Length;
                    var a=members[index].actor;
                    if(!a||!a.CanApproach)continue;
                    float score=a.Priority(now)-(a==last?2:0)-(a==previous?4:0);
                    if(score>best){lead=a;best=score;}
                }
                rotateAt=now+2.35f;
            }
            return self==lead;
        }

        internal bool Ready(float now)=>members.Length==1||now>=nextStrike;
        internal void Commit(GoblinAgent self,int index,float now,float delay)
        {
            if(members.Length==1)return;
            last=self;lead=null;
            turn=(index+1)%members.Length;
            nextStrike=now+delay*(self.Morale<50?1.45f:self.Morale>=80?.9f:1);
        }

        // Use opposite shoulders of the current attacker. Keep the assignment
        // stable while circling and move out of another goblin's path.
        internal Vector3 Flank(int index,Vector3 player,Vector3 here)
        {
            var pivot=lead?lead:last;
            var axis=pivot?pivot.transform.position-player:here-player;
            axis.y=0;
            int direction=1;
            for(int i=0;i<index;i++)
                if(members[i].actor&&members[i].actor!=pivot&&members[i].actor.Health>0)direction=-direction;
            var desired=Quaternion.Euler(0,direction*106,0)*axis.normalized;
            var radial=here-player;
            radial.y=0;
            var arc=SignedAngle(radial,desired,up);
            // Walk around the player instead of cutting through their centre.
            if(Mathf.Abs(arc)>160)arc=direction*160;
            return Quaternion.Euler(0,Mathf.Clamp(arc,-38,38),0)*radial.normalized*3.1f-radial;
        }

        internal Vector3 Separate(GoblinAgent self,Vector3 here)
        {
            Vector3 push=zero;
            foreach(var m in members){
                if(!m.actor||m.actor==self||m.actor.Health<=0)continue;
                var diff=here-m.actor.transform.position;
                if(diff.sqrMagnitude>1.44f)continue;
                diff.y=0;
                push+=diff.normalized*(1.2f-diff.magnitude)*4;
            }
            return push;
        }
    }
}
