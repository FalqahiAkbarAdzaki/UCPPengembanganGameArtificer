using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using MHCardGame.Core;

namespace MHCardGame.UI
{
    /// <summary>
    /// Drives the whole game: setup screen -> battle screen -> result screen. All UI is built from code (see UiKit),
    /// so the project works in any empty scene. Rules live in MHCardGame.Core.BattleEngine.
    /// </summary>
    public class GameController : MonoBehaviour
    {
        // ---- setup state
        GameMode mode = GameMode.Cooperative;
        int playerCount = 2;
        bool campaign = true;
        int elderIndex = 0;
        int bossHpIndex = 0;
        static readonly double[] BossHpScales = { 1.0, 0.75, 0.5 };
        readonly int[] picks = { 0, 3, 2, 6 };

        // ---- runtime
        RectTransform screen;
        GameSession session;
        BattleEngine engine;
        readonly List<CombatPanel> panels = new List<CombatPanel>();
        readonly List<string> logLines = new List<string>();
        Text headerText, promptText, resultText, diceText, logText;
        Button attackBtn, defendBtn, restBtn, cancelBtn;

        static MonsterPortraitDatabase cachedPortraitDb;

public static MonsterPortraitDatabase GetPortraitDb()
{
    if (cachedPortraitDb == null)
    {
        cachedPortraitDb = Resources.Load<MonsterPortraitDatabase>("MonsterPortraitDB");
        if (cachedPortraitDb == null)
            Debug.LogWarning("MonsterPortraitDB tidak ditemukan di Assets/Resources.");
    }
    return cachedPortraitDb;
}

        ActionType? pendingAction;
        Combatant pendingTarget;
        bool cancelled;
        bool targeting;
        List<Combatant> targetList = new List<Combatant>();

        // =================================================================== bootstrap

        static T FindOne<T>() where T : Object
        {
#if UNITY_2023_1_OR_NEWER
            return Object.FindFirstObjectByType<T>();
#else
            return Object.FindObjectOfType<T>();
#endif
        }

        void Awake()
        {
            if (FindOne<Camera>() == null)
            {
                var cam = new GameObject("Main Camera", typeof(Camera)).GetComponent<Camera>();
                cam.tag = "MainCamera";
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = UiKit.Bg;
            }

            if (FindOne<EventSystem>() == null)
            {
                var es = new GameObject("EventSystem", typeof(EventSystem));
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
                var module = es.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
                module.AssignDefaultActions();
#else
                es.AddComponent<StandaloneInputModule>();
#endif
            }

            var cgo = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            cgo.transform.SetParent(transform, false);
            var canvas = cgo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = cgo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            var bg = UiKit.Panel(cgo.transform, "Background", UiKit.Bg, 0, 0, 1, 1);
            screen = UiKit.NewRect(bg.transform, "Screen", 0, 0, 1, 1);
        }

        void Start() { ShowSetup(); }

        // =================================================================== setup screen

