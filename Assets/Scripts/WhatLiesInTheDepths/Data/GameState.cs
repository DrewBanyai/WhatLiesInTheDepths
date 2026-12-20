// What Lies In The Depths — the scene's handle on the dream.
//
// Everything the dream is and does lives in Dream, a plain class with no Unity lifetime, so
// the whole path can be played headlessly (a test, a balancing bot) exactly as the scene
// plays it. This component only owns one, drives it from the clocks, and forwards its
// surface so every view keeps reading GameState.I the way it always has.
using System;
using System.Collections.Generic;
using UnityEngine;
using Ursine;
using Ursine.Economy;

namespace WhatLiesInTheDepths.Data
{
    public sealed class GameState : MonoBehaviour
    {
        public static GameState I { get; private set; }

        [Tooltip("Debug: load the spec set's mid-game snapshot with everything shown, instead of "
               + "starting a new dream from the first journal entry.")]
        public bool startMidGame;

        public Dream Dream { get; private set; }

        // ---- the dream, forwarded ---------------------------------------------------

        public Ledger ledger => Dream.ledger;
        public Unlocks unlocks => Dream.unlocks;
        public List<FocusTask> tasks => Dream.tasks;
        public List<ConstructDef> constructs => Dream.constructs;
        public List<RevelationDef> revelations => Dream.revelations;
        public List<string> absorbed => Dream.absorbed;
        public List<string> kept => Dream.kept;
        public int Realizable => Dream.Realizable;
        public List<VisionDef> visions => Dream.visions;
        public List<string> visionsFinished => Dream.visionsFinished;
        public int VisionTotal => Dream.VisionTotal;
        public VisionDef FindVision(string k) => Dream.FindVision(k);
        public List<RoadLocation> road => Dream.road;
        public List<UnitDef> units => Dream.units;
        public Dictionary<string, UnitDef> unitsUnlockedBy => Dream.unitsUnlockedBy;
        public List<JournalEntry> journal => Dream.journal;
        public List<VeilDef> veils => Dream.veils;
        public VeilDef veil => Dream.veil;
        public int VeilsReached => Dream.VeilsReached;
        public bool HasNextVeil => Dream.HasNextVeil;
        public bool Fork(out RevelationDef a, out RevelationDef b) => Dream.Fork(out a, out b);
        public RevelationDef Partner(RevelationDef r) => Dream.Partner(r);
        public bool AtBottom => Dream.AtBottom;
        /// <summary>What the dive is working: the current veil, or the remains at the bottom.</summary>
        public VeilDef Dive => Dream.Dive;

        public string attendedTaskId { get => Dream.attendedTaskId; set => Dream.attendedTaskId = value; }
        public bool attendingDive { get => Dream.attendingDive; set => Dream.attendingDive = value; }
        public bool diveResumes { get => Dream.diveResumes; set => Dream.diveResumes = value; }
        public double musterCostScale { get => Dream.musterCostScale; set => Dream.musterCostScale = value; }
        public int dreamsCompleted => Dream.dreamsCompleted;
        public bool NewGamePlus => Dream.NewGamePlus;
        public bool CanDreamAgain => Dream.CanDreamAgain;

        public List<Res> resources => Dream.resources;

        public event Action Changed
        {
            add => Dream.Changed += value;
            remove => Dream.Changed -= value;
        }

        public void Dirty() => Dream.Dirty();

        public Res Find(string k) => Dream.Find(k);
        public double Held(string k) => Dream.Held(k);
        public double Ceiling(string k) => Dream.Ceiling(k);
        public bool Short(string k, double n) => Dream.Short(k, n);
        public bool AboveCeiling(string k, double n) => Dream.AboveCeiling(k, n);
        public Refusal Judge(IEnumerable<Amount> cost) => Dream.Judge(cost);
        public int HousingOf(ConstructDef c) => Dream.HousingOf(c);
        public bool Exodus => Dream.Exodus;
        public string ReasonLine(IEnumerable<Amount> cost) => Dream.ReasonLine(cost);
        public bool Spend(IEnumerable<Amount> cost) => Dream.Spend(cost);
        public void Grant(IEnumerable<Amount> gain) => Dream.Grant(gain);

        public int OneiriTotal => Dream.OneiriTotal;
        public int OneiriBound => Dream.OneiriBound;
        public int OneiriFree => Dream.OneiriFree;

