using System;
using System.Collections.Generic;
using UnityEngine;

namespace Boxsand.Magic
{
    public enum Rune
    {
        Cast, Bolt, Field, Blast, Beam, Warp,
        Hit, Expire, After, Pulse, Enter, Signal, OnCast, Bounce, Near, OnMove,
        Fan, Chance, Every, Delay, Repeat, Invoke, Echo, Copy, Capture, Release,
        Freeze, Reflect, Erase, Infuse, Pull, Amplify, Recur, Track, Flood, Build, Matter, Alter, Observe
    }
    public enum Medium : byte { Water, Oil, Lava, Acid, Sand, Glass, Metal, Powder, Gas, Steam, Smoke, Ice, Rock, Wood }
    public enum Pattern { Pool, Stream, Rain, Sphere }
    public enum Process { Heat, Cool, Charge, Push, Pull, Invert, Convert, Absorb, Release, Thicken, Ignite, Shock, Thin, Flammable, Fireproof, Halt, Accelerate, Reflect, Launch, Gravity }
    public enum Condition { Touch, Destroy, Fire, Cold, Shock, Absorb, Hot, Freeze }
    public enum Aspect { Arcane, Fire, Frost, Storm, Void, Sun, Wind, Water, Neutral }
    public enum Structure { StoneWall, TimberWall, Platform, Pillar }
    public enum PathMode { Straight, Seek, Orbit, Ricochet, Pierce, Accelerate, Falling }
    public enum Origin { Here, Aim, Player, Above }

    [Serializable]
    public sealed partial class Inscription
    {
        public int id, parent = -1;
        public Rune rune;
        public Aspect aspect;
        [NonSerialized] internal EffectStyle look;
        public Origin origin;
        public PathMode motion;
        public float speed = 23, radius = .21f, time = 3, angle = 90, strength = 1;
        public int count = 3;
        public string link;
        public Structure structure;
        public float height=2.4f;
        public Medium medium, product;
        public Pattern pattern;
        public Process process;
        public Condition condition;
        public int degrees=20;
        // Missing offsets in older JSON recipes retain the default -25 C.
        public int thermalOffset;
        public int Temperature => thermalOffset-25;

        public Inscription(Rune kind)
        {
            rune = kind;
            RuneDefinition.Initialize(this,kind);
        }

        // Keep the amount of water in existing blueprints when changing its shape.
        public float FloodLitres => Mathf.PI*Mathf.Pow(Mathf.Clamp(radius,.4f,4)/.2f,2)*118*8/255;
        public bool IsBody => rune == Rune.Bolt || rune == Rune.Field;
        public bool IsLeaf => rune is Rune.Blast or Rune.Beam or Rune.Warp or Rune.Invoke or Rune.Echo
            or Rune.Copy or Rune.Capture or Rune.Release or Rune.Freeze or Rune.Reflect or Rune.Erase
            or Rune.Pull or Rune.Amplify or Rune.Recur or Rune.Flood or Rune.Build or Rune.Matter or Rune.Alter;
        public bool Accepts(Rune child)
        {
            if (child == Rune.Cast || IsLeaf) return false;
            return child == Rune.Delay || IsBody == RuneDefinition.IsTrigger(child);
        }
    }

    // Flat parent IDs allow arbitrarily shaped branches without recursive Unity serialization.
    [Serializable]
    public sealed class SpellRecipe
    {
        public const int MaxNodes = 64;
        public string key, title;
        public string lua, prompt, description, mode;
        public int version;
        internal const int RuneManaCost=5;
        internal bool RequiresPress => Scripted || nodes.Exists(n =>
            n.rune is Rune.Field or Rune.Warp or Rune.Flood or Rune.Build or Rune.Matter or Rune.Alter ||
            n.motion == PathMode.Orbit);
        public bool Scripted => !string.IsNullOrWhiteSpace(lua);
        [SerializeField] internal AbilityReport report;
        [NonSerialized] internal AbilityReport permit;
        [NonSerialized] internal Blueprint[] blueprints;
        [NonSerialized] internal string validatedCode,validatedMode;
        internal bool Approved => Scripted && permit!=null && validatedCode==lua && validatedMode==mode;
        public List<Inscription> nodes = new();
        public Inscription Root => nodes[0];

        public SpellRecipe(string name)
        {
            title = name;
            key = Guid.NewGuid().ToString("N");
            nodes.Add(new Inscription(Rune.Cast));
        }

        public Inscription Add(Rune kind, Inscription parent = null)
        {
            int id = 0;
            foreach (var n in nodes) id = Math.Max(id, n.id);
            var added = new Inscription(kind) { id = id + 1, parent = (parent ?? Root).id };
            nodes.Add(added);
            return added;
        }

        public Inscription Find(int id)
        {
            foreach (var n in nodes) if (n.id == id) return n;
            return null;
        }

        public bool Within(Inscription item, Inscription ancestor)
        {
            for (int i = 0; i < nodes.Count && item != null; i++, item = Find(item.parent))
                if (item == ancestor) return true;
            return false;
        }

        public SpellRecipe Clone() => JsonUtility.FromJson<SpellRecipe>(JsonUtility.ToJson(this));

        public bool Valid()
        {
            if (string.IsNullOrWhiteSpace(title) || string.IsNullOrEmpty(key) || nodes == null ||
                nodes.Count == 0 || nodes.Count > MaxNodes || Root == null || Root.rune != Rune.Cast || Root.parent != -1) return false;
            var ids = new HashSet<int>();
            foreach (var n in nodes)
            {
                if (n == null || !n.SocketsValid() || !ids.Add(n.id) || n.id < 0 || (uint)n.rune > (uint)Rune.Observe ||
                    (uint)n.medium>(uint)Medium.Wood || (uint)n.product>(uint)Medium.Wood ||
                    (uint)n.pattern>(uint)Pattern.Sphere || (uint)n.process>(uint)Process.Gravity ||
                    (uint)n.condition>(uint)Condition.Freeze || n.degrees < -100 || n.degrees>1600 ||
                    (uint)n.aspect > (uint)Aspect.Neutral || (uint)n.structure > (uint)Structure.Pillar ||
                    n.thermalOffset < -55 || n.thermalOffset > 25 || !float.IsFinite(n.height) || n.height<0 || n.height>4 ||
                     (uint)n.motion > (uint)PathMode.Falling ||
                    (uint)n.origin > (uint)Origin.Above || !float.IsFinite(n.angle + n.radius + n.speed + n.strength + n.time)
                    || n.count < 1 || n.count > 24 || (n.time < .05f && !(n.rune == Rune.Delay && n.time == 0)) || n.time > 30 || n.radius <= 0 || n.radius > 10
                    || n.speed < 0 || n.speed > 60 || Mathf.Abs(n.strength) > 50 || Mathf.Abs(n.angle) > 360) return false;
                if (n != Root && (Find(n.parent)?.Accepts(n.rune) != true || !Within(n, Root))) return false;
            }
            return true;
        }
    }
}
