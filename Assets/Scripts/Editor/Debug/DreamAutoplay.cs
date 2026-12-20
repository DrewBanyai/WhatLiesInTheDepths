// What Lies In The Depths — the dream debugger's play-through.
//
// One decision, a few times a second, always the next legal move toward the next
// untaken place. It spends, binds, channels and gives battle the way the game's own
// buttons do. The fork is the one choice it will not guess: the saved side is realized,
// and the other side is never touched.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEditor;
using UnityEngine;
using Ursine.Combat;
using Ursine.Economy;
using WhatLiesInTheDepths.Data;
using WhatLiesInTheDepths.UI;

namespace WhatLiesInTheDepths.EditorTools
{
    /// <summary>Plays one dream from the debugger by taking the same actions a player can.
    /// Each pass serves the next untaken place: part, fight, or produce whatever that
    /// place is still waiting on. The fork is the one choice it will not guess.</summary>
    public sealed class DreamAutoplay
    {
        public const string ForkPref = "WhatLies.DreamAutoplay.Fork";
        public const string DefaultFork = "shut";

        /// <summary>Twice their strength is certain and half is hopeless, so four in five
        /// is comfortably the strong side of even. Below that the army is the thing to grow.</summary>
        const double FightAt = 0.8;
        const double Interval = 0.25;
        const int Chain = 24;

        /// <summary>Past this many Oneiri a new dwelling is no longer worth stepping off the road for.</summary>
        const int HouseUpTo = 100;
        /// <summary>Real seconds, at the current work speed, under which a dwelling becomes the priority.</summary>
        const double HouseWithin = 5;

        public static string ForkKey
        {
            get => EditorPrefs.GetString(ForkPref, DefaultFork);
            set => EditorPrefs.SetString(ForkPref, string.IsNullOrEmpty(value) ? DefaultFork : value);
        }

        public string Status { get; private set; } = "Off";
        public bool Running { get; private set; }
        public bool Finished { get; private set; }

        double _next;
        bool _paused;
        string _pauseFp, _pauseFork, _pauseStatus;

        static Dream Dream => GameState.I != null ? GameState.I.Dream : null;

        public void Start()
        {
            Running = true;
            Finished = false;
            _paused = false;
            _next = 0;
            Status = "Sinking the veil";
        }

        public void Stop()
        {
            Running = false;
            if (!Finished) Status = "Off";
        }

        /// <summary>One pass, and never more often than a few times a second.
        /// False when this call did not look at the dream.</summary>
        public bool Tick()
        {
            if (!Running || !Application.isPlaying) return false;
            double now = EditorApplication.timeSinceStartup;
            if (now < _next) return false;
            _next = now + Interval;
            Step();
            return true;
        }

        void Step()
        {
            var d = Dream;
            if (d == null) return;
            if (d.unlocks.Has("gameover")) { Finish(); return; }

            if (_paused && (Fingerprint(d) != _pauseFp || ForkKey != _pauseFork))
                _paused = false;

            var next = d.NextPlace;
            if (next == null) { Pause(d, "the end"); return; }

            string failing = FirstFailing(d, next);
            var aim = new Aim();
            var seen = new HashSet<string>();
            if (failing == null) WantBattle(d, next, aim, 0, seen);
            else Want(d, failing, aim, 0, seen);
            // Attention is worth two Oneiri and can stand on only one job. The first
            // dwelling is what lets a second job run, so chase it until one is standing.
            if (d.OneiriTotal == 0 && (aim.Sink || aim.Tasks.Count > 0))
                SeekHousing(d, aim, seen);
            // A deeper veil is still the dive's job when the dive is held. Otherwise the
            // tick finds no seat, pauses, and leaves the saved pile where it was.
            var gate = Parse(failing).Head;
            if ((gate == "parted" || gate == "fathoms" || gate == "sunk") && d.GaugeOpen)
                aim.Sink = true;

            // Seat before a pause or a purchase. A focus with nothing left to earn still
            // gets its share; a full purse is not a reason to leave it empty.
            Spread(d, aim);
            if (_paused) { Status = _pauseStatus; return; }

            // A sounded veil is passed before a revelation, a vision, or the road.
            // A purchase still leaves the Oneiri seated: the spread is not the action for the tick.
            if (TryPart(d)) { Spread(d, aim); return; }
            // A revelation that can be paid for comes before a dwelling or the road.
            // A full purse poured into a repeatable vision comes next, when that purse is
            // the veil's primary reward and it cannot rise any further.
            // A one-off vision is after that, when its offer can be paid.
            // A construct that can be paid for comes before a battle or a muster.
            if (TryAnyRevelation(d)) { Spread(d, aim); return; }
            if (TryCappedVision(d, aim)) { Spread(d, aim); return; }
            if (TryOneVision(d)) { Spread(d, aim); return; }
            if (TryAnyConstruct(d)) { Spread(d, aim); return; }
            if (TryFork(d)) { Spread(d, aim); return; }
            // A dwelling a few seconds away is taken before the veil can spend the reverie it needs.
            if (TryHouseSoon(d)) return;

            if (failing == null && aim.Chance >= FightAt)
            {
                var assault = FindAssault();
                if (assault != null && assault.Marching)
                {
                    Status = "Battle at " + next.n;
                    Spread(d, aim);
                    return;
                }
                if (assault != null && assault.TryGiveBattle())
                {
                    Status = "Battle at " + next.n;
                    Spread(d, aim);
                    return;
                }
                else
                {
                    Pause(d, "the assault");
                    return;
                }
            }

            if (TryBuy(d, aim)) { Spread(d, aim); return; }
            if (TryChannel(d, aim)) { Spread(d, aim); return; }
            if (TryMuster(d, aim)) { Spread(d, aim); return; }
            if (TrySilence(d, aim)) { Spread(d, aim); return; }
            if (TryHousing(d, aim)) { Spread(d, aim); return; }
            TryLabor(d, failing, aim);
        }

        void Finish()
        {
            Finished = true;
            Running = false;
            _paused = false;
            Status = "Stopped — the dream is over";
        }

        void Pause(Dream d, string what)
        {
            _paused = true;
            _pauseFp = Fingerprint(d);
            _pauseFork = ForkKey;
            _pauseStatus = "Stopped — waiting on " + (string.IsNullOrEmpty(what) ? "the next step" : what);
            Status = _pauseStatus;
        }

        /// <summary>Any revelation that can be paid for, taken before housing, a building, or the road.
        /// The fork side that was not chosen is never one of them.
        /// One a tick, so a price that moves because of the purchase is read again.</summary>
        bool TryAnyRevelation(Dream d)
        {
            foreach (var r in d.revelations)
            {
                if (!CanRealize(d, r)) continue;
                d.Realize(r);
                if (r.Choice)
                {
                    Status = "Choosing " + r.n;
                }
                else Bought(r.n);
                return true;
            }
            return false;
        }

        /// <summary>Feeds one vision that does not repeat, when its offer can be paid.
        /// The pour is the same channel a player leaves running, and it comes before a building.
        /// A vision the purse cannot pay yet yields the tick, so a construct can be bought.</summary>
        bool TryOneVision(Dream d)
        {
            VisionDef open = null;
            foreach (var v in d.visions)
            {
                if (v.rep || v.of == null || v.of.Count == 0 || !d.Shown(v)) continue;
                if (!d.AllHold(v.requires) || DependsOnRejected(d, v.requires)) continue;
                if (open == null) open = v;
                if (v.a || v.p > 0) { open = v; break; }
            }
            if (open == null) return false;

            int sel = PickOffer(d, open, null);
            var offer = open.of[Mathf.Clamp(sel, 0, open.of.Count - 1)];
            if (d.Held(offer.r) < open.OfferCost(offer)) return false;
            return Channel(d, open, sel);
        }

