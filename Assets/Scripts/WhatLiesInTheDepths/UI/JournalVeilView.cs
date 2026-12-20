// What Lies In The Depths — one place in the Journal's archive.
// A place is a run of veils that share a name. Its plate is drawn once, and the
// veils under it are the messages uncovered there, newest first. Nothing here is unread.
using System.Collections.Generic;
using WhatLiesInTheDepths.Core;
using WhatLiesInTheDepths.Data;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Ursine.Text;
using Ursine.Theming;

namespace WhatLiesInTheDepths.UI
{
    public sealed class JournalVeilView : MonoBehaviour
    {
        public Image plate;
        public TMP_Text veilName;
        public RectTransform paragraphs;
        public GameObject paragraphPrefab;
        public Image rule;

        readonly List<GameObject> _entryRoots = new List<GameObject>();
        readonly List<Entry> _entries = new List<Entry>();

        const float PlateW = 448f, PlateH = 266f;

        /// <summary>One place for the scroll: the plate once, then a column the veils fill.
        /// The scene's Journal may not have been given a veil prefab, and the archive
        /// still has to be readable from the rail that is drawn in code.</summary>
        public static JournalVeilView Create(Transform parent, GameObject paragraphPrefab)
        {
            var root = New("Veil", parent);
            var col = root.gameObject.AddComponent<VerticalLayoutGroup>();
            col.spacing = 16f;
            col.padding = new RectOffset(0, 0, 28, 28);
            col.childAlignment = TextAnchor.UpperLeft;
            col.childControlWidth = true;
            col.childControlHeight = true;
            col.childForceExpandWidth = false;
            col.childForceExpandHeight = false;
            var fit = root.gameObject.AddComponent<ContentSizeFitter>();
            fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var holder = New("Plate", root);
            var hold = holder.gameObject.AddComponent<LayoutElement>();
            hold.preferredWidth = PlateW;
            hold.preferredHeight = PlateH;
            hold.flexibleWidth = 0f;
            hold.flexibleHeight = 0f;
            var plate = Picture(New("Art", holder, 0f, 0f, PlateW, PlateH), null, Tok.Art);

            Picture(New("ScrimTop", holder, 0f, 0f, PlateW, 70f), Scrim(true), Tok.Veil, 0.9f);
            Picture(New("ScrimFoot", holder, 0f, 176f, PlateW, 90f), Scrim(false), Tok.Veil);
            var veilName = Words(New("VeilName", holder, 18f, 222f, PlateW - 36f, 34f), TypeRole.Serif, 26f, Tok.Ink);
            veilName.alignment = TextAlignmentOptions.BottomLeft;

            var body = New("Paragraphs", root);
            var stack = body.gameObject.AddComponent<VerticalLayoutGroup>();
            stack.spacing = 28f;
            stack.childAlignment = TextAnchor.UpperLeft;
            stack.childControlWidth = true;
            stack.childControlHeight = true;
            stack.childForceExpandWidth = true;
            stack.childForceExpandHeight = false;
            var bodySize = body.gameObject.AddComponent<LayoutElement>();
            bodySize.preferredWidth = 660f;
            bodySize.flexibleWidth = 0f;

            var ruleRt = New("Rule", root);
            ruleRt.anchorMin = new Vector2(0f, 0f);
            ruleRt.anchorMax = new Vector2(1f, 0f);
            ruleRt.pivot = new Vector2(0.5f, 0f);
            ruleRt.anchoredPosition = Vector2.zero;
            ruleRt.sizeDelta = new Vector2(0f, 1f);
            ruleRt.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            var rule = Picture(ruleRt, null, Tok.Wait);

            var view = root.gameObject.AddComponent<JournalVeilView>();
            view.plate = plate;
            view.veilName = veilName;
            view.paragraphs = body;
            view.paragraphPrefab = paragraphPrefab;
            view.rule = rule;
            return view;
        }

        /// <summary>The place's plate once, then each veil newest first. The list is the
        /// veils of one name only, already in that order. The painting is the place's,
        /// taken from the veil that opened it.</summary>
        public void Bind(IReadOnlyList<VeilDef> newestFirst)
        {
            if (newestFirst == null || newestFirst.Count == 0) return;
            var opened = newestFirst[newestFirst.Count - 1];
            Art.Apply(plate, Art.VeilPlate(opened.ord));
            if (plate != null && plate.sprite == null) plate.sprite = GaugePlate();
            if (veilName != null) veilName.text = opened.n;
            if (plate != null && plate.transform.parent != null)
            {
                var leftover = plate.transform.parent.Find("Ordinal");
                if (leftover != null) leftover.gameObject.SetActive(false);
            }

            foreach (var go in _entryRoots)
            {
                if (go == null) continue;
                go.SetActive(false);
                Destroy(go);
            }
            _entryRoots.Clear();
            _entries.Clear();
            if (paragraphs == null) return;

            foreach (var v in newestFirst)
            {
                var entry = Entry.Make(paragraphs, paragraphPrefab, v);
                _entryRoots.Add(entry.Root);
                _entries.Add(entry);
            }
            LayoutRebuilder.ForceRebuildLayoutImmediate(paragraphs);
        }

