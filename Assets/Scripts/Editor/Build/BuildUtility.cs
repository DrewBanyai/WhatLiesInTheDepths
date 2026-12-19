// What Lies In The Depths — Options, the two questions, and the ending.
using WhatLiesInTheDepths.Core;
using WhatLiesInTheDepths.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static WhatLiesInTheDepths.EditorTools.UiFactory;
using Palette = Ursine.Theming.Palette;
using ThemedGraphic = Ursine.Theming.ThemedGraphic;
using Ursine.Text;
using Ursine.UI;
using Ursine;

namespace WhatLiesInTheDepths.EditorTools
{
    public static class BuildUtility
    {
        const float W = Layout.CenterColumnW;
        const float TrackH = Layout.PanelTrackH;
        const float PageW = 560f;                 // a settings page that fills the width
        /// <summary>What the Options page is inset from the top of its track in the tall stage.
        /// The short one takes most of it back: the page is a fixed column of rows roughly 730
        /// tall, so it fits either track, but only if it is not also holding 60 of air.</summary>
        const float PageInset = 60f;
        const float PageX = (W - PageW) * 0.5f;   // reads as an argument, not a set of preferences

        public static void All()
        {
            AchievementMark();
            AchievementGroupHead();
            Achievements();
            Options();
            Question(QuestionView.Kind.Exit, "UI_ExitQuestion");
            Question(QuestionView.Kind.HardReset, "UI_HardResetQuestion");
            Question(QuestionView.Kind.DreamAgain, "UI_DreamAgainQuestion");
            Ending();
        }

        static float GroupHead(RectTransform page, string title, float y)
        {
            Caps("Head_" + title, page, 0, y, 300f, 10f, title, 9f, Tok.Ink3);
            Rule("Rule_" + title, page, 0, y + 16f, PageW, Tok.Haze2);
            return y + 30f;
        }

        /// <summary>A labelled bar that is set rather than filled, with its value in figures
        /// beside it. Sound uses three; the stage's own size uses a fourth.</summary>
        static (VolumeBar bar, TMP_Text percent) Bar(RectTransform page, string label, float y, float value)
        {
            Txt("Label_" + label, page, 0, y, 200f, 22f, label, TypeRole.Label500, 12.5f, Tok.Ink2,
                TextAlignmentOptions.MidlineLeft);

            var root = Node("Volume_" + label, page, 240f, y + 8f, 280f, 16f);
            var track = Node("Track", root, 0, 5f, 240f, 6f);
            Img(track, SpriteFactory.Round(999), Tok.Track, 1f, true);
            var fill = Node("Fill", track, 0, 0, 240f * value, 6f);
            Img(fill, SpriteFactory.Round(999), Tok.Iris);
            var knob = Node("Knob", root, 240f * value - 8f, 0, 16f, 16f);
            Img(knob, SpriteFactory.Load("Disc"), Tok.Veil);
            Img(Stretch(Node("Ring", knob)), SpriteFactory.Load("Ring_Halo"), Tok.Iris);

            var v = root.gameObject.AddComponent<VolumeBar>();
            v.track = track;
            v.fill = fill;
            v.knob = knob;
            v.width = 240f;
            v.level = value;        // what the fill and the knob above were drawn at

            var pct = Figures("Value", page, 500f, y, 60f, 22f, Fmt.Percent(value * 100), TypeRole.Mono400, 12f,
                              Tok.Ink3, TextAlignmentOptions.MidlineRight);
            return (v, pct);
        }

