using System;
using UnityEngine;

namespace Boxsand.Magic
{
    // A socket changes its host. It never runs as a child of the spell graph.
    public enum Boost { Empty, Haste, Size, Duration, Range, Volley, Pierce, Bounce, Rapid }

    [Serializable]
    public struct Socket
    {
        public Boost kind;
        public int value;
        public Socket(Boost kind,int value) { this.kind=kind; this.value=value; }

        public static int Max(Boost b)=> b switch {
            Boost.Volley=>4, Boost.Pierce or Boost.Bounce=>6, Boost.Rapid=>40, _=>100
        };
        public static int Default(Boost b)=> b switch {
            Boost.Volley=>1, Boost.Pierce or Boost.Bounce=>2, Boost.Rapid=>15, _=>30
        };
        public static bool Counted(Boost b)=>b is Boost.Volley or Boost.Pierce or Boost.Bounce;
        public static bool Fits(Rune host, Boost b)=>b switch {
            Boost.Haste or Boost.Volley or Boost.Pierce or Boost.Bounce=>host==Rune.Bolt,
            Boost.Size=>host is Rune.Bolt or Rune.Beam,
            Boost.Range=>host is Rune.Field or Rune.Blast,
            Boost.Duration=>host is Rune.Bolt or Rune.Field,
            Boost.Rapid=>host==Rune.Cast,
            _=>false
        };
    }

    public sealed partial class Inscription
    {
        public const int Capacity=3;
        // Empty on existing version-one recipes. Values are raw rolls, never baked into base stats.
        public Socket[] sockets;
        public bool Socketable=>rune is Rune.Cast or Rune.Bolt or Rune.Beam or Rune.Field or Rune.Blast;
        public Socket At(int index)=>sockets!=null && index>=0 && index<sockets.Length?sockets[index]:default;
        public int Bonus(Boost kind)
        {
            int total=0;
            if(sockets!=null) foreach(var slot in sockets) if(slot.kind==kind) total+=slot.value;
            return total;
        }
        public int Vacancy()
        {
            for(int i=0;i<Capacity;i++) if(At(i).kind==Boost.Empty)return i;
            return -1;
        }
        public bool AcceptsBoost(Boost b,int index)
        {
            if(index<0 || index>=Capacity || !Socket.Fits(rune,b))return false;
            if(b is not (Boost.Pierce or Boost.Bounce))return true;
            if(motion is PathMode.Pierce or PathMode.Ricochet or PathMode.Orbit)return false;
            for(int i=0;i<Capacity;i++)
                if(i!=index && At(i).kind!=b && At(i).kind is Boost.Pierce or Boost.Bounce)return false;
            return true;
        }
        public bool SetSocket(int index,Socket slot)
        {
            if(index<0||index>=Capacity)return false;
            if(slot.kind!=Boost.Empty && (!AcceptsBoost(slot.kind,index)||slot.value<1||slot.value>Socket.Max(slot.kind)))return false;
            if(sockets==null || sockets.Length<Capacity)Array.Resize(ref sockets,Capacity);
            sockets[index]=slot;
            return true;
        }
        public bool SocketsValid()
        {
            if(sockets==null)return true;
            if(sockets.Length>Capacity)return false;
            for(int i=0;i<sockets.Length;i++)
            {
                var s=sockets[i];
                if(s.kind==Boost.Empty){if(s.value!=0)return false;continue;}
                if(!AcceptsBoost(s.kind,i)||s.value<1||s.value>Socket.Max(s.kind))return false;
            }
            return true;
        }
        public float Speed=>Mathf.Min(90,speed*(1+Bonus(Boost.Haste)*.01f));
        public float Radius=>Mathf.Min(rune is Rune.Bolt or Rune.Beam?2.5f:15f,
            radius*(1+Bonus(rune is Rune.Bolt or Rune.Beam?Boost.Size:Boost.Range)*.01f));
        public float Lifetime=>Mathf.Min(45,time*(1+Bonus(Boost.Duration)*.01f));
        public int Shots=>1+Bonus(Boost.Volley);
        public int Faster=>Mathf.Min(60,Bonus(Boost.Rapid));
    }
}