        public bool Shown(Res r) => Dream.Shown(r);
        public bool Shown(FocusTask t) => Dream.Shown(t);
        public bool Shown(ConstructDef c) => Dream.Shown(c);
        public bool Shown(RevelationDef r) => Dream.Shown(r);
        public bool Shown(VisionDef v) => Dream.Shown(v);
        public bool Shown(UnitDef u) => Dream.Shown(u);
        public bool LedgerOpen => Dream.LedgerOpen;
        public bool GaugeOpen => Dream.GaugeOpen;
        public bool BindingOpen => Dream.BindingOpen;
        public bool MenuOpen(string destination) => Dream.MenuOpen(destination);
        public IEnumerable<Res> ShownResources => Dream.ShownResources;
        public IEnumerable<FocusTask> ShownTasks => Dream.ShownTasks;
        public IEnumerable<ConstructDef> ShownConstructs => Dream.ShownConstructs;
        public IEnumerable<RevelationDef> ShownRevelations => Dream.ShownRevelations;

        public List<AchievementDef> achievements => Dream.achievements;
        public bool Earned(AchievementDef a) => Dream.Earned(a);
        public bool AchievementsOpen => Dream.AchievementsOpen;
        public Hold HoldOf(FocusTask t) => Dream.HoldOf(t);
        public Hold HoldOfDive => Dream.HoldOfDive;

        public int Version => Dream.Version;
        public bool Withdrawn(RevelationDef r) => Dream.Withdrawn(r);
        public bool Open(RoadLocation l) => Dream.Open(l);
        public void TakePlace(RoadLocation l, double army) => Dream.TakePlace(l, army);
        public void LosePlace(RoadLocation l) => Dream.LosePlace(l);

        public bool Build(ConstructDef c) => Dream.Build(c);
        public bool Realize(RevelationDef r) => Dream.Realize(r);
        public bool PartVeil() => Dream.PartVeil();

        // ---- lifetime -------------------------------------------------------------

        void Awake()
        {
            if (I != null && I != this) { Destroy(this); return; }
            I = this;
            // An incremental keeps going when it is not in front: losing focus no longer
            // pauses it, and a minimized window is paced down to 10fps rather than left to
            // draw flat out. A hidden browser tab is still stopped, by the browser.
            BackgroundPacing.Install(10);
            Dream = new Dream(startMidGame);
            if (!startMidGame) Load();
        }

        void Start()
        {
            // Subscribed here rather than in OnEnable so the clocks' Awakes have certainly run.
            if (GameClock.I != null) GameClock.I.Tick += OnTick;
            if (SaveClock.I != null) SaveClock.I.Saved += Save;
            // A palette or contrast change repaints everything that paints itself from the
            // dream's Changed: most views pick their colors at runtime (a lit card, a short
            // price), and without this they kept the last palette's until something else moved.
            WhatLiesInTheDepths.Core.Theme.Changed += Dirty;
            // The Options page's choices are in effect from the first frame, not only once
            // the page has been opened.
            WhatLiesInTheDepths.Core.GameSettings.Load();
        }

        void OnDestroy()
        {
            if (GameClock.I != null) GameClock.I.Tick -= OnTick;
            if (SaveClock.I != null) SaveClock.I.Saved -= Save;
            WhatLiesInTheDepths.Core.Theme.Changed -= Dirty;
            if (I == this) I = null;
        }

        // ---- the save ---------------------------------------------------------------

        public const string SaveSlot = "dream";

        /// <summary>Writes the dream down. The save clock calls this every two minutes and when
        /// the player presses Save; leaving the game calls it too. The debug snapshot is never
        /// saved, so it cannot overwrite a real dream.</summary>
        public void Save()
        {
            WhatLiesInTheDepths.Core.GameSettings.Save();
            if (Dream == null || startMidGame || _resetting) return;
            if (SaveStore.Write(SaveSlot, DreamSave.Write(Dream)))
                Debug.Log("[What Lies In The Depths] Saved to " + SaveStore.Describe(SaveSlot));
        }

        bool _resetting;

        /// <summary>Forgets the save and starts a new dream from the first journal entry.</summary>
        public void HardReset()
        {
            _resetting = true;
            SaveStore.Delete(SaveSlot);
            UnityEngine.SceneManagement.SceneManager.LoadScene(
                UnityEngine.SceneManagement.SceneManager.GetActiveScene().buildIndex);
        }

