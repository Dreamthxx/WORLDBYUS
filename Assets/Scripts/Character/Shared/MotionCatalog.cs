namespace Boxsand
{
    // Public IDs are stable across models. The thousands digit selects the category.
    internal enum MotionId
    {
        // Script-only modes have no public motion number.
        Hold=-1, Mirror=-2,
        Idle=1001, Look=1002, Alert=1003, Listen=1004, Search=1005,
        Walk=2001, Turn=2002, Crouch=2003, Dash=2004, Roll=2005, Slide=2006,
        Rush=2007, Swim=2008, Climb=2009, Circle=2010, Withdraw=2011,
        Takeoff=3001, Jump=3002, Fall=3003, Land=3004, Fly=3005,
        Punch=4001, Sweep=4002, Slam=4003, Pierce=4004, Stomp=4005, Block=4006,
        Aim=4007, Swing=4008, Smash=4009, Leap=4010, Throw=4011, Brace=4012,
        Thrust=4013, Stab=4014, Sling=4015, Charge=4016, Maul=4017, Pounce=4018,
        Lift=5001, Toss=5002, Push=5003, Pull=5004,
        Gather=6001, Fire=6002, Burst=6003, GroundCast=6004, Channel=6005, Thorns=6006, Mend=6007,
        Hit=7001, Launch=7002, Death=7003, StandUp=7004, Stun=7005, Bind=7006,
        Intimidate=8001, Fear=8002, Cheer=8003, Dejected=8004,
        Alarm=9001,
    }

    // Playback inputs, never separate entries in the motion list.
    internal enum MotionPreset { Normal, Slow, Fast, Backward, Side, Strong }

    internal sealed class MotionClip
    {
        internal readonly string key,number,group,title;
        internal readonly int frames;
        internal readonly GoblinMove? native;
        internal readonly float framing;
        internal readonly MotionId action;
        internal bool Directional=>action is MotionId.Hit or MotionId.Launch;

        internal MotionClip(MotionId action,string label,float duration,float framing=1,GoblinMove? native=null)
        {
            this.action=action;this.native=native;this.framing=framing;
            key=action.ToString();
            frames=UnityEngine.Mathf.CeilToInt(duration*30);
            if(action is MotionId.Hold or MotionId.Mirror){
                number=group="";title=key;
                return;
            }
            number=$"M{(int)action:D4}";
            group=MotionCatalog.Group(action);
            title=number+"   "+label;
        }
    }

    internal static class MotionCatalog
    {
        internal static string Group(MotionId id)=>((int)id/1000) switch {
            1=>"행동",
            2=>"이동",
            3=>"공중·착지",
            4=>"공격·방어",
            5=>"상호작용",
            6=>"마법 시전",
            7=>"피격·반응",
            8=>"감정 표현",
            9=>"의사소통",
            _=>throw new System.ArgumentOutOfRangeException(nameof(id))
        };

        internal static void Common(BodyProfile profile,MotionId[] optional)
        {
            void Add(MotionId id,string label,float seconds,float framing=1)=>
                profile.Register(new MotionClip(id,label,seconds,framing));

            Add(MotionId.Idle,"대기",4f);
            Add(MotionId.Look,"대상 응시",3f);
            Add(MotionId.Walk,"이동",2.6f);
            Add(MotionId.Jump,"체공",1.2f,1.55f);
            Add(MotionId.Fall,"낙하",1f,2.2f);
            Add(MotionId.Land,"착지",1.1f);
            Add(MotionId.Hit,"피격 (강한 충격 시 비틀거림)",.9f);
            Add(MotionId.Death,"쓰러짐 (넘어짐·사망)",2f,1.22f);
            Add(MotionId.Turn,"방향 전환",2f);

            void Extra(MotionId id,string label,float seconds,float framing=1){
                if(optional.Length==0||System.Array.IndexOf(optional,id)>=0)Add(id,label,seconds,framing);
            }
            Extra(MotionId.Alert,"경계",2f);
            Extra(MotionId.Crouch,"몸 낮추기",2f);
            Extra(MotionId.Takeoff,"도약",1.4f,1.5f);
            Extra(MotionId.Dash,"측면 회피",.85f);
            Extra(MotionId.Roll,"회피 구르기",.8f);
            Extra(MotionId.Slide,"미끄러지기",1.4f);
            Extra(MotionId.Rush,"돌진",1.5f);

            Extra(MotionId.Punch,"주먹 지르기",.7f);
            Extra(MotionId.Sweep,"가로 휘두르기",1f,1.42f);
            Extra(MotionId.Slam,"내려치기",1.3f,1.4f);
            Extra(MotionId.Toss,"던지기",1.3f);
            Extra(MotionId.Block,"방어",1.8f);

            Extra(MotionId.Gather,"힘 모으기",2.2f);
            Extra(MotionId.Fire,"전방 방출",1f);
            Extra(MotionId.Burst,"광역 방출",1.4f);
            Extra(MotionId.GroundCast,"지면 방출",1.4f);
            Extra(MotionId.Channel,"지속 시전",3f);

            Extra(MotionId.Launch,"날아감",1.4f,1.7f);
            Extra(MotionId.StandUp,"일어서기",1.35f,1.22f);
            Extra(MotionId.Stun,"기절",2f);

            Extra(MotionId.Fly,"비행",4f,1.65f);
            Extra(MotionId.Swim,"수영",2.4f,1.3f);
            Extra(MotionId.Climb,"등반",2.4f,1.65f);

            Extra(MotionId.Pierce,"찌르기",.9f,1.36f);
            Extra(MotionId.Stomp,"밟기",.95f);
            Extra(MotionId.Lift,"잡아 들어 올리기",1.9f);
            Extra(MotionId.Push,"밀기",1.8f);
            Extra(MotionId.Pull,"당기기",1.7f);

            Extra(MotionId.Bind,"속박",2.4f);

            Extra(MotionId.Intimidate,"위협",1.8f);
            Extra(MotionId.Fear,"공포",1.6f);
            Extra(MotionId.Cheer,"환호",2.4f,1.25f);
            Extra(MotionId.Dejected,"낙담",2.6f);
        }
    }
}
