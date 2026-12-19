// What Lies In The Depths — one Construct card. Spec section 7.
using System.Collections.Generic;
using System.Linq;
using WhatLiesInTheDepths.Core;
using WhatLiesInTheDepths.Data;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Ursine.UI;
using Ursine.Economy;
using Ursine;

namespace WhatLiesInTheDepths.UI
{
    public sealed class ConstructCardView : MonoBehaviour
    {
        public UiButton hoverTarget;
        public Image cardGround;
        public Image cardBorder;
        public Image ring;
        public CanvasGroup cardGroup;
        public Image plate;
        public TMP_Text ownedCount;
        public TMP_Text constructName;
        public TMP_Text kind;
        public TMP_Text blurb;
        public RectTransform effects;
        public GameObject effectRowPrefab;
        public RectTransform costs;
        public CostPill costPillPrefab;
        public UiButton build;
        public Image buildGround;
        public TMP_Text buildLabel;
        public TMP_Text reasonLine;
        [Tooltip("The gold band that takes the foot's place once the most that can ever stand is built.")]
        public GameObject limit;
        public TMP_Text limitCaption;
        public TMP_Text limitLine;
        public AttentionDot dot;

        ConstructDef _c;
        bool _hovered;
        List<GameObject> _foot;

        /// <summary>The card's foot: the rule above it, the costs and the Build button. The card
        /// is laid out absolutely, so they are separate children rather than one row.</summary>
        List<GameObject> FootParts()
        {
            var parts = new List<GameObject>();
            if (costs != null) parts.Add(costs.gameObject);
            var rule = transform.Find("Rule");
            if (rule != null) parts.Add(rule.gameObject);
            if (build != null)
            {
                // The button's own root: its nearest ancestor that is a direct child of the card.
                var b = build.transform;
                while (b.parent != null && b.parent != transform) b = b.parent;
                parts.Add(b.gameObject);
            }
            return parts;
        }

        // The court card on the Mind Palace map is one card rebound on every hover. Its
        // handlers must be attached once, or a Build click after three hovers builds three.
        bool _wired;

        public void Bind(ConstructDef c)
        {
            _c = c;
            _hovered = false;
            // Its section's sky, with its own glyph composited on it.
            Art.Apply(plate, Art.ConstructPlate(c.ArtKey));
            if (constructName != null) constructName.text = c.n;
            if (kind != null)
                kind.text = (!string.IsNullOrEmpty(c.kindLabel) ? c.kindLabel
                            : Strings.T("construct.kind." + c.kind.ToString().ToLowerInvariant())).ToUpperInvariant();
            if (blurb != null) blurb.text = c.b;
            if (dot != null) dot.Set(!c.seen);

            if (effects != null && effectRowPrefab != null)
            {
                Rebuild.Clear(effects);
                // The Silent Altar has no effect, so it has no effects panel at all.
                bool anyFx = c.fx != null && c.fx.Count > 0;
                var panel = effects.parent != null && effects.parent != transform ? effects.parent.gameObject : effects.gameObject;
                if (panel.activeSelf != anyFx) panel.SetActive(anyFx);
                if (anyFx) foreach (var f in c.fx)
                {
                    var go = Instantiate(effectRowPrefab, effects);
                    var tx = go.GetComponentInChildren<TMP_Text>();
                    if (tx != null) tx.text = Housed(c, f);
                }
            }
            Fit(ExtraFor(c));

            if (!_wired)
            {
                _wired = true;
                if (hoverTarget != null)
                    hoverTarget.Hovered += h =>
                    {
                        _hovered = h;
                        if (h) _c.seen = true;
                        dot?.Set(!_c.seen);
                        Paint(h);
                    };

                // The card is not a click target; the Build button is. One click, no confirm,
                // no quantity selector, no buy-ten. The price curve is the brake.
                if (build != null)
                    build.Clicked += () =>
                    {
                        if (GameState.I != null) GameState.I.Build(_c);
                    };
            }

            Refresh();
        }

        // ---- height ---------------------------------------------------------------