        void ShowSetup()
        {
            StopAllCoroutines();
            if (engine != null) engine.Logged -= OnLog;
            UiKit.Clear(screen);
            var r = screen;

            UiKit.Label(r, "MONSTER HUNTER CARD GAME", 64, UiKit.Accent, TextAnchor.MiddleCenter, 0, 0.90f, 1, 1, 0, FontStyle.Bold);
            UiKit.Label(r, "Fan-made digital prototype - hot-seat, 2-4 players", 22, UiKit.Dim, TextAnchor.MiddleCenter, 0, 0.865f, 1, 0.91f);

            // mode
            UiKit.Label(r, "Mode", 30, UiKit.Dim, TextAnchor.MiddleRight, 0.03f, 0.78f, 0.17f, 0.85f, 4f);
            UiKit.Btn(r, "Cooperative vs Elder Dragon", mode == GameMode.Cooperative ? UiKit.Accent : UiKit.Neutral,
                () => { mode = GameMode.Cooperative; ShowSetup(); }, 0.18f, 0.78f, 0.46f, 0.85f);
            UiKit.Btn(r, "Competitive (last monster standing)", mode == GameMode.Competitive ? UiKit.Accent : UiKit.Neutral,
                () => { mode = GameMode.Competitive; ShowSetup(); }, 0.46f, 0.78f, 0.74f, 0.85f);

            // players
            UiKit.Label(r, "Players", 30, UiKit.Dim, TextAnchor.MiddleRight, 0.03f, 0.69f, 0.17f, 0.76f, 4f);
            for (int n = 2; n <= 4; n++)
            {
                int count = n;
                UiKit.Btn(r, n.ToString(), playerCount == n ? UiKit.Accent : UiKit.Neutral,
                    () => { playerCount = count; ShowSetup(); }, 0.18f + (n - 2) * 0.07f, 0.69f, 0.25f + (n - 2) * 0.07f, 0.76f);
            }
            if (mode == GameMode.Cooperative)
            {
                UiKit.Btn(r, campaign ? "Campaign: ON (Tutorial > Intermediate > Boss)" : "Campaign: OFF (boss fight only)",
                    campaign ? UiKit.Accent : UiKit.Neutral, () => { campaign = !campaign; ShowSetup(); }, 0.40f, 0.69f, 0.74f, 0.76f, 4f, 24);

                UiKit.Label(r, "Elder Dragon", 30, UiKit.Dim, TextAnchor.MiddleRight, 0.03f, 0.58f, 0.17f, 0.67f, 4f);
                for (int i = 0; i < MonsterDatabase.Elder.Count; i++)
                {
                    int idx = i;
                    var d = MonsterDatabase.Elder[i];
                    UiKit.Btn(r, d.Name + " (" + d.Element + ")\nHP " + d.HP + "  Shield " + d.Shield + "  ATK " + d.Attack,
                        elderIndex == i ? UiKit.Accent : UiKit.Neutral, () => { elderIndex = idx; ShowSetup(); },
                        0.18f + i * 0.19f, 0.58f, 0.37f + i * 0.19f, 0.67f, 4f, 22);
                }
                UiKit.Btn(r, "Boss HP: " + (int)(BossHpScales[bossHpIndex] * 100) + "%\n(click to change)", bossHpIndex == 0 ? UiKit.Neutral : UiKit.Accent,
                    () => { bossHpIndex = (bossHpIndex + 1) % BossHpScales.Length; ShowSetup(); }, 0.76f, 0.58f, 0.95f, 0.67f, 4f, 22);
            }

            // player cards
            float cardTop = mode == GameMode.Cooperative ? 0.54f : 0.64f;
            float cardBottom = 0.20f;
            float w = 0.90f / playerCount;
            for (int i = 0; i < playerCount; i++)
            {
                int p = i;
                float x0 = 0.05f + i * w;
                var card = UiKit.Panel(r, "Card" + i, UiKit.PanelCol, x0, cardBottom, x0 + w, cardTop, 8f);
                var m = MonsterDatabase.Regular[picks[i]];
                UiKit.Label(card.transform, "Player " + (i + 1), 30, UiKit.Dim, TextAnchor.MiddleCenter, 0, 0.82f, 1, 1f);
                UiKit.Btn(card.transform, "<", UiKit.Neutral, () => { picks[p] = (picks[p] + 7) % 8; ShowSetup(); }, 0.03f, 0.58f, 0.2f, 0.82f, 4f, 36);
                UiKit.Btn(card.transform, ">", UiKit.Neutral, () => { picks[p] = (picks[p] + 1) % 8; ShowSetup(); }, 0.80f, 0.58f, 0.97f, 0.82f, 4f, 36);
                UiKit.Label(card.transform, m.Name, 34, UiKit.TextCol, TextAnchor.MiddleCenter, 0.2f, 0.58f, 0.8f, 0.82f, 0, FontStyle.Bold);
                UiKit.Label(card.transform, m.Element.ToString().ToUpper(), 28, UiKit.ElementColor(m.Element), TextAnchor.MiddleCenter, 0, 0.44f, 1, 0.58f, 0, FontStyle.Bold);
                UiKit.Label(card.transform, "HP " + m.HP + "   ATK " + m.Attack + "\nDEF " + m.Defense + "   SPD " + m.Speed, 28, UiKit.TextCol,
                    TextAnchor.UpperCenter, 0, 0.08f, 1, 0.44f);
            }

            UiKit.Label(r, "Element advantage (x1.5): Water > Fire > Ice > Thunder > Water  |  Ice & Thunder > Dragon  |  Dragon > Water & Fire  |  Blast / Poison / Paralysis are neutral",
                18, UiKit.Dim, TextAnchor.MiddleCenter, 0.03f, 0.115f, 0.97f, 0.19f);
            UiKit.Btn(r, "START", UiKit.Accent, StartGame, 0.38f, 0.02f, 0.62f, 0.11f, 4f, 44);
        }