        /// <summary>Three words on a pill, one of them lit. 240 wide on the page's right edge,
        /// 26 tall, each segment 78 — the shape Contrast established and Layout now shares.</summary>
        static SegmentedToggle Segmented(string name, RectTransform page, float y, string[] steps,
                                         float width = 240f)
        {
            float step = (width - 4f) / steps.Length;
            var seg = Node(name, page, PageW - width, y, width, 26f);
            Img(seg, SpriteFactory.Round(999), Tok.Block);
            var toggle = seg.gameObject.AddComponent<SegmentedToggle>();
            Dress(toggle);
            for (int i = 0; i < steps.Length; i++)
            {
                var segRt = Node(steps[i], seg, 2f + i * step, 2f, step, 22f);
                var segImg = Img(segRt, SpriteFactory.Round(999), Tok.IrisL, i == 0 ? 1f : 0f, true);
                var segLabel = Caps("Label", segRt, 0, 0, step, 22f, steps[i], 9f,
                                    i == 0 ? Tok.IrisD : Tok.Ink3, 0.16f, TextAlignmentOptions.Center);
                toggle.segments.Add(segRt.gameObject.AddComponent<UiButton>());
                toggle.grounds.Add(segImg);
                toggle.labels.Add(segLabel);
            }
            return toggle;
        }

