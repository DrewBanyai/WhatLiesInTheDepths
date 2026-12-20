// What Lies In The Depths — center destination. Spec section 9.
// One scroll track: the band, the map, the reading band, then the roster. The band becomes
// the battle rather than opening above it, so nothing below moves, and this menu overlays
// nothing.
using System.Collections.Generic;
using System.Linq;
using WhatLiesInTheDepths.Core;
using WhatLiesInTheDepths.Data;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Ursine.UI;
using Ursine.Combat;
using Ursine.Economy;
using Ursine;

namespace WhatLiesInTheDepths.UI
{
    public sealed class AssaultView : MonoBehaviour
    {
        [Header("Band — at rest, fighting, or telling what happened")]
        public Image bandGround;
        public Image bandBorder;
        public GameObject restRow;
        public TMP_Text yourStrength;
        public TMP_Text fieldsLine;
        public TMP_Text theirStrength;
        public Image verdictGround, verdictBorder;
        public TMP_Text verdictLabel;
        public GameObject fightRow;
        public TMP_Text fightName;
        public ProgressTrack fightBar;
        public TMP_Text fightNumbers;
        public GameObject toldRow;
        public Image toldRing, toldGlyph;
        public TMP_Text toldCaption, toldName, toldTell;

        [Header("Map — 880 x 430")]
        public PathLine roadAhead;
        public PathLine roadWalked;
        public RectTransform home;
        public RectTransform pinLayer;
        public RoadPinView pinPrefab;

        [Header("Reading band — 880 x 152, and it never empties")]
        public Image placeArt;
        public TMP_Text kindCaption, placeName, placeBlurb, benefitCaption, benefitValue;
        /// <summary>Reads the benefit through the rest of its pill, creeping along when it is
        /// longer than that.</summary>
        public Marquee benefitMarquee;
        public TMP_Text fieldCaption, fieldNumber, yours;
        public GameObject chanceRow;
        public Image chanceGround, chanceBorder;
        public TMP_Text chanceLabel;
        public UiButton giveBattle;
        public Image giveBattleGround;
        public TMP_Text giveBattleLabel;
        public GameObject wonRow;
        public Image wonBorder;

        [Header("Roster")]
        public RectTransform roster;
        public GameObject rosterHeadPrefab;
        public UnitCardView unitCardPrefab;
        public ScrollRect scroll;

        // The spec's raw values where it does not use a token.
        static Color GoodEdge => Theme.Mix(Tok.TealL, Tok.Teal, 0.33f);
        static Color TakenEdge => Theme.Mix(Tok.TealL, Tok.Teal, 0.45f);
        static Color FightGround => Theme.Get(Tok.Veil);
        static Color DisabledInk => Theme.Mix(Tok.Ink3, Tok.Ink4, 0.55f);

        readonly List<UnitCardView> _units = new List<UnitCardView>();
        readonly List<RoadPinView> _pins = new List<RoadPinView>();
        readonly System.Random _rng = new System.Random();

        RoadLocation _reading;
        string _roadSig;
        Battle _battle;
        Told _told;
        float _toldUntil;

        /// <summary>A march under way. <c>spent</c> is how much of it is done and <c>at</c> when
        /// that was last counted, so the pace can change mid-march and time away still counts.</summary>
        sealed class Battle { public RoadLocation place; public double mine; public bool win; public float spent, at; }
        sealed class Told { public bool win; public RoadLocation place; public string ben; public double before, after; public int lost; }

        const float BattleSeconds = Layout.BattleMs / 1000f;
        const float ToldSeconds = Layout.BattleResultHoldMs / 1000f;

        void Start()
        {
            // The road is laid out for however many places the dream has (five to a row).
            if (GameState.I != null) Road.Configure(GameState.I.road.Count);
            if (roadAhead != null) roadAhead.SetPath(Road.Path, Road.Space);
            // The old corner mist belonged to a road that ran off to the top right. This road
            // fades by itself, and the mist would only haze the end of the first row.
            var mist = roadAhead != null ? roadAhead.transform.parent.Find("Mist") : null;
            if (mist != null) mist.gameObject.SetActive(false);
            if (roadWalked != null) roadWalked.SetPath(Road.Path, Road.Space);
            if (home != null) home.anchoredPosition = Road.Anchored(0f);
            if (giveBattle != null) giveBattle.Clicked += () => Fight(_reading);

            DrawMap();
            DrawRoster();
            if (GameState.I != null) GameState.I.Changed += Refresh;
            Refresh();
        }

