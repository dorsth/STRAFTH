// STRAFTH - a STRAFTAT mod (BepInEx 5). Dorsth was here.
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace Strafth
{
    // Things done to the players you shoot at in an arena: bots in the trainer, the other players in multiplayer.
    internal static class Bodies
    {
        private static readonly FieldInfo SetupBody = AccessTools.Field(typeof(PlayerSetup), "gameObjectsToDisableForMe");
        private static readonly int OutlineWidthId = Shader.PropertyToID("_ASEOutlineWidth");
        private static readonly int OutlineColorId = Shader.PropertyToID("_ASEOutlineColor");
        private static MaterialPropertyBlock block;

        // The red outline from the outlines setting, through a property block on the body meshes
        // (setting materials would make copies for every player that are never freed).
        // Off with clear: the body goes back to its own look. Off without: no outline at all (for bots).
        public static void Outline(PlayerSetup setup, bool on, bool clear = false)
        {
            Outline(setup, on, clear, OutlineHandler.EnemyColor);
        }

        // Any hat lying loose in the arena is removed right away, whatever knocked it off.
        public static void SweepHats(Arena arena)
        {
            if (arena == null) return;
            GameObject[] hats;
            try { hats = GameObject.FindGameObjectsWithTag("Hat"); } catch { return; }
            foreach (var h in hats)
            {
                if (h == null || h.transform.parent != null) continue;
                Vector3 l = arena.Local(h.transform.position);
                if (l.y > -20f && l.y < 40f && Mathf.Abs(l.x) < 80f && Mathf.Abs(l.z) < 100f) Object.Destroy(h);
            }
        }


        public static void Outline(PlayerSetup setup, bool on, bool clear, Color color)
        {
            if (setup == null || SetupBody == null || !(SetupBody.GetValue(setup) is GameObject[] array))
            {
                return;
            }
            float num = Mathf.Max(0.5f, OutlineHandler.OutlineWidthMultiplier);
            if (block == null)
            {
                block = new MaterialPropertyBlock();
            }
            GameObject[] array2 = array;
            foreach (GameObject gameObject in array2)
            {
                if (gameObject == null)
                {
                    continue;
                }
                SkinnedMeshRenderer component = gameObject.GetComponent<SkinnedMeshRenderer>();
                if (!(component == null) && component.sharedMaterials.Length != 0)
                {
                    if (!on && clear)
                    {
                        component.SetPropertyBlock(null, 0);
                        continue;
                    }
                    float num2 = ((gameObject.name == "SM_Aboubi_Head00") ? 0.02f : 0.04f);
                    component.GetPropertyBlock(block, 0);
                    block.SetFloat(OutlineWidthId, on ? (num2 * num) : 0f);
                    block.SetColor(OutlineColorId, color);
                    component.SetPropertyBlock(block, 0);
                }
            }
        }
    }
}