        static void Options()
        {
            var root = Node("UI_Options", null, 0, 0, W, TrackH);
            // Vertically centered in the center column's height.
            var page = Node("Page", root, PageX, PageInset, PageW, 860f);

            float y = 0f;

            // --- Sound
            y = GroupHead(page, "SOUND", y);
            var rows = Node("SoundRows", page, 0, y, PageW, 96f);
            var soundGroup = rows.gameObject.AddComponent<CanvasGroup>();
            var master = Bar(rows, "Master", 0f, Layout.VolumeMaster);
            var music = Bar(rows, "Music", 32f, Layout.VolumeMusic);
            var effects = Bar(rows, "Effects", 64f, Layout.VolumeEffects);
            y += 100f;

            // A 22px checkbox inside the Sound group: a checkbox modifies what is above it.
            Txt("MuteLabel", page, 30f, y, 200f, 22f, "Mute", TypeRole.Label500, 12.5f, Tok.Ink2,
                TextAlignmentOptions.MidlineLeft);
            var muteRt = Node("Mute", page, 0, y, 22f, 22f);
            var muteBox = Img(muteRt, SpriteFactory.Round(7), Tok.Track, 1f, true);
            Img(Stretch(Node("Border", muteRt)), SpriteFactory.Outline(7), Tok.Haze);
            var mute = muteRt.gameObject.AddComponent<UiButton>();
            Feel(muteRt.gameObject, Tok.IrisD, 0.10f);
            y += 44f;

            // --- Display
            y = GroupHead(page, "DISPLAY", y);
            Txt("FullScreenLabel", page, 0, y, 200f, 22f, "Full screen", TypeRole.Label500, 12.5f, Tok.Ink2,
                TextAlignmentOptions.MidlineLeft);
            var swRt = Node("FullScreen", page, PageW - 34f, y + 2f, 34f, 19f);
            var swTrack = Img(swRt, SpriteFactory.Round(999), Tok.Track, 1f, true);
            var knob = Node("Knob", swRt, 2f, 2f, 15f, 15f);
            Img(knob, SpriteFactory.Load("Disc"), Tok.Veil);
            var swBtn = swRt.gameObject.AddComponent<UiButton>();
            var fullScreen = swRt.gameObject.AddComponent<ToggleSwitch>();
            Dress(fullScreen);
            fullScreen.button = swBtn;
            fullScreen.track = swTrack;
            fullScreen.knob = knob;
            y += 40f;

            // Down from the fit and no further. On a large monitor the stage is drawn very
            // large indeed, and this is the one number on the page that is purely a comfort.
            var uiScale = Bar(page, "Interface size", y, 1f);
            y += 40f;

            // Not the same question as the one above it, which is why it is its own row: that
            // one takes the whole stage down and keeps every proportion, this one changes a
            // proportion deliberately. The smallest labels in this design were set for a page
            // and are read on a screen two feet away. Starts at nothing, so a player who never
            // touches it sees the design exactly as drawn.
            var textSize = Bar(page, "Small text", y, 0f);
            y += 40f;

            // What shape the screen is in, directly under the size of it, because the two of
            // them are one question and Palette is a different one. Auto is the answer for
            // almost everyone — it reads the window — and the other two are here because a
            // player who wants the whole three-column tableau on a small screen, or the larger
            // type on a big one, should not have to resize their window to argue with us.
            Txt("LayoutLabel", page, 0, y, 200f, 22f, "Layout", TypeRole.Label500, 12.5f, Tok.Ink2,
                TextAlignmentOptions.MidlineLeft);
            // Four, so it is wider than Contrast's three and its segments are the same size.
            // Auto answers Full or Compact 1; Compact 2 is only ever chosen on purpose, because
            // which panel you would rather keep in front of you is not something a window size
            // can tell us.
            // 380 rather than Contrast's 240: four segments instead of three, and the longest
            // word in it is nine characters of tracked capitals, which at the top of the Small
            // text bar is 80 of a segment's width. At 320 they ran into each other there.
            var layout = Segmented("Layout", page, y,
                                   new[] { "Auto", "Full", "Compact 1", "Compact 2" }, 380f);
            y += 46f;

            // A palette is shown rather than named, because nobody knows what "Parchment"
            // looks like and everybody can read a stripe.
            Txt("PaletteLabel", page, 0, y, 200f, 20f, "Palette", TypeRole.Label500, 12.5f, Tok.Ink2,
                TextAlignmentOptions.MidlineLeft);
            y += 26f;
            var swatches = new System.Collections.Generic.List<UiButton>();
            var borders = new System.Collections.Generic.List<Image>();
            string[] paletteNames = { "Dream", "Dusk", "Parchment" };
            for (int i = 0; i < 3; i++)
            {
                var card = Node("Swatch_" + paletteNames[i], page, i * 118f, y, 104f, 84f);
                Img(card, SpriteFactory.Round(11), Tok.Veil, 1f, true);
                var border = Img(Stretch(Node("Border", card)), SpriteFactory.Outline(11),
                                 i == 0 ? Tok.Iris : Tok.Haze);
                // A band of ground, agency and ink, with the name beneath.
                Img(Node("Ground", card, 10f, 12f, 84f, 14f), SpriteFactory.Round(999), Tok.Mist);
                Img(Node("Agency", card, 10f, 30f, 84f, 14f), SpriteFactory.Round(999), Tok.Iris);
                Img(Node("Ink", card, 10f, 48f, 84f, 6f), SpriteFactory.Round(999), Tok.Ink);
                Caps("Name", card, 0, 62f, 104f, 12f, paletteNames[i], 9f, Tok.Ink3, 0.16f,
                     TextAlignmentOptions.Center);
                swatches.Add(card.gameObject.AddComponent<UiButton>());
                borders.Add(border);
            }
            y += 100f;

            // Contrast is orthogonal to palette: it touches only the four ink steps and the
            // three rules, and at Hard the four semantic text colors as well.
            Txt("ContrastLabel", page, 0, y, 200f, 22f, "Contrast", TypeRole.Label500, 12.5f, Tok.Ink2,
                TextAlignmentOptions.MidlineLeft);
            var contrast = Segmented("Contrast", page, y, new[] { "Soft", "Firm", "Hard" });
            y += 46f;

            // --- The save
            y = GroupHead(page, "THE SAVE", y);
            var saveNote = Node("SaveNote", page, 0, y, PageW, 48f);
            Img(saveNote, SpriteFactory.Round(9), Tok.Block);
            var saveLine = Txt("Line", saveNote, 14f, 0, PageW - 28f - 124f, 48f, "", TypeRole.Label400, 12f, Tok.Ink2,
                               TextAlignmentOptions.MidlineLeft);
            // Saving by hand, beside the line that says when it last happened.
            var saveButton = OutlineButton("Save", saveNote, PageW - 8f - 110f, 8f, 110f, 32f, "Save", 15f, 9,
                                           Tok.IrisB, Tok.IrisD);
            y += 58f;

            // A copy the player can hold: Export beside Import, and one line saying what happened.
            var transfer = Node("Transfer", page, 0, y, PageW, 40f);
            var transferLine = Txt("Line", transfer, 14f, 0, PageW - 28f - 236f, 40f,
                                   "Keep a copy of the dream, or bring one back.", TypeRole.Label400, 11.5f, Tok.Ink3,
                                   TextAlignmentOptions.MidlineLeft);
            transferLine.fontStyle = FontStyles.Italic;
            // A sentence rather than a label, so it is allowed to wrap — which also puts it on
            // the quieter of the two text rates. At the loud one it grew into the Export button.
            Typeset.Wrap(transferLine, 1.25f);
            var exportButton = OutlineButton("Export", transfer, PageW - 8f - 110f - 8f - 110f, 4f, 110f, 32f, "Export", 15f, 9,
                                             Tok.IrisB, Tok.IrisD);
            var importButton = OutlineButton("Import", transfer, PageW - 8f - 110f, 4f, 110f, 32f, "Import", 15f, 9,
                                             Tok.IrisB, Tok.IrisD);
            y += 58f;

            // --- Beginning again. Dream again (New Game+) sits above Hard reset once unlocked.
            y = GroupHead(page, "BEGINNING AGAIN", y);
            var ngBlock = Node("DreamAgainBlock", page, 0, y, PageW, 76f);
            Img(ngBlock, SpriteFactory.Round(12), Tok.IrisL);
            Img(Stretch(Node("Border", ngBlock)), SpriteFactory.Outline(12), Tok.IrisB);
            Prose("Consequence", ngBlock, 16f, 16f, 340f, 48f,
                  "Begin anew at three times the pace, keeping every mark you have earned.",
                  13f, Tok.IrisD, 1.4f, TypeRole.SerifItalic);
            var dreamAgain = OutlineButton("DreamAgain", ngBlock, 374f, 21f, 170f, 34f, "Dream again", 15.5f, 9,
                                           Tok.IrisB, Tok.IrisD);
            ngBlock.gameObject.SetActive(false);
            y += 88f;

            var block = Node("HardResetBlock", page, 0, y, PageW, 76f);
            var blockImg = Img(block, SpriteFactory.Round(12), Tok.RoseT);
            Img(Stretch(Node("Border", block)), SpriteFactory.Outline(12), Tok.RoseB);
            Prose("Consequence", block, 16f, 16f, 340f, 48f,
                  "Everything the dream has made will be gone, and it does not come back.",
                  13f, Tok.RoseD, 1.4f, TypeRole.SerifItalic);
            var reset = OutlineButton("HardReset", block, 374f, 21f, 170f, 34f, "Hard reset", 15.5f, 9,
                                      Tok.RoseB, Tok.RoseD);

            var view = root.gameObject.AddComponent<OptionsView>();
            view.page = page;
            view.textSize = textSize.bar;
            view.textSizeValue = textSize.percent;
            view.uiScale = uiScale.bar;
            view.uiScaleValue = uiScale.percent;
            view.master = master.bar;
            view.music = music.bar;
            view.effects = effects.bar;
            view.masterValue = master.percent;
            view.musicValue = music.percent;
            view.effectsValue = effects.percent;
            view.mute = mute;
            view.muteBox = muteBox;
            view.soundRows = soundGroup;
            view.fullScreen = fullScreen;
            view.paletteCards = swatches;
            view.paletteBorders = borders;
            view.contrast = contrast;
            view.layout = layout;
            foreach (var n in paletteNames)
            {
                var p = UnityEditor.AssetDatabase.LoadAssetAtPath<Palette>(
                    $"{AssetFactory.ResourcesDir}/Palette_{n}.asset");
                view.palettes.Add(p);
            }
            view.saveLine = saveLine;
            view.save = saveButton.button;
            view.saveBorder = saveButton.border;
            view.saveLabel = saveButton.label;
            view.exportSave = exportButton.button;
            view.exportBorder = exportButton.border;
            view.importSave = importButton.button;
            view.importBorder = importButton.border;
            view.transferLine = transferLine;
            view.dreamAgain = dreamAgain.button;
            view.dreamAgainBlock = ngBlock.gameObject;
            view.hardReset = reset.button;
            view.hardResetBlock = blockImg;

            Save(root.gameObject, "UI_Options");
        }

