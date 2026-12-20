using System;
using System.Collections.Generic;
using System.Linq;

namespace MHCardGame.Core
{
    public class AttackResult
    {
        public Combatant Attacker, Target;
        public int Roll, Speed, Total;
        public bool Triggered;              // Roll + Speed >= threshold
        public double ElementMultiplier = 1;
        public int SpeedMultiplier = 1;
        public bool WeaknessNegated;        // target was Defending against an element it is weak to
        public int RawDamage, FinalDamage, ShieldDamage, HpDamage;
        public int PoisonApplied, ParalysisApplied;
        public bool SpeedDebuffApplied;
        public List<KeyValuePair<Combatant, int>> AoeHits = new List<KeyValuePair<Combatant, int>>();
        public string Summary = "";
    }

    /// <summary>
    /// Pure rules engine for the Monster Hunter Card Game. No Unity dependencies, so it can be unit-tested headlessly.
    /// Flow: call NextTurn() -> returns who acts (or null when the battle is over). Human turns call ExecuteAttack /
    /// ExecuteDefend / ExecuteRest; AI turns call RunAiTurn. Rounds, ailment ticks and shield regen are handled inside NextTurn.
    /// </summary>
    public class BattleEngine
    {
        public readonly List<Combatant> Combatants;
        public readonly GameMode Mode;
        public readonly BattleRules Rules;
        public readonly IDice Dice;

        public int Round { get; private set; }
        public Combatant Current { get; private set; }
        public bool IsOver { get; private set; }
        /// <summary>Winning team (co-op: 0 = hunters, 1 = enemies; competitive: player index). -1 = nobody.</summary>
        public int WinnerTeam { get; private set; }

        public event Action<string> Logged;
        public readonly List<string> Log = new List<string>();

        readonly Queue<Combatant> queue = new Queue<Combatant>();
        bool turnActive;

        public BattleEngine(List<Combatant> combatants, GameMode mode, IDice dice, BattleRules rules = null)
        {
            Combatants = combatants; Mode = mode; Dice = dice; Rules = rules ?? new BattleRules();
            WinnerTeam = -1;
        }

        void Say(string s) { Log.Add(s); if (Logged != null) Logged(s); }

        // ------------------------------------------------------------ turn flow

        /// <summary>Advances to the next combatant that must act. Returns null when the battle has ended.</summary>
        public Combatant NextTurn()
        {
            Current = null; turnActive = false;
            for (int guard = 0; guard < 100000; guard++)
            {
                if (CheckEnd()) return null;
                if (queue.Count == 0)
                {
                    if (Round > 0) { EndRound(); if (CheckEnd()) return null; }
                    BeginRound();
                }
                var c = queue.Dequeue();
                if (!c.Alive) continue;

                c.Defending = false; // Defend lasts until the monster's next turn
                c.Resting = false;
                if (c.SkipNextTurn)
                {
                    c.SkipNextTurn = false;
                    Say(c.Label + " was hit while resting and loses this turn!");
                    FinishTurn(c);
                    continue;
                }
                Current = c; turnActive = true;
                return c;
            }
            return null;
        }

        void BeginRound()
        {
            Round++;
            Say("-- Round " + Round + " --");
            var alive = Combatants.Where(c => c.Alive).ToList();
            IEnumerable<Combatant> ordered;
            if (Mode == GameMode.Cooperative)
            {
                // hunters act in Speed order, then the enemies
                ordered = alive.OrderBy(c => c.Team).ThenByDescending(c => c.Data.Speed).ThenBy(c => c.PlayerIndex);
            }
            else
            {
                ordered = alive.OrderByDescending(c => c.Data.Speed).ThenBy(c => c.PlayerIndex);
            }
            queue.Clear();
            foreach (var c in ordered) queue.Enqueue(c);
        }

        void FinishTurn(Combatant c)
        {
            turnActive = false;
            c.TurnsTaken++;
            if (c.SpeedDebuffTurns > 0) c.SpeedDebuffTurns--;
            if (c.Data.Ability == ElderAbility.ElementCycle && Rules.ElementCycleTurns > 0 && c.TurnsTaken % Rules.ElementCycleTurns == 0)
            {
                c.AdvanceElement();
                Say(c.Label + " shifts to the " + c.CurrentElement + " element!");
            }
        }

