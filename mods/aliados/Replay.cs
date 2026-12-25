// Aliados - tratar, arrastar e reviver aliados no OPERATOR (V10)
// Baseado no FireteamRoles, (C) 2026 Archduke, Operator Development Group.
// Reescrito e adaptado em dezembro de 2026. SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;

namespace Aliados
{
    /// O replay do jogo guarda so o que passa pela rede dele. O host grava aqui, dentro do mesmo arquivo,
    /// a pose real de quem esta abatido. Quem salva o replay pela sala recebe tudo junto.
    /// O jogo ignora eventos que nao conhece, entao o arquivo abre normalmente sem o mod.
    internal static class Replay
    {
        const byte Event = 0xA7, KindEvent = 2;
        const int RecordHeader = 10;

        // ---- gravar (host) ----

        class Rec { internal Frame Last; internal double Sent = -9, Looked = -9; internal bool Seen; }
        static readonly Dictionary<uint, Rec> _rec = new Dictionary<uint, Rec>();
        static readonly byte[] _out = new byte[1024];
        static Il2CppStructArray<byte> _native;
        static System.IntPtr _file; static bool _said;

        static readonly Dictionary<ulong, KeyValuePair<ulong, float>> _turns = new Dictionary<ulong, KeyValuePair<ulong, float>>();
        /// Alguem virou o corpo: a mao dele tambem aparece no replay.
        internal static void Turned(ulong victim, ulong by) { _turns[victim] = new KeyValuePair<ulong, float>(by, U.Now + 1.5f); }

        internal static void Record()
        {
            if (Ragdoll.All.Count == 0 && _rec.Count == 0) return;
            if (!Cfg.CorpoNoReplay.Value || !State.IsHost || !Il2Cpp.ReplayRecorder.IsRecording) { _rec.Clear(); return; }
            var cap = Il2Cpp.ReplayRecorder._capture;
            if (cap == null || cap.Faulted) { _rec.Clear(); return; }
            if (cap.Pointer != _file) { _file = cap.Pointer; _rec.Clear(); _said = false; }
            double now = Il2CppMirror.NetworkTime.localTime;

            foreach (var r in _rec.Values) r.Seen = false;
            foreach (var kv in Ragdoll.All)
            {
                var p = State.Find(kv.Key);
                if (p == null || !p.Live) continue;
                uint who = p.Health.netId;
                if (who == 0U) continue;
                Rec r;
                if (!_rec.TryGetValue(who, out r)) _rec[who] = r = new Rec();
                r.Seen = true;
                if (now - r.Looked < Track.Step * 0.95) continue;
                r.Looked = now;
                var f = kv.Value.Capture();
                if (f == null) continue;
                f.Who = who; f.Hands = Hands(p);
                if (f.Same(r.Last) && now - r.Sent < Track.Rest) continue;
                r.Last = f; r.Sent = now;
                Append(cap, f, now);
                if (!_said) { _said = true; Mod.Log("replay: gravando o corpo dos abatidos"); }
            }
            List<uint> gone = null;
            foreach (var kv in _rec) if (!kv.Value.Seen) (gone ?? (gone = new List<uint>())).Add(kv.Key);
            if (gone != null) foreach (var who in gone) { _rec.Remove(who); Append(cap, new Frame { Who = who, End = true }, now); }
        }

        static uint[] Hands(Peer v)
        {
            var l = new List<uint>();
            if (v.Downed && Cfg.MaoNoColete.Value)
            {
                foreach (var id in v.Draggers) Add(l, id);
                KeyValuePair<ulong, float> t;
                if (_turns.TryGetValue(v.Id, out t)) { if (U.Now < t.Value) Add(l, t.Key); else _turns.Remove(v.Id); }
            }
            return l.ToArray();
        }

        static void Add(List<uint> l, ulong id)
        {
            var p = State.Find(id);
            if (p == null || !p.Live) return;
            uint n = p.Health.netId;
            if (n != 0U && !l.Contains(n)) l.Add(n);
        }

        static void Append(Il2Cpp.ReplayCapture cap, Frame f, double now)
        {
            int n = f.Write(_out);
            if (_native == null) _native = new Il2CppStructArray<byte>(_out.Length);
            for (int i = 0; i < n; i++) _native[i] = _out[i];
            cap.AppendEvent(Event, _native, n, now);
        }

        // ---- assistir ----

        static readonly Dictionary<uint, Track> _tracks = new Dictionary<uint, Track>();
        class Puppet { internal Ragdoll Body; internal Peer P; internal Frame Pose; }
        static readonly Dictionary<uint, Puppet> _shown = new Dictionary<uint, Puppet>();
        static readonly Dictionary<ulong, Peer> _people = new Dictionary<ulong, Peer>();
        static readonly HashSet<System.IntPtr> _refused = new HashSet<System.IntPtr>();
        static bool _watching, _playedLog;

