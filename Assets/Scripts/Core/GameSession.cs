using System.Collections.Generic;

namespace MHCardGame.Core
{
    public class Stage
    {
        public string Name;
        public bool IsBoss;
        public List<MonsterData> Enemies = new List<MonsterData>();
    }

    public class GameSetup
    {
        public GameMode Mode = GameMode.Cooperative;
        public List<MonsterData> PlayerMonsters = new List<MonsterData>();
        public MonsterData Elder;       // co-op boss
        public double BossHpScale = 1.0; // GDD 3.8: lower Elder Dragon HP for newcomers / small groups
        public bool Campaign = true;    // co-op: tutorial -> intermediate -> boss (GDD 3.1.2)
        public BattleRules Rules = new BattleRules();
    }

    /// <summary>Builds the stage list from the setup and creates a fresh BattleEngine per stage.</summary>
    public class GameSession
    {
        public readonly GameSetup Setup;
        public readonly List<Stage> Stages = new List<Stage>();
        public int StageIndex { get; private set; }
        public BattleEngine Engine { get; private set; }
        readonly IDice dice;

        static MonsterData Reg(string name) { return MonsterDatabase.Regular.Find(m => m.Name == name); }

        public GameSession(GameSetup setup, IDice dice)
        {
            Setup = setup; this.dice = dice;
            if (setup.Mode == GameMode.Cooperative)
            {
                if (setup.Campaign)
                {
                    var s1 = new Stage { Name = "Round 1 - Tutorial" };
                    s1.Enemies.Add(Reg("Mizutsune"));
                    var s2 = new Stage { Name = "Round 2 - Intermediate" };
                    s2.Enemies.Add(Reg("Rathalos"));
                    s2.Enemies.Add(Reg("Barioth"));
                    Stages.Add(s1); Stages.Add(s2);
                }
                var boss = new Stage { Name = "Boss - " + setup.Elder.Name, IsBoss = true };
                boss.Enemies.Add(setup.Elder);
                Stages.Add(boss);
            }
            else
            {
                Stages.Add(new Stage { Name = "Free-for-all" });
            }
            StartStage(0);
        }

        public Stage CurrentStage { get { return Stages[StageIndex]; } }
        public bool HasNextStage { get { return StageIndex + 1 < Stages.Count; } }

        public void StartStage(int index)
        {
            StageIndex = index;
            var list = new List<Combatant>();
            bool coop = Setup.Mode == GameMode.Cooperative;
            for (int i = 0; i < Setup.PlayerMonsters.Count; i++)
                list.Add(new Combatant(Setup.PlayerMonsters[i], "P" + (i + 1) + " " + Setup.PlayerMonsters[i].Name, coop ? 0 : i, i, false));
            if (coop)
                foreach (var e in CurrentStage.Enemies)
                    list.Add(new Combatant(e, e.Name, 1, -1, true, Setup.BossHpScale));
            Engine = new BattleEngine(list, Setup.Mode, dice, Setup.Rules);
        }

        /// <summary>Hunters are fully restored between stages (new engine, fresh combatants).</summary>
        public bool NextStage()
        {
            if (!HasNextStage) return false;
            StartStage(StageIndex + 1);
            return true;
        }
    }
}