        // Ailment phase + shield regeneration at the end of every round (GDD 3.3 step 8)
        void EndRound()
        {
            foreach (var c in Combatants)
            {
                if (!c.Alive) continue;
                if (c.PoisonTurns > 0)
                {
                    c.HP = Math.Max(0, c.HP - c.PoisonDamage);
                    c.PoisonTurns--;
                    Say(c.Label + " takes " + c.PoisonDamage + " poison damage (true damage)." + (c.Alive ? "" : " Defeated!"));
                }
                if (c.Alive && c.HasShield && c.Shield < c.MaxShield)
                {
                    double frac = Rules.ShieldRegenPerRound * (c.ParalysisTurns > 0 ? 0.5 : 1.0);
                    int regen = (int)Math.Floor(c.MaxShield * frac + 0.5);
                    if (regen > 0)
                    {
                        c.Shield = Math.Min(c.MaxShield, c.Shield + regen);
                        Say(c.Label + " recovers shield (" + c.Shield + "/" + c.MaxShield + ")" + (c.ParalysisTurns > 0 ? " - halved by paralysis." : "."));
                    }
                }
                if (c.ParalysisTurns > 0) c.ParalysisTurns--;
            }
        }

        // ------------------------------------------------------------ actions

        public List<Combatant> GetTargets(Combatant attacker)
        {
            return Combatants.Where(c => c.Alive && c.Team != attacker.Team).ToList();
        }

        public AttackResult ExecuteAttack(Combatant target, int roll)
        {
            RequireTurn();
            if (target == null || !target.Alive || target.Team == Current.Team) throw new InvalidOperationException("Invalid target");
            var attacker = Current;
            var r = PerformAttack(attacker, target, roll);
            FinishTurn(attacker);
            return r;
        }

        public void ExecuteDefend()
        {
            RequireTurn();
            Current.Defending = true;
            Say(Current.Label + " defends. Weakness is neutralised and incoming damage is reduced by " + Current.Data.Defense + ".");
            FinishTurn(Current);
        }

        public void ExecuteRest()
        {
            RequireTurn();
            var c = Current;
            int heal = c.ParalysisTurns > 0 ? (c.MaxHP - c.HP + 1) / 2 : c.MaxHP - c.HP;
            c.HP = Math.Min(c.MaxHP, c.HP + heal);
            c.Resting = true;
            Say(c.Label + " rests" + (c.ParalysisTurns > 0 ? " (paralysed - only half recovered)" : "") + " and is now at " + c.HP + "/" + c.MaxHP + " HP. If attacked, next turn is lost.");
            FinishTurn(c);
        }

        /// <summary>Enemy behaviour (GDD 2.3.2): always attack the hunter with the highest current HP; ties are random.</summary>
        public AttackResult RunAiTurn(int? roll = null)
        {
            RequireTurn();
            var ai = Current;
            var targets = GetTargets(ai);
            int best = targets.Max(t => t.HP);
            var top = targets.Where(t => t.HP == best).ToList();
            var target = top[top.Count == 1 ? 0 : Dice.Pick(top.Count)];
            return ExecuteAttack(target, roll ?? Dice.Roll());
        }

        void RequireTurn()
        {
            if (!turnActive || Current == null) throw new InvalidOperationException("No active turn. Call NextTurn() first.");
        }

        // ------------------------------------------------------------ damage maths

        static int Rnd(double x) { return (int)Math.Floor(x + 0.5 + 1e-9); }

        public AttackResult PerformAttack(Combatant atk, Combatant tgt, int roll)
        {
            var r = new AttackResult { Attacker = atk, Target = tgt, Roll = roll };
            Element el = atk.CurrentElement;
            r.Speed = atk.EffectiveSpeed;
            r.Total = roll + r.Speed;
            r.Triggered = r.Total >= Rules.Threshold; // exactly 20 counts (GDD 3.2.4)

            r.ElementMultiplier = ElementChart.Multiplier(el, tgt.CurrentElement);
            if (tgt.Defending && r.ElementMultiplier > 1.0) { r.ElementMultiplier = 1.0; r.WeaknessNegated = true; }

            r.SpeedMultiplier = r.Triggered ? (el == Element.Blast ? Rules.BlastMultiplier : Rules.SpeedMultiplier) : 1;
            r.RawDamage = Rnd(atk.Data.Attack * r.ElementMultiplier * r.SpeedMultiplier);

            r.FinalDamage = tgt.Defending ? Math.Max(0, r.RawDamage - tgt.Data.Defense) : r.RawDamage;
            DealDamage(tgt, r.FinalDamage, false, out r.ShieldDamage, out r.HpDamage);

            // Ailments trigger on the same Roll+Speed >= 20 check; stacking is blocked until the old one ends.
            if (r.Triggered && tgt.Alive)
            {
                int turns = Math.Min(Rules.AilmentMaxTurns, r.Total - (Rules.Threshold - 1));
                if (el == Element.Poison && tgt.PoisonTurns == 0)
                {
                    tgt.PoisonTurns = turns; tgt.PoisonDamage = atk.Data.Attack; r.PoisonApplied = turns;
                }
                else if (el == Element.Paralysis && tgt.ParalysisTurns == 0)
                {
                    tgt.ParalysisTurns = turns; r.ParalysisApplied = turns;
                }
            }

            if (atk.Data.Ability == ElderAbility.SpeedDebuff && tgt.Alive)
            {
                tgt.SpeedDebuffTurns = 1; r.SpeedDebuffApplied = true;
            }

            if (atk.Data.Ability == ElderAbility.AreaDamage)
            {
                var team = Combatants.Where(c => c.Team == tgt.Team).ToList();
                int idx = team.IndexOf(tgt);
                int aoe = Rnd(r.RawDamage * Rules.AoePercent);
                foreach (int n in new[] { idx - 1, idx + 1 })
                {
                    if (n < 0 || n >= team.Count || !team[n].Alive) continue;
                    var v = team[n];
                    int dmg = v.Defending ? Math.Max(0, aoe - v.Data.Defense) : aoe;
                    int s, h;
                    DealDamage(v, dmg, false, out s, out h);
                    r.AoeHits.Add(new KeyValuePair<Combatant, int>(v, dmg));
                }
            }

            r.Summary = BuildSummary(r);
            Say(r.Summary);
            return r;
        }