        /// <summary>Pours a repeatable vision when its offer is the veil's primary yield, and that yield is already full.
        /// The dive stops while its first reward is at the ceiling, so the pour is what lets the descent move again.
        /// It comes before a one-off vision or a building, and it lets go once the resource is no longer full.</summary>
        bool TryCappedVision(Dream d, Aim aim)
        {
            VisionDef open = null;
            int sel = -1;
            foreach (var v in d.visions)
            {
                if (!v.rep || v.of == null || v.of.Count == 0 || !d.Shown(v)) continue;
                if (!d.AllHold(v.requires) || DependsOnRejected(d, v.requires)) continue;
                int capped = CappedOffer(d, v);
                if (capped < 0) continue;
                if (open == null) { open = v; sel = capped; }
                if (v.a || v.p > 0f) { open = v; sel = capped; break; }
            }
            if (open != null) return Channel(d, open, sel);

            bool changed = false;
            foreach (var v in d.visions)
            {
                if (!v.rep || !v.a || v.of == null || v.of.Count == 0) continue;
                if (aim != null && aim.Visions.Contains(v)) continue;
                int cur = Mathf.Clamp(v.sel, 0, v.of.Count - 1);
                if (v.of[cur].r == VeilPrimary(d) && AtCap(d, v.of[cur].r)) continue;
                v.a = false;
                changed = true;
            }
            if (changed) d.Dirty();
            return false;
        }

        /// <summary>Turns one vision's channel on and every other channel off.
        /// The game pours the selected offer on its own second, so this only chooses it.
        /// Workers are lifted off that resource until the spread seats them again.</summary>
        bool Channel(Dream d, VisionDef open, int sel)
        {
            bool changed = open.sel != sel || !open.a;
            open.sel = sel;
            open.a = true;
            foreach (var v in d.visions)
            {
                if (v == open || !v.a) continue;
                v.a = false;
                changed = true;
            }
            if (changed) d.Dirty();
            HoldFor(d, open.of[Mathf.Clamp(sel, 0, open.of.Count - 1)].r);
            Status = "Affording " + open.n;
            return true;
        }

        static int CappedOffer(Dream d, VisionDef v)
        {
            string primary = VeilPrimary(d);
            if (primary == null) return -1;
            int best = -1;
            double gain = -1;
            for (int i = 0; i < v.of.Count; i++)
            {
                var o = v.of[i];
                if (o.r != primary || !AtCap(d, o.r) || d.Held(o.r) < v.OfferCost(o)) continue;
                if (o.g <= gain) continue;
                gain = o.g;
                best = i;
            }
            return best;
        }

        /// <summary>The first thing the current dive brings up. A full primary is what stops the descent.</summary>
        static string VeilPrimary(Dream d)
        {
            var dive = d.Dive;
            if (dive?.bring == null || dive.bring.Count == 0) return null;
            return dive.bring[0].k;
        }

        static bool AtCap(Dream d, string k)
        {
            var r = d.Find(k);
            return r != null && r.m > 0 && r.c >= r.m;
        }

        /// <summary>Any construct that can be paid for, taken before a battle or a muster.
        /// One a tick, so the next price is read after the purchase.
        /// A building at its limit, or one the player cannot see, is left alone.</summary>
        bool TryAnyConstruct(Dream d)
        {
            foreach (var c in d.constructs)
            {
                if (!d.Shown(c) || !CanBuild(d, c) || DependsOnRejected(d, c.requires)) continue;
                d.Build(c);
                Bought(c.n);
                return true;
            }
            return false;
        }

        /// <summary>Takes workers off anything that would spend <paramref name="k"/> before a vision can pour it.</summary>
        void HoldFor(Dream d, string k)
        {
            bool changed = false;
            foreach (var t in d.tasks)
            {
                if (t.w == 0 || !Costs(t.cost, k)) continue;
                t.w = 0;
                changed = true;
            }
            if (d.attendedTaskId != null)
            {
                FocusTask at = null;
                foreach (var t in d.tasks)
                    if (t.id == d.attendedTaskId) { at = t; break; }
                if (at != null && Costs(at.cost, k)) { d.attendedTaskId = null; changed = true; }
            }
            var dive = d.Dive;
            if (dive != null && Costs(dive.spend, k))
            {
                if (dive.w != 0) { dive.w = 0; changed = true; }
                if (d.attendingDive) { d.attendingDive = false; changed = true; }
            }
            if (!changed) return;
            d.Dirty();
        }

        /// <summary>Parts a sounded veil the moment it can be passed.
        /// Depth is what later gates ask for, so it is taken before a purchase or a vision.
        /// One a tick, the same one-way step the gauge offers.</summary>
        bool TryPart(Dream d)
        {
            if (!d.PartVeil()) return false;
            Status = "Parting the veil";
            return true;
        }

        bool TryFork(Dream d)
        {
            var side = ChosenSide(d);
            if (!CanRealize(d, side)) return false;
            d.Realize(side);
            Status = "Choosing " + side.n;
            return true;
        }

        bool TryBuy(Dream d, Aim aim)
        {
            foreach (var r in aim.Revelations)
            {
                if (!CanRealize(d, r)) continue;
                d.Realize(r);
                Bought(r.n);
                return true;
            }

            var scarce = new HashSet<string>();
            foreach (var r in aim.Revelations)
            {
                if (CanRealize(d, r) || r.cost == null) continue;
                foreach (var a in r.cost)
                    if (Saving(d, a.k, a.n)) scarce.Add(a.k);
            }
            foreach (var c in aim.Constructs)
            {
                if (!CanBuild(d, c))
                {
                    if (c.cost != null)
                        foreach (var a in c.cost)
                            if (Saving(d, a.k, a.n)) scarce.Add(a.k);
                    continue;
                }
                if (Spends(c.cost, scarce)) continue;
                d.Build(c);
                Bought(c.n);
                return true;
            }
            return false;
        }

        bool TryChannel(Dream d, Aim aim)
        {
            foreach (var v in aim.Visions)
            {
                if (v.of == null || v.of.Count == 0 || !d.visions.Contains(v)) continue;
                int sel = PickOffer(d, v, aim.Stock);
                if (sel < 0) continue;
                if (v.a && v.sel == sel) continue;
                v.sel = sel;
                v.a = true;
                d.Dirty();
                Status = "Affording " + v.n;
                return true;
            }
            return false;
        }

        bool TryMuster(Dream d, Aim aim)
        {
            if (aim.Muster == null || !d.Muster(aim.Muster)) return false;
            Bought(aim.Muster.n);
            return true;
        }

        /// <summary>A Vision left running from an earlier goal will drink a resource this one is saving.</summary>
        bool TrySilence(Dream d, Aim aim)
        {
            foreach (var v in d.visions)
            {
                if (!v.a || aim.Visions.Contains(v) || v.of == null || v.of.Count == 0) continue;
                int sel = Mathf.Clamp(v.sel, 0, v.of.Count - 1);
                if (!aim.Stock.Contains(v.of[sel].r)) continue;
                v.a = false;
                d.Dirty();
                return true;
            }
            return false;
        }

        /// <summary>A dwelling that can be paid for in under five seconds becomes the whole
        /// priority, so reverie spent on the veil cannot keep the dream at one Oneiri.
        /// It stops at a hundred. The five seconds are real time at the current work
        /// speed, with every Oneiri and attention turned onto the cost.</summary>
        bool TryHouseSoon(Dream d)
        {
            if (d.Exodus || d.OneiriTotal >= HouseUpTo) return false;
            var house = SoonestHouse(d);
            if (house == null) return false;

            if (CanBuild(d, house))
            {
                d.Build(house);
                Bought(house.n);
                return true;
            }

            var aim = new Aim();
            WantConstruct(d, house, house.owned + 1, aim, 0, new HashSet<string>());
            TrySilence(d, aim);
            TryLabor(d, null, aim);
            return true;
        }