        // ---- Achievements -------------------------------------------------------
        // The spec's Achievements page: a reading band 812 x 116 across the top, then the
        // marks, 84 square, 20 apart, eight to a row, under a head for each group.
        const float AchX = 34f, AchW = 812f, BandY = 24f, BandH = 116f, MarksY = 164f;

        static void AchievementMark()
        {
            var root = Node("UI_AchievementMark", null, 0, 0, 84f, 84f);
            var ground = Img(root, SpriteFactory.Round(16), Tok.Block, 1f, true);
            var border = Img(Stretch(Node("Border", root)), SpriteFactory.Outline(16), Tok.Haze);
            var glyph = Img(Node("Glyph", root, 24f, 24f, 36f, 36f),
                            SpriteFactory.Glyph("Tab", "achievements") ?? SpriteFactory.Load("Disc"), Tok.IrisD);
            glyph.enabled = false;
            var btn = root.gameObject.AddComponent<UiButton>();

            var m = root.gameObject.AddComponent<WhatLiesInTheDepths.UI.AchievementMark>();
            m.button = btn;
            m.ground = ground;
            m.border = border;
            m.glyph = glyph;
            Save(root.gameObject, "UI_AchievementMark");
        }

        static void AchievementGroupHead()
        {
            var root = Node("UI_AchievementGroupHead", null, 0, 0, AchW, 20f);
            Caps("Name", root, 0, 0, 400f, 12f, "", 9f, Tok.Ink3);
            Figures("Count", root, AchW - 120f, 0, 120f, 12f, "", TypeRole.Mono400, 10.5f, Tok.Ink4,
                    TextAlignmentOptions.MidlineRight);
            Rule("Rule", root, 0, 18f, AchW, Tok.Haze2);
            Save(root.gameObject, "UI_AchievementGroupHead");
        }

