// Aliados - tratar, arrastar e reviver aliados no OPERATOR (V10)
// Baseado no FireteamRoles, (C) 2026 Archduke, Operator Development Group.
// Reescrito e adaptado em dezembro de 2026. SPDX-License-Identifier: GPL-3.0-or-later

using System.Collections.Generic;
using UnityEngine;

namespace Aliados
{
    /// O proprio jogador quando esta abatido.
    internal static class Victim
    {
        internal static bool Down, ChangingStance;
        internal static float GiveUp;
        static float _nextProne, _downSince, _freeAt;

        /// Abatido, ou ainda voltando do ragdoll para a pose deitada.
        internal static bool Locked { get { return Down || U.Now < _freeAt; } }

        static Il2CppCMF.CameraController _look;

        internal static void Reset() { Down = false; GiveUp = 0f; _freeAt = 0f; Unlock(); }

        /// O mouse nao pode girar o corpo no chao.
        internal static void LateTick()
        {
            if (!Down || Ragdoll.Of(Net.Self) == null) { Unlock(); return; }
            var me = State.Me;
            if (me == null || !me.Live) return;
            var c = me.Pn.masterController.cameraController;
            if (c != null && c.enabled) { _look = c; c.enabled = false; }
        }

        internal static void Unlock()
        {
            if (_look != null) _look.enabled = true;
            _look = null;
        }

        internal static void Tick()
        {
            var me = State.Me;
            bool now = me != null && me.Downed && me.Live;
            if (now && !Down) { _downSince = U.Now; _nextProne = U.Now + 0.4f; Medic.Cancel(); _dropTries = 4; _dropAt = 0f; _held = System.IntPtr.Zero; Hud.Toast("You are down. Wait for a teammate."); }
            if (!now && Down && me != null && me.Live)
            {
                // continua deitado; so levanta quando o jogador mandar
                Stance(me);
                _freeAt = U.Now + Ragdoll.RiseSeconds;
                Hud.Toast("You have been revived. Press crouch or prone to get up.");
            }
            Down = now;

            if (!Down)
            {
                GiveUp = 0f;
                return;
            }

            if (_dropTries > 0 && U.Now >= _dropAt) { _dropAt = U.Now + 0.3f; Mod.Guard("largar", () => DropHeld(me)); }
            if (U.Now >= _nextProne) { _nextProne = U.Now + 1.5f; Stance(me); }

            if (Keys.Held(Cfg.Key(Cfg.TeclaDesistir, KeyCode.Backspace)) && !Keys.Typing())
            {
                GiveUp += Time.deltaTime;
                if (GiveUp >= 3f) { GiveUp = 0f; Medic.Send("G", Net.Self, 0); }
            }
            else GiveUp = 0f;

            var body = Ragdoll.Of(Net.Self);
            if (body != null) StayWithBody(me, body);
            else if (me.Draggers.Count > 0) Follow(me);
        }

        static int _dropTries; static float _dropAt; static System.IntPtr _held;

        /// Larga o que esta nas maos pela mesma funcao da tecla de largar.
        static void DropHeld(Peer me)
        {
            _dropTries--;
            if (!Cfg.LargarArma.Value) { _dropTries = 0; return; }
            var med = me.Pn.c_activeMedicalItem;
            if (med != null)
            {
                var sys = me.Health.medicalSystem; var ui = med.uiItem;
                sys.CancelMedicalUse();
                if (ui != null) sys.DropMedicalItem(ui);
                _dropTries = 0;
                return;
            }
            var w = me.Pn.activeWeapon;
            if (w == null || (_held != System.IntPtr.Zero && w.Pointer != _held))
            {
                if (_held != System.IntPtr.Zero) { Mod.Log("largou o que tinha nas maos"); _dropTries = 0; }
                return;
            }
            _held = w.Pointer;
            me.Pn.Body.Equipment.DropHeldItem();
        }