        ConstructDef SoonestHouse(Dream d)
        {
            ConstructDef best = null;
            double bestTime = HouseWithin;
            foreach (var c in d.constructs)
            {
                if (d.HousingOf(c) <= 0 || c.AtLimit || (c.once && c.owned > 0)) continue;
                if (!d.AllHold(c.requires) || DependsOnRejected(d, c.requires)) continue;
                double t = HouseSeconds(d, c);
                if (t >= bestTime) continue;
                bestTime = t;
                best = c;
            }
            return best;
        }

        /// <summary>Real seconds to pay for <paramref name="c"/> if labor stops spending and
        /// works the cost down. Passive income counts. A cost above its ceiling cannot
        /// be waited out, so that house is not a short detour.</summary>
        double HouseSeconds(Dream d, ConstructDef c)
        {
            if (c?.cost == null) return 0;
            bool shortAny = false;
            foreach (var a in c.cost)
            {
                if (d.AboveCeiling(a.k, a.n)) return double.PositiveInfinity;
                if (d.Short(a.k, a.n)) shortAny = true;
            }
            if (!shortAny) return 0;
            if (!HouseFits(d, c, HouseWithin)) return double.PositiveInfinity;
            double lo = 0, hi = HouseWithin;
            for (int i = 0; i < 16; i++)
            {
                double mid = (lo + hi) * 0.5;
                if (HouseFits(d, c, mid)) hi = mid;
                else lo = mid;
            }
            return hi;
        }

        bool HouseFits(Dream d, ConstructDef c, double seconds)
        {
            var have = new Dictionary<string, double>();
            var jobs = new Dictionary<string, double>();
            var specs = new Dictionary<string, Supply>();

            bool Require(string k, double n, int depth)
            {
                if (n <= 1e-9) return true;
                if (depth > 12) return false;
                if (!have.ContainsKey(k))
                {
                    var res = d.Find(k);
                    double v = res?.c ?? 0;
                    if (res != null && res.passive > 0)
                    {
                        v += res.passive * seconds;
                        if (res.m > 0) v = Math.Min(res.m, v);
                    }
                    have[k] = v;
                }
                double take = Math.Min(have[k], n);
                have[k] -= take;
                n -= take;
                if (n <= 1e-9) return true;
                if (!TrySupply(d, k, out var supply) || supply.Net <= 0) return false;
                double times = n / supply.Net;
                string id = supply.Dive ? "dive" : supply.Task.id;
                jobs.TryGetValue(id, out double done);
                jobs[id] = done + times;
                if (!specs.ContainsKey(id)) specs[id] = supply;
                if (supply.Cost == null) return true;
                foreach (var a in supply.Cost)
                {
                    if (a.k == k || a.n <= 0) continue;
                    if (!Require(a.k, times * a.n, depth + 1)) return false;
                }
                return true;
            }

            foreach (var a in c.cost)
                if (!Require(a.k, a.n, 0)) return false;

            double labor = 0;
            double scale = d.WorkScale;
            foreach (var kv in jobs)
            {
                var s = specs[kv.Key];
                labor += kv.Value * s.BaseSeconds / (s.Speed * scale);
            }
            return labor <= (d.OneiriTotal + 2) * seconds + 1e-6;
        }

        bool TrySupply(Dream d, string k, out Supply supply)
        {
            supply = default;
            FocusTask best = null;
            double bestNet = 0, bestScore = -1;
            foreach (var t in d.tasks)
            {
                if (!d.AllHold(t.requires) || DependsOnRejected(d, t.requires)) continue;
                if (d.HoldOf(t) == Hold.Full || t.speed <= 0 || t.baseSeconds <= 0) continue;
                double net = AmountOf(t.gain, k) - AmountOf(t.cost, k);
                if (net <= 0) continue;
                double score = net / t.baseSeconds * t.speed;
                if (score <= bestScore) continue;
                bestScore = score;
                best = t;
                bestNet = net;
            }
            if (best != null)
            {
                supply = new Supply
                {
                    Task = best, Net = bestNet, BaseSeconds = best.baseSeconds, Speed = best.speed, Cost = best.cost
                };
                return true;
            }

            var dive = d.Dive;
            if (dive == null || !d.GaugeOpen || dive.AtFull || d.HoldOfDive == Hold.Full) return false;
            if (dive.speed <= 0 || dive.baseSeconds <= 0) return false;
            double brought = AmountOf(d.DiveBring, k) - AmountOf(dive.spend, k);
            if (brought <= 0) return false;
            supply = new Supply
            {
                Dive = true, Net = brought, BaseSeconds = dive.baseSeconds, Speed = dive.speed, Cost = dive.spend
            };
            return true;
        }

        static double AmountOf(List<Amount> list, string k)
        {
            if (list == null) return 0;
            double n = 0;
            foreach (var a in list)
                if (a.k == k) n += a.n;
            return n;
        }

        /// <summary>The first dwelling, once it can be paid for without spending a resource
        /// the current goal is short of. Further ones wait on a real worker cap, which
        /// the authored tasks do not have, or on a count some later goal asks for.</summary>
        bool TryHousing(Dream d, Aim aim)
        {
            if (d.Exodus || d.OneiriFree > 0) return false;
            bool first = d.OneiriTotal == 0 && (aim.Sink || aim.Tasks.Count > 0);
            if (!first && !WorkersCapped(d, aim)) return false;
            foreach (var c in d.constructs)
            {
                if (c.housing <= 0 || !CanBuild(d, c) || DependsOnRejected(d, c.requires)) continue;
                if (Spends(c.cost, aim.Stock)) continue;
                d.Build(c);
                Bought(c.n);
                return true;
            }
            return false;
        }

        /// <summary>Follows the first dwelling until it can be built. The build itself
        /// stays with <see cref="TryHousing"/>, so it cannot spend a resource the
        /// current goal is still short of.</summary>
        void SeekHousing(Dream d, Aim aim, HashSet<string> seen)
        {
            foreach (var c in d.constructs)
            {
                if (c.housing <= 0 || c.owned > 0 || c.AtLimit) continue;
                if (DependsOnRejected(d, c.requires)) continue;
                if (!d.AllHold(c.requires))
                {
                    Name(aim, c.n);
                    WantAll(d, c.requires, aim, 0, seen);
                }
                return;
            }
        }

        static bool WorkersCapped(Dream d, Aim aim)
        {
            bool any = false;
            if (aim.Sink && d.Dive != null && d.Dive.cap > 0)
            {
                any = true;
                if (d.Dive.w < d.Dive.cap) return false;
            }
            foreach (var t in aim.Tasks)
            {
                if (t.cap <= 0) continue;
                any = true;
                if (t.w < t.cap) return false;
            }
            return any;
        }

        void TryLabor(Dream d, string failing, Aim aim)
        {
            bool seats = aim.Sink || aim.Tasks.Count > 0;
            if (!seats)
            {
                if (aim.Visions.Count > 0)
                    Status = "Affording " + aim.Visions[0].n;
                if (!Marching() && !Productive(d, aim))
                    Pause(d, string.IsNullOrEmpty(aim.Blocker) ? Pretty(d, failing) : aim.Blocker);
                return;
            }

            string name = !string.IsNullOrEmpty(aim.AffordName) ? aim.AffordName : Pretty(d, failing);
            Status = aim.Sink && aim.Tasks.Count == 0 ? "Sinking the veil" : "Affording " + name;

            Spread(d, aim);
            if (!Productive(d, aim) && !Marching())
                Pause(d, string.IsNullOrEmpty(aim.Blocker) ? name : aim.Blocker);
        }