        static void Achievements()
        {
            var root = Node("UI_Achievements", null, 0, 0, W, TrackH);

            // The band. Veil ground and haze edge at rest; iris-l and iris-b on an earned mark.
            var band = Node("Band", root, AchX, BandY, AchW, BandH);
            var bandGround = Img(band, SpriteFactory.Round(14), Tok.Veil);
            var bandBorder = Img(Stretch(Node("Border", band)), SpriteFactory.Outline(14), Tok.Haze);

            var box = Node("Mark", band, 29f, 29f, 58f, 58f);
            var markGround = Img(box, SpriteFactory.Round(13), Tok.Block);
            var markBorder = Img(Stretch(Node("Border", box)), SpriteFactory.Outline(13), Tok.Haze2);
            var markGlyph = Img(Node("Glyph", box, 17f, 17f, 24f, 24f),
                                SpriteFactory.Glyph("Tab", "achievements") ?? SpriteFactory.Load("Disc"), Tok.Ink3);

            const float TextX = 110f, TextW = AchW - 110f - 28f;
            var kicker = Caps("Kicker", band, TextX, 26f, TextW, 12f, "", 9f, Tok.Ink3);
            var title = Txt("Title", band, TextX, 40f, TextW, 30f, "", TypeRole.Serif, 22f, Tok.Ink);
            var body = Prose("Body", band, TextX, 74f, TextW, 24f, "", 13f, Tok.Ink2, 1.4f, TypeRole.Label400);
            var hint = Prose("Hint", band, TextX, 44f, TextW, 50f, "", 17f, Tok.Ink2, 1.4f, TypeRole.SerifItalic);

            // The marks scroll beneath the band; the band stays.
            var (scroll, content) = Scroll("Marks", root, 0, MarksY, W, TrackH - MarksY);
            Stretch((RectTransform)scroll.transform, 0f, MarksY, 0f, 0f);
            var stack = content.GetComponent<VerticalLayoutGroup>();
            if (stack != null) Object.DestroyImmediate(stack);
            var fitter = content.GetComponent<ContentSizeFitter>();
            if (fitter != null) Object.DestroyImmediate(fitter);
            content.sizeDelta = new Vector2(W, 0f);

            var view = root.gameObject.AddComponent<AchievementsView>();
            view.bandGround = bandGround;
            view.bandBorder = bandBorder;
            view.markGround = markGround;
            view.markBorder = markBorder;
            view.markGlyph = markGlyph;
            view.kicker = kicker;
            view.title = title;
            view.body = body;
            view.hint = hint;
            view.content = content;
            view.groupHeadPrefab = Load("UI_AchievementGroupHead");
            view.markPrefab = Load("UI_AchievementMark").GetComponent<WhatLiesInTheDepths.UI.AchievementMark>();
            view.left = AchX;
            view.top = 0f;
            view.width = AchW;

            Save(root.gameObject, "UI_Achievements");
        }

