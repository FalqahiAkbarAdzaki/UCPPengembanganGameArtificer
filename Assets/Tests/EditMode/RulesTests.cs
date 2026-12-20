using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using MHCardGame.Core;

namespace MHCardGame.Tests
{
    public class RulesTests
    {
        static MonsterData Reg(string n) { return MonsterDatabase.Regular.First(m => m.Name == n); }
        static MonsterData Eld(string n) { return MonsterDatabase.Elder.First(m => m.Name == n); }

        static Combatant Hunter(string monster, int idx = 0)
        {
            return new Combatant(Reg(monster), "P" + (idx + 1), 0, idx, false);
        }
        static Combatant Enemy(MonsterData d) { return new Combatant(d, d.Name, 1, -1, true); }

        static BattleEngine Engine(params Combatant[] cs)
        {
            return new BattleEngine(cs.ToList(), GameMode.Cooperative, new RandomDice(1));
        }

        [Test]
        public void StatsMatchGdd()
        {
            Assert.AreEqual(8, MonsterDatabase.Regular.Count);
            Assert.AreEqual(3, MonsterDatabase.Elder.Count);
            var z = Reg("Zinogre");
            Assert.AreEqual(20, z.HP); Assert.AreEqual(6, z.Attack); Assert.AreEqual(3, z.Defense); Assert.AreEqual(15, z.Speed);
            Assert.AreEqual(200, Eld("Fatalis").HP); Assert.AreEqual(8, Eld("Fatalis").Shield);
        }

        [Test]
        public void ElementAdvantageDamage()
        {
            var a = Hunter("Rathalos"); var b = new Combatant(Reg("Barioth"), "B", 1, -1, true);
            var e = Engine(a, b);
            // roll 5 + 11 = 16 < 20 -> x1 speed, Fire beats Ice -> 5 * 1.5 = 7.5 -> 8
            var r = e.PerformAttack(a, b, 5);
            Assert.IsFalse(r.Triggered); Assert.AreEqual(8, r.FinalDamage); Assert.AreEqual(22 - 8, b.HP);
        }

        [Test]
        public void ThresholdExactlyTwentyTriggers()
        {
            var a = Hunter("Rathalos"); var b = Enemy(Reg("Mizutsune"));
            var e = Engine(a, b);
            var r = e.PerformAttack(a, b, 9); // 9 + 11 = 20
            Assert.IsTrue(r.Triggered); Assert.AreEqual(2, r.SpeedMultiplier);
            Assert.AreEqual(10, r.FinalDamage); // Fire vs Water: neutral -> 5 * 2
        }

        [Test]
        public void BlastTriples()
        {
            var a = Hunter("Bazelgeuse"); var b = Enemy(Reg("Mizutsune"));
            var e = Engine(a, b);
            var r = e.PerformAttack(a, b, 8); // 8 + 12 = 20
            Assert.AreEqual(3, r.SpeedMultiplier); Assert.AreEqual(12, r.FinalDamage);
        }

        [Test]
        public void DefendNegatesWeaknessAndSubtractsDefense()
        {
            var atk = Enemy(Reg("Rathalos")); var def = Hunter("Barioth");
            var e = Engine(def, atk);
            def.Defending = true;
            var r = e.PerformAttack(atk, def, 1); // 1+11=12 -> x1; weakness negated -> 5 - DEF 3 = 2
            Assert.IsTrue(r.WeaknessNegated); Assert.AreEqual(5, r.RawDamage); Assert.AreEqual(2, r.FinalDamage);
        }

        [Test]
        public void DefendDamageNeverNegative()
        {
            var atk = Hunter("Pukei-Pukei"); var def = Enemy(Reg("Bazelgeuse")); // atk 3 vs def 4
            var e = Engine(atk, def);
            def.Defending = true;
            var r = e.PerformAttack(atk, def, 1);
            Assert.AreEqual(0, r.FinalDamage); Assert.AreEqual(24, def.HP);
        }

        [Test]
        public void ShieldAbsorbsFirstThenHp()
        {
            var a = Hunter("Arkveld"); var f = Enemy(Eld("Fatalis")); // atk 9, Dragon vs Dragon neutral
            var e = Engine(a, f);
            var r = e.PerformAttack(a, f, 1); // 1 + 5 = 6 -> 9 damage: 8 shield + 1 HP
            Assert.AreEqual(8, r.ShieldDamage); Assert.AreEqual(1, r.HpDamage);
            Assert.AreEqual(0, f.Shield); Assert.AreEqual(199, f.HP);
        }