        void Bought(string name)
        {
            Status = "Affording " + name;
        }

        // ---- what the next place is waiting on --------------------------------

        void Want(Dream d, string cond, Aim aim, int depth, HashSet<string> seen)
        {
            if (string.IsNullOrWhiteSpace(cond) || depth > Chain || d.Holds(cond) || !seen.Add(cond)) return;
            var c = Parse(cond);
            switch (c.Head)
            {
                case "parted":
                case "fathoms":
                case "sunk":
                    WantDepth(d, aim, depth, seen);
                    return;
                case "chose":
                    WantRevelation(d, ChosenSide(d), aim, depth, seen);
                    return;
                case "rev":
                    WantRevelation(d, FindRev(d, c.Id), aim, depth, seen);
                    return;
                case "vision":
                    WantVision(d, d.FindVision(c.Id), 1, aim, depth, seen);
                    return;
                case "vdone":
                    WantVision(d, d.FindVision(c.Id), (int)c.N, aim, depth, seen);
                    return;
                case "built":
                    WantConstruct(d, FindConstruct(d, c.Id), 1, aim, depth, seen);
                    return;
                case "owned":
                    WantConstruct(d, FindConstruct(d, c.Id), c.Compared ? c.N : 1, aim, depth, seen);
                    return;
                case "max":
                    WantFill(d, c.Id, aim, depth, seen);
                    return;
                case "got":
                    WantResource(d, c.Id, 1, aim, depth, seen);
                    return;
                case "held":
                    WantResource(d, c.Id, c.N, aim, depth, seen);
                    return;
                case "zero":
                    if (d.Held(c.Id) > 0) WantSpend(d, c.Id, aim, depth, seen);
                    return;
                case "done":
                    WantTask(d, c.Id, aim, depth, seen);
                    return;
                case "won":
                    WantWin(d, c, aim, depth, seen);
                    return;
                case "lost":
                    if (string.IsNullOrEmpty(aim.Blocker)) aim.Blocker = "a defeat";
                    return;
                case "maxed":
                case "maxedall":
                    WantGrounds(d, aim);
                    return;
                default:
                    WantUnlock(d, cond.Trim(), aim, depth, seen);
                    return;
            }
        }

        void WantDepth(Dream d, Aim aim, int depth, HashSet<string> seen)
        {
            if (!seen.Add("depth"))
            {
                // A held dive is not labor. Marking it as a seat anyway is how a full
                // purse gets reported as a card that is still twenty veils away.
                if (d.GaugeOpen && d.HoldOfDive == Hold.None) aim.Sink = true;
                return;
            }
            if (!d.GaugeOpen)
            {
                WantUnlock(d, "col:gauge", aim, depth + 1, seen);
                return;
            }
            if (d.HoldOfDive == Hold.Short)
            {
                var dive = d.Dive;
                if (dive != null) WantBill(d, dive.spend, aim, depth, seen);
                return;
            }
            if (d.HoldOfDive == Hold.Full)
            {
                var dive = d.Dive;
                if (dive?.bring != null && dive.bring.Count > 0)
                    WantSpend(d, dive.bring[0].k, aim, depth, seen);
                return;
            }
            aim.Sink = true;
        }

        void WantRevelation(Dream d, RevelationDef r, Aim aim, int depth, HashSet<string> seen)
        {
            if (r == null) { Block(aim, "a realization"); return; }
            if (r.realized || d.Withdrawn(r)) return;
            if (Rejected(d, r)) { Block(aim, r.n); return; }
            if (!d.AllHold(r.requires))
            {
                Name(aim, r.n);
                WantAll(d, r.requires, aim, depth, seen);
                return;
            }
            aim.AddRev(r);
            Name(aim, r.n);
            WantBill(d, r.cost, aim, depth, seen);
        }

        void WantConstruct(Dream d, ConstructDef c, double atLeast, Aim aim, int depth, HashSet<string> seen)
        {
            if (c == null) { Block(aim, "a construct"); return; }
            if (DependsOnRejected(d, c.requires)) { Block(aim, c.n); return; }
            if (c.once && c.owned > 0) return;
            if (c.AtLimit || (atLeast > 0 && c.owned >= atLeast)) return;
            if (!d.AllHold(c.requires))
            {
                Name(aim, c.n);
                WantAll(d, c.requires, aim, depth, seen);
                return;
            }
            aim.AddConstruct(c);
            Name(aim, c.n);
            WantBill(d, c.cost, aim, depth, seen);
        }

        void WantVision(Dream d, VisionDef v, int times, Aim aim, int depth, HashSet<string> seen)
        {
            if (v == null) { Block(aim, "a vision"); return; }
            if (times < 1) times = 1;
            if (v.done >= times) return;
            if (DependsOnRejected(d, v.requires)) { Block(aim, v.n); return; }
            if (!d.AllHold(v.requires))
            {
                Name(aim, v.n);
                WantAll(d, v.requires, aim, depth, seen);
                return;
            }
            if (!d.visions.Contains(v)) { Block(aim, v.n); return; }
            int sel = v.of == null || v.of.Count == 0 ? 0 : PickOffer(d, v, aim.Stock);
            if (sel < 0) { Block(aim, v.n); return; }
            aim.AddVision(v);
            Name(aim, v.n);
            if (v.of == null || v.of.Count == 0) return;
            var offer = v.of[Mathf.Clamp(sel, 0, v.of.Count - 1)];
            double cost = v.OfferCost(offer);
            if (d.AboveCeiling(offer.r, cost)) WantCap(d, offer.r, aim, depth + 1, seen);
            else if (d.Held(offer.r) < cost)
            {
                aim.Stock.Add(offer.r);
                WantResource(d, offer.r, cost, aim, depth + 1, seen);
            }
        }

        void WantTask(Dream d, string id, Aim aim, int depth, HashSet<string> seen)
        {
            FocusTask t = null;
            foreach (var task in d.tasks) if (task.id == id) { t = task; break; }
            if (t == null) { Block(aim, id); return; }
            if (DependsOnRejected(d, t.requires)) { Block(aim, t.n); return; }
            if (!d.AllHold(t.requires))
            {
                Name(aim, t.n);
                WantAll(d, t.requires, aim, depth, seen);
                return;
            }
            Name(aim, t.n);
            if (d.HoldOf(t) == Hold.Short) WantBill(d, t.cost, aim, depth, seen);
            else if (d.HoldOf(t) != Hold.Full) aim.AddTask(t);
        }

        void WantFill(Dream d, string id, Aim aim, int depth, HashSet<string> seen)
        {
            var res = d.Find(id);
            if (res == null) { Block(aim, id); return; }
            if (res.m > 0 && res.c >= res.m) return;
            aim.Stock.Add(id);
            Name(aim, res.n);
            WantResource(d, id, res.m > 0 ? res.m : 1, aim, depth, seen);
        }

        void WantWin(Dream d, Clause c, Aim aim, int depth, HashSet<string> seen)
        {
            RoadLocation place = null;
            if (!c.Compared)
                foreach (var l in d.road) if (l.k == c.Id) { place = l; break; }
            if (place != null && place.won) return;
            var next = d.NextPlace;
            if (next == null) { Block(aim, place != null ? place.n : "the road"); return; }
            if (place != null && place != next)
            {
                string fail = FirstFailing(d, next);
                if (fail != null) Want(d, fail, aim, depth + 1, seen);
                else WantBattle(d, next, aim, depth + 1, seen);
                return;
            }
            WantBattle(d, next, aim, depth + 1, seen);
        }