        void StartGame()
        {
            var setup = new GameSetup
            {
                Mode = mode,
                Campaign = campaign && mode == GameMode.Cooperative,
                Elder = MonsterDatabase.Elder[elderIndex],
                BossHpScale = BossHpScales[bossHpIndex],
            };
            for (int i = 0; i < playerCount; i++) setup.PlayerMonsters.Add(MonsterDatabase.Regular[picks[i]]);
            session = new GameSession(setup, new RandomDice());
            BeginStage();
        }

        // =================================================================== battle screen

        void BeginStage()
        {
            StopAllCoroutines();
            if (engine != null) engine.Logged -= OnLog;
            engine = session.Engine;
            engine.Logged += OnLog;
            logLines.Clear();
            BuildBattleScreen();
            StartCoroutine(BattleLoop());
        }

        void BuildBattleScreen()
        {
            UiKit.Clear(screen);
            panels.Clear();
            var r = screen;

            headerText = UiKit.Label(r, "", 34, UiKit.TextCol, TextAnchor.MiddleLeft, 0.01f, 0.93f, 0.58f, 1f, 4f, FontStyle.Bold);
            UiKit.Btn(r, "Menu", UiKit.Neutral, ShowSetup, 0.62f, 0.94f, 0.72f, 0.995f, 3f, 22);

            List<Combatant> top, bottom;
            if (session.Setup.Mode == GameMode.Cooperative)
            {
                top = engine.Combatants.Where(c => c.Team == 1).ToList();
                bottom = engine.Combatants.Where(c => c.Team == 0).ToList();
            }
            else
            {
                int half = (engine.Combatants.Count + 1) / 2;
                top = engine.Combatants.Take(half).ToList();
                bottom = engine.Combatants.Skip(half).ToList();
            }
            LayoutRow(top, 0.60f, 0.93f);
            LayoutRow(bottom, 0.17f, 0.41f);

            promptText = UiKit.Label(r, "", 30, UiKit.Accent, TextAnchor.MiddleLeft, 0.01f, 0.52f, 0.60f, 0.60f, 4f, FontStyle.Bold);
            resultText = UiKit.Label(r, "", 19, UiKit.TextCol, TextAnchor.UpperLeft, 0.01f, 0.41f, 0.60f, 0.52f, 4f);
            var diceBox = UiKit.Panel(r, "Dice", UiKit.PanelCol, 0.61f, 0.42f, 0.72f, 0.59f, 3f);
            UiKit.Label(diceBox.transform, "D20", 20, UiKit.Dim, TextAnchor.UpperCenter, 0, 0.72f, 1, 1f);
            diceText = UiKit.Label(diceBox.transform, "-", 64, UiKit.Accent, TextAnchor.MiddleCenter, 0, 0, 1, 0.78f, 0, FontStyle.Bold);

            attackBtn = UiKit.Btn(r, "ATTACK\nRoll D20 + SPD", UiKit.Neutral, () => pendingAction = ActionType.Attack, 0.01f, 0.01f, 0.19f, 0.16f, 4f, 24);
            defendBtn = UiKit.Btn(r, "DEFEND\nNo weakness, -DEF dmg", UiKit.Neutral, () => pendingAction = ActionType.Defend, 0.19f, 0.01f, 0.37f, 0.16f, 4f, 22);
            restBtn = UiKit.Btn(r, "REST\nFull heal, skip turn", UiKit.Neutral, () => pendingAction = ActionType.Rest, 0.37f, 0.01f, 0.55f, 0.16f, 4f, 22);
            cancelBtn = UiKit.Btn(r, "Cancel", UiKit.Neutral, () => cancelled = true, 0.55f, 0.01f, 0.72f, 0.16f, 4f, 24);
            SetButtons(false, false);

            var logPanel = UiKit.Panel(r, "LogPanel", UiKit.PanelCol, 0.73f, 0.01f, 0.995f, 0.995f, 3f);
            UiKit.Label(logPanel.transform, "Battle log", 26, UiKit.Dim, TextAnchor.MiddleCenter, 0, 0.95f, 1, 1f, 0, FontStyle.Bold);
            var logRect = UiKit.NewRect(logPanel.transform, "LogMask", 0.02f, 0.01f, 0.98f, 0.95f);
            logRect.gameObject.AddComponent<RectMask2D>();
            logText = UiKit.Label(logRect, "", 20, UiKit.TextCol, TextAnchor.LowerLeft, 0, 0, 1, 1, 2f);
            logText.verticalOverflow = VerticalWrapMode.Overflow;
        }

