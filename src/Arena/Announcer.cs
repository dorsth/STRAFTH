// STRAFTH - a STRAFTAT mod (BepInEx 5). Dorsth was here.
using System;
using System.Collections.Generic;
using UnityEngine;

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
            Welcome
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

        private static bool Off => Cfg.AnnouncerVolume.Value <= 0.001f;

        private void Awake()
        {
            I = this;
            src = base.gameObject.AddComponent<AudioSource>();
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
            List<Waiting> list = I.queue;
            for (int i = 0; i < list.Count; i++)
            {
                if (!(list[i].Kind != kind))
                {
                    if (list[i].Rank > rank)
                    {
                        return;
                    }
                    list.RemoveAt(i);
                    break;
                }
            }
            list.Add(new Waiting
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
            float now = Time.unscaledTime;
            queue.RemoveAll((Waiting w) => w.Until < now);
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
            if (clips == null)
            {
                Load();
            }
            AudioClip audioClip = clips[(int)line];
            if (!(audioClip == null))
            {
                float num = Cfg.AnnouncerVolume.Value * Boost;
                int num2 = Mathf.Max(1, Mathf.CeilToInt(num - 0.001f));
                for (int i = 0; i < num2; i++)
                {
                    src.PlayOneShot(audioClip, num / (float)num2);
                }
                busyUntil = Time.unscaledTime + audioClip.length + Gap;
            }
        }

        private void Load()
        {
            clips = new AudioClip[Enum.GetValues(typeof(Line)).Length];
            Add(Line.Fight, VoiceData.Fight, 25152);
            Add(Line.Victory, VoiceData.Victory, 41483);
            Add(Line.Defeat, VoiceData.Defeat, 36684);
            Add(Line.Knockout, VoiceData.Knockout, 39589);
            Add(Line.DoubleKnockout, VoiceData.DoubleKnockout, 57658);
            Add(Line.Eliminated, VoiceData.Eliminated, 44674);
            Add(Line.LastLife, VoiceData.LastLife, 48749);
            Add(Line.DoubleKill, VoiceData.DoubleKill, 48266);
            Add(Line.MultiKill, VoiceData.MultiKill, 50516);
            Add(Line.Streak5, VoiceData.Streak5, 45439);
            Add(Line.Streak10, VoiceData.Streak10, 64743);
            Add(Line.Streak15, VoiceData.Streak15, 72813);
            Add(Line.TakenLead, VoiceData.TakenLead, 56433);
            Add(Line.LostLead, VoiceData.LostLead, 62211);
            Add(Line.FiveFragsLeft, VoiceData.FiveFragsLeft, 55449);
            Add(Line.OneFragLeft, VoiceData.OneFragLeft, 58003);
            Add(Line.OneMinute, VoiceData.OneMinute, 63178);
            Add(Line.Welcome, VoiceData.Welcome, VoiceData.WelcomeSamples);
        }

        private void Add(Line line, byte[] data, int samples)
        {
            try
            {
                AudioClip audioClip = AudioClip.Create("ST_" + line, samples, 1, 32000, stream: false);
                audioClip.SetData(Decode(data, samples), 0);
                clips[(int)line] = audioClip;
            }
            catch (Exception ex)
            {
                Plugin.Log.LogWarning("Announcer line " + line.ToString() + " failed: " + ex.Message);
            }
        }

        private static float[] Decode(byte[] data, int samples)
        {
            float[] array = new float[samples];
            int num = 0;
            int num2 = 0;
            for (int i = 0; i < samples; i++)
            {
                int num3 = data[i >> 1];
                int num4 = (((i & 1) == 0) ? (num3 & 0xF) : (num3 >> 4));
                int num5 = Steps[num2];
                int num6 = num5 >> 3;
                if (((uint)num4 & 4u) != 0)
                {
                    num6 += num5;
                }
                if (((uint)num4 & 2u) != 0)
                {
                    num6 += num5 >> 1;
                }
                if (((uint)num4 & (true ? 1u : 0u)) != 0)
                {
                    num6 += num5 >> 2;
                }
                num = ((((uint)num4 & 8u) != 0) ? (num - num6) : (num + num6));
                if (num > 32767)
                {
                    num = 32767;
                }
                else if (num < -32768)
                {
                    num = -32768;
                }
                num2 += IndexMove[num4 & 7];
                if (num2 < 0)
                {
                    num2 = 0;
                }
                else if (num2 > 88)
                {
                    num2 = 88;
                }
                array[i] = (float)num / 32768f;
            }
            return array;
        }
    }
}
