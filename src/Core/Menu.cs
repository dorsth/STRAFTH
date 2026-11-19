// STRAFTH - a STRAFTAT mod (BepInEx 5). Dorsth was here.
using System;
using System.Collections.Generic;
using System.Globalization;
using BepInEx;
using BepInEx.Configuration;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Strafth.AimTrainer;

namespace Strafth
{
    // The menu window: steam profile at the top, tabs from every feature on the left, the current page on the right.
    internal sealed class Shell : MonoBehaviour
    {
        public static Shell I;
        public static bool IsOpen { get { return I != null && I.open; } }

        public const float W = 1080f,H = 680f;

        private bool open;
        private Canvas canvas;
        private MenuPage page;
        private List<MenuTab> tabs;
        private Texture2D avatar;
        private string steamName;
        private float avatarRetry,avatarGiveUp;
        private readonly List<Texture2D> owned = new List<Texture2D>();

        // the key row waiting for a key press, if any, and the frame the last one was set
        public ConfigEntry<KeyboardShortcut> Rebinding { get; private set; }
        public int ReboundFrame { get; private set; }
        private bool pauseBefore;

        private void Awake()
        {
            I = this;
            SceneManager.activeSceneChanged += OnSceneChanged;
        }

        private void OnDestroy()
        {
            SceneManager.activeSceneChanged -= OnSceneChanged;
            if (I == this) I = null;
        }

        private void OnSceneChanged(Scene a, Scene b) { Close(false); }

        private void Update()
        {
            if (open && avatar == null && Time.unscaledTime > avatarRetry && Time.unscaledTime < avatarGiveUp) TryAvatar();
            // a color being dragged on a picker: the menu is built again with it once the mouse lets go
            if (rebuildOnRelease && !Input.GetMouseButton(0)) { rebuildOnRelease = false; Rebuild(); }
            if (open) CheckLive();
            // the escape that closed the menu is over once the key is up
            if (escapeHeld) _ = SwallowEscape;
            HandleKeys();
        }

        private bool rebuildOnRelease;

        // ---- the window: where it is, moved by its top bar, kept on screen

        // The escape press that closed the menu doesn't also reach the game's own menus (the pause script hears it
        // through the newer input system, sometimes a frame later). Only that press: once the key is up again, the
        // next escape opens the game's menu right away.
        private static int escapeFrame = -10;
        private static bool escapeHeld;

        public static bool SwallowEscape
        {
            get
            {
                if (!escapeHeld) return false;
                if (Time.frameCount - escapeFrame <= 1) return true;
                bool down;
                try { down = UnityInput.Current.GetKey(KeyCode.Escape); } catch { down = Input.GetKey(KeyCode.Escape); }
                if (!down) escapeHeld = false;
                return down;
            }
        }

        private static Vector2? spot;