        static readonly System.Text.RegularExpressions.Regex HousesFigure =
            new System.Text.RegularExpressions.Regex(@"^(Houses <b>)\d+(</b>)");

        /// <summary>The housing line is authored with the construct's own figure ("Houses 3
        /// Oneiri"), but Revelations, Visions and places add to it. Show what one more of it
        /// will actually house, which is what Build gives: nothing, once none come any more.</summary>
        static string Housed(ConstructDef c, string line)
        {
            if (c == null || string.IsNullOrEmpty(line) || c.housing <= 0 || GameState.I == null) return line;
            if (GameState.I.Exodus)
                return HousesFigure.IsMatch(line) ? Strings.T("ui.constructs.housesNone") : line;
            int n = GameState.I.HousingOf(c);
            return HousesFigure.Replace(line, "${1}" + n + "${2}");
        }

        /// <summary>The effects panel is drawn for two lines. Each line past that adds a row's
        /// height (17, plus the stack's 4 gap) to the panel and pushes the foot of the card down
        /// by the same, so a long list of effects never runs into the price and Build.</summary>
        const float RowStep = 21f;
        const int RowsDrawn = 2;

        public static float ExtraFor(ConstructDef c) => Mathf.Max(0, (c?.fx?.Count ?? 0) - RowsDrawn) * RowStep;

        static readonly string[] Foot = { "Rule", "Costs", "Build", "ReasonLine" };
        float _extra;
        bool _measured;
        float _rootHeight, _panelHeight, _rowsHeight;
        readonly List<RectTransform> _footRects = new List<RectTransform>();
        readonly List<float> _footY = new List<float>();

        /// <summary>Makes the card <paramref name="extra"/> taller than the prefab, the whole of
        /// it given to the effects panel. The list calls this with the tallest card's extra so
        /// every card in a grid keeps its foot on the same line.</summary>
        public void Fit(float extra)
        {
            var root = (RectTransform)transform;
            var rows = effects;
            var panel = rows != null ? rows.parent as RectTransform : null;
            if (!_measured)
            {
                _measured = true;
                _rootHeight = root.sizeDelta.y;
                if (panel != null) _panelHeight = panel.sizeDelta.y;
                if (rows != null) _rowsHeight = rows.sizeDelta.y;
                foreach (var name in Foot)
                {
                    var t = transform.Find(name) as RectTransform;
                    if (t == null) continue;
                    _footRects.Add(t);
                    _footY.Add(t.anchoredPosition.y);
                }
            }
            _extra = extra;
            root.sizeDelta = new Vector2(root.sizeDelta.x, _rootHeight + extra);
            if (panel != null && panel != root) panel.sizeDelta = new Vector2(panel.sizeDelta.x, _panelHeight + extra);
            if (rows != null) rows.sizeDelta = new Vector2(rows.sizeDelta.x, _rowsHeight + extra);
            for (int i = 0; i < _footRects.Count; i++)
                _footRects[i].anchoredPosition = new Vector2(_footRects[i].anchoredPosition.x, _footY[i] - extra);
        }

        /// <summary>The card's height as the prefab draws it, before any effects grow it.</summary>
        public float BaseHeight => _measured ? _rootHeight : ((RectTransform)transform).sizeDelta.y - _extra;