        void OnDestroy()
        {
            if (GameState.I != null) GameState.I.Changed -= Refresh;
        }

        static double Army() => GameState.I == null ? 0 : GameState.I.Dream.Army;

        /// <summary>Places are taken in order; only the next one on the road can be entered.</summary>
        static RoadLocation Next() => GameState.I?.road.FirstOrDefault(l => !l.won);

        static int Pct(double x) => (int)System.Math.Round(x * 100.0);

        // good above 55, bad below 45, even between, none at zero.
        enum Verdict { None, Bad, Even, Good }
        static Verdict Judge(double c) => c <= 0 ? Verdict.None : c > 0.55 ? Verdict.Good : c < 0.45 ? Verdict.Bad : Verdict.Even;

        static void PaintVerdict(Verdict v, Image ground, Image border, TMP_Text label)
        {
            Color g, b; Tok ink;
            switch (v)
            {
                case Verdict.Good: g = Theme.Get(Tok.TealL); b = GoodEdge; ink = Tok.TealD; break;
                case Verdict.Even: g = Theme.Get(Tok.Wait); b = Theme.Get(Tok.Haze); ink = Tok.Ink2; break;
                case Verdict.Bad: g = Theme.Get(Tok.RoseT); b = Theme.Get(Tok.RoseB); ink = Tok.RoseD; break;
                default: g = Theme.Get(Tok.RoseL); b = Theme.Get(Tok.RoseB); ink = Tok.RoseD; break;
            }
            if (ground != null) ground.color = g;
            if (border != null) border.color = b;
            if (label != null)
            {
                label.color = Theme.Get(ink);
                label.fontStyle = v == Verdict.None ? FontStyles.Bold : FontStyles.Normal;
            }
        }

        // ---- the band ----------------------------------------------------------

        void DrawBand()
        {
            bool fighting = _battle != null, telling = !fighting && _told != null;
            if (restRow != null) restRow.SetActive(!fighting && !telling);
            if (fightRow != null) fightRow.SetActive(fighting);
            if (toldRow != null) toldRow.SetActive(telling);

            if (fighting)
            {
                if (bandGround != null) bandGround.color = FightGround;
                if (bandBorder != null) bandBorder.color = Theme.Get(Tok.IrisB);
                if (fightName != null) fightName.text = _battle.place.n;
                if (fightNumbers != null)
                    fightNumbers.text = Strings.T("ui.assault.against", Strong(Fmt.Count(_battle.mine), Tok.Prose), Strong(Fmt.Count(_battle.place.en), Tok.Prose));
                return;
            }
            if (telling)
            {
                bool w = _told.win;
                if (bandGround != null) bandGround.color = Theme.Get(w ? Tok.TealL : Tok.RoseT);
                if (bandBorder != null) bandBorder.color = w ? GoodEdge : Theme.Get(Tok.RoseB);
                if (toldRing != null) toldRing.color = w ? TakenEdge : Theme.Get(Tok.RoseB);
                if (toldGlyph != null) { Art.Apply(toldGlyph, Art.Ui(w ? "check" : "cross")); toldGlyph.color = Theme.Get(w ? Tok.TealD : Tok.RoseD); }
                if (toldCaption != null) { toldCaption.text = Strings.T(w ? "ui.assault.taken" : "ui.assault.drivenBack").ToUpperInvariant(); toldCaption.color = Theme.Get(w ? Tok.TealD : Tok.RoseD); }
                if (toldName != null) toldName.text = _told.place.n;
                if (toldTell != null)
                    toldTell.text = w
                        ? TealBold(_told.ben)
                        : Strings.T("ui.assault.lost", Strong(_told.lost + "%", Tok.RoseD),
                                    Strong(Fmt.Count(_told.before), Tok.RoseD), Strong(Fmt.Count(_told.after), Tok.RoseD));
                return;
            }

            if (bandGround != null) bandGround.color = Theme.Get(Tok.Block);
            if (bandBorder != null) bandBorder.color = Theme.Get(Tok.Haze2);
            double a = Army();
            var next = Next();
            if (yourStrength != null) yourStrength.text = Fmt.Count(a);
            bool any = next != null;
            if (fieldsLine != null) { fieldsLine.gameObject.SetActive(any); if (any) fieldsLine.text = Strings.T("ui.assault.fields", next.n); }
            if (theirStrength != null) { theirStrength.gameObject.SetActive(any); if (any) theirStrength.text = Fmt.Count(next.en); }
            if (verdictLabel != null)
            {
                verdictLabel.transform.parent.gameObject.SetActive(any);
                if (any)
                {
                    double c = Odds.Chance(a, next.en);
                    var v = Judge(c);
                    verdictLabel.text = v == Verdict.None ? Strings.T("ui.assault.noChance") : Strings.T("ui.assault.toTake", "<b>" + Pct(c) + "%</b> ");
                    PaintVerdict(v, verdictGround, verdictBorder, verdictLabel);
                }
            }
        }

