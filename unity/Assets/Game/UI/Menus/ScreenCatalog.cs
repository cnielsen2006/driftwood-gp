// Registry of all menu screens + debug helpers used by the launch options (-screen <name>, -script "...") and the PlayMode tests.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace DriftwoodGP.Menus
{
    public static class ScreenCatalog
    {
        public static readonly string[] Names = { "title", "mode", "settings", "tracks", "tt", "select", "garage", "cups", "difficulty", "cupIntro", "cupStandings", "cupPodium" };

        public static Dictionary<string, MenuScreen> All(MenuSystem sys)
        {
            var d = new Dictionary<string, MenuScreen>();
            Action<string, ScreenBuilder> add = (n, b) => d[n] = new MenuScreen(n, b);
            add("title", TitleScreens.Title); add("mode", TitleScreens.Mode); add("settings", SettingsScreen.Build); add("tracks", TracksScreen.Build);
            add("select", (g, a, c) => SelectScreen.Build(g, a, c, false)); add("garage", (g, a, c) => SelectScreen.Build(g, a, c, true));
            add("cups", ChampionshipScreens.Cups); add("difficulty", ChampionshipScreens.Difficulty); add("cupIntro", ChampionshipScreens.Intro);
            add("cupStandings", ChampionshipScreens.Standings); add("cupPodium", ChampionshipScreens.Podium);
            return d;
        }

        public static bool IsMenuScreen(string n) { return n != null && Array.IndexOf(Names, n) >= 0; }
    }

    /// <summary>Debug / test helpers: jump straight to any screen with believable state, run headless cup races.</summary>
    public static class MenuDebug
    {
        /// <summary>Show a menu screen by name ("tt" = time-trial track screen), preparing state it needs (cups in progress, ...).</summary>
        public static void ShowScreen(Game g, string name)
        {
            var meta = MenuSystem.Instance.meta;
            switch (name)
            {
                case "tt": meta.draft.mode = "tt"; g.ShowScreen("tracks", new MenuArgs { mode = "tt" }, true); return;
                case "tracks": meta.draft.mode = "quick"; g.ShowScreen("tracks", new MenuArgs { mode = "quick" }, true); return;
                case "difficulty": meta.draft.cupId = meta.draft.cupId ?? "sandcastle"; g.ShowScreen("difficulty", null, true); return;
                case "select": g.ShowScreen("select", new MenuArgs { next = meta.draft.mode == "cup" ? "cup" : meta.draft.mode ?? "quick" }, true); return;
                case "cupIntro": StartCupDraft(meta, 0); g.ShowScreen("cupIntro", null, true); return;
                case "cupStandings": StartCupDraft(meta, 1); g.ShowScreen("cupStandings", null, true); return;
                case "cupPodium": StartCupDraft(meta, 99); g.ShowScreen("cupPodium", null, true); return;
                default: g.ShowScreen(name, null, true); return;
            }
        }

        /// <summary>Start a Sandcastle cup (normal) and feed it `races` simulated results (all remaining races when races is large). Nothing is credited.</summary>
        public static Cup StartCupDraft(Meta meta, int races, string cupId = "sandcastle", string difficulty = "normal")
        {
            var cup = meta.StartCup(cupId, difficulty); if (cup == null) return null;
            for (int i = 0; i < races && !cup.finished; i++) meta.FeedCupResults(SimulateRace(meta, cup), false);
            return cup;
        }

        /// <summary>Run the cup's current race headless (autopilot player, all 8 finish) and return its results.</summary>
        public static RaceResults SimulateRace(Meta meta, Cup cup)
        {
            var racers = new List<RacerSpec> { Copy(cup.player) }; foreach (var r in cup.rivals) racers.Add(Copy(r));
            var race = new Race(new RaceOptions { track = cup.currentTrack, racers = racers, difficulty = cup.difficulty, mode = "race", seed = cup.seed + cup.index * 101, laps = 1, autopilot = true });
            race.cdRemaining = 0.001f; int guard = 0; while (race.results == null && guard++ < 400) race.Simulate(1f);
            var res = race.results; race.Dispose(); return res;
        }

        static RacerSpec Copy(RacerSpec s) { return new RacerSpec { name = s.name, kartId = s.kartId, driverId = s.driverId, isPlayer = s.isPlayer, upgrades = s.upgrades, aiDifficulty = s.aiDifficulty, aiSkill = s.aiSkill }; }
    }
}
