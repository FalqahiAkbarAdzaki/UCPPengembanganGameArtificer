using System;

namespace MHCardGame.Core
{
    /// <summary>A monster card in play (player or enemy) with its live state.</summary>
    public class Combatant
    {
        static readonly Element[] AlatreonCycle = { Element.Water, Element.Fire, Element.Ice, Element.Thunder };

        public readonly MonsterData Data;
        public readonly string Label;
        public readonly int Team;         // co-op: 0 = hunters, 1 = enemies. competitive: team = player index
        public readonly int PlayerIndex;  // -1 for AI-controlled enemies
        public readonly bool IsAI;

        public int HP, MaxHP, Shield, MaxShield;
        public bool Defending, Resting, SkipNextTurn;
        public int PoisonTurns, PoisonDamage, ParalysisTurns, SpeedDebuffTurns;
        public int TurnsTaken;
        public Element CurrentElement;
        int cycleIndex = 1; // Alatreon starts on Fire per the GDD stat table

        public Combatant(MonsterData data, string label, int team, int playerIndex, bool isAI, double hpScale = 1.0)
        {
            Data = data; Label = label; Team = team; PlayerIndex = playerIndex; IsAI = isAI;
            HP = MaxHP = (data.IsElder && hpScale != 1.0) ? Math.Max(1, (int)Math.Floor(data.HP * hpScale + 0.5)) : data.HP;
            Shield = MaxShield = data.Shield;
            CurrentElement = data.Element;
        }

        public bool Alive { get { return HP > 0; } }
        public bool HasShield { get { return MaxShield > 0; } }
        public int EffectiveSpeed { get { return Math.Max(0, Data.Speed - (SpeedDebuffTurns > 0 ? 2 : 0)); } }

        public void AdvanceElement()
        {
            cycleIndex = (cycleIndex + 1) % AlatreonCycle.Length;
            CurrentElement = AlatreonCycle[cycleIndex];
        }

        public override string ToString() { return Label; }
    }
}
