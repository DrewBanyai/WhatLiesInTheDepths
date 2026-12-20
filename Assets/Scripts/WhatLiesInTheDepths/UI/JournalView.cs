// What Lies In The Depths — center destination. Spec section 4.
// The only destination that is purely read. Append-only; no counts, no search, no jump,
// no source filter. The chapters are the navigation, and beside them the veils already reached.
using System.Collections.Generic;
using System.Linq;
using WhatLiesInTheDepths.Core;
using WhatLiesInTheDepths.Data;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Ursine.UI;
using Ursine;

namespace WhatLiesInTheDepths.UI
{
    public sealed class JournalView : MonoBehaviour
    {
        [Header("Chapter rail")]
        public RectTransform rail;
        public GameObject railItemPrefab;

        [Header("Scroll")]
        public ScrollRect scroll;
        public RectTransform content;
        public JournalEntryView entryPrefab;
        public JournalVeilView veilPrefab;
        public GameObject endMarkPrefab;

        int _chapter = -1;
        bool _veils;
        readonly List<JournalEntryView> _views = new List<JournalEntryView>();
        readonly List<JournalVeilView> _veilViews = new List<JournalVeilView>();
        readonly List<BarItem> _railItems = new List<BarItem>();

        int _written = -1;
        int _reached = -1;
        int _writtenOnVeil = -1;

        void OnEnable()
        {
            // Opening the Journal opens the latest chapter, not the one last read, because
            // the reason to open a journal is nearly always the thing that just happened.
            var s = GameState.I;
            _veils = false;
            if (s != null && s.journal.Count > 0)
                _chapter = s.journal.Max(e => e.ch);

            BuildRail();
            BuildEntries();
            _written = s != null ? s.journal.Count : 0;
            if (s != null) s.Changed += OnChanged;
        }

        void OnDisable()
        {
            if (GameState.I != null) GameState.I.Changed -= OnChanged;
        }

        /// <summary>An entry written while the Journal is open appears in it, and a new
        /// chapter joins the rail. On the veil archive, parting a veil adds a block and
        /// a newly written paragraph appears on the current one. Neither touches seen.</summary>
        void OnChanged()
        {
            var s = GameState.I;
            if (s == null) return;
            if (s.journal.Count != _written)
            {
                _written = s.journal.Count;
                BuildRail();
                BuildEntries();
                return;
            }
            RefreshRail();
            if (!_veils) return;

            if (s.VeilsReached != _reached) { BuildEntries(); return; }
            int top = s.VeilsReached - 1;
            int written = top >= 0 && top < s.veils.Count ? s.veils[top].Written : 0;
            if (written == _writtenOnVeil || _veilViews.Count == 0 || top < 0) return;
            _writtenOnVeil = written;
            _veilViews[0].RefreshNewest(s.veils[top]);
        }

        void Update()
        {
            if (scroll == null) return;
            foreach (var v in _views) v.MarkSeenIfVisible(scroll.viewport);
        }

        /// <summary>Only chapters that have written something exist. The rail grows from one
        /// item to five across the game — five showing on the first night would tell the
        /// player how much dream is left, which is the number this interface never discloses.</summary>
        void BuildRail()
        {
            if (rail == null || railItemPrefab == null) return;
            Rebuild.Clear(rail);
            _railItems.Clear();

            var s = GameState.I;
            if (s == null) return;

            var present = s.journal.Select(e => e.ch).Distinct().OrderBy(c => c).ToList();
            foreach (var ch in present)
            {
                int captured = ch;
                var go = Instantiate(railItemPrefab, rail);
                var item = go.GetComponent<BarItem>();
                if (item != null && item.label != null)
                    item.label.text = Ursine.Text.Loc.Has("journal.chapter." + ch)
                        ? Strings.T("journal.chapter." + ch) : Strings.T("ui.journal.chapter");
                if (item != null && item.numeral != null) item.numeral.text = Fmt.Roman(ch);

                if (item != null)
                {
                    // A chapter is a place in the story, so it is set in the serif and
                    // marked with an underline exactly as a destination is.
                    item.Configure(
                        () => !_veils && _chapter == captured,
                        () => s.journal.Any(e => e.ch == captured && !e.seen),
                        () => { _veils = false; _chapter = captured; BuildEntries(); RefreshRail(); });
                    _railItems.Add(item);
                }
            }

            // A place to reread. Its unseen mark stays off, so a new veil never lights it.
            var veilGo = Instantiate(railItemPrefab, rail);
            var veils = veilGo.GetComponent<BarItem>();
            if (veils != null && veils.label != null)
                veils.label.text = Strings.T("ui.journal.veils");
            if (veils != null && veils.numeral != null) veils.numeral.gameObject.SetActive(false);
            if (veils != null)
            {
                veils.Configure(() => _veils, () => false,
                    () => { _veils = true; BuildEntries(); RefreshRail(); });
                _railItems.Add(veils);
            }
            RefreshRail();
        }

        void RefreshRail()
        {
            foreach (var i in _railItems) i.Refresh();
        }

        void BuildEntries()
        {
            if (content == null) return;
            Rebuild.Clear(content);
            _views.Clear();
            _veilViews.Clear();

            var s = GameState.I;
            if (s == null) return;
            if (_veils) { BuildVeils(s); return; }
            if (entryPrefab == null) return;

            // Within a chapter, newest first.
            var entries = s.journal.Where(e => e.ch == _chapter).OrderByDescending(e => e.d).ToList();
            foreach (var e in entries)
            {
                var v = Instantiate(entryPrefab, content);
                v.Bind(e);
                _views.Add(v);
            }

            // The end mark only appears under the first chapter. Every other chapter simply
            // stops — the bottom of Chapter III is not the beginning of anything.
            bool endMark = endMarkPrefab != null && _chapter == 1;
            if (endMark) Instantiate(endMarkPrefab, content);
            // The spec closes every entry with a rule except the last one of the list; the
            // end mark counts as the list's last item, so above it the rule stays.
            if (!endMark && _views.Count > 0) _views[_views.Count - 1].SetRule(false);

            if (scroll != null) scroll.verticalNormalizedPosition = 1f;
        }

        /// <summary>Reached places, newest first. A place is a run of veils that share a
        /// name, so its plate is drawn once and the veils under it run newest first.
        /// A veil not yet reached is left off, and nothing here states how many remain.</summary>
        void BuildVeils(GameState s)
        {
            _reached = s.VeilsReached;
            int top = _reached - 1;
            _writtenOnVeil = top >= 0 && top < s.veils.Count ? s.veils[top].Written : 0;
            if (top < 0) return;

            var prose = entryPrefab != null ? entryPrefab.paragraphPrefab : null;
            int n = Mathf.Min(_reached, s.veils.Count);
            var place = new List<VeilDef>();
            for (int i = n - 1; i >= 0;)
            {
                place.Clear();
                string name = s.veils[i].n;
                while (i >= 0 && s.veils[i].n == name)
                {
                    place.Add(s.veils[i]);
                    i--;
                }
                var v = veilPrefab != null
                    ? Instantiate(veilPrefab, content)
                    : JournalVeilView.Create(content, prose);
                v.Bind(place);
                _veilViews.Add(v);
            }
            if (_veilViews.Count > 0) _veilViews[_veilViews.Count - 1].SetRule(false);
            foreach (var v in _veilViews)
                LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)v.transform);
            if (content != null) LayoutRebuilder.ForceRebuildLayoutImmediate(content);
            if (scroll != null) scroll.verticalNormalizedPosition = 1f;
        }
    }
}
