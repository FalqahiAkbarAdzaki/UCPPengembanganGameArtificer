using System.Text;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using MHCardGame.Core;

namespace MHCardGame.UI
{
    /// <summary>One monster "card" on screen: name, element, stats, HP / shield bars, status effects. Clickable for targeting.</summary>
    public class CombatPanel
    {
        public readonly Combatant Unit;
        public readonly Button Button;
        readonly Image bg;
        readonly Text nameText, elementText, statsText, hpText, shieldText, statusText;
        readonly RectTransform hpFill, shieldFill;
        readonly Image portrait;
        string hint = "";
        bool targetable;

        public CombatPanel(Transform parent, Combatant unit, float x0, float y0, float x1, float y1, UnityAction onClick)
        {
            Unit = unit;
            var rt = UiKit.NewRect(parent, "Panel_" + unit.Label, x0, y0, x1, y1, 6f);
            bg = rt.gameObject.AddComponent<Image>();
            bg.color = UiKit.PanelCol;
            Button = rt.gameObject.AddComponent<Button>();
            Button.targetGraphic = bg;
            Button.transition = Selectable.Transition.None;
            Button.onClick.AddListener(onClick);

            // Optional portrait: drop a Sprite named after the monster in Assets/Resources/Monsters/ (e.g. Rathalos.png)
            var sprite = Resources.Load<Sprite>("Monsters/" + unit.Data.Name);
            float left = 0.04f;
            if (sprite != null)
            {
                portrait = UiKit.Panel(rt, "Portrait", Color.white, 0.02f, 0.30f, 0.30f, 0.98f, 4f);
                portrait.sprite = sprite; portrait.preserveAspect = true;
                left = 0.32f;
            }

            nameText = UiKit.Label(rt, unit.Label, 28, UiKit.TextCol, TextAnchor.MiddleLeft, left, 0.80f, 0.64f, 1f, 2f, FontStyle.Bold);
            elementText = UiKit.Label(rt, "", 24, UiKit.TextCol, TextAnchor.MiddleRight, 0.60f, 0.80f, 0.97f, 1f, 2f, FontStyle.Bold);
            statsText = UiKit.Label(rt, "", 20, UiKit.Dim, TextAnchor.UpperLeft, left, 0.52f, 0.97f, 0.80f, 2f);

            hpFill = UiKit.Bar(rt, new Color(0.05f, 0.06f, 0.08f), UiKit.HpCol, left, 0.38f, 0.97f, 0.50f);
            hpText = UiKit.Label(rt, "", 18, Color.white, TextAnchor.MiddleCenter, left, 0.38f, 0.97f, 0.50f, 0f, FontStyle.Bold);
            if (unit.HasShield)
            {
                shieldFill = UiKit.Bar(rt, new Color(0.05f, 0.06f, 0.08f), UiKit.ShieldCol, left, 0.24f, 0.97f, 0.36f);
                shieldText = UiKit.Label(rt, "", 18, Color.white, TextAnchor.MiddleCenter, left, 0.24f, 0.97f, 0.36f, 0f, FontStyle.Bold);
            }
            statusText = UiKit.Label(rt, "", 19, UiKit.Accent, TextAnchor.UpperLeft, 0.04f, 0.01f, 0.97f, 0.23f, 2f);
            Refresh(false);
        }

        public void SetTargetable(bool value, string hintText)
        {
            targetable = value; hint = hintText ?? "";
            Refresh(false);
        }

        public void Refresh(bool isActive)
        {
            var u = Unit;
            nameText.text = u.Label;
            elementText.text = u.CurrentElement.ToString().ToUpper();
            elementText.color = UiKit.ElementColor(u.CurrentElement);

            var sb = new StringBuilder();
            sb.Append("ATK ").Append(u.Data.Attack);
            if (!u.Data.IsElder) sb.Append("   DEF ").Append(u.Data.Defense);
            sb.Append("   SPD ").Append(u.EffectiveSpeed);
            if (u.Data.IsElder && !string.IsNullOrEmpty(u.Data.AbilityText))
                sb.Append("\n<size=16>").Append(u.Data.AbilityText).Append("</size>");
            statsText.text = sb.ToString();

            UiKit.SetFill(hpFill, u.MaxHP > 0 ? (float)u.HP / u.MaxHP : 0f);
            hpText.text = "HP " + u.HP + " / " + u.MaxHP;
            if (shieldFill != null)
            {
                UiKit.SetFill(shieldFill, (float)u.Shield / u.MaxShield);
                shieldText.text = "Shield " + u.Shield + " / " + u.MaxShield;
            }

            var st = new StringBuilder();
            if (!string.IsNullOrEmpty(hint)) st.Append(hint).Append("  ");
            if (u.PoisonTurns > 0) st.Append("POISON ").Append(u.PoisonTurns).Append("t (").Append(u.PoisonDamage).Append("/t)  ");
            if (u.ParalysisTurns > 0) st.Append("PARALYSED ").Append(u.ParalysisTurns).Append("t  ");
            if (u.SpeedDebuffTurns > 0) st.Append("SPD-2  ");
            if (u.Defending) st.Append("DEFENDING  ");
            if (u.Resting) st.Append("RESTING  ");
            if (u.SkipNextTurn) st.Append("WILL LOSE TURN  ");
            statusText.text = st.ToString();

            if (!u.Alive) bg.color = new Color(0.22f, 0.10f, 0.10f);
            else if (targetable) bg.color = new Color(0.45f, 0.20f, 0.18f);
            else if (isActive) bg.color = new Color(0.22f, 0.27f, 0.12f);
            else bg.color = UiKit.PanelCol;

            Button.interactable = true;
        }
    }
}
