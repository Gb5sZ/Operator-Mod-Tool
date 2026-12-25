// Aliados - tratar, arrastar e reviver aliados no OPERATOR (V10)
// Baseado no FireteamRoles, (C) 2026 Archduke, Operator Development Group.
// Reescrito e adaptado em dezembro de 2026. SPDX-License-Identifier: GPL-3.0-or-later

using System.Collections.Generic;
using UnityEngine;
using Il2CppRootMotion.FinalIK;

namespace Aliados
{
    /// A mao de quem puxa vai ate a alca do colete, com o mesmo sistema das macanetas.
    /// Roda em todas as maquinas, para todos verem.
    internal static class Grip
    {
        const FullBodyBipedEffector Hand = FullBodyBipedEffector.LeftHand;

        class Hold
        {
            internal ulong Victim; internal int Side; internal InteractionSystem Sys; internal InteractionObject Strap;
            internal float Retry; internal Il2Cpp.PlayerNetworking Pn;
        }

        static readonly Dictionary<ulong, Hold> _holds = new Dictionary<ulong, Hold>();
        static readonly Dictionary<string, InteractionObject> _straps = new Dictionary<string, InteractionObject>();
        static readonly List<KeyValuePair<float, Il2Cpp.PlayerNetworking>> _regrip = new List<KeyValuePair<float, Il2Cpp.PlayerNetworking>>();
        static bool _logged;
        static int _refused;

        internal static void Forget() { _holds.Clear(); _straps.Clear(); _regrip.Clear(); }

        internal static void Tick()
        {
            if (!Cfg.MaoNoColete.Value) return;
            var want = new Dictionary<ulong, ulong>();
            foreach (var p in State.Peers.Values)
                if (p.Downed && p.Live) foreach (var d in p.Draggers) want[d] = p.Id;
            if (Medic.Dragging != 0UL) want[Net.Self] = Medic.Dragging;
            else if (Medic.Turning != 0UL) want[Net.Self] = Medic.Turning;
            else want.Remove(Net.Self);

            Run(want, State.Find);
        }

        /// want: quem segura -> quem e segurado. Usado tambem pelo replay.
        internal static void Run(Dictionary<ulong, ulong> want, System.Func<ulong, Peer> find)
        {
            foreach (var id in new List<ulong>(_holds.Keys))
            {
                ulong v;
                var by = find(id);
                if (!want.TryGetValue(id, out v) || v != _holds[id].Victim || by == null || !by.Live) Release(id);
            }
            foreach (var kv in want)
            {
                var by = find(kv.Key); var v = find(kv.Value);
                if (by == null || !by.Live || v == null || !v.Live) continue;
                Hold h;
                if (!_holds.TryGetValue(kv.Key, out h)) { h = Take(by, v); _holds[kv.Key] = h; }
                Keep(h);
            }
            for (int i = _regrip.Count - 1; i >= 0; i--)
                if (U.Now >= _regrip[i].Key) { var pn = _regrip[i].Value; _regrip.RemoveAt(i); Mod.Guard("mao.arma", () => HoldWeapon(pn)); }
        }

        static Hold Take(Peer by, Peer v)
        {
            var h = new Hold { Victim = v.Id, Pn = by.Pn, Sys = by.Pn.interactionSystem };
            bool leftTaken = false, rightTaken = false;
            foreach (var o in _holds.Values) if (o.Victim == v.Id) { if (o.Side == 0) leftTaken = true; else rightTaken = true; }
            var l = v.Pn.leftShoulder; var r = v.Pn.rightShoulder;
            if (l == null || r == null) return h;
            bool nearLeft = (l.transform.position - by.Pos).sqrMagnitude <= (r.transform.position - by.Pos).sqrMagnitude;
            h.Side = leftTaken ? 1 : rightTaken ? 0 : nearLeft ? 0 : 1;
            h.Strap = Strap(v, h.Side);
            return h;
        }

        /// Ponto de pegada na alca, preso ao peito da vitima.
        static InteractionObject Strap(Peer v, int side)
        {
            string key = v.Id + "/" + side;
            InteractionObject s;
            if (_straps.TryGetValue(key, out s) && s != null) return s;

            var l = v.Pn.leftShoulder; var r = v.Pn.rightShoulder;
            if (l.GetComponentsInChildren<Transform>(true).Length > 60) return side == 0 ? l : r;   // e o proprio osso: usar direto

            var go = Object.Instantiate(l.gameObject);
            go.name = "Aliados_Alca" + side;
            var cols = go.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < cols.Length; i++) { cols[i].enabled = false; Object.Destroy(cols[i]); }

            Vector3 a = l.transform.position, b = r.transform.position, mid = (a + b) * 0.5f;
            var doll = Ragdoll.Of(v.Id);
            var bone = doll != null ? doll.ChestBone : v.ChestBone != null ? v.ChestBone : l.transform.parent;
            go.transform.SetPositionAndRotation(mid + ((side == 0 ? a : b) - mid) * 0.6f, l.transform.rotation);
            go.transform.SetParent(bone, true);
            s = go.GetComponent<InteractionObject>();
            if (s != null) s.Initiate();
            _straps[key] = s;
            return s;
        }

        static void Keep(Hold h)
        {
            if (h.Sys == null || h.Strap == null) return;
            if (!h.Pn.SupportHandHeldOff) h.Pn.SupportHandHeldOff = true;   // a arma nao puxa a mao de volta
            var cur = h.Sys.GetInteractionObject(Hand);
            if (cur == null || cur.Pointer != h.Strap.Pointer)
            {
                if (U.Now < h.Retry) return;
                h.Retry = U.Now + 0.25f;
                bool ok = Il2Cpp.HandPoseSet.StartBest(h.Sys, Hand, h.Strap, true);
                if (!ok) ok = h.Sys.StartInteraction(Hand, h.Strap, true);
                if (!ok) h.Sys.StopInteraction(Hand);       // solta o que a mao segurava; tenta de novo em seguida
                if (ok ? !_logged : ++_refused == 12)
                { _logged = ok; Mod.Log("mao na alca: " + (ok ? "ok (apos " + _refused + " recusas)" : "recusada, em interacao=" + h.Sys.IsInInteraction(Hand) + " ativo=" + h.Sys.isActiveAndEnabled)); }
                return;
            }
            if (!h.Sys.IsPaused(Hand) && h.Sys.GetProgress(Hand) >= 0.45f) h.Sys.PauseInteraction(Hand);
        }

        static void Release(ulong id)
        {
            var h = _holds[id]; _holds.Remove(id);
            Mod.Guard("mao.soltar", () =>
            {
                if (h.Pn != null) h.Pn.SupportHandHeldOff = false;
                if (h.Sys == null || h.Strap == null) return;
                var cur = h.Sys.GetInteractionObject(Hand);
                if (cur != null && cur.Pointer == h.Strap.Pointer && !h.Sys.ResumeInteraction(Hand)) h.Sys.StopInteraction(Hand);
                _regrip.Add(new KeyValuePair<float, Il2Cpp.PlayerNetworking>(U.Now + 0.25f, h.Pn));
            });
        }

        static void HoldWeapon(Il2Cpp.PlayerNetworking pn)
        {
            if (pn == null) return;
            var w = pn.c_activeWeapon;
            var mods = w != null ? w.ModBehaviors : null;
            if (mods != null) mods.Grab_Grip();
        }
    }
}