        static void Stance(Peer me)
        {
            var mc = me.Pn.masterController;
            var st = mc != null ? mc.playerStance : null;
            if (st == null || (st.isProne && !st.ProneTransition)) return;
            bool crouched = st.isCrouched, doll = Ragdoll.Of(me.Id) != null;
            ChangingStance = true;
            try
            {
                if (!st.isProne && !mc.TrySetStance(false, true)) return;
                // com ragdoll a animacao esta parada: a postura muda direto, sem esperar a transicao
                if (doll || U.Now - _downSince > 3f) { st.isCrouched = false; st.isProne = true; st.ProneTransition = false; }
                else if (!st.ProneTransition) mc.BeginProneTransition(crouched);
            }
            finally { ChangingStance = false; }
        }

        /// O boneco acompanha o proprio corpo, que e quem tem peso.
        static void StayWithBody(Peer me, Ragdoll body)
        {
            Vector3 from = me.Pos, d = body.HipsPos - from;
            d.y = 0f;
            float dist = d.magnitude;
            if (dist < 0.05f || dist > 4f) return;
            float step = Mathf.Min(dist, 6f * Time.deltaTime);
            if (!Blocked(from, d / dist, step)) me.Root.position = from + d / dist * step;
        }

        /// Cada um move o proprio corpo na rede, entao e a vitima que segue quem a puxa.
        static void Follow(Peer me)
        {
            Vector3 mid = Vector3.zero; int n = 0;
            foreach (var id in me.Draggers) { var by = State.Find(id); if (by != null && by.Live) { mid += by.Pos; n++; } }
            if (n == 0) return;
            Vector3 from = me.Pos;
            const float leash = 0.9f;
            Vector3 d = mid / n - from;
            d.y = 0f;
            float dist = d.magnitude;
            if (dist <= leash || dist > 8f) return;
            float step = Mathf.Min(dist - leash, Medic.PullSpeed(n) * 2f * Time.deltaTime);
            Vector3 dir = d / dist;
            if (Blocked(from, dir, step)) return;
            me.Root.position = from + dir * step;
        }

        static bool Blocked(Vector3 from, Vector3 dir, float step)
        {
            var hits = Physics.SphereCastAll(from + Vector3.up * 0.5f, 0.25f, dir, step + 0.1f, ~0, QueryTriggerInteraction.Ignore);
            if (hits == null) return false;
            for (int i = 0; i < hits.Length; i++)
            {
                var t = hits[i].transform;
                if (t == null) continue;
                var root = t.root.Pointer;
                bool player = false;
                foreach (var p in State.Peers.Values) if (p.Root != null && p.Root.Pointer == root) { player = true; break; }
                if (!player && !Ragdoll.Owns(t.root)) return true;
            }
            return false;
        }
    }

    /// Quem socorre: tratar, reviver e arrastar.
    internal static class Medic
    {
        internal static ulong Treating, Dragging, Turning;
        internal static float Progress;
        internal static string Doing = "";

        static int _seq;
        static readonly List<string> _sent = new List<string>();
        static ulong _lobby;
        static float _elapsed, _waitUntil, _grabGrace;
        static string _step = "";
        static bool _waiting;
        static Il2Cpp.InventoryItem _item;
        static float _oldSpeed = -1f;
        static bool _needRelease;
        static float _turn;

        internal static void Send(string kind, ulong victim, int part)
        {
            if (_lobby != Net.Lobby) { _lobby = Net.Lobby; _sent.Clear(); _seq = 0; }
            _seq++;
            _sent.Add(_seq + "," + kind + "," + victim + "," + part);
            if (_sent.Count > 4) _sent.RemoveAt(0);
            Net.Set(Net.Act, string.Join(";", _sent.ToArray()));
        }

        internal static void Cancel() { StopTreat(); StopDrag(); Turning = 0UL; _turn = 0f; }

        /// Conta aos outros quem esta sendo tratado.
        internal static void Announce() { Net.Set(Net.Treat, Treating != 0UL ? Treating.ToString() : ""); }