        [Test]
        public void PoisonPiercesShieldAndDoesNotStack()
        {
            var p = Hunter("Pukei-Pukei"); var f = Enemy(Eld("Fatalis"));
            var e = Engine(p, f);
            var r = e.PerformAttack(p, f, 10); // 10 + 13 = 23 -> 2x, poison 23-19 = 4 turns
            Assert.AreEqual(4, r.PoisonApplied); Assert.AreEqual(3, f.PoisonDamage);
            var r2 = e.PerformAttack(p, f, 20); // 33 -> would be 5 turns but cannot stack
            Assert.AreEqual(0, r2.PoisonApplied); Assert.AreEqual(4, f.PoisonTurns);
        }

        [Test]
        public void PoisonTicksAsTrueDamageAtRoundEnd()
        {
            var p = Hunter("Pukei-Pukei"); var f = Enemy(Eld("Fatalis"));
            var e = Engine(p, f);
            e.NextTurn();                      // Pukei acts
            e.ExecuteAttack(f, 10);            // poison applied
            e.NextTurn();                      // Fatalis acts
            e.RunAiTurn(1);
            int hp = f.HP, shield = f.Shield;
            e.NextTurn();                      // end of round -> poison tick -> round 2 begins
            Assert.AreEqual(hp - 3, f.HP);
            Assert.AreEqual(3, f.PoisonTurns);
            Assert.GreaterOrEqual(f.Shield, shield); // poison never touches shield
        }

        [Test]
        public void ParalysisMaxFiveTurnsAndHalvesShieldRegen()
        {
            var l = Hunter("Lala-Barina"); var f = Enemy(Eld("Fatalis"));
            var e = Engine(l, f);
            var r = e.PerformAttack(l, f, 20); // 34 -> capped at 5
            Assert.AreEqual(5, r.ParalysisApplied);
            f.Shield = 0;
            e.NextTurn(); e.ExecuteDefend();   // Lala (speed 14) acts first
            e.NextTurn(); e.RunAiTurn(1);
            e.NextTurn();                      // round end: paralysed regen = half of 8 = 4
            Assert.AreEqual(4, f.Shield);
            Assert.AreEqual(4, f.ParalysisTurns);
        }

        [Test]
        public void ShieldRegensFullyWhenNotParalysed()
        {
            var a = Hunter("Rathalos"); var f = Enemy(Eld("Fatalis"));
            var e = Engine(a, f);
            f.Shield = 1;
            e.NextTurn(); e.ExecuteDefend();
            e.NextTurn(); e.RunAiTurn(1);
            e.NextTurn();
            Assert.AreEqual(8, f.Shield);
        }

        [Test]
        public void RestHealsFullAndIsSkippedIfAttacked()
        {
            var z = Hunter("Zinogre"); var f = Enemy(Eld("Fatalis"));
            var e = Engine(z, f);
            e.NextTurn(); z.HP = 5; e.ExecuteRest();
            Assert.AreEqual(20, z.HP);
            e.NextTurn(); e.RunAiTurn(1);      // Fatalis hits the resting Zinogre
            Assert.IsTrue(z.SkipNextTurn);
            var next = e.NextTurn();           // new round: Zinogre's turn is skipped, so Fatalis is next
            Assert.AreSame(f, next);
        }

        [Test]
        public void RestNotPenalisedIfNotAttacked()
        {
            var z = Hunter("Zinogre"); var f = Enemy(Reg("Mizutsune"));
            var e = Engine(z, f);
            e.NextTurn(); z.HP = 5; e.ExecuteRest();
            Assert.IsFalse(z.SkipNextTurn);
        }

        [Test]
        public void VelkhanaLowersSpeedForNextTurnOnly()
        {
            var z = Hunter("Zinogre"); var v = Enemy(Eld("Velkhana"));
            var e = Engine(z, v);
            e.NextTurn(); e.ExecuteDefend();
            e.NextTurn(); e.RunAiTurn(1);
            Assert.AreEqual(13, z.EffectiveSpeed);
            e.NextTurn();                      // Zinogre's next turn
            e.ExecuteDefend();
            Assert.AreEqual(15, z.EffectiveSpeed);
        }

        [Test]
        public void AlatreonCyclesElementEveryThreeTurns()
        {
            var a = Enemy(Eld("Alatreon"));
            var h = Hunter("Arkveld"); h.HP = h.MaxHP = 9999;
            var e = Engine(h, a);
            Assert.AreEqual(Element.Fire, a.CurrentElement);
            var seen = new List<Element>();
            for (int i = 0; i < 12; i++)
            {
                e.NextTurn(); e.ExecuteDefend();
                e.NextTurn(); e.RunAiTurn(1);
                seen.Add(a.CurrentElement);
            }
            // after turns 3, 6, 9, 12: Ice, Thunder, Water, Fire
            Assert.AreEqual(Element.Fire, seen[1]);
            Assert.AreEqual(Element.Ice, seen[2]);
            Assert.AreEqual(Element.Ice, seen[4]);
            Assert.AreEqual(Element.Thunder, seen[5]);
            Assert.AreEqual(Element.Water, seen[8]);
            Assert.AreEqual(Element.Fire, seen[11]);
        }

