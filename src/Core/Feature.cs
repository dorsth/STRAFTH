// STRAFTH - a STRAFTAT mod (BepInEx 5). Dorsth was here.
using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using UnityEngine;

namespace Strafth
{
    // A part of the mod with its own menu tabs and settings. To add one: make a class like this,
    // register it in Plugin.Awake and give it tabs. The menu window, nav and settings page are shared.
    //
    // Adding a page: make a MenuPage, build it with PageUI's rows (Row, Toggle, Pick, Slider, Key, ColorPicker...)
    // and open it from another page with ui.Link. Linked pages are found by the search on their own; a page the
    // search shouldn't read (a long list it covers another way) overrides InSearch. A page that changes by itself
    // overrides Live. A settings section is a SettingsLink from the feature's Settings().
    internal abstract class Feature
    {
        public abstract string Name { get; }

        // Bind config, apply patches, add components to the host object.
        public abstract void Init(ConfigFile config, GameObject host);

        // Nav entries on the left of the menu, in order.
        public virtual IEnumerable<MenuTab> Tabs() { yield break; }

        // Buttons under the nav, like "leave arena". Asked again every time the menu is built.
        public virtual IEnumerable<MenuAction> Actions() { yield break; }

        // Sections on the shared settings page, each its own page.
        public virtual IEnumerable<SettingsLink> Settings() { yield break; }

        public virtual void OnMenuOpened() { }
        public virtual void OnMenuClosed(bool byUser) { }


        public virtual MenuPage OpenOn()
        {
            return null;
        }
    }

    internal static class Features
    {
        public static readonly List<Feature> All = new List<Feature>();
        public static void Add(Feature f) { All.Add(f); }
    }

    internal sealed class MenuTab
    {
        public string Label;
        public Func<MenuPage> Root;
        // where it goes in the nav, lowest first: play 10, profile 20, visuals 30, audio 40, settings 100
        public int Order;
        // in the list on the left; the profile isn't, your picture and name at the top open it
        public bool InNav = true;
        public MenuTab(string label, Func<MenuPage> root, int order = 50) { Label = label; Root = root; Order = order; }
    }

    // A row on the settings page that opens a page of settings, with a short summary on the right.
    internal sealed class SettingsLink
    {
        public string Label,Info;
        public Func<MenuPage> Page;
        public SettingsLink(string label, string info, Func<MenuPage> page) { Label = label; Info = info; Page = page; }
    }

    internal sealed class MenuAction
    {
        public string Label;
        public Action Run;
        public bool Filled;
        // what clicking it does, shown on hover: the same word can mean different things
        public string Tip;
        public MenuAction(string label, Action run, bool filled = false, string tip = null) { Label = label; Run = run; Filled = filled; Tip = tip; }
    }

    // One screen in the menu. Parent is where the back button goes, null on a tab's first page.
    internal abstract class MenuPage
    {
        public MenuTab Tab;
        public MenuPage Parent;
        public abstract string[] Path { get; }
        public abstract void Build(PageUI ui);

        // Whether the search reads this page and the pages it links to (PageUI.Link). Pages the search lists in its
        // own way (scenarios, modes) or that only lead to those say no.
        public virtual bool InSearch { get { return true; } }

        // What the page shows that can change on its own (friends coming online, an answer from strafth.com). While
        // the page is open the menu asks twice a second and builds it again when this changes. Null: nothing live.
        public virtual string Live() { return null; }

        // A panel of its own beside the menu window (the scenario's leaderboard): built after the page, same height.
        public virtual bool HasSide { get { return false; } }
        public virtual void BuildSide(PageUI ui) { }
        // Something floating over the window and the side panel (a run's details), built last. The root covers both.
        public virtual void BuildOver(PageUI ui) { }

        protected T Child<T>(T page) where T : MenuPage
        {
            page.Parent = this;
            page.Tab = Tab;
            return page;
        }
    }
}
