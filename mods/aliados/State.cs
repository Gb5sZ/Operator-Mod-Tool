// Aliados - tratar, arrastar e reviver aliados no OPERATOR (V10)
// Baseado no FireteamRoles, (C) 2026 Archduke, Operator Development Group.
// Reescrito e adaptado em dezembro de 2026. SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using UnityEngine;
using Steam = Il2CppSteamworks.SteamMatchmaking;
using CSteamID = Il2CppSteamworks.CSteamID;

namespace Aliados
{
    internal class Peer
    {
        internal ulong Id;
        internal string Name = "?";
        internal bool HasMod;
        internal bool Downed, Treated;
        internal float DiesAt;
        internal int Face;                          // 0 ainda caindo, 1 de brucos, 2 barriga para cima
        internal readonly List<ulong> Draggers = new List<ulong>();
        internal Il2Cpp.PlayerNetworking Pn;
        internal Il2Cpp.Health Health;
        internal Transform Root;
        internal Transform ChestBone;               // so no replay

        internal bool Live { get { try { return Pn != null && Health != null && Root != null && !Health.isDead; } catch { return false; } } }
        internal Vector3 Pos { get { return Root.position; } }
        /// Onde o corpo aparece na tela.
        internal Vector3 BodyPos { get { var r = Ragdoll.Of(Id); return r != null ? r.ChestPos : Pos; } }
    }

    /// Mensagens entre jogadores: dados de membro do lobby da Steam.
    internal static class Net
    {
        internal const string Ver = "aliados_v", Down = "aliados_down", Act = "aliados_act", Drag = "aliados_drag", Treat = "aliados_treat";
        internal const string Schema = "10";
        internal static ulong Self, Lobby, Owner;
        static readonly Dictionary<string, string> _mine = new Dictionary<string, string>();

        internal static void Refresh()
        {
            try { Self = Il2CppSteamworks.SteamUser.GetSteamID().m_SteamID; } catch { }
            ulong lobby = 0UL;
            try { var s = Il2CppVectorGames.SteamLobby.singleton; if (s != null) lobby = s.lobbyID.m_SteamID; } catch { }
            if (lobby != Lobby)
            {
                Lobby = lobby;
                _mine.Clear();
                Mod.Log(lobby == 0UL ? "fora de lobby" : "no lobby " + lobby);
                if (lobby != 0UL) { Set(Ver, Schema); Set(Down, ""); Set(Act, ""); Set(Drag, ""); Set(Treat, ""); }
            }
            Owner = 0UL;
            if (Lobby != 0UL) try { Owner = Steam.GetLobbyOwner(new CSteamID(Lobby)).m_SteamID; } catch { }
        }

        internal static void Set(string key, string value)
        {
            string old;
            if (_mine.TryGetValue(key, out old) && old == value) return;
            _mine[key] = value;
            if (Lobby != 0UL) Steam.SetLobbyMemberData(new CSteamID(Lobby), key, value);
        }

        internal static string Get(ulong member, string key)
        {
            string v;
            if (member == Self) return _mine.TryGetValue(key, out v) ? v : "";
            if (Lobby == 0UL || member == 0UL) return "";
            return Steam.GetLobbyMemberData(new CSteamID(Lobby), new CSteamID(member), key) ?? "";
        }

        internal static List<ulong> Members()
        {
            var l = new List<ulong>();
            if (Lobby != 0UL)
            {
                var id = new CSteamID(Lobby);
                int n = Steam.GetNumLobbyMembers(id);
                for (int i = 0; i < n; i++) l.Add(Steam.GetLobbyMemberByIndex(id, i).m_SteamID);
            }
            if (!l.Contains(Self) && Self != 0UL) l.Add(Self);
            return l;
        }
    }

    internal static class State
    {
        internal static readonly Dictionary<ulong, Peer> Peers = new Dictionary<ulong, Peer>();
        internal static bool IsPvp;
        static float _nextPoll, _nextScan;

        internal static bool IsHost { get { try { return Il2CppMirror.NetworkServer.active; } catch { return false; } } }
        internal static bool Enabled { get { return Net.Lobby != 0UL && !IsPvp; } }
        internal static Peer Me { get { return Find(Net.Self); } }
        internal static Peer Find(ulong id) { Peer p; return Peers.TryGetValue(id, out p) ? p : null; }