        internal static float PullSpeed(int people)
        { return people >= 2 ? Cfg.R(Cfg.VelocidadeEmDupla, 0.3f, 6f) : Cfg.R(Cfg.VelocidadeArrastando, 0.3f, 4f); }

        internal static void Tick()
        {
            var me = State.Me;
            if (me == null || !me.Live || me.Downed) { if (Treating != 0UL || Dragging != 0UL || Turning != 0UL) Cancel(); return; }

            var kDrag = Cfg.Key(Cfg.TeclaArrastar, KeyCode.X);
            var kTreat = Cfg.Key(Cfg.TeclaTratar, KeyCode.V);

            if (Dragging != 0UL)
            {
                var v = State.Find(Dragging);
                bool bad = !Crouched(me) || v == null || !v.Live || !v.Downed
                    || (U.Now > _grabGrace && !v.Draggers.Contains(Net.Self))
                    || Vector3.Distance(me.Pos, v.BodyPos) > 2.2f;
                if (bad || (Keys.Pressed(kDrag) && !Keys.Typing())) StopDrag();
                return;
            }

            if (Turn(me)) return;

            bool held = Keys.Held(kTreat);
            if (!held) _needRelease = false;
            if (held && !_needRelease && !Keys.Typing())
            {
                var v = Treating != 0UL ? State.Find(Treating) : Look(me, true);
                if (v != null) { Treat(me, v); return; }
            }
            StopTreat();

            if (Keys.Pressed(kDrag) && !Keys.Typing())
            {
                var v = Look(me, false);
                if (v != null)
                {
                    string no = GrabProblem(me, v);
                    if (no.Length > 0) Hud.Toast(char.ToUpper(no[0]) + no.Substring(1)); else StartDrag(me, v);
                }
            }
        }

        static bool Turn(Peer me)
        {
            if (Treating != 0UL || !Keys.Held(Cfg.Key(Cfg.TeclaVirar, KeyCode.J)) || Keys.Typing()) { Turning = 0UL; _turn = 0f; return false; }
            var v = Turning != 0UL ? State.Find(Turning) : Look(me, false);
            if (v == null || !v.Live || !v.Downed || v.Face != 1 || Vector3.Distance(me.Pos, v.BodyPos) > Cfg.R(Cfg.Alcance, 1f, 6f) + 0.7f)
            { Turning = 0UL; _turn = 0f; return false; }
            Turning = v.Id;
            if (_turn < 0f) return true;                    // pedido enviado, esperando o corpo virar
            _turn += Time.deltaTime;
            Doing = "Turning over " + v.Name; Progress = Mathf.Clamp01(_turn / 1.2f);
            if (_turn >= 1.2f) { _turn = -1f; Send("T", v.Id, 0); }
            return true;
        }

        internal static bool Crouched(Peer me)
        {
            try { var st = me.Pn.masterController.playerStance; return st != null && st.isCrouched && !st.isProne; }
            catch { return false; }
        }

        /// So da para pegar pelo colete (perto do peito, do lado da cabeca, nunca pelos pes) e agachado. Vazio = pode.
        internal static string GrabProblem(Peer me, Peer v)
        {
            var doll = Ragdoll.Of(v.Id);
            if (doll != null)
            {
                Vector3 d = me.Pos - doll.ChestPos; d.y = 0f;
                float dist = d.magnitude;
                if (dist > Cfg.R(Cfg.DistanciaParaPuxar, 0.6f, 1.4f) || Mathf.Abs(me.Pos.y - doll.ChestPos.y) > 1f) return "get closer to the shoulder to drag";
                if ((dist >= 0.3f && Vector3.Dot(d / dist, doll.HeadWay) <= -0.2f)) return "move to the shoulder to drag";
            }
            return Crouched(me) ? "" : "crouch to drag";
        }

        internal static bool NeedsCare(Peer p)
        {
            if (p.Downed) return true;
            Il2Cpp.HealthBodyPart part; bool fr;
            return Body.Next(p.Health, out part, out fr);
        }

