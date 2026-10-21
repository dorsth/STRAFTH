// STRAFTH - a STRAFTAT mod (BepInEx 5). Dorsth was here.
using System;
using System.Collections.Generic;
using UnityEngine;
using FishNet;
using FishNet.Component.Transforming;
using FishNet.Managing.Client;
using FishNet.Managing.Timing;
using FishNet.Object;
using HarmonyLib;
using Strafth.AimTrainer;
using System.Collections;
using System.Globalization;
using System.Reflection;
using TMPro;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Strafth
{
    // The announcer: short voice lines for the big moments in multiplayer (fight, victory and defeat, knockouts,
    // multi kills and kill streaks, taking or losing the lead, frags left, one minute left). Lines wait in a queue
    // so they never talk over each other, the more important one first. Played at the announcer volume.
    internal sealed class Announcer : MonoBehaviour
    {
        public enum Line
        {
            Fight,
            Victory,
            Defeat,
            Knockout,
            DoubleKnockout,
            Eliminated,
            LastLife,
            DoubleKill,
            MultiKill,
            Streak5,
            Streak10,
            Streak15,
            TakenLead,
            LostLead,
            FiveFragsLeft,
            OneFragLeft,
            OneMinute,
            Welcome,
            NewRecord
        }

        private sealed class Waiting
        {
            public Line Line;

            public int Rank;

            public string Kind;

            public float Until;
        }

        private static Announcer I;

        private AudioSource src;

        private AudioClip[] clips;

        private readonly List<Waiting> queue = new List<Waiting>();

        private float busyUntil;

        private const float Gap = 0.12f;

        private const float Boost = 2f;

        private static readonly int[] Steps = new int[89]
        {
            7, 8, 9, 10, 11, 12, 13, 14, 16, 17,
            19, 21, 23, 25, 28, 31, 34, 37, 41, 45,
            50, 55, 60, 66, 73, 80, 88, 97, 107, 118,
            130, 143, 157, 173, 190, 209, 230, 253, 279, 307,
            337, 371, 408, 449, 494, 544, 598, 658, 724, 796,
            876, 963, 1060, 1166, 1282, 1411, 1552, 1707, 1878, 2066,
            2272, 2499, 2749, 3024, 3327, 3660, 4026, 4428, 4871, 5358,
            5894, 6484, 7132, 7845, 8630, 9493, 10442, 11487, 12635, 13899,
            15289, 16818, 18500, 20350, 22385, 24623, 27086, 29794, 32767
        };

        private static readonly int[] IndexMove = new int[8] { -1, -1, -1, -1, 2, 4, 6, 8 };

        private const float WelcomeLevel = 0.45f;

        private static bool Off => Cfg.AnnouncerVolume.Value <= 0.001f;

        private void Awake()
        {
            I = this;
            src = gameObject.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.spatialBlend = 0f;
            src.bypassReverbZones = true;
        }

        public static void Say(Line line, int rank, string kind, float life = 3f)
        {
            if (I == null || Off)
            {
                return;
            }
            List<Waiting> pending = I.queue;
            for (int i = 0; i < pending.Count; i++)
            {
                if (!(pending[i].Kind != kind))
                {
                    if (pending[i].Rank > rank)
                    {
                        return;
                    }
                    pending.RemoveAt(i);
                    break;
                }
            }
            pending.Add(new Waiting
            {
                Line = line,
                Rank = rank,
                Kind = kind,
                Until = Time.unscaledTime + life
            });
        }

        // "welcome to STRAFTH", once per game launch: the first time the menu opens
        private static bool welcomed;
        public static void Welcome()
        {
            if (welcomed || !Cfg.WelcomeVoice.Value) return;
            welcomed = true;
            Say(Line.Welcome, 0, "welcome", 4f);
        }

        public static void Clear()
        {
            if (I != null)
            {
                I.queue.Clear();
            }
        }

        public static void Preview()
        {
            if (!(I == null) && !Off && !(Time.unscaledTime < I.busyUntil))
            {
                I.Play(Line.Fight);
            }
        }

        private void Update()
        {
            if (queue.Count == 0 || Time.unscaledTime < busyUntil)
            {
                return;
            }
            float unscaledTime = Time.unscaledTime;
            for (int num = queue.Count - 1; num >= 0; num--)
            {
                if (queue[num].Until < unscaledTime)
                {
                    queue.RemoveAt(num);
                }
            }
            if (queue.Count == 0)
            {
                return;
            }
            Waiting waiting = queue[0];
            foreach (Waiting item in queue)
            {
                if (item.Rank > waiting.Rank)
                {
                    waiting = item;
                }
            }
            queue.Remove(waiting);
            if (!Off)
            {
                Play(waiting.Line);
            }
        }

        private void Play(Line line)
        {
            AudioClip clip = Clip(line);
            if (!(clip == null))
            {
                // the welcome is as loud as the other lines, but it plays in the quiet menu with nothing around it, so
                // it came across louder: a bit lower
                float volume = Cfg.AnnouncerVolume.Value * Boost * (line == Line.Welcome ? WelcomeLevel : 1f);
                int shots = Mathf.Max(1, Mathf.CeilToInt(volume - 0.001f));
                for (int i = 0; i < shots; i++)
                {
                    src.PlayOneShot(clip, volume / (float)shots);
                }
                busyUntil = Time.unscaledTime + clip.length + Gap;
            }
        }

        // Each line is decoded the first time it plays (about a millisecond), not all of them at once on the first
        // line of the game (which with the welcome line off came at "fight", as a match started).
        private bool[] tried;

        private AudioClip Clip(Line line)
        {
            int i = (int)line;
            if (clips == null)
            {
                int n = Enum.GetValues(typeof(Line)).Length;
                clips = new AudioClip[n];
                tried = new bool[n];
            }
            if (i < 0 || i >= clips.Length) return null;
            if (clips[i] == null && !tried[i])
            {
                tried[i] = true;
                byte[] data;
                int samples;
                if (Source(line, out data, out samples)) Add(line, data, samples);
            }
            return clips[i];
        }

        private static bool Source(Line line, out byte[] data, out int samples)
        {
            switch (line)
            {
                case Line.Fight: data = VoiceData.Fight; samples = VoiceData.FightSamples; return true;
                case Line.Victory: data = VoiceData.Victory; samples = VoiceData.VictorySamples; return true;
                case Line.Defeat: data = VoiceData.Defeat; samples = VoiceData.DefeatSamples; return true;
                case Line.Knockout: data = VoiceData.Knockout; samples = VoiceData.KnockoutSamples; return true;
                case Line.DoubleKnockout: data = VoiceData.DoubleKnockout; samples = VoiceData.DoubleKnockoutSamples; return true;
                case Line.Eliminated: data = VoiceData.Eliminated; samples = VoiceData.EliminatedSamples; return true;
                case Line.LastLife: data = VoiceData.LastLife; samples = VoiceData.LastLifeSamples; return true;
                case Line.DoubleKill: data = VoiceData.DoubleKill; samples = VoiceData.DoubleKillSamples; return true;
                case Line.MultiKill: data = VoiceData.MultiKill; samples = VoiceData.MultiKillSamples; return true;
                case Line.Streak5: data = VoiceData.Streak5; samples = VoiceData.Streak5Samples; return true;
                case Line.Streak10: data = VoiceData.Streak10; samples = VoiceData.Streak10Samples; return true;
                case Line.Streak15: data = VoiceData.Streak15; samples = VoiceData.Streak15Samples; return true;
                case Line.TakenLead: data = VoiceData.TakenLead; samples = VoiceData.TakenLeadSamples; return true;
                case Line.LostLead: data = VoiceData.LostLead; samples = VoiceData.LostLeadSamples; return true;
                case Line.FiveFragsLeft: data = VoiceData.FiveFragsLeft; samples = VoiceData.FiveFragsLeftSamples; return true;
                case Line.OneFragLeft: data = VoiceData.OneFragLeft; samples = VoiceData.OneFragLeftSamples; return true;
                case Line.OneMinute: data = VoiceData.OneMinute; samples = VoiceData.OneMinuteSamples; return true;
                case Line.Welcome: data = VoiceData.Welcome; samples = VoiceData.WelcomeSamples; return true;
                case Line.NewRecord: data = VoiceData.NewRecord; samples = VoiceData.NewRecordSamples; return true;
                default: data = null; samples = 0; return false;
            }
        }

        private void Add(Line line, byte[] data, int samples)
        {
            try
            {
                AudioClip clip = AudioClip.Create("ST_" + line, samples, 1, VoiceData.Rate, stream: false);
                clip.SetData(Decode(data, samples), 0);
                clips[(int)line] = clip;
            }
            catch (Exception ex)
            {
                Plugin.Log.LogWarning("Announcer line " + line.ToString() + " failed: " + ex.Message);
            }
        }

        private static float[] Decode(byte[] data, int samples)
        {
            float[] pcm = new float[samples];
            int sample = 0;
            int index = 0;
            for (int i = 0; i < samples; i++)
            {
                int packed = data[i >> 1];
                int code = (((i & 1) == 0) ? (packed & 0xF) : (packed >> 4));
                int step = Steps[index];
                int delta = step >> 3;
                if ((code & 4) != 0)
                {
                    delta += step;
                }
                if ((code & 2) != 0)
                {
                    delta += step >> 1;
                }
                if ((code & 1) != 0)
                {
                    delta += step >> 2;
                }
                sample = (((code & 8) != 0) ? (sample - delta) : (sample + delta));
                if (sample > 32767)
                {
                    sample = 32767;
                }
                else if (sample < -32768)
                {
                    sample = -32768;
                }
                index += IndexMove[code & 7];
                if (index < 0)
                {
                    index = 0;
                }
                else if (index > 88)
                {
                    index = 88;
                }
                pcm[i] = (float)sample / 32768f;
            }
            return pcm;
        }
    }
}