        internal static Peer Find(Il2Cpp.Health h)
        {
            foreach (var p in Peers.Values)
                try { if (p.Health != null && p.Health.Pointer == h.Pointer) return p; } catch { }
            return null;
        }

        internal static void OnScene() { Peers.Clear(); _nextScan = 0f; _nextPoll = 0f; }

        internal static void Tick()
        {
            if (U.Now < _nextPoll) return;
            _nextPoll = U.Now + 0.2f;

            Net.Refresh();
            var members = Net.Members();
            if (U.Now >= _nextScan)
            {
                _nextScan = U.Now + 1f;
                bool was = IsPvp;
                try { IsPvp = Il2Cpp.OperationsManager.IsPVP; } catch { IsPvp = false; }
                if (was != IsPvp) Mod.Log(IsPvp ? "modo PvP: mod desligado" : "modo cooperativo: mod ligado");
                Rescan(members);
            }

            for (int i = 0; i < members.Count; i++)
            {
                var p = Find(members[i]);
                if (p != null) p.HasMod = p.Id == Net.Self || Net.Get(p.Id, Net.Ver) == Net.Schema;
            }
            if (Enabled) ReadDowned();
        }

        static void Rescan(List<ulong> members)
        {
            var gone = new List<ulong>();
            foreach (var kv in Peers)
            {
                kv.Value.Pn = null; kv.Value.Health = null; kv.Value.Root = null;
                if (!members.Contains(kv.Key)) gone.Add(kv.Key);
            }
            foreach (var g in gone) Peers.Remove(g);
            foreach (var m in members) if (m != 0UL && !Peers.ContainsKey(m)) Peers[m] = new Peer { Id = m };

            Il2CppSystem.Collections.Generic.HashSet<Il2Cpp.Health> alive = null;
            try { alive = Il2Cpp.Health.AllAlivePlayers; } catch { }
            if (alive == null) return;

            var e = alive.GetEnumerator();
            while (e.MoveNext())
            {
                try
                {
                    var h = e.Current;
                    if (h == null || h.isBot) continue;
                    var pn = h.playerNetworking;
                    if (pn == null) pn = h.transform.root.GetComponentInChildren<Il2Cpp.PlayerNetworking>(true);
                    if (pn == null) continue;
                    var pm = pn.PlayerMaster;
                    ulong id = pm != null ? pm.NetworkthisPlayerSteam64 : 0UL;
                    if (id == 0UL && pn.isOwned) id = Net.Self;
                    var p = Find(id);
                    if (p == null) continue;
                    p.Pn = pn; p.Health = h; p.Root = pn.transform.root;
                    if (pm != null && !string.IsNullOrEmpty(pm.NetworkthisPlayerName)) p.Name = pm.NetworkthisPlayerName;
                }
                catch { }
            }
        }

        /// Lista de abatidos publicada pelo host: id:segundos:quemArrasta,quemArrasta:lado;...
        static void ReadDowned()
        {
            string raw = Net.Get(IsHost ? Net.Self : Net.Owner, Net.Down);
            var seen = new HashSet<ulong>();
            foreach (var row in raw.Split(';'))
            {
                var f = row.Split(':');
                if (f.Length < 4) continue;
                var p = Find(U.Id(f[0]));
                if (p == null) continue;
                seen.Add(p.Id);
                float at = U.Now + U.Int(f[1]);
                if (!p.Downed)
                {
                    p.DiesAt = at;
                    if (p.Id != Net.Self) Hud.Toast(p.Name + " is down!");
                }
                else if (at < p.DiesAt || at > p.DiesAt + 3f) p.DiesAt = at;
                p.Downed = true;
                p.Draggers.Clear();
                foreach (var d in f[2].Split(',')) { ulong id = U.Id(d); if (id != 0UL) p.Draggers.Add(id); }
                p.Face = U.Int(f[3]);
            }
            foreach (var p in Peers.Values) p.Treated = false;
            foreach (var p in Peers.Values)
            {
                if (!p.HasMod) continue;
                var v = Find(U.Id(Net.Get(p.Id, Net.Treat)));
                if (v != null) v.Treated = true;
            }
            foreach (var p in Peers.Values)
                if (p.Downed && !seen.Contains(p.Id)) { p.Downed = false; p.Draggers.Clear(); p.Face = 0; }
        }
    }