        // Options spec, sections 3 and 4: 560 wide, radius 14, padding 26 / 28 / 24, 13 between
        // rows. A 44 mark tile (radius 12) with its glyph at 24; a small-caps kicker over a
        // Cormorant 27 title; a serif italic body at 14.5; a block panel for the one fact about
        // the save; then the two answers, 40 tall, radius 10, Cormorant 16.5. The Hard reset
        // question is the same shape made grave: rose frame, rose tile, rose kicker, and the
        // only filled rose button in the game. Rows are stacked by the view once the words are
        // in, so a longer language pushes the answers down instead of under the text.
        static void Question(QuestionView.Kind kind, string prefabName)
        {
            bool reset = kind == QuestionView.Kind.HardReset;
            const float CardW = PageW, Inner = PageW - 56f;
            var root = Node(prefabName, null, 0, 0, W, TrackH);

            var card = Panel("Question", root, PageX, 300f, CardW, 330f, 14);
            card.anchorMin = card.anchorMax = new Vector2(0.5f, 0.5f);
            card.pivot = new Vector2(0.5f, 0.5f);
            card.anchoredPosition = new Vector2(0f, 40f);
            var frame = card.Find("Border").GetComponent<Image>();
            var shadow = card.Find("Shadow").GetComponent<Image>();

            var tile = Node("Mark", card, 28f, 26f, 44f, 44f);
            var tileGround = Img(tile, SpriteFactory.Round(12), reset ? Tok.RoseL : Tok.IrisL);
            var glyph = Img(Node("Glyph", tile, 10f, 10f, 24f, 24f),
                            SpriteFactory.Glyph("Ui", reset ? "reset" : "door") ?? SpriteFactory.Load("Disc"),
                            reset ? Tok.RoseD : Tok.IrisD);

            var kicker = Caps("Kicker", card, 28f, 83f, Inner, 10f, "", 8.5f, reset ? Tok.RoseD : Tok.IrisD);
            var title = Txt("Title", card, 28f, 99f, Inner, 30f, "", TypeRole.Serif, 27f, Tok.Ink);
            var body = Prose("Body", card, 28f, 142f, Inner, 46f, "", 14.5f, Tok.Prose, 1.58f, TypeRole.SerifItalic);

            var note = Node("SaveNote", card, 28f, 201f, Inner, 42f);
            Img(note, SpriteFactory.Round(9), Tok.Block);
            var saveNote = Prose("Line", note, 12f, 10f, Inner - 24f, 22f, "", 13f, Tok.Ink2, 1.5f, TypeRole.Label400);
            saveNote.richText = true;

            // The safe answer sits first and is the filled one.
            float bw = (Inner - 10f) * 0.5f;
            var answers = Node("Answers", card, 28f, 260f, Inner, 40f);
            var no = PrimaryButton("No", answers, 0f, 0f, bw, 40f, "", 16.5f, 10);
            var yes = reset
                ? PrimaryButton("Yes", answers, bw + 10f, 0f, bw, 40f, "", 16.5f, 10, Tok.RoseD, Tok.Veil)
                : PrimaryButton("Yes", answers, bw + 10f, 0f, bw, 40f, "", 16.5f, 10, Tok.Veil, Tok.RoseD);
            var yesBorder = Img(Stretch(Node("Border", yes.root)), SpriteFactory.Outline(10), Tok.RoseB, reset ? 0f : 1f);
            yesBorder.transform.SetSiblingIndex(0);

            var view = root.gameObject.AddComponent<QuestionView>();
            view.kind = kind;
            view.card = card;
            view.frame = frame;
            view.shadow = shadow;
            view.markGround = tileGround;
            view.mark = glyph;
            view.kicker = kicker;
            view.title = title;
            view.body = body;
            view.noteRoot = note;
            view.saveNote = saveNote;
            view.answers = answers;
            view.no = no.button;
            view.noGround = no.ground;
            view.noLabel = no.label;
            view.yes = yes.button;
            view.yesGround = yes.ground;
            view.yesBorder = yesBorder;
            view.yesLabel = yes.label;

            Save(root.gameObject, prefabName);
        }