        public void Refresh()
        {
            if (_c == null || GameState.I == null) return;
            // Read from the construct every time, so a visit that marked it seen clears it here too.
            if (dot != null) dot.Set(!_c.seen);

            // A Revelation, Vision or place can change how many one more houses while the
            // card is on screen; the rest of its lines never change without a rebind.
            if (_c.housing > 0 && effects != null && _c.fx != null)
            {
                // Only the live rows: a row cleared this frame is switched off but not yet gone.
                int i = 0;
                foreach (Transform row in effects)
                {
                    if (!row.gameObject.activeSelf) continue;
                    if (i >= _c.fx.Count) break;
                    var tx = row.GetComponentInChildren<TMP_Text>();
                    if (tx != null) tx.text = Housed(_c, _c.fx[i]);
                    i++;
                }
            }

            // Something built once and done — The Silent Altar — has nothing left to buy: no
            // count, no price and no Build, so it never looks like something to buy more of.
            // So has one built to the most that will ever stand (ConstructDef.most): its next
            // price is above a ceiling for good. It keeps its count, and the foot becomes a gold
            // band saying it is at its limit, at full opacity — it is done, not refused.
            bool atLimit = _c.AtLimit;
            bool finished = (_c.once && _c.owned > 0) || atLimit;
            var state = finished ? Refusal.None : GameState.I.Judge(_c.cost);
            _c.state = state;
            if (_foot == null) _foot = FootParts();
            foreach (var part in _foot)
                if (part != null && part.activeSelf == finished) part.SetActive(!finished);
            if (limit != null && limit.activeSelf != atLimit) limit.SetActive(atLimit);
            if (atLimit)
            {
                if (limitCaption != null)
                {
                    limitCaption.text = Strings.T("ui.constructs.limitCap").ToUpperInvariant();
                    limitCaption.color = Theme.Get(Tok.GoldD);
                }
                if (limitLine != null)
                {
                    limitLine.text = Strings.T("ui.constructs.limitLine", Fmt.Count(_c.most));
                    limitLine.color = Theme.Get(Tok.Ink2);
                }
            }

            if (ownedCount != null)
            {
                // The card appears reading x2, never x0 — the stock carries across an upgrade.
                ownedCount.text = "×" + Fmt.Count(_c.owned);
                ownedCount.color = Theme.Get(atLimit ? Tok.GoldD : Tok.IrisD);
                // The pill behind the figure goes with it: a one-of-a-kind build (The Nightlight,
                // the Altar) and a card with none built yet show no count and no empty pill.
                bool counted = _c.owned > 0 && !_c.once;
                var pill = ownedCount.transform.parent;
                if (pill != null && pill.name == "OwnedPill") pill.gameObject.SetActive(counted);
                ownedCount.gameObject.SetActive(counted);
            }

            if (costs != null && costPillPrefab != null && !finished) SyncPills();

            // Short of a resource: only the failing pill goes rose; the card keeps full
            // opacity and its plate, because this resolves itself while the player watches.
            // Above a ceiling: the whole card drops to 50%, plate included.
            if (cardGroup != null) cardGroup.alpha = state == Refusal.AboveCeiling ? 0.5f : 1f;

            if (build != null) build.SetInteractable(state == Refusal.None);
            if (buildGround != null)
                buildGround.color = state == Refusal.None ? Theme.Get(Tok.Iris) : Theme.Get(Tok.Track);
            if (buildLabel != null)
            {
                buildLabel.text = Strings.T("ui.constructs.build");
                buildLabel.color = state == Refusal.None ? Theme.Get(Tok.OnIris) : Theme.Get(Tok.Ink4);
            }

            if (reasonLine != null)
            {
                // When several costs fail the sentence names only the largest shortfall.
                string reason = state == Refusal.None ? null : GameState.I.ReasonLine(_c.cost);
                if (finished) reason = null;
                reasonLine.gameObject.SetActive(!string.IsNullOrEmpty(reason));
                reasonLine.text = reason ?? string.Empty;
            }

            // A refresh can arrive while the pointer is on the card — every second, or the
            // moment a Build spends — so the hover state is kept rather than painted away.
            Paint(_hovered);
        }

        // ---- the price row ----------------------------------------------------------

        /// <summary>What a pill last showed, so a refresh can tell a price that moved from one
        /// that did not.</summary>
        struct Price
        {
            public string k;
            public double n;
            public string name;
        }

        readonly List<CostPill> _pills = new List<CostPill>();
        readonly List<Price> _priced = new List<Price>();
        bool _costsWidened;
        // The row's fit is measured, so it holds only for what was measured: these figures, at
        // this type size.
        bool _fitted;
        float _fittedAt = -1f;