        [Test]
        public void FatalisAoeHitsAdjacentHuntersForQuarter()
        {
            var h0 = Hunter("Arkveld", 0); var h1 = Hunter("Arkveld", 1); var h2 = Hunter("Arkveld", 2);
            var f = Enemy(Eld("Fatalis"));
            var e = Engine(h0, h1, h2, f);
            var r = e.PerformAttack(f, h1, 20); // 29 -> 2x -> 18 on target (Dragon vs Dragon neutral); AOE = 4.5 -> 5 (rounded)
            Assert.AreEqual(18, r.FinalDamage);
            Assert.AreEqual(35 - 18, h1.HP);
            Assert.AreEqual(35 - 5, h0.HP);
            Assert.AreEqual(35 - 5, h2.HP);
        }

        [Test]
        public void AiTargetsHighestHp()
        {
            var weak = Hunter("Lala-Barina", 0); var strong = Hunter("Arkveld", 1);
            var f = Enemy(Reg("Rathalos"));
            var e = Engine(weak, strong, f);
            e.NextTurn(); e.ExecuteDefend(); e.NextTurn(); e.ExecuteDefend();
            Assert.AreSame(f, e.NextTurn());
            var r = e.RunAiTurn(1);
            Assert.AreSame(strong, r.Target);
        }

        [Test]
        public void CoopTurnOrderIsHuntersBySpeedThenEnemies()
        {
            var slow = Hunter("Arkveld", 0); var fast = Hunter("Zinogre", 1); var f = Enemy(Eld("Velkhana"));
            var e = Engine(slow, fast, f);
            Assert.AreSame(fast, e.NextTurn()); e.ExecuteDefend();
            Assert.AreSame(slow, e.NextTurn()); e.ExecuteDefend();
            Assert.AreSame(f, e.NextTurn());
        }

        [Test]
        public void CoopHuntersWinWhenBossDies()
        {
            var a = Hunter("Arkveld"); var f = Enemy(Reg("Pukei-Pukei"));
            var e = Engine(a, f);
            f.HP = 1;
            e.NextTurn(); e.ExecuteAttack(f, 10);
            Assert.IsNull(e.NextTurn());
            Assert.IsTrue(e.IsOver); Assert.AreEqual(0, e.WinnerTeam);
        }

        [Test]
        public void CompetitiveLastTeamStandingWins()
        {
            var a = new Combatant(Reg("Arkveld"), "A", 0, 0, false);
            var b = new Combatant(Reg("Pukei-Pukei"), "B", 1, 1, false);
            var e = new BattleEngine(new List<Combatant> { a, b }, GameMode.Competitive, new RandomDice(1));
            b.HP = 1;
            Assert.AreSame(b, e.NextTurn()); // Pukei is faster (13 vs 5)
            e.ExecuteDefend();
            Assert.AreSame(a, e.NextTurn());
            e.ExecuteAttack(b, 1);
            Assert.IsNull(e.NextTurn());
            Assert.AreEqual(0, e.WinnerTeam);
        }

        [Test]
        public void FullRandomBattlesAlwaysTerminate()
        {
            for (int seed = 0; seed < 300; seed++)
            {
                var dice = new RandomDice(seed);
                var setup = new GameSetup { Mode = seed % 2 == 0 ? GameMode.Cooperative : GameMode.Competitive, Campaign = true };
                int players = 2 + seed % 3;
                for (int i = 0; i < players; i++) setup.PlayerMonsters.Add(MonsterDatabase.Regular[(seed + i * 3) % 8]);
                setup.Elder = MonsterDatabase.Elder[seed % 3];
                var s = new GameSession(setup, dice);
                int safety = 0;
                do
                {
                    var eng = s.Engine;
                    Combatant c;
                    while ((c = eng.NextTurn()) != null)
                    {
                        if (c.IsAI) { eng.RunAiTurn(); continue; }
                        int pick = dice.Pick(3);
                        if (pick == 0 || eng.GetTargets(c).Count == 0) { var t = eng.GetTargets(c); eng.ExecuteAttack(t[dice.Pick(t.Count)], dice.Roll()); }
                        else if (pick == 1) eng.ExecuteDefend();
                        else eng.ExecuteRest();
                        Assert.Less(++safety, 100000);
                    }
                    Assert.IsTrue(eng.IsOver);
                    if (eng.WinnerTeam != 0) break;
                } while (s.NextStage());
            }
        }
    }
}