        /// Aliado na mira. treat=false considera so os abatidos.
        internal static Peer Look(Peer me, bool treat)
        {
            var cam = Camera.main;
            Vector3 eye = cam != null ? cam.transform.position : me.Pos + Vector3.up * 1.5f;
            Vector3 fwd = cam != null ? cam.transform.forward : me.Root.forward;
            float range = Cfg.R(Cfg.Alcance, 1f, 6f);
            Peer best = null; float score = -9f;
            foreach (var p in State.Peers.Values)
            {
                if (p.Id == Net.Self || !p.Live) continue;
                if (treat ? !NeedsCare(p) : !p.Downed) continue;
                if (Mathf.Min(Vector3.Distance(me.Pos, p.Pos), Vector3.Distance(me.Pos, p.BodyPos)) > range) continue;
                Vector3 aim = (p.Downed ? p.BodyPos + Vector3.up * 0.15f : p.Pos + Vector3.up * 1.1f) - eye;
                float dot = Vector3.Dot(fwd, aim.normalized);
                if (dot < 0.6f) continue;
                float s = dot + (p.Downed ? 1f : 0f);
                if (s > score) { score = s; best = p; }
            }
            return best;
        }

        // ---- tratar ----

        static void Treat(Peer me, Peer v)
        {
            if (!v.Live || Vector3.Distance(me.Pos, v.Pos) > Cfg.R(Cfg.Alcance, 1f, 6f) + 0.7f) { _needRelease = true; StopTreat(); return; }
            if (Treating == 0UL) { Treating = v.Id; _step = ""; _waiting = false; }

            Il2Cpp.HealthBodyPart part; bool fracture;
            string kind; float need;
            if (Body.Next(v.Health, out part, out fracture) && !(fracture && v.Downed))
            {
                kind = fracture ? "S" : "B";
                need = Cfg.R(Cfg.SegundosPorCurativo, 0.5f, 30f);
            }
            else if (v.Downed && v.Face == 1 && Cfg.VirarParaReviver.Value)
            { Hud.Toast("Turn " + v.Name + " over before reviving"); _needRelease = true; if (_waiting) Consume(); StopTreat(); return; }
            else if (v.Downed) { kind = "R"; part = Il2Cpp.HealthBodyPart.Chest; need = Cfg.R(Cfg.SegundosParaReviver, 0.5f, 60f); }
            else { Hud.Toast(v.Name + " has been treated"); _needRelease = true; Consume(); StopTreat(); return; }

            string step = kind + (int)part;
            if (step != _step)
            {
                if (_waiting) Consume();          // o ferimento anterior fechou: gasta o item usado
                _step = step; _elapsed = 0f; _waiting = false;
                _item = kind == "R" ? null : FindItem(me, kind, part);
                if (kind != "R" && _item == null && Cfg.ExigirItens.Value)
                {
                    Hud.Toast("You have no item for that");
                    _needRelease = true; StopTreat(); return;
                }
            }

            if (_waiting)
            {
                Progress = 1f;
                if (U.Now > _waitUntil) { _waiting = false; _elapsed = 0f; }   // sem resposta do host: tenta de novo
                return;
            }

            bool improvised = kind != "R" && _item == null;
            if (improvised) need *= 2f;
            Doing = kind == "R" ? "Reviving " + v.Name
                : (improvised ? "Improvising" : ItemName(_item)) + ": " + v.Name + ", " + Body.Name(part);
            _elapsed += Time.deltaTime;
            Progress = Mathf.Clamp01(_elapsed / need);
            if (_elapsed < need) return;

            Send(kind, v.Id, (int)part);
            _waiting = true;
            _waitUntil = U.Now + 3f;
        }

        static void StopTreat()
        {
            Treating = 0UL; Progress = 0f; Doing = ""; _step = ""; _elapsed = 0f; _waiting = false; _item = null;
        }