        static string Strong(string s, Tok t) => "<b><color=#" + ColorUtility.ToHtmlStringRGB(Theme.Get(t)) + ">" + s + "</color></b>";
        static string TealBold(string s)
        {
            string teal = "#" + ColorUtility.ToHtmlStringRGB(Theme.Get(Tok.TealD));
            return (s ?? "").Replace("<b>", "<b><color=" + teal + ">").Replace("</b>", "</color></b>");
        }

        // ---- the map -----------------------------------------------------------

        /// <summary>How many places past the next one the road ahead is drawn before it is gone.</summary>
        const int AheadPlaces = 3;

        void DrawMap()
        {
            var s = GameState.I;
            if (s == null) return;
            _roadSig = RoadSignature();
            foreach (var p in _pins) if (p != null) Destroy(p.gameObject);
            _pins.Clear();

            // Taken places, plus the one being faced. The rest is road and weather.
            int shown = 0;
            for (int i = 0; i < s.road.Count; i++) if (s.road[i].won) shown = i + 1;
            shown = Mathf.Min(s.road.Count, shown + 1);

            // Walked as far as the place being faced. Ahead, the road is drawn a few places
            // further and fades out along its length, so the map never says how far it goes.
            var next = Next();
            int nextIndex = next != null ? s.road.IndexOf(next) : -1;
            float cut = nextIndex >= 0 ? Road.Fraction(nextIndex) : 1f;
            if (roadWalked != null) roadWalked.SetRange(0f, cut);
            if (roadAhead != null)
            {
                if (nextIndex < 0) roadAhead.SetRange(0f, 0f);
                else
                {
                    int reach = Mathf.Min(s.road.Count - 1, nextIndex + AheadPlaces);
                    float end = Road.Fraction(reach);
                    roadAhead.fade = false;
                    roadAhead.fadeTail = Mathf.Max(1f, (end - cut) * Road.Path.Length * 0.85f);
                    roadAhead.SetRange(cut, end);
                }
            }

            if (pinLayer != null && pinPrefab != null)
                for (int i = 0; i < shown; i++)
                {
                    var pin = Instantiate(pinPrefab, pinLayer);
                    pin.name = "Pin " + s.road[i].k;
                    pin.Bind(s.road[i], i);
                    // Resting on any place reads it; leaving it goes back to the place you face,
                    // so a place looked at in passing never keeps the reading band (and Give
                    // battle) away from the one that can be fought.
                    pin.Rested += (p, on) =>
                    {
                        if (on) Read(p.Place);
                        else if (_reading == p.Place) Read(null);
                    };
                    _pins.Add(pin);
                }
            MarkPins();
        }