        /// <summary>Brings the price row up to the construct's cost. A refresh arrives on every
        /// change the dream announces, so the pills are made once and rewritten where they
        /// stand; only a cost that names different resources makes new ones.</summary>
        void SyncPills()
        {
            var s = GameState.I;
            var cost = _c.cost;
            if (!Priced(cost)) BuildPills(cost);

            bool moved = false;
            for (int i = 0; i < _pills.Count; i++)
            {
                var a = cost[i];
                var res = s.Find(a.k);
                string name = res != null ? res.n : a.k;
                Refusal ps = s.AboveCeiling(a.k, a.n) ? Refusal.AboveCeiling
                           : s.Short(a.k, a.n) ? Refusal.Short : Refusal.None;
                _pills[i].Set(name, a.n, ps);

                var was = _priced[i];
                if (was.n == a.n && was.name == name) continue;
                _priced[i] = new Price { k = a.k, n = a.n, name = name };
                moved = true;
            }

            // Nothing can be measured on a card that is not showing (the list behind the map), so
            // its row is left as it is and fitted on the first refresh after it shows.
            if (!costs.gameObject.activeInHierarchy) { _fitted = false; return; }
            if (moved || !_fitted || !Mathf.Approximately(_fittedAt, Ursine.Text.TextScale.Amount)) FitCosts();
        }

        /// <summary>Whether the pills standing in the row are for exactly these resources, in
        /// this order.</summary>
        bool Priced(List<Amount> cost)
        {
            int n = cost != null ? cost.Count : 0;
            if (_pills.Count != n) return false;
            for (int i = 0; i < n; i++)
                if (_pills[i] == null || _priced[i].k != cost[i].k) return false;
            return true;
        }

        void BuildPills(List<Amount> cost)
        {
            Rebuild.Clear(costs);
            _pills.Clear();
            _priced.Clear();
            _fitted = false;
            if (cost == null) return;
            foreach (var a in cost)
            {
                var pill = Instantiate(costPillPrefab, costs);
                Art.Apply(pill.glyph, Art.Resource(a.k));
                ResourceHover.On(pill.gameObject, a.k);   // lights its row in the ledger
                _pills.Add(pill);
                _priced.Add(new Price { k = a.k });
            }
        }

        /// <summary>The prices get every pixel left of Build (8 short of it), not the 280 the
        /// card was first drawn with. When three prices with names like Moonsilver still will
        /// not fit, every pill drops its name and keeps its glyph and amount — all or none, as on
        /// a unit card — so a squeezed row never runs its words into each other. The card itself
        /// cannot widen: two of them fill the center column exactly.</summary>
        void FitCosts()
        {
            if (costs == null || _pills.Count == 0) return;
            if (!_costsWidened && build != null)
            {
                _costsWidened = true;
                var b = build.transform as RectTransform;
                while (b != null && b.parent != transform) b = b.parent as RectTransform;
                if (b != null)
                {
                    float room = b.anchoredPosition.x - costs.anchoredPosition.x - 8f;
                    if (room > costs.sizeDelta.x) costs.sizeDelta = new Vector2(room, costs.sizeDelta.y);
                }
            }

            var row = costs.GetComponent<HorizontalOrVerticalLayoutGroup>();
            float gap = row != null ? row.spacing : 8f;
            float need = gap * (_pills.Count - 1);
            foreach (var p in _pills)
            {
                p.ShowLabel(true);
                LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)p.transform);
                need += p.WidthWithLabel();
            }
            bool names = need <= costs.sizeDelta.x + 0.5f;
            if (!names) foreach (var p in _pills) p.ShowLabel(false);

            _fitted = true;
            _fittedAt = Ursine.Text.TextScale.Amount;
        }

        void Paint(bool hovered)
        {
            // Hover rings and lightens the card, and there is no lift — the card is not
            // pressable, so it must not look it. Suppressed on both refusal states.
            bool allow = hovered && _c != null && _c.state == Refusal.None && !(_c.once && _c.owned > 0) && !_c.AtLimit;
            if (cardBorder != null) cardBorder.color = Theme.Get(allow ? Tok.IrisB : Tok.Haze);
            if (cardGround != null) cardGround.color = allow ? Theme.Get(Tok.Lit) : Theme.Get(Tok.Veil);
            if (ring != null) ring.color = Theme.Get(Tok.Iris, allow ? 0.10f : 0f);
        }
    }
}
