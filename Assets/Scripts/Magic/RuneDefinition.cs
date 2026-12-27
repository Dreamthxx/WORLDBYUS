namespace Boxsand.Magic
{
    internal static class RuneDefinition
    {
        internal static bool IsTrigger(Rune kind) => kind is Rune.Observe or >= Rune.Hit and <= Rune.OnMove;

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

        static bool CanConnect(SpellRecipe draft, Inscription n, Rune r)
        {
            if (n == null || !n.Accepts(r)) return false;
            bool incoming = false, body = false, area = false;
            for (var p = n; p != null; p = draft.Find(p.parent))
            {
                var kind=p.rune;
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