        /// <summary>The veil being dived is the first entry of the first place. A paragraph
        /// it has just uncovered is written there, and the plate above it stays put.</summary>
        public void RefreshNewest(VeilDef v)
        {
            if (_entries.Count == 0 || v == null) return;
            _entries[0].Fill(v, paragraphPrefab);
        }

        /// <summary>The last veil of the list, with nothing under it, drops its rule.</summary>
        public void SetRule(bool on)
        {
            if (rule != null) rule.gameObject.SetActive(on);
        }

        static RectTransform New(string name, Transform parent, float x = 0f, float y = 0f, float w = 0f, float h = 0f)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, -y);
            rt.sizeDelta = new Vector2(w, h);
            return rt;
        }

        static Image Picture(RectTransform rt, Sprite sprite, Tok token, float alpha = 1f)
        {
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.raycastTarget = false;
            img.gameObject.AddComponent<ThemedGraphic>().Bind((int)token, alpha);
            return img;
        }

        static TMP_Text Words(RectTransform rt, TypeRole face, float size, Tok token)
        {
            var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
            Typeset.Set(t, face, size, (int)token);
            t.raycastTarget = false;
            return t;
        }

        static Sprite _down, _up, _gaugePlate;

        static Sprite Scrim(bool down)
        {
            var cached = down ? _down : _up;
            if (cached != null) return cached;
            var tex = new Texture2D(1, 32, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            for (int y = 0; y < 32; y++)
            {
                float a = down ? 1f - y / 31f : y / 31f;
                tex.SetPixel(0, y, new Color(1f, 1f, 1f, a));
            }
            tex.Apply();
            var s = Sprite.Create(tex, new Rect(0f, 0f, 1f, 32f), new Vector2(0.5f, 0.5f), 100f);
            if (down) _down = s; else _up = s;
            return s;
        }

        static Sprite GaugePlate()
        {
            if (_gaugePlate != null) return _gaugePlate;
            var gauge = Object.FindAnyObjectByType<GaugeView>();
            _gaugePlate = gauge != null && gauge.plate != null ? gauge.plate.sprite : null;
            return _gaugePlate;
        }

        sealed class Entry
        {
            public GameObject Root;
            RectTransform _body;
            readonly List<GameObject> _lines = new List<GameObject>();

            public static Entry Make(Transform parent, GameObject paragraphPrefab, VeilDef v)
            {
                var root = New("Entry", parent);
                var col = root.gameObject.AddComponent<VerticalLayoutGroup>();
                col.spacing = 8f;
                col.childAlignment = TextAnchor.UpperLeft;
                col.childControlWidth = true;
                col.childControlHeight = true;
                col.childForceExpandWidth = true;
                col.childForceExpandHeight = false;
                root.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;

                var labelRt = New("Ordinal", root, 0f, 0f, 660f, 14f);
                var labelSize = labelRt.gameObject.AddComponent<LayoutElement>();
                labelSize.preferredHeight = 14f;
                labelSize.flexibleWidth = 1f;
                var label = Words(labelRt, TypeRole.Label700, 9f, Tok.IrisD);
                Typeset.SmallCaps(label, 9f, 0.18f, (int)Tok.IrisD);
                label.alignment = TextAlignmentOptions.MidlineLeft;
                label.text = Strings.T("ui.gauge.ordinal", Strings.Ordinal(v.ord)).ToUpperInvariant();

                var body = New("Lines", root);
                var stack = body.gameObject.AddComponent<VerticalLayoutGroup>();
                stack.spacing = 9f;
                stack.childAlignment = TextAnchor.UpperLeft;
                stack.childControlWidth = true;
                stack.childControlHeight = true;
                stack.childForceExpandWidth = true;
                stack.childForceExpandHeight = false;
                body.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;

                var entry = new Entry { Root = root.gameObject, _body = body };
                entry.Fill(v, paragraphPrefab);
                return entry;
            }

            public void Fill(VeilDef v, GameObject paragraphPrefab)
            {
                foreach (var go in _lines)
                {
                    if (go == null) continue;
                    go.SetActive(false);
                    Object.Destroy(go);
                }
                _lines.Clear();
                if (paragraphPrefab == null || _body == null || v == null || v.entry == null) return;
                int shown = v.Written;
                for (int i = 0; i < shown && i < v.entry.Count; i++)
                {
                    var go = Object.Instantiate(paragraphPrefab, _body);
                    var t = go.GetComponentInChildren<TMP_Text>();
                    if (t != null)
                    {
                        t.text = v.entry[i];
                        t.ForceMeshUpdate();
                    }
                    _lines.Add(go);
                }
                LayoutRebuilder.ForceRebuildLayoutImmediate(_body);
            }
        }
    }
}
