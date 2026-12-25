// Aliados - tratar, arrastar e reviver aliados no OPERATOR (V10)
// Baseado no FireteamRoles, (C) 2026 Archduke, Operator Development Group.
// Reescrito e adaptado em dezembro de 2026. SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;

namespace Aliados
{
    /// Uma pose do corpo. Sem tipos do jogo, para poder ser testada fora dele.
    internal class Frame
    {
        internal const byte Version = 1;
        internal double Time;
        internal uint Who;
        internal bool End;
        internal ushort Bones;                      // confere se os ossos sao os mesmos
        internal uint[] Hands = new uint[0];        // quem esta com a mao no colete
        internal float[] P, Q;                      // posicao (x,y,z) e rotacao (x,y,z,w) de cada osso; o 0 e a base

        internal int Count { get { return P == null ? 0 : P.Length / 3; } }

        internal int Write(byte[] d)
        {
            int at = 0;
            d[at++] = Version; d[at++] = (byte)(End ? 1 : 0);
            U32(d, ref at, Who);
            if (End) return at;
            d[at++] = (byte)Bones; d[at++] = (byte)(Bones >> 8);
            d[at++] = (byte)Hands.Length;
            foreach (var h in Hands) U32(d, ref at, h);
            d[at++] = (byte)Count;
            for (int k = 0; k < 3; k++) U32(d, ref at, (uint)BitConverter.SingleToInt32Bits(P[k]));
            for (int i = 0; i < Count; i++)
            {
                if (i > 0) for (int k = 0; k < 3; k++) S16(d, ref at, (P[i * 3 + k] - P[k]) * 5000f);     // 0,2 mm, ate 6,5 m
                for (int k = 0; k < 4; k++) S16(d, ref at, Q[i * 4 + k] * 32767f);
            }
            return at;
        }

        internal static Frame Read(byte[] d, int length, double time)
        {
            if (length < 6 || length > d.Length || d[0] != Version) return null;
            int at = 1;
            var f = new Frame { Time = time, End = (d[at++] & 1) != 0 };
            f.Who = R32(d, ref at);
            if (f.End) return f;
            if (length < 10) return null;
            f.Bones = (ushort)(d[at] | d[at + 1] << 8); at += 2;
            int hands = d[at++];
            if (length < at + hands * 4 + 1) return null;
            f.Hands = new uint[hands];
            for (int i = 0; i < hands; i++) f.Hands[i] = R32(d, ref at);
            int n = d[at++];
            if (n == 0 || length != at + 12 + n * 14 - 6) return null;
            f.P = new float[n * 3]; f.Q = new float[n * 4];
            for (int k = 0; k < 3; k++) { f.P[k] = BitConverter.Int32BitsToSingle((int)R32(d, ref at)); if (float.IsNaN(f.P[k]) || float.IsInfinity(f.P[k])) return null; }
            for (int i = 0; i < n; i++)
            {
                if (i > 0) for (int k = 0; k < 3; k++) f.P[i * 3 + k] = f.P[k] + RS16(d, ref at) / 5000f;
                for (int k = 0; k < 4; k++) f.Q[i * 4 + k] = RS16(d, ref at) / 32767f;
                Norm(f.Q, i * 4);
            }
            return f;
        }

        /// Quase parado em relacao a outra pose.
        internal bool Same(Frame o)
        {
            if (o == null || o.Count != Count || o.Hands.Length != Hands.Length) return false;
            for (int i = 0; i < Hands.Length; i++) if (Hands[i] != o.Hands[i]) return false;
            for (int i = 0; i < P.Length; i++) if (Math.Abs(P[i] - o.P[i]) > 0.002f) return false;
            for (int i = 0; i < Count; i++)
            {
                float dot = 0f; for (int k = 0; k < 4; k++) dot += Q[i * 4 + k] * o.Q[i * 4 + k];
                if (Math.Abs(dot) < 0.99999f) return false;     // cerca de meio grau
            }
            return true;
        }

        internal static Frame Mix(Frame a, Frame b, float t)
        {
            var f = new Frame { Time = a.Time, Who = a.Who, Bones = a.Bones, Hands = a.Hands, P = new float[a.P.Length], Q = new float[a.Q.Length] };
            for (int i = 0; i < f.P.Length; i++) f.P[i] = a.P[i] + (b.P[i] - a.P[i]) * t;
            for (int i = 0; i < f.Count; i++)
            {
                float dot = 0f; for (int k = 0; k < 4; k++) dot += a.Q[i * 4 + k] * b.Q[i * 4 + k];
                float s = dot < 0f ? -1f : 1f;
                for (int k = 0; k < 4; k++) { float x = a.Q[i * 4 + k]; f.Q[i * 4 + k] = x + (b.Q[i * 4 + k] * s - x) * t; }
                Norm(f.Q, i * 4);
            }
            return f;
        }

        static void Norm(float[] q, int at)
        {
            float m = 0f; for (int k = 0; k < 4; k++) m += q[at + k] * q[at + k];
            if (m < 0.0001f) { q[at] = q[at + 1] = q[at + 2] = 0f; q[at + 3] = 1f; return; }
            m = 1f / (float)Math.Sqrt(m); for (int k = 0; k < 4; k++) q[at + k] *= m;
        }

        static void U32(byte[] d, ref int at, uint v) { for (int k = 0; k < 4; k++) d[at++] = (byte)(v >> (8 * k)); }
        static uint R32(byte[] d, ref int at) { uint v = 0; for (int k = 0; k < 4; k++) v |= (uint)d[at++] << (8 * k); return v; }
        static void S16(byte[] d, ref int at, float v)
        { short s = (short)Math.Max(-32767f, Math.Min(32767f, (float)Math.Round(v))); d[at++] = (byte)s; d[at++] = (byte)(s >> 8); }
        static float RS16(byte[] d, ref int at) { short s = (short)(d[at] | d[at + 1] << 8); at += 2; return s; }
    }

    /// Poses de um jogador ao longo do replay. Responde qualquer instante, para avancar e voltar.
    internal class Track
    {
        internal const double Step = 1.0 / 15.0, Rest = 1.0, Lost = 2.0;
        internal readonly List<Frame> Frames = new List<Frame>();

        internal Frame At(double time)
        {
            int lo = 0, hi = Frames.Count;
            while (lo < hi) { int m = (lo + hi) / 2; if (Frames[m].Time <= time) lo = m + 1; else hi = m; }
            if (lo == 0) return null;
            var a = Frames[lo - 1];
            if (a.End || time - a.Time > Lost) return null;
            if (lo == Frames.Count) return a;
            var b = Frames[lo];
            if (b.End || b.Count != a.Count || b.Time - a.Time > Lost) return a;
            // parado, o corpo e gravado poucas vezes: segurar a pose e so mexer no fim do intervalo
            double from = Math.Max(a.Time, b.Time - Step * 1.5), span = b.Time - from;
            if (time <= from || span < 0.0001) return a;
            return Frame.Mix(a, b, (float)((time - from) / span));
        }
    }
}