        void DealDamage(Combatant t, int dmg, bool trueDamage, out int toShield, out int toHp)
        {
            toShield = 0; toHp = 0;
            if (dmg <= 0) return;
            if (!trueDamage && t.Shield > 0) { toShield = Math.Min(t.Shield, dmg); t.Shield -= toShield; }
            toHp = Math.Min(t.HP, dmg - toShield);
            t.HP -= toHp;
            if (t.Resting) t.SkipNextTurn = true; // attacked while resting -> next turn auto-skipped
        }

        string BuildSummary(AttackResult r)
        {
            var sb = new System.Text.StringBuilder();
            sb.Append(r.Attacker.Label).Append(" (").Append(r.Attacker.CurrentElement).Append(") attacks ").Append(r.Target.Label)
              .Append(". Roll ").Append(r.Roll).Append(" + SPD ").Append(r.Speed).Append(" = ").Append(r.Total)
              .Append(r.Triggered ? " (>= " + Rules.Threshold + ": x" + r.SpeedMultiplier + ")" : " (x1)");
            if (r.ElementMultiplier > 1.0) sb.Append(", weakness x1.5");
            if (r.WeaknessNegated) sb.Append(", weakness negated by Defend");
            sb.Append(". Damage ").Append(r.FinalDamage);
            if (r.Target.Defending) sb.Append(" (").Append(r.RawDamage).Append(" - DEF ").Append(r.Target.Data.Defense).Append(")");
            if (r.ShieldDamage > 0) sb.Append(" [shield -").Append(r.ShieldDamage).Append("]");
            if (r.HpDamage > 0) sb.Append(" [HP -").Append(r.HpDamage).Append("]");
            sb.Append(".");
            if (r.PoisonApplied > 0) sb.Append(" Poisoned for ").Append(r.PoisonApplied).Append(" turns.");
            if (r.ParalysisApplied > 0) sb.Append(" Paralysed for ").Append(r.ParalysisApplied).Append(" turns.");
            if (r.SpeedDebuffApplied) sb.Append(" Speed -2 next turn.");
            foreach (var h in r.AoeHits) sb.Append(" AOE hits ").Append(h.Key.Label).Append(" for ").Append(h.Value).Append(".");
            if (!r.Target.Alive) sb.Append(" ").Append(r.Target.Label).Append(" is defeated!");
            foreach (var h in r.AoeHits) if (!h.Key.Alive) sb.Append(" ").Append(h.Key.Label).Append(" is defeated!");
            return sb.ToString();
        }

        // ------------------------------------------------------------ end of battle

        bool CheckEnd()
        {
            if (IsOver) return true;
            if (Mode == GameMode.Cooperative)
            {
                bool hunters = Combatants.Any(c => c.Team == 0 && c.Alive);
                bool enemies = Combatants.Any(c => c.Team == 1 && c.Alive);
                if (!enemies) Finish(0);
                else if (!hunters) Finish(1);
            }
            else
            {
                var teams = Combatants.Where(c => c.Alive).Select(c => c.Team).Distinct().ToList();
                if (teams.Count <= 1) Finish(teams.Count == 1 ? teams[0] : -1);
            }
            return IsOver;
        }

        void Finish(int team)
        {
            IsOver = true; WinnerTeam = team;
            Say("== Battle over ==");
        }
    }
}