        private static Vector2 Spot()
        {
            if (spot.HasValue) return spot.Value;
            var v = Vector2.zero;
            var parts = (CoreConfig.MenuSpot.Value ?? "").Split(',');
            if (parts.Length == 2)
            {
                float.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out v.x);
                float.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out v.y);
            }
            spot = v;
            return v;
        }

        private static void SaveSpot(Vector2 p)
        {
            spot = p;
            CoreConfig.MenuSpot.Value = Mathf.RoundToInt(p.x).ToString(CultureInfo.InvariantCulture) + "," + Mathf.RoundToInt(p.y).ToString(CultureInfo.InvariantCulture);
        }

        // The spot is the middle of the window. It and its side panel stay on the screen (the canvas is 1080 high, as
        // wide as the screen's shape makes it).
        private static Vector2 ClampSpot(Vector2 p)
        {
            float canvasW = 1080f * Screen.width / Mathf.Max(1f, Screen.height);
            float hw = Mathf.Max(0f, (canvasW - W) / 2f), hh = Mathf.Max(0f, (1080f - H) / 2f);
            // the side panel sticks out to the right of the window: the window keeps far enough left for it to fit
            float right = sideShown ? Mathf.Max(-hw, hw - SideGap - SideW) : hw;
            return new Vector2(Mathf.Clamp(p.x, -hw, right), Mathf.Clamp(p.y, -hh, hh));
        }

        public const float SideW = 360f, SideGap = 10f;
        private static bool sideShown;
        // the window stays where it is when the side panel comes up (no push), the panel slides out from under it
        private static float shift;
        private static float Shift { get { return 0f; } }
        private static bool sideWasShown;

        // Where the menu opens when nothing is going on: your profile the first time each launch, then the page you
        // left it on.
        private MenuPage lastPage;

        private MenuPage Resume()
        {
            var p = lastPage;
            while (p is SearchPage) p = p.Parent;
            if (p != null) return p;
            foreach (var t in Tabs) if (t.Label == "profile") return RootOf(t);
            return null;
        }

        private void OpenProfile()
        {
            foreach (var t in Tabs) if (t.Label == "profile") { Show(RootOf(t)); return; }
        }

        // a live page (MenuPage.Live) is built again when what it shows changes, not while the mouse is held
        private string liveShown;
        private float liveNext;

        private void CheckLive()
        {
            if (page == null || Time.unscaledTime < liveNext || Input.GetMouseButton(0)) return;
            liveNext = Time.unscaledTime + 0.5f;
            string now;
            try { now = page.Live(); }
            catch (Exception e) { Plugin.Log.LogWarning("Live page check failed: " + e.Message); now = null; }
            if (now != null && liveShown != null && now != liveShown) Rebuild();
            else liveShown = now;
        }

        // build the menu again once the mouse button is up (a picker can't be rebuilt under the mouse mid drag)
        public void RebuildWhenReleased() { rebuildOnRelease = true; }

        // where the page was scrolled to, kept while the same page is built again (a toggle, a pick)
        private MenuPage scrolledPage;
        private float scrolledTo;

        private void LateUpdate()
        {
            if (!open) return;
            if (Cursor.lockState != CursorLockMode.None) Cursor.lockState = CursorLockMode.None;
            if (!Cursor.visible) Cursor.visible = true;
        }

        public static bool KeyDown(KeyCode k)
        {
            try { return UnityInput.Current.GetKeyDown(k); }
            catch { return Input.GetKeyDown(k); }
        }

        private static KeyCode[] allKeys;

        private void HandleKeys()
        {
            if (Rebinding != null)
            {
                if (KeyDown(KeyCode.Escape))
                {
                    Rebinding = null;
                    Rebuild();
                    return;
                }
                if (allKeys == null)
                {
                    allKeys = (KeyCode[])Enum.GetValues(typeof(KeyCode));
                }
                KeyCode[] keys = allKeys;
                foreach (KeyCode keyCode in keys)
                {
                    switch (keyCode)
                    {
                    case KeyCode.None:
                    case KeyCode.Escape:
                    case KeyCode.Mouse0:
                    case KeyCode.Mouse1:
                    case KeyCode.Mouse2:
                    case KeyCode.Mouse3:
                    case KeyCode.Mouse4:
                    case KeyCode.Mouse5:
                    case KeyCode.Mouse6:
                        continue;
                    }
                    if (keyCode < KeyCode.JoystickButton0 && KeyDown(keyCode))
                    {
                        Rebinding.Value = new KeyboardShortcut(keyCode);
                        Rebinding = null;
                        ReboundFrame = Time.frameCount;
                        Rebuild();
                        return;
                    }
                }
            }
            // escape closes the menu, unless it's stopping a text field
            else if (open && KeyDown(KeyCode.Escape) && !Game.Typing && Time.frameCount - TextBox.LastTypingFrame > 1)
            {
                escapeFrame = Time.frameCount;
                escapeHeld = true;
                Close(byUser: true);
            }
            else if (KeyDown(CoreConfig.MenuKey.Value.MainKey) && !Game.Typing)
            {
                if (open)
                {
                    Close(byUser: true);
                }
                else
                {
                    Open(StartPage() ?? Resume());
                }
            }
        }

        public void StartRebind(ConfigEntry<KeyboardShortcut> entry) { Rebinding = entry; Rebuild(); }

        private List<MenuTab> Tabs
        {
            get
            {
                if (tabs != null) return tabs;
                tabs = new List<MenuTab>();
                foreach (var f in Features.All)
                {
                    try { tabs.AddRange(f.Tabs()); }
                    catch (Exception e) { Plugin.Log.LogError(f.Name + " tabs failed: " + e); }
                }
                tabs.Add(new MenuTab("settings", () => new SettingsPage(), 100));
                // by order, and in the order they came for the same order
                var sorted = new List<KeyValuePair<int, MenuTab>>();
                for (int i = 0; i < tabs.Count; i++) sorted.Add(new KeyValuePair<int, MenuTab>(tabs[i].Order * 1000 + i, tabs[i]));
                sorted.Sort((a, b) => a.Key.CompareTo(b.Key));
                tabs.Clear();
                foreach (var kv in sorted) tabs.Add(kv.Value);
                return tabs;
            }
        }

        private static MenuPage RootOf(MenuTab tab)
        {
            var p = tab.Root();
            p.Tab = tab;
            p.Parent = null;
            return p;
        }

        // Opens the menu on a page, or on the first tab.
        public void Open(MenuPage target = null)
        {
            if (Ban.Stop()) return;
            bool wasOpen = open;
            open = true;
            if (!wasOpen) { index = null; query = ""; }
            page = target ?? RootOf(Tabs[0]);
            if (page.Tab == null) page.Tab = Tabs[0];
            if (!wasOpen)
            {
                var pm = PauseManager.Instance;
                pauseBefore = pm != null && pm.pause;
                avatarGiveUp = Time.unscaledTime + 20f;
                UI.Prepare();
                UI.EnsureEventSystem();
                Announcer.Welcome();
                foreach (var f in Features.All)
                {
                    try { f.OnMenuOpened(); }
                    catch (Exception e) { Plugin.Log.LogError(f.Name + " menu open failed: " + e); }
                }
            }
            Build();
        }

        public void Show(MenuPage target)
        {
            if (target == null) return;
            // leaving the search for a page clears it
            if (!(target is SearchPage)) query = "";
            page = target;
            Rebuild();
        }

        // ---- search

        private string query = "";
        private List<SearchHit> index;

        public string Query { get { return query; } }

        private void OnSearch(string q)
        {
            query = q;
            if (page is SearchPage sp) { sp.Refill(); return; }
            if (q.Trim().Length == 0) return;
            page = new SearchPage { Tab = page != null ? page.Tab : null, Parent = page };
            Rebuild();
        }

        public sealed class SearchHit
        {
            public string Label, Where, Hay;
            public Func<MenuPage> Open;
        }

        // Every scenario, mode and setting the menu has, with where it is: read once per open of the menu. Scenarios
        // and modes come from their lists; the setting pages are built out of sight once to read their rows.
        public List<SearchHit> SearchIndex()
        {
            if (index != null) return index;
            index = new List<SearchHit>();
            var seen = new HashSet<string>();
            void Add(string label, string where, string extra, Func<MenuPage> open)
            {
                string tip = null;
                int nl = label.IndexOf('\n');
                if (nl >= 0) { tip = label.Substring(nl + 1); label = label.Substring(0, nl); }
                if (string.IsNullOrEmpty(label) || !seen.Add(label + "|" + where)) return;
                index.Add(new SearchHit
                {
                    Label = label, Where = where, Open = open,
                    Hay = (label + " " + where + " " + tip + " " + extra).ToLowerInvariant(),
                });
            }
            MenuTab Tab(string label) { foreach (var t in Tabs) if (t.Label == label) return t; return null; }
            MenuPage Under(MenuPage parent, MenuPage child) { child.Parent = parent; child.Tab = parent.Tab; return child; }

            // the tabs themselves
            foreach (var t in Tabs) { var tab = t; Add(tab.Label, "", "", () => RootOf(tab)); }
            // scenarios
            foreach (var d in Scenarios.All)
            {
                var id = d.Id;
                Add(d.Title, "aim trainer, " + d.Group, Scenarios.WeaponName(d.Gun) + (d.Dual ? " dual double" : "") + " aim trainer scenario", () => TrainerPages.ScenarioPageFor(id));
            }
            // multiplayer modes
            var play = Tab("play");
            if (play != null)
                foreach (var m in Duels.ModeDef.All)
                {
                    var def = m;
                    Add(def.Name, "multiplayer", string.Join(" ", def.Tags ?? new string[0]) + " mode",
                        () => Under(Under(RootOf(play), new MultiplayerPage()), new Duels.DuelPage(def)));
                }
            // every other page: from each tab's first page along the links on it, each page read for its rows
            var holder = new GameObject("ST_SearchRead");
            holder.SetActive(false);
            try
            {
                var root = holder.AddComponent<RectTransform>();
                var visited = new HashSet<string>();
                void Read(Func<MenuPage> make, int depth)
                {
                    MenuPage p;
                    try { p = make(); } catch (Exception e) { Plugin.Log.LogWarning("Search couldn't open a page: " + e.Message); return; }
                    if (p == null || !p.InSearch || depth > 6) return;
                    string[] path = p.Path;
                    string where = string.Join(" / ", path);
                    if (!visited.Add(where)) return;
                    // the page itself, under where it is
                    if (path.Length > 1) Add(path[path.Length - 1], string.Join(" / ", path, 0, path.Length - 1), "", make);
                    var ui = new PageUI(this, root, p) { Recorded = new List<string>(), Links = new List<Func<MenuPage>>() };
                    try { p.Build(ui); }
                    catch (Exception e) { Plugin.Log.LogWarning("Search couldn't read " + where + ": " + e.Message); return; }
                    // the pages it links to first: a row that opens a page is found as that page (opening it), and
                    // only as the row when that page isn't read (it says so with InSearch)
                    foreach (var link in ui.Links) Read(link, depth + 1);
                    foreach (string r in ui.Recorded) Add(r, where, "setting", make);
                }
                foreach (var t in Tabs) { var tab = t; Read(() => RootOf(tab), 0); }
            }
            finally { Destroy(holder); }
            return index;
        }

        // the hits for what's typed, best first: names that start with it, then names that have it, then the rest
        public List<SearchHit> Find(string q)
        {
            var hits = new List<SearchHit>();
            string[] words = (q ?? "").ToLowerInvariant().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (words.Length == 0) return hits;
            string whole = string.Join(" ", words);
            var scored = new List<KeyValuePair<int, SearchHit>>();
            int n = 0;
            foreach (var h in SearchIndex())
            {
                bool all = true;
                foreach (string w in words) if (!h.Hay.Contains(w)) { all = false; break; }
                if (!all) continue;
                string label = h.Label.ToLowerInvariant();
                int rank = label.StartsWith(whole, StringComparison.Ordinal) ? 0 : label.Contains(whole) ? 1 : 2;
                scored.Add(new KeyValuePair<int, SearchHit>(rank * 10000 + n++, h));
            }
            scored.Sort((a, b) => a.Key.CompareTo(b.Key));
            foreach (var kv in scored) hits.Add(kv.Value);
            return hits;
        }

        public void Rebuild() { if (open) Build(); }

        public void Close(bool byUser)
        {
            if (!open) return;
            open = false;
            lastPage = page;
            Rebinding = null;
            sideWasShown = false;
            Teardown();
            Blur.DrawMenu(null);
            // the menu held the game paused, give it back what it had
            var pm = PauseManager.Instance;
            if (pm != null) pm.pause = pauseBefore;
            // settings changed in the menu are written once here instead of on every slider step
            try { Plugin.Settings.Save(); } catch (Exception e) { Plugin.Log.LogWarning("Could not save settings: " + e.Message); }
            foreach (var f in Features.All)
            {
                try { f.OnMenuClosed(byUser); }
                catch (Exception e) { Plugin.Log.LogError(f.Name + " menu close failed: " + e); }
            }
        }

        public Texture2D Own(Texture2D t)
        {
            if (t != null) owned.Add(t);
            return t;
        }

        private void Teardown()
        {
            foreach (var t in owned) if (t != null) Destroy(t);
            owned.Clear();
            if (canvas != null) Destroy(canvas.gameObject);
            canvas = null;
        }

        private void TryAvatar()
        {
            avatarRetry = Time.unscaledTime + 1f;
            string n;
            var t = UI.Avatar(out n);
            if (!string.IsNullOrEmpty(n)) steamName = n;
            // built again once the mouse is up, never under a drag
            if (t != null) { avatar = t; RebuildWhenReleased(); }
        }

        private void Build()
        {
            Teardown();
            sideShown = page != null && page.HasSide;
            // drawn by its own camera at the end of each frame, over a live blur of everything under it
            canvas = UI.MakeCanvas("ST_Menu", 32000, Blur.MenuCamera());
            Blur.DrawMenu(canvas);
            if (avatar == null && Time.unscaledTime > avatarRetry)
            {
                TryAvatarQuiet();
            }
            RectTransform rectTransform = (RectTransform)canvas.transform;
            Image image = UI.Panel(rectTransform, new Color(0f, 0f, 0f, 0f));
            UI.Fill(image.rectTransform);
            image.raycastTarget = true;
            // see-through and blurred everywhere: in a match, the home screen, a lobby, the game's menus
            Image glass = UI.Glass(rectTransform, UI.MenuGlassAlpha);
            RectTransform rectTransform2 = glass.rectTransform;
            Vector2 anchorMin = (rectTransform2.anchorMax = new Vector2(0.5f, 0.5f));
            rectTransform2.anchorMin = anchorMin;
            rectTransform2.sizeDelta = new Vector2(1080f, 680f);
            rectTransform2.anchoredPosition = ClampSpot(Spot()) - new Vector2(shift, 0f);
            glass.raycastTarget = true;
            // the top bar moves the window
            var dragBar = UI.Panel(rectTransform2, new Color(0f, 0f, 0f, 0f));
            dragBar.raycastTarget = true;
            UI.At(dragBar.rectTransform, 0f, 0f, 1080f, 72f);
            var drag = dragBar.gameObject.AddComponent<WindowDrag>();
            drag.Window = rectTransform2;
            // dragged by the window, kept as the middle of the window and its panel
            drag.Clamp = p => ClampSpot(p + new Vector2(shift, 0f)) - new Vector2(shift, 0f);
            drag.Moving = p => spot = p + new Vector2(shift, 0f);
            drag.Moved = p => SaveSpot(p + new Vector2(shift, 0f));
            drag.Center = new Vector2(-Shift, 0f);
            // your picture and name open your profile
            Image meLit = page.Tab != null && !page.Tab.InNav ? UI.Accent(rectTransform2) : null;
            var meButton = UI.Btn(rectTransform2, null, 20f, OpenProfile);
            if (avatar != null)
            {
                RawImage rawImage = UI.Node("avatar", rectTransform2).gameObject.AddComponent<RawImage>();
                rawImage.texture = avatar;
                rawImage.raycastTarget = false;
                UI.At(rawImage.rectTransform, 20f, 14f, 44f, 44f);
            }
            else
            {
                UI.At(UI.Panel(rectTransform2, UI.Tint(0.2f), UI.RoundSmall).rectTransform, 20f, 14f, 44f, 44f);
            }
            TextMeshProUGUI versionLabel = UI.Label(rectTransform2, "strafth " + Plugin.Version, 14f, UI.Dim);
            UI.At(versionLabel.rectTransform, 76f, 12f, 400f, 20f);
            TextMeshProUGUI textMeshProUGUI = UI.Label(rectTransform2, string.IsNullOrEmpty(steamName) ? "player" : steamName, 24f, UI.Txt);
            textMeshProUGUI.enableWordWrapping = false;
            textMeshProUGUI.overflowMode = TextOverflowModes.Overflow;
            UI.At(textMeshProUGUI.rectTransform, 76f, 28f, 540f, 40f);
            // as wide as the longer of your name and the version line above it, so a short name doesn't cut the version off
            float nameW = Mathf.Min(540f, Mathf.Max(textMeshProUGUI.GetPreferredValues(textMeshProUGUI.text).x, versionLabel.GetPreferredValues(versionLabel.text).x));
            float meW = Mathf.Max(140f, 76f + nameW + 14f - 12f);
            UI.At((RectTransform)meButton.transform, 12f, 8f, meW, 56f);
            if (meLit != null) UI.At(meLit.rectTransform, 12f, 8f, meW, 56f);
            // strafth.com's homepage: a box like the search's, just left of it (when your name leaves room)
            const float siteW = 116f, siteX = 660f - 8f - siteW;
            if (12f + meW + 12f <= siteX)
            {
                var site = UI.Btn(rectTransform2, "website", 17f, () => Application.OpenURL(AimTrainer.Leaderboard.Site));
                var img = site.GetComponent<Image>();
                img.color = FieldStyle.Fill;
                // drawn like the search box, its edge lit on hover. No colour fade on the button: the menu builds again on
                // every page, and a fade from the button's first colour made it flash each time
                site.transition = Selectable.Transition.None;
                var edge = UI.Edge(img, FieldStyle.EdgeIdle);
                edge.raycastTarget = false;
                var hover = site.gameObject.AddComponent<UnityEngine.EventSystems.EventTrigger>();
                var enter = new UnityEngine.EventSystems.EventTrigger.Entry { eventID = UnityEngine.EventSystems.EventTriggerType.PointerEnter };
                enter.callback.AddListener(_ => edge.color = FieldStyle.EdgeTyping);
                var exit = new UnityEngine.EventSystems.EventTrigger.Entry { eventID = UnityEngine.EventSystems.EventTriggerType.PointerExit };
                exit.callback.AddListener(_ => edge.color = FieldStyle.EdgeIdle);
                hover.triggers.Add(enter);
                hover.triggers.Add(exit);
                UI.At((RectTransform)site.transform, siteX, 17f, siteW, 38f);
                UI.Center(site);
                foreach (var t in site.GetComponentsInChildren<TextMeshProUGUI>(true)) t.color = UI.Mix(0.7f);
            }
            // search everything in the menu: scenarios, modes, settings. The same text field as every other one
            TextBox.Make(rectTransform2, 660f, 17f, 340f, 38f, new TextBox.Options
            {
                Text = query,
                Icon = true,
                Placeholder = "search",
                Limit = 30,
                Key = "menu search",
                Changed = OnSearch,
            });
            Button button = UI.Btn(rectTransform2, "x", 20f, delegate
            {
                Close(byUser: true);
            });
            UI.At((RectTransform)button.transform, 1016f, 16f, 40f, 40f);
            UI.Center(button);
            UI.At(UI.Panel(rectTransform2, UI.Tint(0.15f)).rectTransform, 0f, 72f, 1080f, 1f);
            UI.At(UI.Panel(rectTransform2, UI.Tint(0.15f)).rectTransform, 210f, 73f, 1f, 607f);
            float tabY = 92f;
            foreach (MenuTab tab in Tabs)
            {
                MenuTab t = tab;
                if (!t.InNav) continue;
                if (t == page.Tab)
                {
                    UI.At(UI.Accent(rectTransform2).rectTransform, 14f, tabY, 182f, 44f);
                }
                UI.At((RectTransform)UI.Btn(rectTransform2, t.Label, 22f, delegate
                {
                    Show(RootOf(t));
                }).transform, 14f, tabY, 182f, 44f);
                tabY += 50f;
            }
            float actionY = 614f;
            foreach (Feature feature in Features.All)
            {
                IEnumerable<MenuAction> actions;
                try
                {
                    actions = feature.Actions();
                }
                catch (Exception ex)
                {
                    Plugin.Log.LogError(feature.Name + " actions failed: " + ex);
                    continue;
                }
                foreach (MenuAction action in actions)
                {
                    MenuAction act = action;
                    Button actButton = UI.Btn(rectTransform2, act.Label, 22f, delegate
                    {
                        act.Run();
                    }, act.Filled);
                    UI.At((RectTransform)actButton.transform, 14f, actionY, 182f, 44f);
                    UI.LeftAlign(actButton);
                    if (act.Tip != null)
                    {
                        actButton.gameObject.AddComponent<TipArea>().Text = act.Tip;
                    }
                    actionY -= 50f;
                }
            }
            // the page, in a view that scrolls (mouse wheel, or the bar on the right) when it's taller than the window
            RectTransform view = UI.Node("content", rectTransform2);
            UI.At(view, 240f, 88f, 830f, PageUI.ContentH);
            view.gameObject.AddComponent<RectMask2D>();
            RectTransform rectTransform3 = UI.Node("page", view);
            UI.At(rectTransform3, 0f, 0f, 810f, PageUI.ContentH);
            PageUI ui = new PageUI(this, rectTransform3, page);
            try
            {
                page.Build(ui);
                liveShown = page.Live();
                liveNext = Time.unscaledTime + 0.5f;
            }
            catch (Exception ex2)
            {
                Plugin.Log.LogError("Menu page failed: " + ex2);
                UI.At(UI.Label(rectTransform3, "this page failed to load, check the log", 18f, UI.Mix(0.6f)).rectTransform, 0f, 60f, 810f, 30f);
            }
            float pageH = Mathf.Max(PageUI.ContentH, ui.Y + 8f);
            rectTransform3.sizeDelta = new Vector2(810f, pageH);
            if (pageH > PageUI.ContentH + 0.5f)
            {
                // see-through, but it catches the wheel between and beside the rows too (without it only a row under
                // the mouse scrolled the page)
                var catcher = view.gameObject.AddComponent<Image>();
                catcher.color = new Color(0f, 0f, 0f, 0f);
                var sr = view.gameObject.AddComponent<ScrollRect>();
                sr.content = rectTransform3;
                sr.viewport = view;
                sr.horizontal = false;
                sr.vertical = true;
                sr.movementType = ScrollRect.MovementType.Clamped;
                sr.inertia = false;
                view.gameObject.AddComponent<SmoothWheel>().Init(sr);
                // only the handle shows: a thin pill, no track behind it (the track read as a second line)
                var track = UI.Node("scroll bar", view);
                UI.At(track, 815f, 0f, 6f, PageUI.ContentH);
                var area = UI.Node("handle area", track);
                UI.Fill(area);
                var handle = UI.Panel(area, UI.Tint(0.35f), UI.RoundSmall);
                handle.raycastTarget = true;
                UI.Fill(handle.rectTransform);
                var bar = track.gameObject.AddComponent<Scrollbar>();
                bar.handleRect = handle.rectTransform;
                bar.targetGraphic = handle;
                bar.direction = Scrollbar.Direction.BottomToTop;
                sr.verticalScrollbar = bar;
                sr.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.Permanent;
                if (scrolledPage == page) rectTransform3.anchoredPosition = new Vector2(0f, Mathf.Clamp(scrolledTo, 0f, pageH - PageUI.ContentH));
                // the bar set from where the page is now, not left where it was on the last page until the first scroll
                Canvas.ForceUpdateCanvases();
                sr.verticalNormalizedPosition = 1f - Mathf.Clamp01(rectTransform3.anchoredPosition.y / Mathf.Max(1f, pageH - PageUI.ContentH));
                var shownPage = page;
                sr.onValueChanged.AddListener(_ => { scrolledPage = shownPage; scrolledTo = rectTransform3.anchoredPosition.y; });
            }
            if (scrolledPage != page) { scrolledPage = page; scrolledTo = 0f; }
            RectTransform sidePanel = sideShown ? BuildSide(rectTransform2) : null;
            // the panel slides out from behind the window as the window moves over to make room (and back when it's
            // gone): a fifth of a second, then the slide switches itself off
            bool sideNew = sideShown && !sideWasShown;
            sideWasShown = sideShown;
            if (sideNew || !Mathf.Approximately(shift, Shift))
            {
                var slide = rectTransform2.gameObject.AddComponent<SideSlide>();
                slide.Window = rectTransform2;
                slide.Side = sidePanel;
                slide.From = shift;
                slide.To = Shift;
                slide.Spot = () => ClampSpot(Spot());
                slide.Set = v => shift = v;
            }
            // last on the window: makes it solid in the menu's picture (see Blur.AlphaOnly)
            var seal = UI.Panel(rectTransform2, Color.white, UI.Round);
            seal.material = Blur.AlphaOnly();
            UI.Fill(seal.rectTransform);
            // over everything, still moved with the window
            var over = UI.Node("over", rectTransform2);
            UI.At(over, 0f, 0f, W + (sideShown ? SideGap + SideW : 0f), H);
            try { page.BuildOver(new PageUI(this, over, page)); }
            catch (Exception ex) { Plugin.Log.LogError("Menu overlay failed: " + ex); }
            BuildTip(rectTransform);
        }

        // the side panel's contents, kept to build them again on their own
        private RectTransform sideRoot;

        public void RebuildSide()
        {
            if (!open || sideRoot == null || page == null || !page.HasSide) return;
            for (int i = sideRoot.childCount - 1; i >= 0; i--) Destroy(sideRoot.GetChild(i).gameObject);
            try { page.BuildSide(new PageUI(this, sideRoot, page)); }
            catch (Exception ex) { Plugin.Log.LogError("Menu side panel failed: " + ex); }
        }

        // the page's own panel to the right of the window, moved with it
        private RectTransform BuildSide(RectTransform win)
        {
            var glass = UI.Glass(win, UI.MenuGlassAlpha);
            glass.raycastTarget = true;
            UI.At(glass.rectTransform, W + SideGap, 0f, SideW, H);
            var root = UI.Node("side", glass.rectTransform);
            UI.Fill(root);
            sideRoot = root;
            try { page.BuildSide(new PageUI(this, root, page)); }
            catch (Exception ex)
            {
                Plugin.Log.LogError("Menu side panel failed: " + ex);
                UI.At(UI.Label(root, "this panel failed to load", 16f, UI.Mix(0.6f)).rectTransform, 20f, 20f, SideW - 40f, 30f);
            }
            var seal = UI.Panel(glass.transform, Color.white, UI.Round);
            seal.material = Blur.AlphaOnly();
            UI.Fill(seal.rectTransform);
            return glass.rectTransform;
        }

        // ---- hover tips

        private RectTransform tipRoot;
        private TextMeshProUGUI tipText;
        private RectTransform canvasRoot;

        private void BuildTip(RectTransform root)
        {
            canvasRoot = root;
            var panel = UI.Panel(root, UI.A(UI.Mix(0.16f), 0.95f), UI.RoundSmall);
            tipRoot = panel.rectTransform;
            tipRoot.anchorMin = tipRoot.anchorMax = new Vector2(0.5f, 0.5f);
            tipRoot.pivot = new Vector2(0f, 1f);
            tipText = UI.Label(panel.transform, "", 16f, UI.Txt);
            tipText.enableWordWrapping = false;
            UI.Fill(tipText.rectTransform);
            tipText.margin = new Vector4(12f, 0f, 12f, 0f);
            panel.gameObject.SetActive(false);
        }

        public void ShowTip(string text, Vector2 screen)
        {
            if (tipRoot == null) return;
            tipText.text = text;
            // one line, or more (a graph point: date, then score)
            var size = tipText.GetPreferredValues(text);
            tipRoot.sizeDelta = new Vector2(size.x + 24f, Mathf.Max(32f, size.y + 14f));
            tipRoot.gameObject.SetActive(true);
            tipRoot.SetAsLastSibling();
            MoveTip(screen);
        }

        public void MoveTip(Vector2 screen)
        {
            if (tipRoot == null || !tipRoot.gameObject.activeSelf) return;
            Vector2 local;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRoot, screen, UI.CamOf(canvasRoot), out local)) return;
            var half = canvasRoot.rect.size * 0.5f;
            float x = Mathf.Min(local.x + 18f, half.x - tipRoot.sizeDelta.x - 8f);
            tipRoot.anchoredPosition = new Vector2(x, local.y - 22f);
        }

        public void HideTip()
        {
            if (tipRoot != null) tipRoot.gameObject.SetActive(false);
        }

        private void TryAvatarQuiet()
        {
            string n;
            avatar = UI.Avatar(out n);
            if (!string.IsNullOrEmpty(n)) steamName = n;
            avatarRetry = Time.unscaledTime + 1f;
        }


        private static MenuPage StartPage()
        {
            foreach (Feature f in Features.All)
            {
                try
                {
                    MenuPage menuPage = f.OpenOn();
                    if (menuPage != null)
                    {
                        return menuPage;
                    }
                }
                catch (Exception ex)
                {
                    Plugin.Log.LogError(f.Name + " start page failed: " + ex);
                }
            }
            return null;
        }
    }

    // Builds rows top to bottom on a page. Y is where the next row goes.
    internal sealed class PageUI
    {
        public const float CW = 810f;
        public RectTransform Root { get; private set; }
        // while the search reads a page (Shell.SearchIndex): every row's label and tip, nothing is shown or clicked
        public List<string> Recorded;
        // true while the search reads the page: nothing is shown, so a page can skip asking strafth.com or Steam
        public bool Reading { get { return Recorded != null; } }
        // rows from here on aren't found by the search (a reset button, a list of choices like the skies)
        public bool Unlisted;
        // and the pages its links open, so the search goes on into them
        public List<Func<MenuPage>> Links;
        public readonly MenuPage Page;
        public float Y;
        private readonly Shell shell;

        public PageUI(Shell shell, RectTransform root, MenuPage page)
        {
            this.shell = shell;
            Root = root;
            Page = page;
        }

        public void Show(MenuPage p) { shell.Show(p); }
        public void Rebuild() { shell.Rebuild(); }
        // just the side panel, built again where it is (a hover that changes what it shows)
        public void RebuildSide() { shell.RebuildSide(); }
        public Texture2D Own(Texture2D t) { return shell.Own(t); }

        public static string Pct(float v) { return Mathf.RoundToInt(v * 100f).ToString(CultureInfo.InvariantCulture) + "%"; }

        // "play / clicking" with a back arrow when the page has a parent.
        public void Crumb()
        {
            // where you are: the pages before this one small, this one bright
            var path = Page.Path;
            string trail = "";
            for (int i = 0; i < path.Length - 1; i++) trail += path[i] + "  /  ";
            var t = UI.Label(Root, "<size=17><color=#" + ColorUtility.ToHtmlStringRGB(UI.Dim) + ">" + trail + "</color></size>" + (path.Length > 0 ? path[path.Length - 1] : ""), 22f, UI.Txt);
            t.enableWordWrapping = false;
            float x = 0f;
            if (Page.Parent != null)
            {
                var parent = Page.Parent;
                var back = UI.Btn(Root, "<", 20f, () => shell.Show(parent));
                UI.At((RectTransform)back.transform, 0f, 0f, 36f, 32f);
                UI.Center(back);
                x = 46f;
            }
            UI.At(t.rectTransform, x, 0f, 700f, 32f);
            Y = 48f;
        }

        // A list that scrolls (wheel or dragging the thin bar) inside x, y, w, h, contentH tall. Returns where to build
        // the rows, from the top left.
        public RectTransform Scroller(float x, float y, float w, float h, float contentH, float start = 0f, Action<float> moved = null)
        {
            var view = UI.Node("list", Root);
            UI.At(view, x, y, w, h);
            view.gameObject.AddComponent<RectMask2D>();
            var content = UI.Node("rows", view);
            UI.At(content, 0f, 0f, w - (contentH > h ? 10f : 0f), Mathf.Max(h, contentH));
            if (contentH <= h + 0.5f) return content;
            var catcher = view.gameObject.AddComponent<Image>();
            catcher.color = new Color(0f, 0f, 0f, 0f);
            var sr = view.gameObject.AddComponent<ScrollRect>();
            sr.content = content;
            sr.viewport = view;
            sr.horizontal = false;
            sr.vertical = true;
            sr.movementType = ScrollRect.MovementType.Clamped;
            sr.inertia = false;
            view.gameObject.AddComponent<SmoothWheel>().Init(sr);
            var track = UI.Node("scroll bar", view);
            UI.At(track, w - 6f, 0f, 6f, h);
            var area = UI.Node("handle area", track);
            UI.Fill(area);
            var handle = UI.Panel(area, UI.Tint(0.35f), UI.RoundSmall);
            handle.raycastTarget = true;
            UI.Fill(handle.rectTransform);
            var bar = track.gameObject.AddComponent<Scrollbar>();
            bar.handleRect = handle.rectTransform;
            bar.targetGraphic = handle;
            bar.direction = Scrollbar.Direction.BottomToTop;
            sr.verticalScrollbar = bar;
            sr.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.Permanent;
            // back where it was before the page was built again
            content.anchoredPosition = new Vector2(0f, Mathf.Clamp(start, 0f, contentH - h));
            Canvas.ForceUpdateCanvases();
            sr.verticalNormalizedPosition = 1f - Mathf.Clamp01(content.anchoredPosition.y / Mathf.Max(1f, contentH - h));
            if (moved != null) sr.onValueChanged.AddListener(_ => moved(content.anchoredPosition.y));
            return content;
        }

        public TextMeshProUGUI Text(string text, float size, Color color, float x, float y, float w, float h, TextAlignmentOptions align = TextAlignmentOptions.MidlineLeft)
        {
            var t = UI.Label(Root, text, size, color, align);
            UI.At(t.rectTransform, x, y, w, h);
            return t;
        }

        public void Header(string text, string tag = null, Color tagColor = default)
        {
            var h = Text(text, 15f, UI.Dim, Pad, Y + 8f, 400f, 26f);
            h.characterSpacing = 0f;
            UI.MainFont(h);
            // a rank beside it (a benchmark category's), in its color
            if (!string.IsNullOrEmpty(tag)) ColorTag(Root, tag, tagColor, Pad + h.GetPreferredValues(text).x + 10f, Y + 9f, 22f, 13f, false);
            Y += 38f;
        }

        // Every row is the same height and spacing, labels start at 16 and values end 16 from the right edge.
        public const float RowH = 46f,Step = 52f,Pad = 16f;
        public float RowHeight = RowH, RowStep = Step;
        public const float ContentH = 572f;

        // A list from here to the bottom of the page that scrolls (mouse wheel, or the bar on the right) when its
        // rows don't all fit. Fill it with FillList.
        public sealed class ScrollList
        {
            public RectTransform View, Content;
        }

        public ScrollList List()
        {
            var view = UI.Node("list", Root);
            UI.At(view, 0f, Y, CW, ContentH - Y);
            view.gameObject.AddComponent<RectMask2D>();
            // see-through, but it catches the wheel between rows too
            var catcher = view.gameObject.AddComponent<Image>();
            catcher.color = new Color(0f, 0f, 0f, 0f);
            var content = UI.Node("rows", view);
            UI.At(content, 0f, 0f, CW, 0f);
            var sr = view.gameObject.AddComponent<ScrollRect>();
            sr.content = content;
            sr.viewport = view;
            sr.horizontal = false;
            sr.vertical = true;
            sr.movementType = ScrollRect.MovementType.Clamped;
            sr.inertia = false;
            view.gameObject.AddComponent<SmoothWheel>().Init(sr);
            // a thin bar on the right edge, only when there's more to scroll to
            // (just the handle, like the page's own bar)
            var track = UI.Node("scroll bar", Root);
            UI.At(track, CW + 5f, Y, 6f, ContentH - Y);
            var area = UI.Node("handle area", track);
            UI.Fill(area);
            var handle = UI.Panel(area, UI.Tint(0.3f), UI.RoundSmall);
            handle.raycastTarget = true;
            UI.Fill(handle.rectTransform);
            var bar = track.gameObject.AddComponent<Scrollbar>();
            bar.handleRect = handle.rectTransform;
            bar.targetGraphic = handle;
            bar.direction = Scrollbar.Direction.BottomToTop;
            sr.verticalScrollbar = bar;
            sr.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
            // the list fills the page to the bottom, without making the page itself one row too tall to fit (the page
            // got a scroll bar of its own next to the list's: two bars)
            Y = ContentH - 8f;
            return new ScrollList { View = view, Content = content };
        }

        // (Re)builds a list's rows with the page's own row methods, keeping where it was scrolled to when it can.
        public void FillList(ScrollList list, Action rows)
        {
            for (int i = list.Content.childCount - 1; i >= 0; i--) UnityEngine.Object.Destroy(list.Content.GetChild(i).gameObject);
            var root = Root;
            float y = Y;
            Root = list.Content;
            Y = 0f;
            try { rows(); }
            finally
            {
                float h = Mathf.Max(0f, Y - (RowStep - RowHeight));
                Root = root;
                Y = y;
                list.Content.sizeDelta = new Vector2(CW, h);
                float most = Mathf.Max(0f, h - list.View.rect.height);
                var pos = list.Content.anchoredPosition;
                list.Content.anchoredPosition = new Vector2(0f, Mathf.Clamp(pos.y, 0f, most));
            }
        }

        private const float ControlX = 250f,RightEdge = 794f;

        // A full width clickable row with an optional value on the right, and an optional tip on hover.
        public Button Row(string left, string right, UnityAction onClick, bool selected = false, string tip = null, Color? rightColor = null)
        {
            if (Recorded != null && !Unlisted) Recorded.Add(left + (tip != null ? "\n" + tip : ""));
            if (selected) UI.At(UI.Accent(Root).rectTransform, 0f, Y, CW, RowHeight);
            else Bar();
            var b = UI.Btn(Root, left, 22f, onClick);
            UI.At((RectTransform)b.transform, 0f, Y, CW, RowHeight);
            if (right != null)
            {
                var r = UI.Label(b.transform, right, 18f, rightColor ?? UI.Dim, TextAlignmentOptions.MidlineRight);
                r.enableWordWrapping = false;
                UI.Fill(r.rectTransform);
                r.margin = new Vector4(0f, 0f, Pad, 0f);
            }
            // no tips on the rows: the labels say enough, only the leave and end buttons explain themselves
            Y += RowStep;
            return b;
        }

        // A small word in a color, in a box of the same color (a see-through fill and a brighter edge), so it reads on
        // any menu color: the benchmark rank, a podium place. Returns its width. Centered on the middle of the small
        // letters for words (a p or g doesn't pull it down), of the capitals for numbers; measured from where the text
        // actually lands, 1 px under the exact middle (the slanted letters look high otherwise).
        public static float ColorTag(Transform parent, string text, Color c, float x, float y, float h, float size, bool numbers, bool fromRight = false)
        {
            var box = UI.Panel(parent, UI.A(c, 0.16f), UI.RoundSmall);
            UI.Edge(box, UI.A(c, 0.55f));
            var r = UI.Label(box.transform, text, size, c, TextAlignmentOptions.Center);
            r.enableWordWrapping = false;
            r.raycastTarget = false;
            float w = r.GetPreferredValues(text).x + size * 1.3f;
            UI.Fill(r.rectTransform);
            r.margin = Vector4.zero;
            UI.At(box.rectTransform, fromRight ? x - w : x, y, w, h);
            r.ForceMeshUpdate();
            if (r.textInfo != null && r.textInfo.characterCount > 0)
            {
                var fi = r.font.faceInfo;
                float scale = r.fontSize / Mathf.Max(1f, fi.pointSize);
                float mid = r.textInfo.characterInfo[0].baseLine + (numbers ? fi.capLine : fi.meanLine) * scale * 0.5f;
                float off = mid - r.rectTransform.rect.center.y + 1f; // above the middle when > 0
                r.margin = off > 0f ? new Vector4(0f, off * 2f, 0f, 0f) : new Vector4(0f, 0f, 0f, -off * 2f);
            }
            return w;
        }

        // the podium's colors, for a first, second and third place
        public static readonly Color Gold = new Color32(0xe8, 0xc1, 0x5a, 0xff), Silver = new Color32(0xc6, 0xce, 0xd8, 0xff), Bronze = new Color32(0xd6, 0x8c, 0x5e, 0xff);
        public static Color? Podium(int place) { return place == 1 ? Gold : place == 2 ? Silver : place == 3 ? (Color?)Bronze : null; }

        // A row with two values on the right in fixed columns, so they line up from row to row: a score, and its place
        // a little fainter at the far right. A top 3 place sits in its podium color; a benchmark scenario's score has the
        // rank it's worth beside it, in that rank's color.
        public const float PlaceW = 110f,ValueW = 100f;

        public void Row2(string left, string value, string place, UnityAction onClick, bool selected = false, int rank = 0, string tier = null, Color tierColor = default)
        {
            // no place (your own scores from this pc): one value against the edge like any row
            if (string.IsNullOrEmpty(place)) { Row(left, value, onClick, selected); return; }
            float y = Y;
            Row(left, null, onClick, selected);
            var medal = Podium(rank);
            if (medal.HasValue) ColorTag(Root, place, medal.Value, CW - Pad + 10f, y + 11f, 26f, 16f, true, fromRight: true);
            else
            {
                var p = Text(place ?? "", 18f, UI.Mix(0.5f), CW - Pad - PlaceW, y, PlaceW, RowHeight, TextAlignmentOptions.Right);
                p.enableWordWrapping = false;
                p.raycastTarget = false;
            }
            var v = Text(value ?? "", 18f, UI.Dim, CW - Pad - PlaceW - 16f - ValueW, y, ValueW, RowHeight, TextAlignmentOptions.Right);
            v.enableWordWrapping = false;
            v.raycastTarget = false;
            if (!string.IsNullOrEmpty(tier)) ColorTag(Root, tier, tierColor, CW - Pad - PlaceW - 16f - ValueW - 14f, y + 12f, 24f, 14f, false, fromRight: true);
        }

        // A row that opens another page. Use it for every row that leads somewhere: the search follows these to
        // find every page, so a new page is searchable as soon as a page links to it.
        public void Link(string left, string right, Func<MenuPage> open, bool selected = false)
        {
            if (Links != null) Links.Add(open);
            Row(left, right, () => shell.Show(open()), selected);
        }

        // A row that flips a setting when clicked.
        public void Toggle(string label, string tip, bool value, Action<bool> set)
        {
            Row(label, value ? "on" : "off", () => { set(!value); shell.Rebuild(); }, false, tip, value ? UI.Txt : UI.Mix(0.4f));
        }

        // A row that waits for a key press when clicked.
        public void Key(string label, string tip, ConfigEntry<KeyboardShortcut> entry)
        {
            bool waiting = shell.Rebinding == entry;
            Row(label, waiting ? "press a key" : KeyLabel(entry.Value.MainKey), () => shell.StartRebind(entry), waiting, tip);
        }

        // how a key reads: the number keys as their number ("alpha1" is "1"), the rest by name
        public static string KeyLabel(KeyCode k)
        {
            if (k >= KeyCode.Alpha0 && k <= KeyCode.Alpha9) return ((int)(k - KeyCode.Alpha0)).ToString(System.Globalization.CultureInfo.InvariantCulture);
            if (k >= KeyCode.Keypad0 && k <= KeyCode.Keypad9) return "num " + (int)(k - KeyCode.Keypad0);
            return k.ToString().ToLowerInvariant();
        }

        // each row sits on its own darker bar
        private void Bar()
        {
            var b = UI.Panel(Root, UI.MenuRow, UI.RoundSmall);
            UI.At(b.rectTransform, 0f, Y, CW, RowHeight);
        }

        private void Label(string label, bool bar = true)
        {
            if (Recorded != null && !Unlisted) Recorded.Add(label);
            if (bar) Bar();
            var t = Text(label, 22f, UI.Txt, Pad, Y, ControlX - Pad, RowH);
            t.enableWordWrapping = false;
        }

        // label  <  value  >
        // (tip: shown while the pointer is on the value)
        public void Pick(string label, string value, Action<int> step, string tip = null)
        {
            Label(label);
            var prev = UI.Btn(Root, "<", 20f, () => step(-1));
            UI.At((RectTransform)prev.transform, ControlX, Y + 3f, 40f, 40f);
            UI.Center(prev);
            var shown = Text(value.ToLowerInvariant(), 18f, UI.Txt, ControlX + 46f, Y, RightEdge - ControlX - 92f, RowH, TextAlignmentOptions.Center);
            if (!string.IsNullOrEmpty(tip))
            {
                shown.raycastTarget = true;
                shown.gameObject.AddComponent<TipArea>().Text = tip;
            }
            var next = UI.Btn(Root, ">", 20f, () => step(1));
            UI.At((RectTransform)next.transform, RightEdge - 40f, Y + 3f, 40f, 40f);
            UI.Center(next);
            Y += Step;
        }

        // label  ----o----  value
        public void Slider(string label, float min, float max, float val, Func<float, string> show, Action<float> set)
        {
            Label(label);
            var v = Text(show(val), 18f, UI.Dim, RightEdge - 100f, Y, 100f, RowH, TextAlignmentOptions.MidlineRight);
            var s = UI.MakeSlider(Root, min, max, val, x => { set(x); v.text = show(x); });
            UI.At((RectTransform)s.transform, ControlX, Y + 9f, RightEdge - ControlX - 116f, 28f);
            Y += Step;
        }

        // Small rounded tags in a row, for short facts like how a scenario scores.
        public void Tags(IList<string> tags, float x, float y)
        {
            foreach (var tag in tags)
            {
                var t = UI.Pill(Root, tag);
                float w = UI.SetPill(t, tag);
                UI.At((RectTransform)t.transform.parent, x, y, w, 28f);
                x += w + 8f;
            }
        }

        // The last hue, saturation and value each picker was left at, by page and label. Black has no hue and grays
        // have no saturation, so reading them back from the color alone would jump the picker to red.
        private static readonly Dictionary<string, Vector3> pickerHsv = new Dictionary<string, Vector3>();

        // A saturation/value square and a hue strip, like any color picker, with the hex code and the color beside.
        // It sits on a taller bar like any row: the label on the left, the picker against the right edge, the hex
        // field on the label's line like on a hex row.
        public void ColorPicker(string label, Color start, Action<Color> set, string id = null)
        {
            const float S = 128f, hexW = 150f, hexH = 40f;
            float rowH = S + 6f;
            if (Recorded != null && !Unlisted) Recorded.Add(label);
            UI.At(UI.Panel(Root, UI.MenuRow, UI.RoundSmall).rectTransform, 0f, Y, CW, rowH);
            Text(label, 22f, UI.Txt, Pad, Y, ControlX - Pad, RowH).enableWordWrapping = false;
            float y = Y + 3f;
            float stripX = RightEdge - 22f, x = stripX - 12f - S, colX = x - 16f - hexW;
            float h, sat, value;
            Color.RGBToHSV(start, out h, out sat, out value);
            string key = string.Join("/", Page.Path) + "/" + (id ?? label);
            Vector3 kept;
            if (pickerHsv.TryGetValue(key, out kept) && Same(Color.HSVToRGB(kept.x, kept.y, kept.z), start))
            {
                h = kept.x; sat = kept.y; value = kept.z;
            }

            var square = UI.Node("sv", Root).gameObject.AddComponent<RawImage>();
            UI.At(square.rectTransform, x, y, S, S);
            var svTex = Own(new Texture2D(48, 48, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear });
            square.texture = svTex;

            var strip = UI.Node("hue", Root).gameObject.AddComponent<RawImage>();
            UI.At(strip.rectTransform, stripX, y, 22f, S);
            var hueTex = Own(new Texture2D(1, 64, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear });
            for (int i = 0; i < 64; i++) hueTex.SetPixel(0, i, Color.HSVToRGB(i / 63f, 1f, 1f));
            hueTex.Apply();
            strip.texture = hueTex;

            var dot = UI.Panel(square.transform, Color.white, UI.Round);
            dot.rectTransform.anchorMin = dot.rectTransform.anchorMax = Vector2.zero;
            dot.rectTransform.sizeDelta = new Vector2(12f, 12f);
            var bar = UI.Panel(strip.transform, Color.white);
            bar.rectTransform.anchorMin = new Vector2(0f, 0f);
            bar.rectTransform.anchorMax = new Vector2(1f, 0f);
            bar.rectTransform.sizeDelta = new Vector2(6f, 3f);

            // the hex code on the label's line, the color under it down to the square's bottom
            var swatch = UI.Panel(Root, start, UI.RoundSmall);
            UI.At(swatch.rectTransform, colX, y + hexH + 10f, hexW, S - hexH - 10f);

            Action<string> showHex = null;
            Action redraw = () =>
            {
                for (int yy = 0; yy < 48; yy++)
                    for (int xx = 0; xx < 48; xx++)
                        svTex.SetPixel(xx, yy, Color.HSVToRGB(h, xx / 47f, yy / 47f));
                svTex.Apply();
            };
            Action place = () =>
            {
                dot.rectTransform.anchoredPosition = new Vector2(sat * S, value * S);
                dot.color = value > 0.5f ? UI.Bg : Color.white;
                bar.rectTransform.anchoredPosition = new Vector2(0f, h * S);
            };
            Action<Color> send = c =>
            {
                pickerHsv[key] = new Vector3(h, sat, value);
                swatch.color = c;
                set(c);
            };
            Action apply = () =>
            {
                var c = Color.HSVToRGB(h, sat, value);
                place();
                showHex(ColorUtility.ToHtmlStringRGB(c).ToLowerInvariant());
                send(c);
            };
            showHex = HexBox.Make(Root, colX, y, hexW, hexH, 18f, start, c =>
            {
                float nh, ns, nv;
                Color.RGBToHSV(c, out nh, out ns, out nv);
                // a typed black or gray keeps the hue (and for black the saturation) you had
                if (nv > 0f && ns > 0f) h = nh;
                if (nv > 0f) sat = ns;
                value = nv;
                redraw();
                place();
                send(c);
            });
            redraw();
            place();

            square.gameObject.AddComponent<DragArea>().OnPick = v => { sat = v.x; value = v.y; apply(); };
            strip.gameObject.AddComponent<DragArea>().OnPick = v => { h = v.y; redraw(); apply(); };
            Y += rowH + (Step - RowH);
        }

        private static bool Same(Color a, Color b)
        {
            return Mathf.Abs(a.r - b.r) < 0.003f && Mathf.Abs(a.g - b.g) < 0.003f && Mathf.Abs(a.b - b.b) < 0.003f;
        }


        // ---- people: a Steam picture, a name, what they're doing, and small buttons (invite, join) on the right

        public sealed class RowButton
        {
            public string Text;
            public UnityAction Click;
            public RowButton(string text, UnityAction click) { Text = text; Click = click; }
        }

        // small buttons from the right edge leftward, in the middle of a row h high; a button without a click is
        // shown as done (like "invited"). Returns where the leftmost starts.
        private float RowButtons(IList<RowButton> buttons, float y, float h, Selectable row = null)
        {
            float x = RightEdge - 6f;
            if (buttons == null) return RightEdge;
            for (int i = buttons.Count - 1; i >= 0; i--)
            {
                var rb = buttons[i];
                if (rb == null) continue;
                var b = UI.Btn(Root, rb.Text, 17f, rb.Click);
                var label = b.GetComponentInChildren<TextMeshProUGUI>();
                float w = Mathf.Max(86f, label.GetPreferredValues(rb.Text).x + 30f);
                UI.At((RectTransform)b.transform, x - w, y + (h - 34f) / 2f, w, 34f);
                UI.Center(b);
                // a chip you can see before the mouse is on it
                var cb = b.colors;
                cb.normalColor = cb.selectedColor = new Color(1f, 1f, 1f, 0.75f);
                cb.disabledColor = new Color(1f, 1f, 1f, 0.35f);
                b.colors = cb;
                UI.Edge((Image)b.targetGraphic, UI.Tint(rb.Click != null ? 0.3f : 0.12f)).raycastTarget = false;
                if (rb.Click == null) { b.interactable = false; label.color = UI.Dim; }
                else
                {
                    var chip = b.gameObject.AddComponent<Chip>();
                    chip.Back = (Image)b.targetGraphic;
                    chip.Label = label;
                    chip.Row = row;
                    chip.Idle = chip.Back.color;
                    chip.IdleText = label.color;
                }
                x -= w + 8f;
            }
            return x + 2f;
        }

        // a Steam picture, or a soft square until Steam has it
        public void Face(Texture2D face, float x, float y, float size)
        {
            if (face != null)
            {
                var img = UI.Node("face", Root).gameObject.AddComponent<RawImage>();
                img.texture = face;
                img.raycastTarget = false;
                UI.At(img.rectTransform, x, y, size, size);
            }
            else
            {
                var ph = UI.Panel(Root, UI.Tint(0.1f), UI.RoundSmall);
                UI.At(ph.rectTransform, x, y, size, size);
            }
        }

        // A player on a row: picture, name (with a small tag after it, like "strafth"), what they're doing on the
        // right, and buttons. Clicking the row opens them.
        public void Person(Texture2D face, string name, string right, UnityAction open, IList<RowButton> buttons = null, string tag = null)
        {
            // people aren't settings: the search never lists them
            Bar();
            var row = UI.Btn(Root, "", 22f, open);
            UI.At((RectTransform)row.transform, 0f, Y, CW, RowHeight);
            Face(face, 8f, Y + 6f, 34f);
            float bx = RowButtons(buttons, Y, RowHeight, row);
            float nameX = 54f;
            float rightW = 0f;
            TextMeshProUGUI r = null;
            if (!string.IsNullOrEmpty(right))
            {
                r = Text(right, 18f, UI.Dim, nameX, Y, bx - nameX - 12f, RowH, TextAlignmentOptions.MidlineRight);
                r.enableWordWrapping = false;
                r.raycastTarget = false;
                rightW = r.GetPreferredValues(right).x + 16f;
            }
            float room = bx - nameX - 12f - rightW;
            var n = Text(name ?? "", 22f, UI.Txt, nameX, Y, room, RowH);
            n.enableWordWrapping = false;
            n.overflowMode = TextOverflowModes.Ellipsis;
            n.raycastTarget = false;
            if (!string.IsNullOrEmpty(tag))
            {
                float nw = Mathf.Min(n.GetPreferredValues(name ?? "").x, room);
                var pill = UI.Pill(Root, tag, 14f);
                float pw = UI.SetPill(pill, tag);
                if (nw + 10f + pw <= room)
                {
                    UI.At((RectTransform)pill.transform.parent, nameX + nw + 10f, Y + 11f, pw, 24f);
                }
                else UnityEngine.Object.Destroy(pill.transform.parent.gameObject);
            }
            Y += RowStep;
        }

        // The top of a profile: a big picture, the name, one line under it, and buttons on the right.
        // rank: a word in its own small box in its color in front of the line (a benchmark rank), or null
        public void Head(Texture2D face, string title, string line, IList<RowButton> buttons = null, string rank = null, Color rankColor = default(Color), UnityAction onFace = null)
        {
            const float H = 80f;
            UI.At(UI.Panel(Root, UI.MenuRow, UI.RoundSmall).rectTransform, 0f, Y, CW, H);
            // the picture as a button (a profile: their page on strafth.com), lit around it on hover
            if (onFace != null) UI.At((RectTransform)UI.Btn(Root, null, 16f, onFace).transform, 6f, Y + 6f, 68f, 68f);
            Face(face, 10f, Y + 10f, 60f);
            float bx = RowButtons(buttons, Y, H);
            var t = Text(title ?? "", 26f, UI.Txt, 86f, Y + 12f, bx - 86f - 12f, 32f);
            t.enableWordWrapping = false;
            t.overflowMode = TextOverflowModes.Ellipsis;
            float lx = 86f;
            if (!string.IsNullOrEmpty(rank))
            {
                float rw = ColorTag(Root, rank, rankColor, lx, Y + 43f, 26f, 17f, false);
                lx += rw + 10f;
            }
            var l = Text(line ?? "", 17f, UI.Dim, lx, Y + 44f, bx - lx - 12f, 24f);
            l.enableWordWrapping = false;
            l.overflowMode = TextOverflowModes.Ellipsis;
            Y += H + (Step - RowH);
        }

        // A row of small tiles, each a caption over a value ("best place", "#1"), as wide as the page together.
        public void Tiles(IList<KeyValuePair<string, string>> tiles)
        {
            const float H = 72f, gap = 6f;
            int n = tiles.Count;
            if (n == 0) return;
            float w = (CW - gap * (n - 1)) / n;
            for (int i = 0; i < n; i++)
            {
                float x = i * (w + gap);
                UI.At(UI.Panel(Root, UI.MenuRow, UI.RoundSmall).rectTransform, x, Y, w, H);
                // lined up by the font's own lines (not each word's letters), so every caption and value sits at the
                // same height
                var v = UI.Stat(Root, tiles[i].Key, x + Pad, Y + 12f, w - Pad * 2f, 24f, TextAlignmentOptions.TopLeft);
                v.text = tiles[i].Value;
            }
            Y += H + (Step - RowH);
        }

        // a short dim line, for "loading" and "no one found"
        public void Note(string text)
        {
            var t = Text(text, 17f, UI.Dim, Pad, Y, CW - Pad * 2f, 30f);
            t.enableWordWrapping = false;
            Y += 38f;
        }

        // a text field the width of the page, as tall as a row
        public TextBox Field(TextBox.Options o)
        {
            var f = TextBox.Make(Root, 0f, Y, CW, RowH, o);
            Y += Step;
            return f;
        }

        // label  [#hex code]  [color]
        public void HexColor(string label, Color start, Action<Color> set)
        {
            Label(label);
            Image swatch = UI.Panel(Root, start, UI.RoundSmall);
            UI.At(swatch.rectTransform, RightEdge - 40f, Y + 3f, 40f, 40f);
            HexBox.Make(Root, RightEdge - 40f - 10f - 150f, Y + 3f, 150f, 40f, 18f, start, c =>
            {
                swatch.color = c;
                set(c);
            });
            Y += Step;
        }
    }

    // The settings tab: a row per section, each opening its own page, so the list stays short as settings grow.
    internal sealed class SettingsPage : MenuPage
    {
        public override string[] Path { get { return new[] { "settings" }; } }

        public override void Build(PageUI ui)
        {
            ui.Crumb();
            ui.Link("general", "menu key, restart key, strafth.com, updates", () => Child(new GeneralSettingsPage()));
            foreach (var f in Features.All)
            {
                IEnumerable<SettingsLink> links;
                try { links = f.Settings(); }
                catch (Exception e) { Plugin.Log.LogError(f.Name + " settings failed: " + e); continue; }
                foreach (var l in links)
                {
                    var link = l;
                    ui.Link(link.Label, link.Info, () => Child(link.Page()));
                }
            }
        }
    }

    internal sealed class GeneralSettingsPage : MenuPage
    {
        public override string[] Path { get { return new[] { "settings", "general" }; } }

        public override void Build(PageUI ui)
        {
            ui.Crumb();
            ui.Header("keys");
            ui.Key("menu key", "opens this menu", CoreConfig.MenuKey);
            // (both trainers restart on it, so it lives here)
            ui.Key("restart key", "restarts the aim trainer scenario or the route", Cfg.RestartKey);
            ui.Header("strafth.com");
            ui.Toggle("share my aim scores", "off hides your scores on strafth.com, on again brings them back", Cfg.ShareScores.Value, v => { Cfg.ShareScores.Value = v; ShareSync.Changed(); });
            ui.Toggle("share my route times", "off hides your times on strafth.com, on again brings them back", Routes.RouteTrainer.ShareTimes.Value, v => { Routes.RouteTrainer.ShareTimes.Value = v; ShareSync.Changed(); });
            ui.Header("updates");
            ui.Toggle("check at start", "asks thunderstore once, at start, whether a newer STRAFTH is out", Updates.AtStart.Value, v => { Updates.AtStart.Value = v; Plugin.Settings.Save(); });
            ui.Row("update", Updates.Status(), () => { Updates.Use(Plugin.I); ui.Rebuild(); }, false, "checks thunderstore and puts a newer STRAFTH in place. installed with a mod manager: update it there");
            if (Updates.Ready()) ui.Row("restart now", null, () => Updates.Restart(), false, "closes the game and starts it again through steam, with the new version");
        }
    }

    // search: what's typed in the box at the top, matched against every scenario, mode and setting
    internal sealed class SearchPage : MenuPage
    {
        public override string[] Path { get { return new[] { "search" }; } }
        public override bool InSearch { get { return false; } }

        private PageUI ui;
        private PageUI.ScrollList list;

        public override void Build(PageUI ui)
        {
            this.ui = ui;
            ui.Crumb();
            list = ui.List();
            Refill();
        }

        public void Refill()
        {
            if (ui == null || list == null || list.Content == null || Shell.I == null) return;
            ui.FillList(list, () =>
            {
                string q = Shell.I.Query.Trim();
                if (q.Length == 0)
                {
                    ui.Text("type a scenario, a mode or a setting", 18f, UI.Dim, PageUI.Pad, ui.Y + 8f, PageUI.CW, 30f);
                    ui.Y += PageUI.Step;
                    return;
                }
                var hits = Shell.I.Find(q);
                if (hits.Count == 0)
                {
                    ui.Text("nothing matches that", 18f, UI.Dim, PageUI.Pad, ui.Y + 8f, PageUI.CW, 30f);
                    ui.Y += PageUI.Step;
                    return;
                }
                int shown = 0;
                foreach (var h in hits)
                {
                    if (++shown > 40) break;
                    var hit = h;
                    ui.Row(hit.Label, hit.Where, () => ui.Show(hit.Open()));
                }
            });
        }
    }

    // The side panel's way in and out: the window glides over by half the panel's width while the panel slides out
    // from under its edge and fades in. Only runs while it moves.
    internal sealed class SideSlide : MonoBehaviour
    {
        public RectTransform Window, Side;
        public float From, To;
        public Func<Vector2> Spot;
        public Action<float> Set;
        private float t;
        private CanvasGroup fade;
        private const float Time_ = 0.2f, Tuck = 40f;

        private void Start()
        {
            if (Side != null) fade = Side.gameObject.AddComponent<CanvasGroup>();
            Step(0f);
        }

        private void Update() { Step(Time.unscaledDeltaTime); }

        private void Step(float dt)
        {
            t = Mathf.Min(1f, t + dt / Time_);
            float e = 1f - (1f - t) * (1f - t) * (1f - t);
            float now = Mathf.Lerp(From, To, e);
            Set(now);
            if (Window != null) Window.anchoredPosition = new Vector2(Spot().x - now, Window.anchoredPosition.y);
            if (Side != null)
            {
                Side.anchoredPosition = new Vector2(Shell.W + Shell.SideGap - Tuck * (1f - e), Side.anchoredPosition.y);
                if (fade != null) fade.alpha = e;
            }
            if (t >= 1f)
            {
                if (fade != null) Destroy(fade);
                Destroy(this);
            }
        }
    }
}