        void MarkPins()
        {
            foreach (var p in _pins)
            {
                p.SetOn(p.Place == _reading);
                p.SetFighting(_battle != null && p.Place == _battle.place);
            }
        }

        void Read(RoadLocation place)
        {
            _reading = place;
            DrawSlot();
            MarkPins();
        }

        // ---- the reading band --------------------------------------------------

        void DrawSlot()
        {
            var s = GameState.I;
            if (s == null || s.road.Count == 0) return;
            var place = _reading ?? Next() ?? s.road[s.road.Count - 1];
            _reading = place;
            double a = Army(), c = Odds.Chance(a, place.en);
            bool isNext = place == Next(), won = place.won;

            Art.Apply(placeArt, Art.PlaceArt(place.k));
            if (kindCaption != null) { kindCaption.text = Strings.T(won ? "ui.assault.taken" : "ui.assault.next").ToUpperInvariant(); kindCaption.color = Theme.Get(won ? Tok.TealD : Tok.IrisD); }
            if (placeName != null) placeName.text = place.n;
            if (placeBlurb != null) placeBlurb.text = place.bl;
            if (benefitCaption != null)
            {
                string cap = Strings.T(won ? "ui.assault.gave" : "ui.assault.whenWon").ToUpperInvariant();
                if (benefitCaption.text != cap)
                {
                    benefitCaption.text = cap;
                    // The caption keeps all of its width; the benefit gives way.
                    var le = benefitCaption.GetComponent<LayoutElement>();
                    if (le != null) le.minWidth = le.preferredWidth = Mathf.Ceil(benefitCaption.GetPreferredValues(cap).x);
                }
            }
            if (benefitMarquee != null) benefitMarquee.Show(TealBold(place.ben));
            else if (benefitValue != null) benefitValue.text = TealBold(place.ben);

            if (fieldCaption != null) fieldCaption.text = Strings.T(won ? "ui.assault.fielded" : "ui.assault.field").ToUpperInvariant();
            if (fieldNumber != null) fieldNumber.text = Fmt.Count(place.en);
            string mine = "<b><color=#" + ColorUtility.ToHtmlStringRGB(Theme.Get(Tok.Ink)) + ">";
            if (yours != null)
                yours.text = won
                    ? Strings.T("ui.assault.takenWith", mine + Fmt.Count(place.tookWith > 0 ? place.tookWith : place.en) + "</color></b>")
                    : Strings.T("ui.assault.youBring", mine + Fmt.Count(a) + "</color></b>");

            if (chanceRow != null) chanceRow.SetActive(!won);
            // A place can be next on the road and still be shut: the way to it opens only when
            // what it requires holds (usually a depth). The line says so, instead of the odds,
            // so a greyed Give battle never looks like a fault.
            string shut = isNext && !won ? ShutReason(s, place) : null;
            if (!won && chanceLabel != null)
            {
                var v = shut != null ? Verdict.None : Judge(c);
                chanceLabel.text = shut
                    ?? (v == Verdict.None ? Strings.T("ui.assault.noChanceHere") : Strings.T("ui.assault.toTake", "<b>" + Pct(c) + "%</b>"));
                PaintVerdict(v, chanceGround, chanceBorder, chanceLabel);
            }

            if (wonRow != null) wonRow.SetActive(won);
            if (wonBorder != null) wonBorder.color = GoodEdge;
            if (giveBattle != null)
            {
                giveBattle.gameObject.SetActive(!won);
                bool live = isNext && c > 0 && _battle == null && s.Open(place);
                giveBattle.SetInteractable(live);
                if (giveBattleGround != null) giveBattleGround.color = Theme.Get(live ? Tok.Iris : Tok.Track);
                if (giveBattleLabel != null)
                {
                    giveBattleLabel.text = Strings.T(_battle != null && _battle.place == place ? "ui.assault.underWay" : "ui.assault.giveBattle");
                    giveBattleLabel.color = live ? Theme.Get(Tok.OnIris) : DisabledInk;
                }
            }
        }