        void WantBattle(Dream d, RoadLocation place, Aim aim, int depth, HashSet<string> seen)
        {
            if (place == null || depth > Chain || !seen.Add("battle:" + place.k)) return;
            Name(aim, place.n);
            aim.Chance = Odds.Chance(d.Army, place.en);
            if (aim.Chance >= FightAt) return;

            var unit = BestMuster(d, out bool affordable);
            if (unit != null)
            {
                Name(aim, unit.n);
                var cost = d.MusterCost(unit);
                if (affordable) { aim.Muster = unit; return; }
                bool ceiling = false;
                if (cost != null)
                    foreach (var a in cost)
                        if (d.AboveCeiling(a.k, a.n)) { WantCap(d, a.k, aim, depth + 1, seen); ceiling = true; }
                if (!ceiling) WantBill(d, cost, aim, depth, seen);
                return;
            }

            var prospect = Prospect(d);
            if (prospect == null) { Block(aim, "an army"); return; }
            Name(aim, prospect.n);
            WantAll(d, prospect.requires, aim, depth, seen);
        }

        void WantResource(Dream d, string k, double n, Aim aim, int depth, HashSet<string> seen)
        {
            if (string.IsNullOrEmpty(k) || depth > Chain) return;
            if (d.Held(k) >= n && !d.AboveCeiling(k, n)) return;
            if (!seen.Add("res:" + k)) return;
            if (d.AboveCeiling(k, n)) { WantCap(d, k, aim, depth + 1, seen); return; }

            var task = Producer(d, k);
            if (task != null)
            {
                if (d.HoldOf(task) == Hold.Short)
                {
                    if (task.cost != null)
                        foreach (var a in task.cost)
                            if (a.k != k && d.Short(a.k, a.n))
                                WantResource(d, a.k, a.n, aim, depth + 1, seen);
                    return;
                }
                aim.AddTask(task);
                Name(aim, d.Find(k)?.n ?? task.n);
                return;
            }

            if (DiveBrings(d, k))
            {
                WantDepth(d, aim, depth + 1, seen);
                return;
            }

            foreach (var t in d.tasks)
            {
                if (!Gains(t, k) || d.AllHold(t.requires) || DependsOnRejected(d, t.requires)) continue;
                Name(aim, t.n);
                WantAll(d, t.requires, aim, depth, seen);
                return;
            }

            // Already arriving on its own. The dive can spend it as soon as a whole one is held.
            var res = d.Find(k);
            if (res != null && res.passive > 0) { Name(aim, res.n); return; }

            // A rate with no task behind it comes from a finished vision. Dread starts that
            // way, and the vision stays shut until lucidity can pay for the revelation
            // that offers it. A card that itself asks for a deeper veil is not a way through.
            VisionDef income = null;
            foreach (var v in d.visions)
            {
                if (v.done > 0 || !Rates(v.effects, k) || DependsOnRejected(d, v.requires)) continue;
                if (WaitsOnDepth(d, v.requires)) continue;
                if (d.AllHold(v.requires)) { income = v; break; }
                if (income == null) income = v;
            }
            if (income != null)
            {
                WantVision(d, income, 1, aim, depth, seen);
                return;
            }
            foreach (var c in d.constructs)
            {
                if (!Rates(c.effects, k) || c.AtLimit || (c.once && c.owned > 0)) continue;
                if (DependsOnRejected(d, c.requires) || WaitsOnDepth(d, c.requires)) continue;
                WantConstruct(d, c, 1, aim, depth, seen);
                return;
            }
            foreach (var r in d.revelations)
            {
                if (r.realized || d.Withdrawn(r) || Rejected(d, r) || !Rates(r.effects, k)) continue;
                if (WaitsOnDepth(d, r.requires)) continue;
                WantRevelation(d, r, aim, depth, seen);
                return;
            }

            Block(aim, res != null ? res.n : k);
        }

        /// <summary>The purse is full, so the dive is standing still. Spend the resource
        /// on something that can be done now. A reservoir that spends it and raises the
        /// ceiling comes before a task whose card is still many veils away: following
        /// that card asks the dive to move, which is the thing the full purse forbids.</summary>
        void WantSpend(Dream d, string k, Aim aim, int depth, HashSet<string> seen)
        {
            if (!seen.Add("spend:" + k)) return;
            RevelationDef owed = null;
            foreach (var r in d.revelations)
            {
                if (r.Choice || r.realized || d.Withdrawn(r) || Rejected(d, r)) continue;
                if (!Costs(r.cost, k) || !d.AllHold(r.requires) || PricedPastCeiling(d, r.cost, k)) continue;
                if (!Payable(d, r.cost)) { if (owed == null) owed = r; continue; }
                TakeRevelation(d, r, aim, depth, seen);
                return;
            }

            var build = SpendConstruct(d, k, true, true) ?? SpendConstruct(d, k, false, true);
            if (build == null)
                build = SpendConstruct(d, k, true, false) ?? SpendConstruct(d, k, false, false);
            if (build != null)
            {
                aim.AddConstruct(build);
                Name(aim, build.n);
                WantBill(d, build.cost, aim, depth, seen);
                return;
            }
            if (owed != null)
            {
                TakeRevelation(d, owed, aim, depth, seen);
                return;
            }

            foreach (var t in d.tasks)
            {
                if (!Costs(t.cost, k) || !d.AllHold(t.requires) || DependsOnRejected(d, t.requires)) continue;
                if (d.HoldOf(t) == Hold.Full) continue;
                Name(aim, t.n);
                if (d.HoldOf(t) == Hold.Short) WantBill(d, t.cost, aim, depth, seen);
                else aim.AddTask(t);
                return;
            }
            foreach (var t in d.tasks)
            {
                if (!Costs(t.cost, k) || d.AllHold(t.requires) || DependsOnRejected(d, t.requires)) continue;
                if (WaitsOnDepth(d, t.requires)) continue;
                WantAll(d, t.requires, aim, depth, seen);
                return;
            }
            Block(aim, d.Find(k)?.n ?? k);
        }

        void TakeRevelation(Dream d, RevelationDef r, Aim aim, int depth, HashSet<string> seen)
        {
            aim.AddRev(r);
            Name(aim, r.n);
            WantBill(d, r.cost, aim, depth, seen);
        }

        ConstructDef SpendConstruct(Dream d, string k, bool raising, bool payable)
        {
            foreach (var c in d.constructs)
            {
                if (c.AtLimit || (c.once && c.owned > 0)) continue;
                if (!Costs(c.cost, k) || !d.AllHold(c.requires) || DependsOnRejected(d, c.requires)) continue;
                if (PricedPastCeiling(d, c.cost, k)) continue;
                if (payable != Payable(d, c.cost)) continue;
                if (raising && !Raises(c.effects, k)) continue;
                return c;
            }
            return null;
        }

        /// <summary>True when meeting <paramref name="reqs"/> still needs the dive to go
        /// deeper. Used while the dive is held, so a card behind that depth is not a way
        /// to unstick it.</summary>
        bool WaitsOnDepth(Dream d, List<string> reqs) => WaitsOnDepth(d, reqs, new HashSet<string>());

        bool WaitsOnDepth(Dream d, List<string> reqs, HashSet<string> walked)
        {
            if (reqs == null) return false;
            foreach (var req in reqs)
            {
                if (d.Holds(req)) continue;
                var c = Parse(req);
                if (c.Head == "parted" || c.Head == "fathoms" || c.Head == "sunk") return true;
                if (c.Head != "rev" || !walked.Add("rev:" + c.Id)) continue;
                var rev = FindRev(d, c.Id);
                if (rev != null && !rev.realized && !d.Withdrawn(rev) && WaitsOnDepth(d, rev.requires, walked))
                    return true;
            }
            return false;
        }