        // The full 1920 x 1080, edge to edge, on the screen's own ground with the bloom
        // moved to the top center. No margin, no plate, no frame — the first time in the
        // game that anything ignores the three-column budget, and the last.
        static void Ending()
        {
            var root = Node("UI_Ending", null, 0, 0, Layout.ScreenW, Layout.ScreenH);
            Img(root, null, Tok.Mist);
            Img(Stretch(Node("Bloom", root)), SpriteFactory.Load("Bloom_Page"), Tok.Veil, 0.8f);

            var (scroll, content) = Scroll("Scroll", root, 0, 0, Layout.ScreenW, Layout.ScreenH);
            Stretch((RectTransform)scroll.transform);
            Stack(content, 0f, new RectOffset(0, 0, 0, 132));   // the scroll reserves 132

            // Art 1920 x 460, full bleed at the top, its last 150 dissolving into the ground.
            var artHolder = Node("Art", content, 0, 0, Layout.ScreenW, 460f);
            artHolder.gameObject.AddComponent<LayoutElement>().preferredHeight = 460f;
            // Artwork, seen through the Art wash: as drawn on the light palettes, dimmed on Dusk.
            var art = Img(Stretch(Node("Image", artHolder)), SpriteFactory.Load("Plate_Ending"), Tok.Art);
            var dissolve = Node("Dissolve", artHolder, 0, 310f, Layout.ScreenW, 150f);
            Img(dissolve, SpriteFactory.Load("Scrim_Up"), Tok.Mist);

            var titleBlock = Node("TitleBlock", content, 0, 0, Layout.ScreenW, 120f);
            titleBlock.gameObject.AddComponent<LayoutElement>().preferredHeight = 120f;
            var smallCaps = Caps("SmallCaps", titleBlock, 0, 24f, Layout.ScreenW, 12f, "THE DREAM ENDS", 10f,
                                 Tok.Ink3, 0.20f, TextAlignmentOptions.Center);
            // The largest type anywhere in the game by a factor of two, and it is allowed to
            // be because nothing else is on this surface competing for the eye.
            var title = Txt("Title", titleBlock, 0, 44f, Layout.ScreenW, 64f, "", TypeRole.Serif, 52f, Tok.Ink,
                            TextAlignmentOptions.Center);

            var message = Node("Message", content, 0, 0, 760f, 300f);
            message.gameObject.AddComponent<LayoutElement>().preferredHeight = 300f;
            var messageStack = Node("Blocks", message, (Layout.ScreenW - 760f) * 0.5f, 0, 760f, 300f);
            Stack(messageStack, 22f);
            for (int i = 0; i < 3; i++)
                Prose("Paragraph" + i, messageStack, 0, 0, 760f, 80f,
                      "Placeholder ending prose. Rewrite freely: nothing depends on the words except their length.",
                      17.5f, Tok.Prose, 1.74f);

            // Holds the credits below the fold, so the first part of the ending is the art and
            // the story alone. The down arrow scrolls past it (EndingView).
            var gap = Node("Gap", content, 0, 0, Layout.ScreenW, 180f);
            gap.gameObject.AddComponent<LayoutElement>().preferredHeight = 180f;

            var credits = Node("Credits", content, 0, 0, Layout.ScreenW, 120f);
            credits.gameObject.AddComponent<LayoutElement>().preferredHeight = 120f;
            string[] roles = { "DESIGN", "CODE", "ART" };
            for (int i = 0; i < 3; i++)
            {
                float cy = 12f + i * 34f;
                Caps("Role" + i, credits, Layout.ScreenW * 0.5f - 180f, cy, 112f, 12f, roles[i], 9f, Tok.Ink3,
                     0.16f, TextAlignmentOptions.Right);
                // The name is read from Strings.json (ui.ending.creditName) when the ending opens.
                Txt("Name" + i, credits, Layout.ScreenW * 0.5f - 52f, cy - 6f, 260f, 24f,
                    "Drew Banyai", TypeRole.Serif, 19f, Tok.Ink, TextAlignmentOptions.MidlineLeft);
            }

            // The thanks: a title and a body of a few paragraphs, both from Strings.json. The
            // panel is sized to the body when the ending opens.
            var plug = Node("Plug", content, 0, 0, 760f, 150f);
            var plugLe = plug.gameObject.AddComponent<LayoutElement>();
            plugLe.preferredHeight = 150f;
            var plugPanel = Node("Panel", plug, (Layout.ScreenW - 760f) * 0.5f, 0, 760f, 130f);
            Img(plugPanel, SpriteFactory.Round(12), Tok.Block);
            Img(Stretch(Node("Border", plugPanel)), SpriteFactory.Outline(12), Tok.Haze2);
            var plugTitle = Txt("Title", plugPanel, 24f, 20f, 700f, 30f, "With thanks", TypeRole.Serif, 23f, Tok.Ink);
            var plugBody = Prose("Body", plugPanel, 24f, 58f, 700f, 56f, "", 15f, Tok.Ink2, 1.6f);

            // Answers pinned to the bottom over a gradient scrim — the DepthGauge plate
            // foot, reused at full width.
            var answers = Node("Answers", root, 0, Layout.ScreenH - 132f, Layout.ScreenW, 132f);
            Img(answers, SpriteFactory.Load("Scrim_Up"), Tok.Mist);
            float ax = Layout.ScreenW * 0.5f;

            // Part one: a single round control with a down arrow. It takes the page down to the
            // credits, and only then do the three answers arrive (EndingView).
            var more = OutlineButton("More", answers, ax - 28f, 36f, 56f, 56f, "", 18f, 28, Tok.IrisB, Tok.IrisD);
            var moreArrow = Img(Center(Node("Arrow", more.root), 20f, 15f), SpriteFactory.Glyph("Ui", "arrow"), Tok.IrisD);
            moreArrow.rectTransform.localEulerAngles = new Vector3(0f, 0f, -90f);
            moreArrow.raycastTarget = false;

            // Part two: the three answers, together, faded in as one.
            var choices = Stretch(Node("Choices", answers));
            var hardReset = OutlineButton("HardReset", choices, ax - 340f, 40f, 200f, 46f, "Dream again", 18f, 11,
                                          Tok.IrisB, Tok.IrisD);
            var cont = PrimaryButton("Continue", choices, ax - 126f, 40f, 252f, 46f, "Continue", 18f, 11);
            var exit = OutlineButton("Exit", choices, ax + 140f, 40f, 200f, 46f, "Exit", 18f, 11,
                                     Tok.Haze, Tok.Ink2);

            var view = root.gameObject.AddComponent<EndingView>();
            view.art = art;
            view.smallCapsLine = smallCaps;
            view.title = title;
            view.message = messageStack;
            view.credits = credits;
            view.scroll = scroll;
            view.thanks = plugLe;
            view.thanksPanel = plugPanel;
            view.thanksTitle = plugTitle;
            view.thanksBody = plugBody;
            view.more = more.button;
            view.moreBorder = more.border;
            view.moreArrow = moreArrow;
            view.choices = choices.gameObject.AddComponent<CanvasGroup>();
            view.hardReset = hardReset.button;
            view.hardResetBorder = hardReset.border;
            view.hardResetLabel = hardReset.label;
            view.cont = cont.button;
            view.contGround = cont.ground;
            view.contLabel = cont.label;
            view.exit = exit.button;
            view.exitBorder = exit.border;
            view.exitLabel = exit.label;

            Save(root.gameObject, "UI_Ending");
        }
    }
}