        /// <summary>Why the next place cannot be entered yet, or null when it can. Names the first
        /// thing it is waiting on: a depth reads as the veil it opens at (or the bottom, for the
        /// last one), and the final stretch names the choice it is waiting for.</summary>
        static string ShutReason(GameState s, RoadLocation place)
        {
            if (place?.requires == null || s.Open(place)) return null;
            foreach (var r in place.requires)
            {
                if (s.Dream.Holds(r)) continue;
                const string parted = "parted>=";
                if (r.StartsWith(parted, System.StringComparison.Ordinal)
                    && int.TryParse(r.Substring(parted.Length), out int n))
                {
                    // Parting every veil leaves you at the bottom, which is not a veil of its
                    // own: the last places on the road open there, not at "veil 101".
                    if (n >= s.veils.Count) return Strings.T("ui.assault.opensAtBottom");
                    return Strings.T("ui.assault.opensAtVeil", "<b>" + Fmt.Count(n + 1) + "</b>");
                }
                if (r == "chose")
                {
                    // The last stretch waits on the choice: name both sides of it.
                    var sides = s.revelations.FindAll(x => x.Choice && !x.realized);
                    if (sides.Count >= 2)
                        return Strings.T("ui.assault.opensWithChoice", "<b>" + sides[0].n + "</b>", "<b>" + sides[1].n + "</b>");
                }
                if (r.StartsWith("rev:", System.StringComparison.Ordinal))
                {
                    var rev = s.revelations.Find(x => x.k == r.Substring(4));
                    if (rev != null) return Strings.T("ui.assault.opensWithRealization", "<b>" + rev.n + "</b>");
                }
                return Strings.T("ui.assault.notOpenYet");
            }
            return null;
        }

        // ---- battle ------------------------------------------------------------

        /// <summary>A march is on the road. The roll was already taken; these seconds are only the walking.</summary>
        public bool Marching => _battle != null;

        /// <summary>Gives battle at the next place, the same press as the button.
        /// The march is this view's own clock, so a sleeping destination is opened
        /// first; otherwise the roll would be taken and never resolve.
        /// False when a march is already out, the place is shut, or there is no chance.</summary>
        public bool TryGiveBattle()
        {
            if (_battle != null) return false;
            var place = Next();
            if (place == null || GameState.I == null || !GameState.I.Open(place)) return false;
            if (Odds.Chance(Army(), place.en) <= 0) return false;
            if (!isActiveAndEnabled)
            {
                if (Router.I == null) return false;
                Router.I.Open(Destination.Assault);
            }
            if (!isActiveAndEnabled) return false;
            Fight(place);
            return _battle != null;
        }

        void Fight(RoadLocation place)
        {
            if (_battle != null || place == null || place.won || place != Next()) return;
            if (GameState.I == null || !GameState.I.Open(place)) return;
            double a = Army(), c = Odds.Chance(a, place.en);
            if (c <= 0) return;
            // The roll is taken here, at the press. The ten seconds are the march, not the dice.
            _battle = new Battle { place = place, mine = a, win = _rng.NextDouble() < c, at = Time.unscaledTime };
            _told = null;
            Refresh();
        }

        void Update()
        {
            if (_battle != null)
            {
                // The march keeps the dream's work pace, so the debugger's speed hurries it too.
                float now = Time.unscaledTime;
                float pace = GameState.I != null ? GameState.I.Dream.WorkScale : 1f;
                _battle.spent += (now - _battle.at) * pace;
                _battle.at = now;
                float u = Mathf.Clamp01(_battle.spent / BattleSeconds);
                if (fightBar != null)
                {
                    fightBar.width = ((RectTransform)fightBar.transform).rect.width;
                    fightBar.Set(u);
                }
                if (u >= 1f) Resolve();
            }
            else if (_told != null && Time.unscaledTime >= _toldUntil)
            {
                _told = null;
                DrawBand();
            }
        }