        static readonly Il2Cpp.InventoryItem.ItemType[] Limb =
        { Il2Cpp.InventoryItem.ItemType.Bandage, Il2Cpp.InventoryItem.ItemType.PressureDressing, Il2Cpp.InventoryItem.ItemType.HemostaticInjector, Il2Cpp.InventoryItem.ItemType.Tourniquet };
        static readonly Il2Cpp.InventoryItem.ItemType[] Torso =
        { Il2Cpp.InventoryItem.ItemType.PressureDressing, Il2Cpp.InventoryItem.ItemType.Bandage, Il2Cpp.InventoryItem.ItemType.HemostaticInjector };
        static readonly Il2Cpp.InventoryItem.ItemType[] Splint = { Il2Cpp.InventoryItem.ItemType.Splint };

        static Il2Cpp.InventoryItem FindItem(Peer me, string kind, Il2Cpp.HealthBodyPart part)
        {
            Il2Cpp.InventoryItem found = null;
            Mod.Guard("inventario", () =>
            {
                var med = me.Health.medicalSystem;
                var items = med != null ? med.inventoryItems : null;
                if (items == null) return;
                foreach (var want in kind == "S" ? Splint : ((int)part >= 3 ? Limb : Torso))
                    for (int i = 0; i < items.Count; i++)
                    {
                        var it = items[i];
                        if (it == null || it.itemType != want) continue;
                        var world = it.worldItem;
                        if (world == null || world.currentUses <= 0) continue;
                        found = it; return;
                    }
            });
            return found;
        }

        static void Consume()
        {
            var it = _item; _item = null;
            if (it == null) return;
            Mod.Guard("gastar item", () =>
            {
                var me = State.Me;
                if (me == null || me.Health == null) return;
                var world = it.worldItem;
                if (world != null) world.CMD_ConsumeUse(me.Health.medicalSystem);
            });
        }

        static string ItemName(Il2Cpp.InventoryItem it)
        {
            switch (it.itemType)
            {
                case Il2Cpp.InventoryItem.ItemType.Tourniquet: return "Tourniquet";
                case Il2Cpp.InventoryItem.ItemType.Bandage: return "Bandage";
                case Il2Cpp.InventoryItem.ItemType.Splint: return "Splint";
                case Il2Cpp.InventoryItem.ItemType.HemostaticInjector: return "Hemostatic injector";
                case Il2Cpp.InventoryItem.ItemType.PressureDressing: return "Pressure dressing";
                default: return "Treating";
            }
        }

        // ---- arrastar ----

        static void StartDrag(Peer me, Peer v)
        {
            if (v.Draggers.Count >= 2) { Hud.Toast("Two people are already dragging " + v.Name); return; }
            Dragging = v.Id;
            _grabGrace = U.Now + 4f;
            Net.Set(Net.Drag, v.Id.ToString());
        }

        static void StopDrag()
        {
            if (Dragging == 0UL && _oldSpeed < 0f) return;
            Dragging = 0UL;
            Net.Set(Net.Drag, "");
            var w = Walker();
            if (w != null && _oldSpeed > 0f) w.movementSpeed = _oldSpeed;
            _oldSpeed = -1f;
        }

        static Il2CppCMF.AdvancedWalkerController Walker()
        {
            var me = State.Me;
            if (me == null || !me.Live) return null;
            var mc = me.Pn.masterController;
            return mc != null ? mc.walkerController : null;
        }

        internal static void LateTick()
        {
            if (Dragging == 0UL) return;
            var w = Walker();
            if (w == null) return;
            if (_oldSpeed < 0f) _oldSpeed = w.movementSpeed;
            var v = State.Find(Dragging);
            float cap = PullSpeed(v != null ? v.Draggers.Count : 1);
            var doll = Ragdoll.Of(Dragging); var me = State.Me;
            if (doll != null && me != null)      // o peso segura quem tenta andar mais rapido que o corpo
                cap *= Mathf.Clamp(1.15f - doll.Stretch(Net.Self, me.Pos) * 1.3f, 0.2f, 1f);
            w.movementSpeed = Mathf.Min(Mathf.Max(_oldSpeed, w.movementSpeed), cap);
        }
    }
}
