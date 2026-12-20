using System;
using System.Collections.Generic;

namespace MHCardGame.Core
{
    public enum Element { Fire, Water, Ice, Thunder, Dragon, Blast, Poison, Paralysis }

    public enum ActionType { Attack, Defend, Rest }

    public enum ElderAbility { None, SpeedDebuff, ElementCycle, AreaDamage }

    public enum GameMode { Cooperative, Competitive }

    /// <summary>
    /// Element advantage table. The GDD says "keunggulan elemen = 1.5x" but does not list which element beats which,
    /// so this is the single place to edit it. Blast / Poison / Paralysis are "ailment elements" and are neutral both ways.
    /// Default: Water > Fire > Ice > Thunder > Water (same cycle as Alatreon), Ice & Thunder > Dragon, Dragon > Water & Fire.
    /// </summary>
    public static class ElementChart
    {
        static readonly Dictionary<Element, Element[]> Beats = new Dictionary<Element, Element[]>
        {
            { Element.Water,   new[] { Element.Fire } },
            { Element.Fire,    new[] { Element.Ice } },
            { Element.Ice,     new[] { Element.Thunder, Element.Dragon } },
            { Element.Thunder, new[] { Element.Water, Element.Dragon } },
            { Element.Dragon,  new[] { Element.Water, Element.Fire } },
        };

        public static bool HasAdvantage(Element attacker, Element defender)
        {
            Element[] list;
            if (!Beats.TryGetValue(attacker, out list)) return false;
            return Array.IndexOf(list, defender) >= 0;
        }

        public static double Multiplier(Element attacker, Element defender)
        {
            return HasAdvantage(attacker, defender) ? 1.5 : 1.0;
        }
    }

    public class MonsterData
    {
        public string Name;
        public Element Element;
        public int HP, Attack, Defense, Speed;
        public bool IsElder;
        public int Shield;
        public ElderAbility Ability;
        public string AbilityText = "";
        public string Title = "";
        public string Lore = "";

        public override string ToString() { return Name; }
    }

    /// <summary>Stats copied 1:1 from the GDD tables (section 2.2).</summary>
    public static class MonsterDatabase
    {
        static MonsterData M(string n, Element e, int hp, int atk, int def, int spd)
        {
            return new MonsterData { Name = n, Element = e, HP = hp, Attack = atk, Defense = def, Speed = spd };
        }

        public static readonly List<MonsterData> Regular = new List<MonsterData>
        {
            M("Rathalos",     Element.Fire,      21, 5, 3, 11),
            M("Mizutsune",    Element.Water,     18, 4, 2, 10),
            M("Barioth",      Element.Ice,       22, 7, 3,  9),
            M("Zinogre",      Element.Thunder,   20, 6, 3, 15),
            M("Arkveld",      Element.Dragon,    35, 9, 1,  5),
            M("Bazelgeuse",   Element.Blast,     24, 4, 4, 12),
            M("Pukei-Pukei",  Element.Poison,    16, 3, 3, 13),
            M("Lala-Barina",  Element.Paralysis, 15, 4, 2, 14),
        };

        public static readonly List<MonsterData> Elder = new List<MonsterData>
        {
            new MonsterData
            {
                Name = "Velkhana", Element = Element.Ice, IsElder = true,
                HP = 135, Attack = 7, Shield = 6, Speed = 10,
                Ability = ElderAbility.SpeedDebuff,
                AbilityText = "Its attacks lower the target's Speed by 2 for their next turn.",
                Title = "Queen of Ice",
                Lore = "Born of the frozen wastes, Velkhana freezes everything it touches."
            },
            new MonsterData
            {
                Name = "Alatreon", Element = Element.Fire, IsElder = true,
                HP = 165, Attack = 6, Shield = 4, Speed = 12,
                Ability = ElderAbility.ElementCycle,
                AbilityText = "Element changes every 3 turns: Fire > Ice > Thunder > Water > Fire...",
                Title = "Lord of the Five Elements",
                Lore = "Alatreon cycles through the elements, adapting to every hunter."
            },
            new MonsterData
            {
                Name = "Fatalis", Element = Element.Dragon, IsElder = true,
                HP = 200, Attack = 9, Shield = 8, Speed = 9,
                Ability = ElderAbility.AreaDamage,
                AbilityText = "Attacks are AOE: monsters beside the target take 25% of the damage.",
                Title = "Black Dragon of Darkness",
                Lore = "Fatalis is the dragon of ruin, said to have toppled kingdoms alone."
            },
        };
    }

    /// <summary>Tunable numbers from GDD section 3.8 (Game Balance) plus a few knobs for the assumptions I had to make.</summary>
    public class BattleRules
    {
        public int Threshold = 20;              // Roll + Speed >= Threshold triggers the speed multiplier / ailment
        public int AilmentMaxTurns = 5;
        public double AoePercent = 0.25;        // Fatalis
        public int ElementCycleTurns = 3;       // Alatreon
        public double ShieldRegenPerRound = 1.0;// fraction of max shield restored each round (halved while Paralyzed)
        public int SpeedMultiplier = 2;
        public int BlastMultiplier = 3;
    }

    public interface IDice
    {
        int Roll();           // 1..20
        int Pick(int count);  // 0..count-1
    }

    public class RandomDice : IDice
    {
        readonly Random rng;
        public RandomDice(int? seed = null) { rng = seed.HasValue ? new Random(seed.Value) : new Random(); }
        public int Roll() { return rng.Next(1, 21); }
        public int Pick(int count) { return rng.Next(count); }
    }
}
