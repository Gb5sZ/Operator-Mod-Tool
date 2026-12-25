// Aliados - tratar, arrastar e reviver aliados no OPERATOR (V10)
// Baseado no FireteamRoles, (C) 2026 Archduke, Operator Development Group.
// Reescrito e adaptado em dezembro de 2026. SPDX-License-Identifier: GPL-3.0-or-later

using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace Aliados
{
    /// Tudo que decide vida e morte roda so no host.
    internal static class Host
    {
        class Rec
        {
            internal ulong Id;
            internal Il2Cpp.Health Health;
            internal float Deadline;
            internal int Shooter;
            internal readonly List<ulong> Draggers = new List<ulong>();
            internal int Face;
            internal float Since;
            internal int Missing;
            internal readonly List<KeyValuePair<Il2Cpp.TeamRuntimeData, Transform>> Hidden = new List<KeyValuePair<Il2Cpp.TeamRuntimeData, Transform>>();
        }

        static readonly Dictionary<ulong, Rec> _down = new Dictionary<ulong, Rec>();
        static readonly Dictionary<ulong, int> _used = new Dictionary<ulong, int>();
        static readonly Dictionary<ulong, int> _lastSeq = new Dictionary<ulong, int>();
        internal static bool AllowDeath;
        static float _nextRead, _nextPublish;

        internal static bool IsDown(Il2Cpp.Health h)
        {
            if (_down.Count == 0 || h == null) return false;
            foreach (var r in _down.Values)
                try { if (r.Health != null && r.Health.Pointer == h.Pointer) return true; } catch { }
            return false;
        }

        const int BleedShooter = -3;

        /// true = a morte foi trocada por "abatido".
        internal static bool InterceptDeath(Il2Cpp.Health h, Il2Cpp.HealthBodyPart cause, int shooter)
        {
            if (h == null || h.isBot || h.isDead) return false;
            if (AllowDeath || !State.IsHost) return false;
            if (IsDown(h)) return true;

            var p = State.Find(h);
            string why = null;
            int used = 0;
            if (p != null) _used.TryGetValue(p.Id, out used);
            if (Net.Lobby == 0UL) why = "sem lobby online";
            else if (State.IsPvp) why = "modo PvP";
            else if (p == null) why = "jogador ainda nao identificado";
            else if (!p.HasMod) why = "sem o mod nesta versao";
            else if (used >= Mathf.Max(0, Cfg.RevividasPorMissao.Value)) why = "ja foi revivido " + used + " vezes";
            // So conta tiro que zerou a cabeca. A causa informada pelo jogo nao e confiavel; -3 e sangramento.
            else if (Cfg.TiroNaCabecaMata.Value && h.HeadHP <= 0.01f && shooter != BleedShooter) why = "ferimento fatal na cabeca";
            else if (!AnyRescuer(p.Id)) why = "ninguem de pe para socorrer";

            string info = " (causa " + (int)cause + ", autor " + shooter + ", cabeca " + h.HeadHP.ToString("0") + ", peito " + h.ChestHP.ToString("0")
                + ", abdomen " + h.StomachHP.ToString("0") + ", total " + h.TotalHP.ToString("0") + "; golpes: " + Hits.Take(h) + ")";
            if (why != null) { Mod.Log("MORTE DIRETA: " + (p != null ? p.Name : "?") + ", " + why + info); return false; }

            var r = new Rec { Id = p.Id, Health = h, Shooter = shooter, Since = U.Now, Deadline = U.Now + Cfg.R(Cfg.SegundosAteMorrer, 10f, 900f) };
            _down[p.Id] = r;
            Floor(h);
            HideFromAi(r, p.Root);
            Publish();
            Mod.Log("ABATIDO: " + p.Name + info);
            return true;
        }

        static bool AnyRescuer(ulong victim)
        {
            foreach (var p in State.Peers.Values)
                if (p.Id != victim && p.HasMod && p.Live && !_down.ContainsKey(p.Id)) return true;
            return false;
        }

        /// Mantem um minimo de vida para o jogo nao considerar o jogador morto.
        static void Floor(Il2Cpp.Health h)
        {
            float sum = 0f;
            foreach (var part in Body.Parts)
            {
                float v = Body.Hp(h, part);
                if (v < 5f) { v = 5f; Body.SetHp(h, part, v); }
                sum += v;
            }
            if (h.TotalHP < 5f) h.NetworkTotalHP = sum;
        }

        internal static void Tick()
        {
            if (!State.IsHost)
            {
                if (_down.Count > 0) { _down.Clear(); Net.Set(Net.Down, ""); }
                return;
            }
            if (U.Now >= _nextRead) { _nextRead = U.Now + 0.2f; ReadActions(); ReadDrags(); Watch(); }
            if (_down.Count > 0 && U.Now >= _nextPublish) Publish();
        }

        static void Watch()
        {
            if (_down.Count == 0) return;
            List<ulong> kill = null, drop = null;
            foreach (var r in _down.Values)
            {
                var p = State.Find(r.Id);
                bool dead; try { dead = r.Health == null || r.Health.isDead; } catch { dead = true; }
                if (p == null || dead)
                {
                    if (dead || ++r.Missing > 15) (drop ?? (drop = new List<ulong>())).Add(r.Id);
                    continue;
                }
                r.Missing = 0;
                Floor(r.Health);
                if (r.Face == 0 && U.Now - r.Since > 2f)
                {
                    var doll = Ragdoll.Of(r.Id);
                    r.Face = (doll != null ? doll.FaceDown : Random.value < 0.5f) ? 1 : 2;
                    _nextPublish = 0f;
                }
                if (!AnyRescuer(r.Id)) r.Deadline = Mathf.Min(r.Deadline, U.Now + 4f);
                if (U.Now >= r.Deadline) (kill ?? (kill = new List<ulong>())).Add(r.Id);
            }
            if (drop != null) { foreach (var id in drop) _down.Remove(id); Publish(); }
            if (kill != null) foreach (var id in kill) Kill(id);
        }

        /// Pedidos dos socorristas: seq,tipo,vitima,parte;...  (os ultimos quatro)
        static void ReadActions()
        {
            foreach (var p in new List<Peer>(State.Peers.Values))
            {
                if (!p.HasMod) continue;
                string raw = Net.Get(p.Id, Net.Act);
                int last; _lastSeq.TryGetValue(p.Id, out last);
                if (raw.Length == 0) { _lastSeq[p.Id] = 0; continue; }
                foreach (var row in raw.Split(';'))
                {
                    var f = row.Split(',');
                    if (f.Length < 4) continue;
                    int seq = U.Int(f[0]);
                    if (seq <= last) continue;
                    last = seq;
                    Apply(p, f[1], U.Id(f[2]), (Il2Cpp.HealthBodyPart)U.Int(f[3]));
                }
                _lastSeq[p.Id] = last;
            }
        }

        static void Apply(Peer from, string kind, ulong victimId, Il2Cpp.HealthBodyPart part)
        {
            var v = State.Find(victimId);
            if (v == null || !v.Live) return;
            if (kind == "G")
            {
                if (from.Id == victimId && _down.ContainsKey(victimId)) Kill(victimId);
                return;
            }
            if (from.Id == victimId || !CanHelp(from, v)) return;

            var h = v.Health;
            if (kind == "B") Body.StopBleed(h, part);
            else if (kind == "S") h.CMD_FixFracture(part);
            else if (kind == "T") { Rec t; if (_down.TryGetValue(victimId, out t) && t.Face == 1) { t.Face = 2; Replay.Turned(victimId, from.Id); Publish(); } }
            else if (kind == "R" && _down.ContainsKey(victimId) && !Body.Bleeding(h)
                && !(Cfg.VirarParaReviver.Value && _down[victimId].Face == 1)) Revive(v, from);
        }

        static bool CanHelp(Peer from, Peer victim)
        {
            return from.Live && !_down.ContainsKey(from.Id)
                && Vector3.Distance(from.Pos, victim.Pos) <= Cfg.R(Cfg.Alcance, 1f, 6f) + 2f;
        }

        static void ReadDrags()
        {
            if (_down.Count == 0) return;
            bool changed = false;
            foreach (var r in _down.Values)
            {
                var v = State.Find(r.Id);
                var now = new List<ulong>();
                if (v != null && v.Live)
                    foreach (var p in State.Peers.Values)
                        if (p.HasMod && p.Id != r.Id && U.Id(Net.Get(p.Id, Net.Drag)) == r.Id && CanHelp(p, v)) now.Add(p.Id);
                // no maximo dois; quem ja estava puxando tem preferencia
                var keep = new List<ulong>();
                foreach (var id in r.Draggers) if (now.Contains(id)) keep.Add(id);
                foreach (var id in now) if (keep.Count < 2 && !keep.Contains(id)) keep.Add(id);
                bool same = keep.Count == r.Draggers.Count;
                foreach (var id in keep) if (!r.Draggers.Contains(id)) same = false;
                if (same) continue;
                r.Draggers.Clear(); r.Draggers.AddRange(keep); changed = true;
            }
            if (changed) Publish();
        }

        static void Revive(Peer v, Peer by)
        {
            Rec r; if (!_down.TryGetValue(v.Id, out r)) return;
            _down.Remove(v.Id);
            int used; _used.TryGetValue(v.Id, out used); _used[v.Id] = used + 1;

            var h = v.Health;
            float k = Cfg.R(Cfg.VidaAoReviver, 0.1f, 1f);
            h.ApplyFreshVitals();
            float total = h.TotalHP;
            foreach (var part in Body.Parts) Body.SetHp(h, part, Body.Hp(h, part) * k);
            h.NetworkTotalHP = total * k;

            ShowToAi(r);
            Publish();
            Mod.Log("REVIVIDO: " + v.Name + " por " + by.Name);
        }

        static void Kill(ulong id)
        {
            Rec r; if (!_down.TryGetValue(id, out r)) return;
            _down.Remove(id);
            ShowToAi(r);
            Mod.Log("MORREU: " + id);
            AllowDeath = true;
            try { if (r.Health != null && !r.Health.isDead) r.Health.Die(Il2Cpp.HealthBodyPart.Chest, r.Shooter); }
            finally { AllowDeath = false; Publish(); }
        }

        /// O jogo renasceu este jogador: esquecer o registro.
        internal static void Forget(Il2Cpp.Health h)
        {
            if (!State.IsHost || _down.Count == 0) return;
            foreach (var r in new List<Rec>(_down.Values))
                if (r.Health != null && r.Health.Pointer == h.Pointer) { _down.Remove(r.Id); ShowToAi(r); Publish(); }
        }

        internal static void Clear(string why)
        {
            if (_down.Count > 0) Mod.Log("limpando abatidos: " + why);
            foreach (var r in _down.Values) ShowToAi(r);
            _down.Clear(); _used.Clear();
            Net.Set(Net.Down, "");
        }

        static void Publish()
        {
            _nextPublish = U.Now + 2f;
            var sb = new StringBuilder();
            foreach (var r in _down.Values)
            {
                if (sb.Length > 0) sb.Append(';');
                sb.Append(r.Id).Append(':').Append(Mathf.Max(0, Mathf.CeilToInt(r.Deadline - U.Now))).Append(':').Append(string.Join(",", r.Draggers)).Append(':').Append(r.Face);
            }
            Net.Set(Net.Down, sb.ToString());
        }

        /// Inimigos param de mirar em quem esta abatido.
        static void HideFromAi(Rec r, Transform root)
        {
            Mod.Guard("ia.esconder", () =>
            {
                var teams = Il2Cpp.TeamManager.OperatorTeams;
                if (teams == null || root == null) return;
                for (int id = 0; id <= 8; id++)
                {
                    Il2Cpp.TeamRuntimeData team;
                    if (!teams.TryGetValue(id, out team) || team == null) continue;
                    var list = team.AllTeamsTargets;
                    if (list == null) continue;
                    for (int i = list.Count - 1; i >= 0; i--)
                    {
                        var t = list[i];
                        if (t == null || t.root.Pointer != root.Pointer) continue;
                        r.Hidden.Add(new KeyValuePair<Il2Cpp.TeamRuntimeData, Transform>(team, t));
                    }
                }
                foreach (var kv in r.Hidden) kv.Key.RemoveTarget(kv.Value);
            });
        }

        static void ShowToAi(Rec r)
        {
            Mod.Guard("ia.mostrar", () =>
            {
                foreach (var kv in r.Hidden) if (kv.Value != null) kv.Key.AddTarget(kv.Value);
                r.Hidden.Clear();
            });
        }
    }
}