        void LayoutRow(List<Combatant> list, float y0, float y1)
        {
            if (list.Count == 0) return;
            float w = 0.72f / list.Count;
            for (int i = 0; i < list.Count; i++)
            {
                var unit = list[i];
                panels.Add(new CombatPanel(screen, unit, i * w, y0, (i + 1) * w, y1, () => OnPanelClicked(unit)));
            }
        }

        void OnPanelClicked(Combatant unit)
        {
            if (targeting && targetList.Contains(unit)) pendingTarget = unit;
        }

        void OnLog(string line)
        {
            logLines.Add(line);
            if (logLines.Count > 40) logLines.RemoveAt(0);
            if (logText != null) logText.text = string.Join("\n", logLines.ToArray());
        }

        void SetButtons(bool actions, bool cancel)
        {
            attackBtn.interactable = actions;
            defendBtn.interactable = actions;
            restBtn.interactable = actions;
            cancelBtn.interactable = cancel;
        }

        void RefreshAll()
        {
            if (headerText != null)
            {
                string stage = session.CurrentStage.Name;
                headerText.text = stage + "   |   Round " + Mathf.Max(1, engine.Round);
            }
            foreach (var p in panels) p.Refresh(p.Unit == engine.Current);
        }

        void ClearTargetHighlights()
        {
            foreach (var p in panels) p.SetTargetable(false, "");
            targetList.Clear();
        }

        // =================================================================== battle flow

        IEnumerator BattleLoop()
        {
            yield return null;
            while (true)
            {
                var c = engine.NextTurn();
                RefreshAll();
                if (c == null) break;
                if (c.IsAI) yield return AiTurn(c);
                else yield return HumanTurn(c);
                RefreshAll();
            }
            yield return new WaitForSeconds(0.9f);
            ShowResult();
        }

        IEnumerator RollAnimation(int finalRoll)
        {
            for (int i = 0; i < 12; i++)
            {
                diceText.text = Random.Range(1, 21).ToString();
                yield return new WaitForSeconds(0.04f);
            }
            diceText.text = finalRoll.ToString();
        }

        IEnumerator AiTurn(Combatant c)
        {
            promptText.text = c.Label + " is attacking...";
            yield return new WaitForSeconds(0.9f);
            int roll = engine.Dice.Roll();
            yield return RollAnimation(roll);
            var res = engine.RunAiTurn(roll);
            resultText.text = res.Summary;
            RefreshAll();
            yield return new WaitForSeconds(1.5f);
        }

