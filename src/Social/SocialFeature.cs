// STRAFTH - a STRAFTAT mod (BepInEx 5). Dorsth was here.
using System.Collections.Generic;
using BepInEx.Configuration;
using UnityEngine;

namespace Strafth.Social
{
    // The profile tab: you and your scores, your Steam friends (invite them, join them), and finding other players
    // on strafth.com. It only reads: nothing here changes a run, a match or the leaderboard.
    internal sealed class SocialFeature : Feature
    {
        public override string Name { get { return "social"; } }

        public override void Init(ConfigFile config, GameObject host)
        {
            host.AddComponent<SocialRunner>();
        }

        // your profile asked for when the menu opens, so it's in when you click your name
        public override void OnMenuOpened() { SocialRunner.Prefetch(); }

        public override IEnumerable<MenuTab> Tabs()
        {
            yield return new MenuTab("profile", () => new ProfilePage(Net.Me), 20) { InNav = false };
        }
    }

    // runs the strafth.com requests, sends a search once you stop typing, and sets the hidden STRAFTH status once
    internal sealed class SocialRunner : MonoBehaviour
    {
        private void Awake() { Profiles.Init(this); }

        private void Update()
        {
            Friends.Tick();
            Profiles.Tick();
            // once, as soon as Steam is up: your profile is ready before you ever open it
            if (!prefetched && Time.unscaledTime > nextTry)
            {
                nextTry = Time.unscaledTime + 2f;
                prefetched = Prefetch();
            }
        }

        private static bool prefetched;
        private static float nextTry;

        public static bool Prefetch()
        {
            ulong me = Net.Me;
            if (me == 0 || !Cfg.ShareScores.Value) return me != 0;
            Profiles.Get(me);
            Profiles.Bench(me);
            return true;
        }
    }
}