        static bool Payable(Dream d, List<Amount> cost)
        {
            if (cost == null) return true;
            foreach (var a in cost)
                if (d.Short(a.k, a.n) || d.AboveCeiling(a.k, a.n)) return false;
            return true;
        }

        static bool PricedPastCeiling(Dream d, List<Amount> cost, string k)
        {
            if (cost == null) return false;
            foreach (var a in cost)
                if (a.k == k && d.AboveCeiling(a.k, a.n)) return true;
            return false;
        }

        void WantCap(Dream d, string k, Aim aim, int depth, HashSet<string> seen)
        {
            if (depth > Chain || !seen.Add("cap:" + k)) return;
            foreach (var c in d.constructs)
            {
                if (!Raises(c.effects, k) || c.AtLimit || (c.once && c.owned > 0)) continue;
                if (DependsOnRejected(d, c.requires)) continue;
                // One standing copy is not enough while the bill is still over the ceiling.
                WantConstruct(d, c, c.owned + 1, aim, depth, seen);
                return;
            }
            foreach (var r in d.revelations)
            {
                if (r.realized || d.Withdrawn(r) || Rejected(d, r) || !Raises(r.effects, k)) continue;
                WantRevelation(d, r, aim, depth, seen);
                return;
            }
            Block(aim, d.Find(k)?.n ?? k);
        }

        void WantUnlock(Dream d, string id, Aim aim, int depth, HashSet<string> seen)
        {
            if (depth > Chain || d.unlocks.Has(id) || !seen.Add("un:" + id)) return;
            foreach (var rule in d.rules)
            {
                if (rule.grants == null || !rule.grants.Contains(id) || DependsOnRejected(d, rule.when)) continue;
                WantAll(d, rule.when, aim, depth, seen);
                return;
            }
            foreach (var c in d.constructs)
            {
                if (c.grants == null || !c.grants.Contains(id) || DependsOnRejected(d, c.requires)) continue;
                WantConstruct(d, c, 1, aim, depth, seen);
                return;
            }
            foreach (var r in d.revelations)
            {
                if (r.grants == null || !r.grants.Contains(id) || Rejected(d, r)) continue;
                WantRevelation(d, r, aim, depth, seen);
                return;
            }
            foreach (var v in d.visions)
            {
                if (v.grants == null || !v.grants.Contains(id)) continue;
                WantVision(d, v, 1, aim, depth, seen);
                return;
            }
            foreach (var v in d.visionsDone)
            {
                if (v.grants == null || !v.grants.Contains(id)) continue;
                WantVision(d, v, Math.Max(1, v.done), aim, depth, seen);
                return;
            }
            foreach (var l in d.road)
            {
                if (l.grants == null || !l.grants.Contains(id)) continue;
                Want(d, "won:" + l.k, aim, depth + 1, seen);
                return;
            }
            foreach (var v in d.veils)
            {
                if (v.grants == null || !v.grants.Contains(id)) continue;
                WantDepth(d, aim, depth + 1, seen);
                return;
            }
            Block(aim, Pretty(d, id));
        }

        void WantGrounds(Dream d, Aim aim)
        {
            foreach (var c in d.constructs)
            {
                if (c.once || c.most <= 0 || c.AtLimit || !d.AllHold(c.requires)) continue;
                if (DependsOnRejected(d, c.requires)) continue;
                aim.AddConstruct(c);
            }
            if (aim.Constructs.Count == 0) Block(aim, "the grounds");
        }

        void WantBill(Dream d, List<Amount> cost, Aim aim, int depth, HashSet<string> seen)
        {
            if (cost == null) return;
            foreach (var a in cost)
            {
                if (d.AboveCeiling(a.k, a.n)) WantCap(d, a.k, aim, depth + 1, seen);
                else if (d.Short(a.k, a.n))
                {
                    aim.Stock.Add(a.k);
                    WantResource(d, a.k, a.n, aim, depth + 1, seen);
                }
            }
        }

        void WantAll(Dream d, List<string> reqs, Aim aim, int depth, HashSet<string> seen)
        {
            if (reqs == null) return;
            foreach (var r in reqs)
                if (!d.Holds(r)) Want(d, r, aim, depth + 1, seen);
        }

        // ---- labor -------------------------------------------------------------

        /// <summary>Seats the Oneiri for this goal on every tick, including a tick spent on a purchase.
        /// A saved pile otherwise stays where it was, because a revelation or a building
        /// returns before labor would have moved anyone.</summary>
        void Spread(Dream d, Aim aim)
        {
            if (d == null) return;
            Assign(d, aim ?? new Aim());
        }

        /// <summary>Binds Oneiri for the goal, with no focus holding more than half of them.
        /// The goal's focus is filled first, up to that half, because that is the work that
        /// moves the dream. Everyone left is split evenly across every other shown focus
        /// and the dive, including one whose purse is already full.</summary>
        void Assign(Dream d, Aim aim)
        {
            var priority = new List<Seat>();
            if (aim.Sink && d.Dive != null) priority.Add(new Seat { Dive = true, Weight = 1 });
            foreach (var t in aim.Tasks)
                priority.Add(new Seat { Task = t, Weight = Math.Max(1, Shortfall(d, t, aim)) });
            priority.Sort((a, b) => b.Weight.CompareTo(a.Weight));

            int total = d.OneiriTotal;
            int half = total <= 1 ? total : total / 2;
            bool hasLead = priority.Count > 0;
            var lead = hasLead ? priority[0] : default;
            string leadId = hasLead && !lead.Dive ? lead.Task?.id : null;
            var others = new List<Seat>();
            // Every focus on the board takes a share, full purse included. The dive is
            // one of those places whenever the gauge is open.
            if (d.Dive != null && d.GaugeOpen && !(hasLead && lead.Dive))
                others.Add(new Seat { Dive = true, Weight = 1 });
            foreach (var t in d.tasks)
            {
                if (t == null || t.id == leadId || !d.Shown(t)) continue;
                others.Add(new Seat { Task = t, Weight = 1 });
            }
            if (!hasLead && others.Count == 0) return;

            int pool = total;
            int leadGive = 0;
            if (hasLead)
            {
                int leadCap = others.Count > 0 ? half : total;
                leadGive = Math.Min(pool, Math.Min(leadCap, Room(d, lead)));
                pool -= leadGive;
            }

            var give = new int[others.Count];
            if (others.Count > 0 && pool > 0)
            {
                // The same count on every task. A remainder that will not divide
                // is handed out one apiece, so the counts stay within one of each other.
                int share = pool / others.Count;
                int extra = pool % others.Count;
                for (int i = 0; i < others.Count; i++)
                {
                    int n = share + (i < extra ? 1 : 0);
                    int room = Math.Min(half, Room(d, others[i]));
                    if (n > room) n = room;
                    give[i] = n;
                    pool -= n;
                }
                while (pool > 0)
                {
                    bool placed = false;
                    for (int i = 0; i < others.Count && pool > 0; i++)
                    {
                        int room = Math.Min(half, Room(d, others[i])) - give[i];
                        if (room <= 0) continue;
                        give[i] += 1;
                        pool -= 1;
                        placed = true;
                    }
                    if (!placed) break;
                }
            }

            var want = new Dictionary<string, int>();
            int wantDive = hasLead && lead.Dive ? leadGive : 0;
            if (hasLead && !lead.Dive && lead.Task != null) want[lead.Task.id] = leadGive;
            for (int i = 0; i < others.Count; i++)
            {
                if (others[i].Dive) wantDive = give[i];
                else if (others[i].Task != null) want[others[i].Task.id] = give[i];
            }

            bool changed = false;
            foreach (var t in d.tasks)
            {
                int w = want.TryGetValue(t.id, out int n) ? n : 0;
                if (t.w == w) continue;
                t.w = w;
                changed = true;
            }
            var dive = d.Dive;
            if (dive != null && dive.w != wantDive)
            {
                dive.w = wantDive;
                changed = true;
            }

            if (!hasLead) { if (changed) d.Dirty(); return; }
            bool attendDive = lead.Dive;
            string attend = attendDive || lead.Task == null ? null : lead.Task.id;
            if (d.attendingDive != attendDive || d.attendedTaskId != attend)
            {
                d.attendingDive = attendDive;
                d.attendedTaskId = attend;
                changed = true;
            }
            if (changed) d.Dirty();
        }