        IEnumerator HumanTurn(Combatant c)
        {
            promptText.text = c.Label + " - choose an action";
            pendingAction = null;
            SetButtons(true, false);

            while (true)
            {
                while (!pendingAction.HasValue) yield return null;
                var act = pendingAction.Value;
                pendingAction = null;

                if (act == ActionType.Defend)
                {
                    SetButtons(false, false);
                    engine.ExecuteDefend();
                    resultText.text = c.Label + " braces for impact.";
                    break;
                }
                if (act == ActionType.Rest)
                {
                    SetButtons(false, false);
                    engine.ExecuteRest();
                    resultText.text = c.Label + " rests.";
                    break;
                }

                // attack: choose a target
                var targets = engine.GetTargets(c);
                Combatant target;
                if (targets.Count == 1) target = targets[0];
                else
                {
                    targetList = targets;
                    foreach (var p in panels)
                    {
                        if (!targets.Contains(p.Unit)) continue;
                        string hint = "";
                        if (ElementChart.HasAdvantage(c.CurrentElement, p.Unit.CurrentElement))
                            hint = p.Unit.Defending ? "Defending: no weakness bonus" : "WEAK x1.5!";
                        p.SetTargetable(true, hint);
                    }
                    promptText.text = c.Label + " - click a target";
                    SetButtons(false, true);
                    pendingTarget = null; cancelled = false; targeting = true;
                    while (pendingTarget == null && !cancelled) yield return null;
                    targeting = false;
                    ClearTargetHighlights();
                    if (cancelled)
                    {
                        promptText.text = c.Label + " - choose an action";
                        SetButtons(true, false);
                        continue;
                    }
                    target = pendingTarget;
                }

                SetButtons(false, false);
                promptText.text = c.Label + " attacks " + target.Label + "!";
                int roll = engine.Dice.Roll();
                yield return RollAnimation(roll);
                var res = engine.ExecuteAttack(target, roll);
                resultText.text = res.Summary;
                break;
            }
            RefreshAll();
            yield return new WaitForSeconds(1.3f);
        }

        // =================================================================== result screen

        void ShowResult()
        {
            var r = UiKit.Panel(screen, "Result", new Color(0, 0, 0, 0.82f), 0, 0, 1, 1);
            var box = UiKit.Panel(r.transform, "Box", UiKit.PanelCol, 0.2f, 0.18f, 0.8f, 0.82f, 0);

            string title, body = "";
            bool hunterWin = engine.WinnerTeam == 0;
            bool coop = session.Setup.Mode == GameMode.Cooperative;

            if (coop)
            {
                bool flawless = engine.Combatants.Where(c => c.Team == 0).All(c => c.Alive);
                if (hunterWin)
                {
                    title = session.HasNextStage ? "STAGE CLEARED" : "VICTORY!";
                    if (!session.HasNextStage && session.CurrentStage.IsBoss)
                    {
                        var d = session.CurrentStage.Enemies[0];
                        body = d.Name + ", " + d.Title + ", has fallen.\n\n\"" + d.Lore + "\"";
                    }
                    if (flawless) body += "\n\nFlawless: no hunter was lost!";
                }
                else
                {
                    title = "DEFEATED";
                    body = "Every hunter has fallen.";
                }
            }
            else
            {
                var winner = engine.Combatants.FirstOrDefault(c => c.Team == engine.WinnerTeam);
                title = winner != null ? winner.Label + " WINS!" : "DRAW";
                body = winner != null ? winner.Data.Name + " is the last monster standing." : "Nobody is left standing.";
            }

            UiKit.Label(box.transform, title, 64, hunterWin || !coop ? UiKit.Accent : new Color(0.9f, 0.3f, 0.3f), TextAnchor.MiddleCenter, 0, 0.68f, 1, 0.95f, 0, FontStyle.Bold);
            UiKit.Label(box.transform, body, 28, UiKit.TextCol, TextAnchor.UpperCenter, 0.06f, 0.30f, 0.94f, 0.68f);

            if (coop && hunterWin && session.HasNextStage)
            {
                UiKit.Btn(box.transform, "Next stage", UiKit.Accent, () => { session.NextStage(); BeginStage(); }, 0.10f, 0.06f, 0.48f, 0.24f, 4f, 34);
            }
            else
            {
                string again = coop && !hunterWin ? "Retry stage" : "Play again";
                UiKit.Btn(box.transform, again, UiKit.Accent, () =>
                {
                    session.StartStage(coop && !hunterWin ? session.StageIndex : 0);
                    BeginStage();
                }, 0.10f, 0.06f, 0.48f, 0.24f, 4f, 34);
            }
            UiKit.Btn(box.transform, "Main menu", UiKit.Neutral, ShowSetup, 0.52f, 0.06f, 0.90f, 0.24f, 4f, 34);
        }
    }

    public static class Bootstrap
    {
        /// <summary>Spawns the game automatically in any scene, so no manual scene setup is required.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Init()
        {
#if UNITY_2023_1_OR_NEWER
            if (Object.FindFirstObjectByType<GameController>() != null) return;
#else
            if (Object.FindObjectOfType<GameController>() != null) return;
#endif
            new GameObject("MonsterHunterCardGame").AddComponent<GameController>();
        }
    }
}