        /// Chamado quando o jogo abre um replay, antes de comecar a tocar.
        internal static unsafe void Open(Il2Cpp.ReplayFileReader reader)
        {
            Close();
            if (reader == null) return;
            Il2CppStructArray<byte> raw = null;
            var body = new byte[1024];
            int count = 0;
            var chunks = reader.Chunks;
            for (int c = 0; c < chunks.Count; c++)
            {
                int len = reader.ReadChunk(c, ref raw);
                if (raw == null) continue;
                len = Math.Min(len, raw.Length);
                double t0 = chunks[c].T0;
                byte* d = (byte*)raw.Pointer + 4 * System.IntPtr.Size;       // dados da matriz do il2cpp
                for (int at = 0; at + RecordHeader <= len;)
                {
                    uint us = *(uint*)(d + at + 2); int size = *(int*)(d + at + 6);
                    if (size < 0 || size > len - at - RecordHeader) break;
                    if (d[at] == KindEvent && d[at + 1] == Event && size <= body.Length)
                    {
                        for (int i = 0; i < size; i++) body[i] = d[at + RecordHeader + i];
                        var f = Frame.Read(body, size, t0 + us * 1e-6);
                        if (f != null)
                        {
                            Track t;
                            if (!_tracks.TryGetValue(f.Who, out t)) _tracks[f.Who] = t = new Track();
                            t.Frames.Add(f); count++;
                        }
                    }
                    at += RecordHeader + size;
                }
            }
            foreach (var t in _tracks.Values)
            {   // estavel: mantem a ordem de gravacao em tempos iguais
                var l = new List<Frame>(System.Linq.Enumerable.OrderBy(t.Frames, x => x.Time));
                t.Frames.Clear(); t.Frames.AddRange(l);
            }
            _watching = _tracks.Count > 0; _playedLog = false;
            Mod.Log(_watching ? "replay: " + count + " poses de " + _tracks.Count + " abatido(s)" : "replay sem corpos gravados pelo mod");
        }

        internal static void Close()
        {
            foreach (var s in new List<Puppet>(_shown.Values)) Drop(s, false);
            _shown.Clear(); _tracks.Clear(); _people.Clear(); _refused.Clear(); _watching = false;
        }

        internal static void Scene()
        {   // o mapa do replay carrega depois de abrir o arquivo: guardar as poses
            _shown.Clear(); _people.Clear(); _refused.Clear(); _rec.Clear(); _turns.Clear();
        }

        /// O jogo vai matar este corpo: devolver a animacao antes.
        internal static void HandOver(Il2Cpp.Health h)
        {
            if (_shown.Count == 0 || h == null) return;
            foreach (var kv in new List<KeyValuePair<uint, Puppet>>(_shown))
                if (kv.Value.P.Health != null && kv.Value.P.Health.Pointer == h.Pointer) { _shown.Remove(kv.Key); Drop(kv.Value, false); }
        }

        internal static void LateTick()
        {
            if (!_watching) return;
            if (!Il2Cpp.ReplayPlayback.Active) { Close(); return; }
            double now = Il2Cpp.ReplayViewer.Position;
            var want = new Dictionary<ulong, ulong>();
            foreach (var kv in _tracks)
            {
                var f = kv.Value.At(now);
                Puppet s; _shown.TryGetValue(kv.Key, out s);
                if (s != null && !(s.P.Live && s.Body.Valid())) { _shown.Remove(kv.Key); if (s.P.Root != null && s.Body.Valid()) Drop(s, false); s = null; }
                if (f == null) { if (s != null) { _shown.Remove(kv.Key); Drop(s, true); } continue; }
                if (s == null)
                {
                    var p = Person(kv.Key);
                    if (p == null || !p.Live || _refused.Contains(p.Health.Pointer)) continue;
                    Ragdoll.Settle(p);
                    var body = Ragdoll.Puppet(p, f.Bones, f.Count);
                    if (body == null) { _refused.Add(p.Health.Pointer); Mod.Log("replay: ossos diferentes, corpo de " + kv.Key + " nao mostrado"); continue; }
                    _shown[kv.Key] = s = new Puppet { Body = body, P = p };
                    p.ChestBone = body.ChestBone;
                    if (!_playedLog) { _playedLog = true; Mod.Log("replay: mostrando o corpo do abatido"); }
                }
                s.Pose = f; s.Body.Show(f);
                foreach (var h in f.Hands) want[h] = kv.Key;
            }
            if (Cfg.MaoNoColete.Value) Mod.Guard("replay.mao", () => Grip.Run(want, id => Person((uint)id)));
        }

        static void Drop(Puppet s, bool lying)
        {
            Mod.Guard("replay.corpo", () => { if (s.Body.Valid()) s.Body.EndPuppet(lying); });
            s.P.ChestBone = null;
        }

        static Peer Person(uint netId)
        {
            Peer p;
            if (_people.TryGetValue(netId, out p) && p.Pn != null && p.Health != null && p.Root != null) return p;
            _people.Remove(netId);
            var all = Il2CppMirror.NetworkClient.spawned;
            Il2CppMirror.NetworkIdentity ni;
            if (all == null || !all.TryGetValue(netId, out ni) || ni == null) return null;
            var h = ni.GetComponentInChildren<Il2Cpp.Health>(true);
            if (h == null) return null;
            var pn = h.playerNetworking;
            if (pn == null) pn = h.transform.root.GetComponentInChildren<Il2Cpp.PlayerNetworking>(true);
            if (pn == null) return null;
            p = new Peer { Id = netId, Pn = pn, Health = h, Root = pn.transform.root };
            _people[netId] = p;
            return p;
        }
    }
}