        void Resolve()
        {
            var b = _battle;
            _battle = null;
            var s = GameState.I;
            if (b.win)
            {
                // Everything winning does — the discount, the unit it hands over, its grants —
                // is the dream's to do, so the debugger's "Take it" does exactly the same.
                s.TakePlace(b.place, b.mine);
                _told = new Told { win = true, place = b.place, ben = b.place.ben };
                _reading = Next() ?? b.place;
            }
            else
            {
                // A loss costs a tenth of the army; the dream takes it.
                var loss = s.Dream.LoseBattle(b.place, _rng);
                _told = new Told { win = false, place = b.place, before = loss.before, after = loss.after, lost = loss.pct };
                _reading = b.place;
            }
            _toldUntil = Time.unscaledTime + ToldSeconds;
            DrawMap();
            DrawRoster();
            s.Dirty();
        }

        // ---- the roster --------------------------------------------------------

        void DrawRoster()
        {
            var s = GameState.I;
            if (s == null || roster == null || unitCardPrefab == null) return;
            _roster = RosterSignature();
            foreach (Transform c in roster) Destroy(c.gameObject);
            _units.Clear();

            var width = PrefabRect.Size(unitCardPrefab).x;
            foreach (var section in s.units.Where(s.Shown).Select(u => u.sec ?? Strings.T("ui.assault.levied")).Distinct())
            {
                if (rosterHeadPrefab != null)
                {
                    var head = Instantiate(rosterHeadPrefab, roster);
                    var t = head.GetComponentInChildren<TMP_Text>();
                    if (t != null) t.text = section.ToUpperInvariant();
                }
                // Two columns, 16 gutter, each row as tall as the taller card.
                var grid = (RectTransform)new GameObject(section + " grid", typeof(RectTransform)).transform;
                grid.SetParent(roster, false);
                var rows = grid.gameObject.AddComponent<VerticalLayoutGroup>();
                rows.spacing = 16f;
                rows.childControlWidth = rows.childControlHeight = true;
                rows.childForceExpandWidth = rows.childForceExpandHeight = false;
                RectTransform row = null;
                int inRow = 0;
                foreach (var u in s.units.Where(x => s.Shown(x) && (x.sec ?? Strings.T("ui.assault.levied")) == section))
                {
                    if (row == null || inRow == 2)
                    {
                        row = (RectTransform)new GameObject("Row", typeof(RectTransform)).transform;
                        row.SetParent(grid, false);
                        var h = row.gameObject.AddComponent<HorizontalLayoutGroup>();
                        h.spacing = 16f;
                        h.childControlWidth = h.childControlHeight = true;
                        h.childForceExpandWidth = false;
                        h.childForceExpandHeight = true;
                        inRow = 0;
                    }
                    var card = Instantiate(unitCardPrefab, row);
                    var le = card.GetComponent<LayoutElement>();
                    if (le == null) le = card.gameObject.AddComponent<LayoutElement>();
                    le.preferredWidth = width;
                    card.Bind(u);
                    _units.Add(card);
                    inRow++;
                }
            }
        }

        /// <summary>The roster is built once and rebuilt only when what it holds changes: a unit
        /// appearing, or an upgrade renaming or redrawing one.</summary>
        string _roster;

        /// <summary>Which places are taken, so a change made from outside the view is seen.</summary>
        static string RoadSignature()
        {
            var s = GameState.I;
            if (s == null) return "";
            var sb = new System.Text.StringBuilder(s.road.Count);
            foreach (var l in s.road) sb.Append(l.won ? '1' : '0');
            return sb.ToString();
        }

        static string RosterSignature()
        {
            var s = GameState.I;
            if (s == null) return string.Empty;
            var b = new System.Text.StringBuilder();
            foreach (var u in s.units) if (s.Shown(u)) b.Append(u.k).Append(',');
            b.Append('|').Append(s.Version);
            return b.ToString();
        }

        void Refresh()
        {
            // The road changed without a battle here (the Dream Debugger took or gave back a
            // place): the pins, the road walked and the place being read all follow it.
            if (_battle == null && RoadSignature() != _roadSig)
            {
                _reading = Next();
                _told = null;
                DrawMap();
            }
            if (RosterSignature() != _roster) DrawRoster();
            DrawBand();
            DrawSlot();
            MarkPins();
            foreach (var u in _units) u.Refresh();
        }
    }
}