        static int Room(Dream d, Seat s)
        {
            if (s.Dive) return d.Dive != null && d.Dive.cap > 0 ? d.Dive.cap : int.MaxValue;
            return s.Task != null && s.Task.cap > 0 ? s.Task.cap : int.MaxValue;
        }

        static double Shortfall(Dream d, FocusTask t, Aim aim)
        {
            double n = 0;
            if (t.gain == null) return 1;
            foreach (var a in t.gain)
            {
                if (!aim.Stock.Contains(a.k)) continue;
                var res = d.Find(a.k);
                double gap = res == null ? 1 : Math.Max(0, (res.m > 0 ? res.m : res.c + 1) - res.c);
                n += gap;
            }
            return n;
        }

        bool Productive(Dream d, Aim aim)
        {
            if (aim.Sink && DiveRuns(d)) return true;
            foreach (var t in aim.Tasks)
                if (TaskRuns(d, t)) return true;
            foreach (var id in aim.Stock)
            {
                var r = d.Find(id);
                if (r != null && r.passive > 0 && (r.m <= 0 || r.c < r.m)) return true;
            }
            foreach (var v in aim.Visions)
                if (v.a && OfferPayable(d, v)) return true;
            return false;
        }

        static bool DiveRuns(Dream d)
        {
            var dive = d.Dive;
            if (dive == null || !d.GaugeOpen || d.HoldOfDive != Hold.None) return false;
            if (dive.AtFull) return false;
            if (dive.w <= 0 && !d.attendingDive) return false;
            return !double.IsInfinity(dive.Period(d.attendingDive));
        }

        static bool TaskRuns(Dream d, FocusTask t)
        {
            if (t == null || !d.AllHold(t.requires) || d.HoldOf(t) != Hold.None) return false;
            if (t.w <= 0 && d.attendedTaskId != t.id) return false;
            return !double.IsInfinity(t.Period(d.attendedTaskId == t.id));
        }

        // ---- the fork, and what a purchase is allowed to be -------------------

        RevelationDef ChosenSide(Dream d)
        {
            string key = ForkKey;
            foreach (var r in d.revelations)
                if (r.Choice && r.k == key) return r;
            foreach (var r in d.revelations)
                if (r.Choice && r.k == DefaultFork) return r;
            foreach (var r in d.revelations)
                if (r.Choice) return r;
            return null;
        }

        bool Rejected(Dream d, RevelationDef r)
        {
            if (r == null || !r.Choice) return false;
            var side = ChosenSide(d);
            return side == null || r.k != side.k;
        }

        bool DependsOnRejected(Dream d, List<string> requires)
        {
            if (requires == null) return false;
            foreach (var r in d.revelations)
            {
                if (!r.Choice || !Rejected(d, r)) continue;
                if (requires.Contains("rev:" + r.k)) return true;
            }
            return false;
        }

        bool CanRealize(Dream d, RevelationDef r)
        {
            if (r == null || r.realized || d.Withdrawn(r) || Rejected(d, r)) return false;
            if (!d.AllHold(r.requires)) return false;
            return d.Judge(r.cost) == Refusal.None;
        }

        static bool CanBuild(Dream d, ConstructDef c)
        {
            if (c == null || (c.once && c.owned > 0) || c.AtLimit) return false;
            if (!d.AllHold(c.requires)) return false;
            return d.Judge(c.cost) == Refusal.None;
        }

        UnitDef BestMuster(Dream d, out bool affordable)
        {
            affordable = false;
            UnitDef best = null, paid = null;
            double bestScore = -1, paidScore = -1;
            foreach (var u in d.units)
            {
                if (!d.AllHold(u.requires) || DependsOnRejected(d, u.requires)) continue;
                var cost = d.MusterCost(u);
                if (!EverPayable(d, cost)) continue;
                double sum = 0;
                if (cost != null) foreach (var a in cost) sum += a.n;
                double score = u.p / Math.Max(1.0, sum);
                if (score > bestScore) { bestScore = score; best = u; }
                if (d.Judge(cost) == Refusal.None && score > paidScore)
                {
                    paidScore = score;
                    paid = u;
                }
            }
            if (paid != null) { affordable = true; return paid; }
            return best;
        }

        /// <summary>A price the purse can reach, or one a building or card can still lift the
        /// ceiling for. A full purse with nothing left to raise it will never pay, so that
        /// soldier is not a way to grow the army.</summary>
        bool EverPayable(Dream d, List<Amount> cost)
        {
            if (cost == null) return true;
            foreach (var a in cost)
            {
                if (d.PastReach(a.k, a.n)) return false;
                if (d.AboveCeiling(a.k, a.n) && !CanRaise(d, a.k)) return false;
            }
            return true;
        }

        bool CanRaise(Dream d, string k)
        {
            foreach (var c in d.constructs)
            {
                if (!Raises(c.effects, k) || c.AtLimit || (c.once && c.owned > 0)) continue;
                if (DependsOnRejected(d, c.requires)) continue;
                return true;
            }
            foreach (var r in d.revelations)
            {
                if (r.realized || d.Withdrawn(r) || Rejected(d, r) || !Raises(r.effects, k)) continue;
                return true;
            }
            return false;
        }

        UnitDef Prospect(Dream d)
        {
            UnitDef best = null;
            int missing = int.MaxValue;
            foreach (var u in d.units)
            {
                if (d.AllHold(u.requires) || DependsOnRejected(d, u.requires)) continue;
                int n = 0;
                if (u.requires != null)
                    foreach (var r in u.requires)
                        if (!d.Holds(r)) n++;
                if (n >= missing) continue;
                missing = n;
                best = u;
            }
            return best;
        }

        static FocusTask Producer(Dream d, string k)
        {
            FocusTask best = null;
            double bestRate = -1;
            foreach (var t in d.tasks)
            {
                if (!Gains(t, k) || !d.AllHold(t.requires) || d.HoldOf(t) == Hold.Full) continue;
                double gained = 0;
                if (t.gain != null)
                    foreach (var a in t.gain)
                        if (a.k == k) gained += a.n;
                double rate = gained / Math.Max(0.1, t.baseSeconds);
                if (d.HoldOf(t) == Hold.Short) rate *= 0.01;
                if (rate <= bestRate) continue;
                bestRate = rate;
                best = t;
            }
            return best;
        }

        static int PickOffer(Dream d, VisionDef v, HashSet<string> stock)
        {
            int payable = -1, free = -1;
            double payableGain = -1, freeGain = -1;
            for (int i = 0; i < v.of.Count; i++)
            {
                var o = v.of[i];
                if (v.rep && d.PastReach(o.r, v.OfferCost(o))) continue;
                bool scarce = stock != null && stock.Contains(o.r);
                if (!scarce && o.g > freeGain) { freeGain = o.g; free = i; }
                if (!scarce && d.Held(o.r) >= v.OfferCost(o) && o.g > payableGain)
                {
                    payableGain = o.g;
                    payable = i;
                }
            }
            if (payable >= 0) return payable;
            if (free >= 0) return free;
            return v.rep ? -1 : 0;
        }

