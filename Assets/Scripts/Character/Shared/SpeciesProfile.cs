using System;
using Cue=Boxsand.Magic.SpellAudio.Cue;

namespace Boxsand
{
    [Flags]
    internal enum SpeciesTraits { None=0, ToolUser=1, Predator=2, Small=4, Grazer=8 }
    internal enum Attitude { Neutral, Ally, Wary, Threat, Hostile }

    // Food and social relations are independent. Neither grants sight or starts combat.
    internal readonly struct BaseRelation
    {
        internal readonly Attitude attitude;
        internal readonly bool potentialPrey;
        internal BaseRelation(Attitude attitude,bool potentialPrey=false)
        {
            this.attitude=attitude;
            this.potentialPrey=potentialPrey;
        }
    }

    // One definition per species, shared by every role and controller.
    internal sealed class SpeciesProfile
    {
        internal static readonly SpeciesProfile Human=new("human",SpeciesTraits.ToolUser){stepLength=1.78f};
        // Preserve the existing encounter rules for humans, regardless of who drives the body.
        static readonly ExceptionRule hostileToHumans=new(Human,new BaseRelation(Attitude.Hostile));
        internal static readonly SpeciesProfile Goblin=new("goblin",SpeciesTraits.Small|SpeciesTraits.ToolUser,
            threatenedBy:SpeciesTraits.Predator,exceptions:new[]{hostileToHumans}){hurt=Cue.Grunt};
        internal static readonly SpeciesProfile Wolf=new("wolf",SpeciesTraits.Predator,
            waryOf:SpeciesTraits.ToolUser,prey:SpeciesTraits.Small|SpeciesTraits.Grazer,otherPacks:Attitude.Wary,
            exceptions:new[]{hostileToHumans}){step=Cue.Paw,hurt=Cue.Yelp,stepLength=1.34f};

        internal static readonly SpeciesProfile Deer=new("deer",SpeciesTraits.Grazer,
            threatenedBy:SpeciesTraits.Predator,waryOf:SpeciesTraits.ToolUser){step=Cue.Hoof,stepLength=1.22f};
        internal static readonly SpeciesProfile Rabbit=new("rabbit",SpeciesTraits.Grazer|SpeciesTraits.Small,
            threatenedBy:SpeciesTraits.Predator,waryOf:SpeciesTraits.ToolUser){step=Cue.Hop,stepLength=.69f,stepGain=.53f,stepRange=13};

        internal Cue step {get;private set;}=Cue.Boot;
        internal Cue hurt {get;private set;}=Cue.Rustle;
        internal float stepLength {get;private set;}=.9f;
        internal float stepGain {get;private set;}=1;
        internal float stepRange {get;private set;}=20;

        internal readonly struct ExceptionRule
        {
            internal readonly SpeciesProfile target;
            internal readonly BaseRelation relation;
            internal ExceptionRule(SpeciesProfile target,BaseRelation relation)
            {
                this.target=target;
                this.relation=relation;
            }
        }

        internal readonly string id;
        internal readonly SpeciesTraits traits;
        readonly SpeciesTraits threatenedBy,waryOf,prey;
        readonly Attitude otherPacks;
        readonly ExceptionRule[] exceptions;

        internal SpeciesProfile(string id,SpeciesTraits traits=SpeciesTraits.None,
            SpeciesTraits threatenedBy=0,SpeciesTraits waryOf=0,SpeciesTraits prey=0,
            Attitude otherPacks=Attitude.Neutral,params ExceptionRule[] exceptions)
        {
            this.id=id;
            this.traits=traits;
            this.threatenedBy=threatenedBy;
            this.waryOf=waryOf;
            this.prey=prey;
            this.otherPacks=otherPacks;
            this.exceptions=exceptions;
        }

        internal BaseRelation Toward(SpeciesProfile other)
        {
            if(other==null)return default;
            if(other==this)return new(otherPacks);
            foreach(var rule in exceptions)if(rule.target==other)return rule.relation;
            var attitude=(threatenedBy&other.traits)!=0?Attitude.Threat:
                (waryOf&other.traits)!=0?Attitude.Wary:Attitude.Neutral;
            return new(attitude,(prey&other.traits)!=0);
        }
    }
}