        /// <summary>Starts a new dream at New Game+ pace (3x Focus, dive and channelling speed),
        /// carrying over every earned achievement mark.</summary>
        public void DreamAgain()
        {
            if (Dream == null || startMidGame || !Dream.CanDreamAgain) return;
            var next = new Dream(false);
            next.dreamsCompleted = Math.Max(1, Dream.dreamsCompleted + (Dream.unlocks.Has("gameover") ? 1 : 0));
            foreach (var u in Dream.unlocks.All)
                if (u.StartsWith("ach:", StringComparison.Ordinal)) next.unlocks.Add(u);
            next.Dirty();

            _resetting = true;
            SaveStore.Write(SaveSlot, DreamSave.Write(next));
            UnityEngine.SceneManagement.SceneManager.LoadScene(
                UnityEngine.SceneManagement.SceneManager.GetActiveScene().buildIndex);
        }

        // ---- a save the player can hold -------------------------------------------------

        /// <summary>What every exported save's file name starts with. Import on a desktop build
        /// looks for the newest file starting with this.</summary>
        public const string ExportPrefix = "WhatLiesInTheDepths-save";

        /// <summary>Saves, then hands the player a copy of the save as a file.</summary>
        public SaveTransfer.Outcome ExportSave(out string where)
        {
            where = null;
            if (Dream == null || startMidGame) return SaveTransfer.Outcome.Failed;
            SaveNow();
            string name = ExportPrefix + "-" + System.DateTime.Now.ToString("yyyy-MM-dd-HHmm",
                System.Globalization.CultureInfo.InvariantCulture) + ".json";
            return SaveTransfer.Export(name, DreamSave.Write(Dream), out where);
        }

        public enum ImportResult { Loaded, Cancelled, NoneFound, NotASave }

        /// <summary>Asks for a save file. If it reads as a dream it becomes the save — the one it
        /// replaces is kept as the backup — and the game starts again from it. A file that does
        /// not read changes nothing.</summary>
        public void ImportSave(System.Action<ImportResult> done)
        {
            if (startMidGame) { done?.Invoke(ImportResult.NotASave); return; }
            SaveTransfer.Import(ExportPrefix, (outcome, text, from) =>
            {
                if (outcome == SaveTransfer.Outcome.Cancelled) { done?.Invoke(ImportResult.Cancelled); return; }
                if (outcome == SaveTransfer.Outcome.NoneFound) { done?.Invoke(ImportResult.NoneFound); return; }
                if (outcome != SaveTransfer.Outcome.Done || string.IsNullOrEmpty(text)) { done?.Invoke(ImportResult.NotASave); return; }

                bool ok;
                try { ok = DreamSave.Read(new Dream(false), text, out _); }
                catch { ok = false; }
                if (!ok) { done?.Invoke(ImportResult.NotASave); return; }

                // Nothing may save the old dream over this one on the way out.
                SaveNow();
                _resetting = true;
                SaveStore.Write(SaveSlot, text);
                done?.Invoke(ImportResult.Loaded);
                UnityEngine.SceneManagement.SceneManager.LoadScene(
                    UnityEngine.SceneManagement.SceneManager.GetActiveScene().buildIndex);
            });
        }

        /// <summary>Saves, then leaves. A web page cannot close itself, so there it only saves.</summary>
        public void SaveAndQuit()
        {
            SaveNow();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        void Load()
        {
            string text = SaveStore.Read(SaveSlot);
            if (string.IsNullOrEmpty(text)) return;
            if (TryLoad(text)) return;
            // The current save would not read: fall back to the one before it.
            string previous = SaveStore.ReadBackup(SaveSlot);
            if (!string.IsNullOrEmpty(previous) && previous != text) TryLoad(previous);
        }

        bool TryLoad(string text)
        {
            var d = new Dream(false);
            if (!DreamSave.Read(d, text, out string error))
            {
                Debug.LogWarning("[What Lies In The Depths] The save could not be read (" + error + "); starting a new dream.");
                return false;
            }
            Dream = d;
            return true;
        }

        // Leaving the game saves it. A phone backgrounds an app without quitting it (and may
        // then close it without warning), and a browser tab loses focus before it is closed, so
        // each of those is a save point as well as quitting on the desktop.
        void OnApplicationPause(bool paused) { if (paused) SaveNow(); }
        void OnApplicationQuit() => SaveNow();
        void OnApplicationFocus(bool focused)
        {
            if (!focused && Application.platform == RuntimePlatform.WebGLPlayer) SaveNow();
        }

        /// <summary>Saves at once and restarts the two-minute count, so the Options page and
        /// the Exit question read "saved 0s ago".</summary>
        public void SaveNow()
        {
            if (SaveClock.I != null) SaveClock.I.SaveNow();
            else Save();
        }

        void Update()
        {
            Dream?.Step(Time.deltaTime);
            WhatLiesInTheDepths.Core.GameSettings.Flush();
        }

        void OnTick() => Dream?.Tick();
    }
}