        static bool OfferPayable(Dream d, VisionDef v)
        {
            if (!v.a || v.of == null || v.of.Count == 0) return false;
            int sel = Mathf.Clamp(v.sel, 0, v.of.Count - 1);
            return d.Held(v.of[sel].r) >= v.OfferCost(v.of[sel]);
        }

        // ---- small reads -------------------------------------------------------

        static string FirstFailing(Dream d, RoadLocation place)
        {
            if (place?.requires == null) return null;
            foreach (var r in place.requires)
                if (!string.IsNullOrWhiteSpace(r) && !d.Holds(r)) return r;
            return null;
        }

        static RevelationDef FindRev(Dream d, string k)
        {
            foreach (var r in d.revelations) if (r.k == k) return r;
            return null;
        }

        static ConstructDef FindConstruct(Dream d, string g)
        {
            foreach (var c in d.constructs) if (c.g == g) return c;
            return null;
        }

        static bool DiveBrings(Dream d, string k)
        {
            var bring = d.DiveBring;
            if (bring == null) return false;
            foreach (var a in bring) if (a.k == k && a.n > 0) return true;
            return false;
        }

        static bool Gains(FocusTask t, string k)
        {
            if (t?.gain == null) return false;
            foreach (var a in t.gain) if (a.k == k && a.n > 0) return true;
            return false;
        }

        static bool Costs(List<Amount> cost, string k)
        {
            if (cost == null) return false;
            foreach (var a in cost) if (a.k == k && a.n > 0) return true;
            return false;
        }

        /// <summary>A purse being filled toward a bill it can actually hold.
        /// A cost above the ceiling is always short, and saving cannot close it:
        /// the way through is a building that spends some of that resource to raise the ceiling.</summary>
        static bool Saving(Dream d, string k, double n) => d.Short(k, n) && !d.AboveCeiling(k, n);

        static bool Spends(List<Amount> cost, HashSet<string> keys)
        {
            if (cost == null || keys == null || keys.Count == 0) return false;
            foreach (var a in cost) if (keys.Contains(a.k)) return true;
            return false;
        }

        static bool Rates(List<Effect> effects, string k)
        {
            if (effects == null) return false;
            foreach (var e in effects)
                if (e.kind == Fx.Rate && e.of == k && e.n > 0) return true;
            return false;
        }

        static bool Raises(List<Effect> effects, string k)
        {
            if (effects == null) return false;
            foreach (var e in effects)
                if ((e.kind == Fx.Cap || e.kind == Fx.CapPct) && e.of == k && e.n > 0) return true;
            return false;
        }

        static void Name(Aim aim, string n)
        {
            if (string.IsNullOrEmpty(aim.AffordName) && !string.IsNullOrEmpty(n)) aim.AffordName = n;
        }

        static void Block(Aim aim, string n)
        {
            if (string.IsNullOrEmpty(aim.Blocker)) aim.Blocker = n;
        }

        string Pretty(Dream d, string cond)
        {
            if (string.IsNullOrEmpty(cond)) return "the road";
            var c = Parse(cond);
            switch (c.Head)
            {
                case "chose":
                    var side = ChosenSide(d);
                    return side != null ? side.n : "the fork";
                case "rev":
                    return FindRev(d, c.Id)?.n ?? c.Id ?? cond;
                case "vision":
                case "vdone":
                    return d.FindVision(c.Id)?.n ?? c.Id ?? cond;
                case "owned":
                case "built":
                    return FindConstruct(d, c.Id)?.n ?? c.Id ?? cond;
                case "held":
                case "max":
                case "got":
                case "zero":
                    return d.Find(c.Id)?.n ?? c.Id ?? cond;
                case "parted":
                case "fathoms":
                case "sunk":
                    return "a deeper veil";
                case "won":
                    if (c.Id == null) return "the road";
                    foreach (var l in d.road) if (l.k == c.Id) return l.n;
                    return "the road";
                case "done":
                    foreach (var t in d.tasks) if (t.id == c.Id) return t.n;
                    return c.Id ?? cond;
                default:
                    return cond;
            }
        }

        static Clause Parse(string cond)
        {
            var c = new Clause();
            if (string.IsNullOrWhiteSpace(cond)) return c;
            int at = cond.IndexOf(">=", StringComparison.Ordinal);
            string lhs = at < 0 ? cond.Trim() : cond.Substring(0, at).Trim();
            if (at >= 0 && double.TryParse(cond.Substring(at + 2).Trim(), NumberStyles.Float,
                    CultureInfo.InvariantCulture, out double n))
            {
                c.Compared = true;
                c.N = n;
            }
            int colon = lhs.IndexOf(':');
            c.Head = colon < 0 ? lhs : lhs.Substring(0, colon);
            c.Id = colon < 0 ? null : lhs.Substring(colon + 1);
            return c;
        }

        static string Fingerprint(Dream d)
        {
            var b = new StringBuilder();
            b.Append(d.unlocks.Count).Append('|').Append(d.veilIndex).Append('|').Append(d.AtBottom ? 1 : 0);
            b.Append('|').Append(d.veil != null ? d.veil.sunk : 0).Append('|').Append(d.fathomsTotal);
            b.Append('|').Append(d.Army).Append('|');
            foreach (var r in d.resources) b.Append(r.c).Append(',');
            b.Append('|');
            foreach (var c in d.constructs) b.Append(c.owned).Append(',');
            b.Append('|');
            foreach (var v in d.visions) b.Append(v.done).Append(':').Append(v.p).Append(',');
            return b.ToString();
        }

        static AssaultView FindAssault()
        {
            var all = UnityEngine.Object.FindObjectsByType<AssaultView>(FindObjectsInactive.Include);
            AssaultView asleep = null;
            foreach (var v in all)
            {
                if (v == null || !v.gameObject.scene.IsValid() || !v.gameObject.scene.isLoaded) continue;
                if (v.isActiveAndEnabled) return v;
                asleep = v;
            }
            return asleep;
        }

        static bool Marching()
        {
            var view = FindAssault();
            return view != null && view.Marching;
        }

        struct Clause
        {
            public string Head, Id;
            public bool Compared;
            public double N;
        }

        struct Supply
        {
            public bool Dive;
            public FocusTask Task;
            public double Net;
            public double BaseSeconds;
            public double Speed;
            public List<Amount> Cost;
        }

        struct Seat
        {
            public bool Dive;
            public FocusTask Task;
            public double Weight;
        }

        sealed class Aim
        {
            public bool Sink;
            public double Chance;
            public UnitDef Muster;
            public string AffordName, Blocker;
            public readonly List<FocusTask> Tasks = new List<FocusTask>();
            public readonly List<RevelationDef> Revelations = new List<RevelationDef>();
            public readonly List<ConstructDef> Constructs = new List<ConstructDef>();
            public readonly List<VisionDef> Visions = new List<VisionDef>();
            public readonly HashSet<string> Stock = new HashSet<string>();

            public void AddTask(FocusTask t) { if (t != null && !Tasks.Contains(t)) Tasks.Add(t); }
            public void AddRev(RevelationDef r) { if (r != null && !Revelations.Contains(r)) Revelations.Add(r); }
            public void AddConstruct(ConstructDef c) { if (c != null && !Constructs.Contains(c)) Constructs.Add(c); }
            public void AddVision(VisionDef v) { if (v != null && !Visions.Contains(v)) Visions.Add(v); }
        }
    }
}
