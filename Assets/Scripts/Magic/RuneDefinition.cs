using System;

namespace Boxsand.Magic
{
    public enum RuneGroup { Form, Element, Trigger, Control, Meta }

    public static class RuneDefinition
    {
        public static readonly Rune[] All=(Rune[])Enum.GetValues(typeof(Rune));
        public static RuneGroup Group(Rune r)=>r switch
        {
            Rune.Observe or >=Rune.Hit and <=Rune.OnMove=>RuneGroup.Trigger,
            Rune.Flood or Rune.Build or Rune.Matter or Rune.Alter=>RuneGroup.Element,
            <=Rune.Warp=>RuneGroup.Form,
            >=Rune.Fan and <=Rune.Repeat or Rune.Track or Rune.Recur or Rune.Invoke or Rune.Echo=>RuneGroup.Control,
            _=>RuneGroup.Meta
        };

        internal static void Initialize(Inscription node,Rune kind)
        {
            switch (kind)
            {
                case Rune.Matter: node.radius=1.4f;node.count=6;node.time=2;node.speed=4;node.origin=Origin.Aim;node.aspect=Aspect.Water;break;
                case Rune.Alter: node.radius=2;node.degrees=180;node.strength=4;node.origin=Origin.Aim;break;
                case Rune.Observe: node.radius=1;break;
                case Rune.Flood: node.radius=2.6f; node.aspect=Aspect.Water; node.origin=Origin.Aim; break;
                case Rune.Build: node.radius=2; node.origin=Origin.Aim; break;
                case Rune.Field: node.radius= 2; node.time= 7; break;
                case Rune.Blast: node.radius= 2.4f; break;
                case Rune.Near: node.radius= 3; break;
                case Rune.Fan: node.count= 5; break;
                case Rune.Pulse: case Rune.Delay: case Rune.Repeat: case Rune.After: node.time= .5f; break;
                case Rune.Copy: node.angle= 36; break;
                case Rune.Chance: node.strength= .5f; break;
                case Rune.Pull: node.strength= 9; break;
                case Rune.Amplify: node.strength= 1.5f; break;
            }
        }

        // A body needs an event between it and its payload. Keep the serialized
        // tree explicit, even when the workshop inserts the edge in one step.
        public static Rune Bridge(Inscription parent,Rune child)
        {
            if(parent==null || !parent.IsBody || parent.Accepts(child))return Rune.Cast;
            return child switch
            {
                Rune.Capture or Rune.Freeze or Rune.Reflect or Rune.Erase or Rune.Infuse or Rune.Amplify
                    =>parent.rune==Rune.Field?Rune.Enter:Rune.Cast,
                Rune.Copy=>parent.rune==Rune.Field?Rune.Enter:Rune.Hit,
                Rune.Release or Rune.Pull=>parent.rune==Rune.Field?Rune.Pulse:Rune.Cast,
                Rune.Bolt=>Rune.Delay,
                _=>parent.rune==Rune.Bolt?Rune.Hit:Rune.Pulse
            };
        }

        public static bool CanConnect(SpellRecipe draft,Inscription n,Rune r)
            =>FitsContext(draft,n,r,null,Rune.Cast);

        // Preview a replacement without modifying the draft or cloning it on every pointer move.
        public static bool CanReplace(SpellRecipe draft,Inscription edge,Rune proposed)
        {
            if(!CanConnect(draft,draft.Find(edge.parent),proposed))return false;
            if(proposed==edge.rune || edge.rune!=Rune.Enter && proposed!=Rune.Delay)return true;
            foreach(var node in draft.nodes)
            {
                if(node.rune is not (Rune.Copy or Rune.Capture or Rune.Freeze or Rune.Reflect or Rune.Erase
                    or Rune.Infuse or Rune.Amplify or Rune.Release or Rune.Pull))continue;
                if(!FitsContext(draft,draft.Find(node.parent),node.rune,edge,proposed))return false;
            }
            return true;
        }

        static bool FitsContext(SpellRecipe draft,Inscription n,Rune r,Inscription edge,Rune proposed)
        {
            if (n == null || !n.Accepts(r)) return false;
            bool incoming = false, body = false, area = false;
            for (var p = n; p != null; p = draft.Find(p.parent))
            {
                var kind=p==edge?proposed:p.rune;
                if (kind == Rune.Enter) incoming = true;
                if (kind==Rune.Delay && draft.Find(p.parent)?.IsBody==true &&
                    r is Rune.Release or Rune.Pull or Rune.Copy) return false;
                if (p.IsBody) { body = true; area = p.rune == Rune.Field; break; }
            }
            if (r==Rune.Enter && !area || (r is Rune.Bounce or Rune.Hit) && area) return false;
            if ((r is Rune.Capture or Rune.Freeze or Rune.Reflect or Rune.Erase or Rune.Infuse or Rune.Amplify) && !incoming) return false;
            if ((r is Rune.Release or Rune.Pull) && !area || r == Rune.Copy && (!body || area && !incoming)) return false;
            return true;
        }

        public static bool ConnectionsValid(SpellRecipe draft)
        {
            foreach(var n in draft.nodes)
                if(n!=draft.Root && !CanConnect(draft,draft.Find(n.parent),n.rune))return false;
            return true;
        }
    }
}