    internal static class Body
    {
        internal static readonly Il2Cpp.HealthBodyPart[] Parts =
        {
            Il2Cpp.HealthBodyPart.Head, Il2Cpp.HealthBodyPart.Chest, Il2Cpp.HealthBodyPart.Stomach,
            Il2Cpp.HealthBodyPart.LArm, Il2Cpp.HealthBodyPart.RArm, Il2Cpp.HealthBodyPart.LLeg, Il2Cpp.HealthBodyPart.RLeg
        };

        static readonly string[] Names = { "head", "chest", "stomach", "left arm", "right arm", "left leg", "right leg" };
        internal static string Name(Il2Cpp.HealthBodyPart p) { int i = (int)p; return i >= 0 && i < Names.Length ? Names[i] : "body"; }

        internal static float Hp(Il2Cpp.Health h, Il2Cpp.HealthBodyPart p)
        {
            switch ((int)p)
            {
                case 0: return h.HeadHP; case 1: return h.ChestHP; case 2: return h.StomachHP; case 3: return h.LArmHP;
                case 4: return h.RArmHP; case 5: return h.LLegHP; case 6: return h.RLegHP; default: return 0f;
            }
        }

        internal static void SetHp(Il2Cpp.Health h, Il2Cpp.HealthBodyPart p, float v)
        {
            switch ((int)p)
            {
                case 0: h.NetworkHeadHP = v; break; case 1: h.NetworkChestHP = v; break; case 2: h.NetworkStomachHP = v; break;
                case 3: h.NetworkLArmHP = v; break; case 4: h.NetworkRArmHP = v; break;
                case 5: h.NetworkLLegHP = v; break; case 6: h.NetworkRLegHP = v; break;
            }
        }

        internal static float Bleed(Il2Cpp.Health h, Il2Cpp.HealthBodyPart p)
        {
            switch ((int)p)
            {
                case 0: return h.BleedingDamage_Head; case 1: return h.BleedingDamage_Chest; case 2: return h.BleedingDamage_Stomach;
                case 3: return h.BleedingDamage_LArm; case 4: return h.BleedingDamage_RArm;
                case 5: return h.BleedingDamage_LLeg; case 6: return h.BleedingDamage_RLeg; default: return 0f;
            }
        }

        internal static void StopBleed(Il2Cpp.Health h, Il2Cpp.HealthBodyPart p)
        {
            switch ((int)p)
            {
                case 0: h.NetworkBleedingDamage_Head = 0f; break; case 1: h.NetworkBleedingDamage_Chest = 0f; break;
                case 2: h.NetworkBleedingDamage_Stomach = 0f; break; case 3: h.NetworkBleedingDamage_LArm = 0f; break;
                case 4: h.NetworkBleedingDamage_RArm = 0f; break; case 5: h.NetworkBleedingDamage_LLeg = 0f; break;
                case 6: h.NetworkBleedingDamage_RLeg = 0f; break;
            }
        }

        internal static bool Broken(Il2Cpp.Health h, Il2Cpp.HealthBodyPart p)
        {
            switch ((int)p)
            {
                case 3: return h.Fractured_LArm; case 4: return h.Fractured_RArm;
                case 5: return h.Fractured_LLeg; case 6: return h.Fractured_RLeg; default: return false;
            }
        }

        internal static bool Bleeding(Il2Cpp.Health h)
        { foreach (var p in Parts) if (Bleed(h, p) > 0.001f) return true; return false; }

        /// Proximo ferimento a tratar: sangramentos primeiro (o pior antes), depois fraturas.
        internal static bool Next(Il2Cpp.Health h, out Il2Cpp.HealthBodyPart part, out bool fracture)
        {
            part = Il2Cpp.HealthBodyPart.Chest; fracture = false;
            float worst = 0.001f; bool any = false;
            foreach (var p in Parts) { float b = Bleed(h, p); if (b > worst) { worst = b; part = p; any = true; } }
            if (any) return true;
            foreach (var p in Parts) if (Broken(h, p)) { part = p; fracture = true; return true; }
            return false;
        }
    }
}
