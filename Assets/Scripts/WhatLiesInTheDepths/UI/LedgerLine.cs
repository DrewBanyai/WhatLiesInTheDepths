// What Lies In The Depths — one line of a spent / gained ledger, and whether it can be met.
//
// Used by the Focus cards and the Depth Gauge alike, so a cost you are short of looks the
// same wherever it is written: rose ground, rose edge, rose ink. A gain whose store is
// already at its ceiling goes gold the same way.
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Ursine;
using Ursine.Economy;
using WhatLiesInTheDepths.Core;
using WhatLiesInTheDepths.Data;

namespace WhatLiesInTheDepths.UI
{
    public sealed class LedgerLine
    {
        public Amount amount;
        public bool spent;
        public Tok tone;
        public Image ground, border, glyph;
        public TMP_Text figure, name;
        Refusal _shown = (Refusal)(-1);
        int _paintedFor = -1;

        // Bumped on every palette or contrast change, so a line whose verdict has not moved still
        // repaints once in the new colors. Without it, a line first painted on Dusk kept Dusk's
        // gold (or rose) after switching to Dream, until a reload.
        static int _theme;
        static LedgerLine() { Theme.Changed += () => _theme++; }
        Ursine.UI.ResourceHover _hover;

        /// <summary>Wraps an instance of the UI_LedgerLine prefab.</summary>
        public static LedgerLine On(GameObject go, Amount a, bool spent, Tok tone, bool showGlyph)
        {
            var l = new LedgerLine { amount = a, spent = spent, tone = tone };
            l._hover = Ursine.UI.ResourceHover.On(go, a.k);   // lights its row in the ledger
            var g = go.transform.Find("Glyph");
            if (g != null)
            {
                g.gameObject.SetActive(showGlyph);
                if (showGlyph)
                {
                    l.glyph = g.GetComponent<Image>();
                    Art.Apply(l.glyph, Art.Resource(a.k));
                }
            }
            var gr = go.transform.Find("Ground");
            if (gr != null) l.ground = gr.GetComponent<Image>();
            var bd = go.transform.Find("Border");
            if (bd != null) l.border = bd.GetComponent<Image>();
            var ts = go.GetComponentsInChildren<TMP_Text>(true);
            if (ts.Length > 0) l.figure = ts[0];
            if (ts.Length > 1) l.name = ts[1];
            return l;
        }

        /// <summary>Points each line at the list's current amounts and rewrites any figure
        /// that has moved. The dream rebuilds its amount lists whenever an effect lands, so a
        /// line left holding the old one would go on showing the old number. Lines are matched
        /// to amounts in order within their own column (spent or gained). Answers whether any
        /// figure changed; a count mismatch means the caller should rebuild instead.</summary>
        public static bool Resync(List<LedgerLine> lines, bool spent, List<Amount> amounts, string sign)
        {
            int i = 0; bool changed = false;
            foreach (var l in lines)
            {
                if (l.spent != spent) continue;
                if (amounts == null || i >= amounts.Count) return changed;
                var a = amounts[i++];
                if (l.amount == null || l.amount.n != a.n || l.amount.k != a.k)
                {
                    changed = true;
                    if (l.figure != null) l.figure.text = sign + Fmt.Amount(a.n);
                }
                l.amount = a;
                if (l._hover != null) l._hover.key = a.k;
            }
            return changed;
        }

        /// <summary>Whether one column's lines are for exactly these resources, in this order.
        /// When they are, <see cref="Resync"/> is enough. When they are not the column has to
        /// be rebuilt, because a line's name and glyph are written only when it is made.</summary>
        public static bool Matches(List<LedgerLine> lines, bool spent, List<Amount> amounts)
        {
            int i = 0, n = amounts != null ? amounts.Count : 0;
            foreach (var l in lines)
            {
                if (l.spent != spent) continue;
                if (i >= n || l.amount == null || l.amount.k != amounts[i].k) return false;
                i++;
            }
            return i == n;
        }

        /// <summary>How many lines sit in one column.</summary>
        public static int CountOf(List<LedgerLine> lines, bool spent)
        {
            int n = 0;
            foreach (var l in lines) if (l.spent == spent) n++;
            return n;
        }

        /// <summary>Repaints only when the verdict or the palette has changed.</summary>
        public void Paint()
        {
            var s = GameState.I;
            if (s == null) return;
            Refusal state = Refusal.None;
            if (spent && s.Short(amount.k, amount.n)) state = Refusal.Short;
            // Gold means "cannot be added to": the store is already at its ceiling, the same
            // test that holds the work (Dream.HoldOf). A haul that would only partly fit is
            // not gold; the work runs and the store tops off.
            else if (!spent && s.Ceiling(amount.k) > 0
                     && s.Held(amount.k) >= s.Ceiling(amount.k)) state = Refusal.AboveCeiling;
            if (state == _shown && _paintedFor == _theme) return;
            _shown = state;
            _paintedFor = _theme;

            Tok groundTok = state == Refusal.Short ? Tok.RoseL : Tok.GoldL;
            Tok edge = state == Refusal.Short ? Tok.RoseB : Tok.GoldB;
            Tok ink = state == Refusal.Short ? Tok.RoseD : Tok.GoldD;
            bool refusing = state != Refusal.None;

            if (ground != null) ground.color = Theme.Get(groundTok, refusing ? 1f : 0f);
            if (border != null) border.color = Theme.Get(edge, refusing ? 1f : 0f);
            if (figure != null) figure.color = Theme.Get(refusing ? ink : tone);
            if (name != null) name.color = Theme.Get(refusing ? ink : (glyph != null ? Tok.Prose : tone));
            if (glyph != null) glyph.color = refusing ? Theme.Get(ink) : Theme.Get(Tok.Prose, 0.8f);
        }
    }
}
