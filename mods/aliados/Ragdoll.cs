// Aliados - tratar, arrastar e reviver aliados no OPERATOR (V10)
// Baseado no FireteamRoles, (C) 2026 Archduke, Operator Development Group.
// Reescrito e adaptado em dezembro de 2026. SPDX-License-Identifier: GPL-3.0-or-later

using System.Collections.Generic;
using UnityEngine;

namespace Aliados
{
    /// Corpo mole-rigido de quem esta abatido, visto pelos outros jogadores.
    /// Cada maquina simula o seu; a posicao oficial continua sendo a do jogador na rede.
    internal class Ragdoll
    {
        class Bone
        {
            internal Rigidbody Rb; internal Transform T; internal Collider Col; internal int Parent = -1;
            internal bool Kin, Trig, Grav, On; internal float LinDamp, AngDamp, MaxAng, Mass;
            internal Vector3 Pos, NewPos; internal Quaternion Rot, NewRot, Rest, EndRot;
        }

        internal static readonly Dictionary<ulong, Ragdoll> All = new Dictionary<ulong, Ragdoll>();
        static readonly HashSet<ulong> _failed = new HashSet<ulong>();
        static bool _described;

        readonly List<Bone> _b = new List<Bone>();
        readonly List<Behaviour> _off = new List<Behaviour>();
        readonly List<Renderer> _hidden = new List<Renderer>();
        ulong _id; Il2Cpp.Health _h; Transform _root, _ls, _rs, _head, _belly;
        int _hips, _chest; float _hardAt, _lost, _endAt; bool _set, _ending;
        Vector3 _endPos; int _face, _tries; bool _rolling; float _rollSign, _rollEnd, _rollY, _checkAt;

        internal Vector3 ChestPos { get { return _b[_chest].T.position; } }
        internal Transform ChestBone { get { return _b[_chest].T; } }

        internal static Ragdoll Of(ulong id) { Ragdoll r; return All.TryGetValue(id, out r) && !r._ending ? r : null; }

        // ---- ciclo ----

        internal static void Tick()
        {
            foreach (var p in State.Peers.Values)
            {
                bool want = p.Downed && p.Live && Cfg.Ragdoll.Value;
                Ragdoll r; All.TryGetValue(p.Id, out r);
                if (!p.Downed) _failed.Remove(p.Id);
                if (want && r != null && r._ending) { All.Remove(p.Id); r = null; }
                if (want && r == null && !_failed.Contains(p.Id))
                {
                    var n = new Ragdoll();
                    bool ok = false;
                    Mod.Guard("ragdoll", () => ok = n.Begin(p));
                    if (ok) { All[p.Id] = n; if (p.Id == Net.Self) HeadCam.Begin(n._head, n._root); }
                    else { _failed.Add(p.Id); Mod.Guard("ragdoll.desfazer", () => n.Restore(false)); }
                }
                else if (!p.Downed && r != null && !r._ending) r.StartGettingUp();
                else if (want && r != null && r._hideAt > 0f && U.Now > r._hideAt) { r._hideAt = 0f; Mod.Guard("arma", () => r.HideWeapon(p)); }
            }
            List<ulong> gone = null;
            foreach (var kv in All)
                if (!kv.Value.Valid() || (kv.Value._ending && U.Now >= kv.Value._endAt) || !State.Peers.ContainsKey(kv.Key))
                    (gone ?? (gone = new List<ulong>())).Add(kv.Key);
            if (gone != null) foreach (var id in gone)
            {
                var r = All[id]; All.Remove(id);
                if (!r._ending) Mod.Guard("ragdoll.fim", () => { if (r._h != null && r._root != null) r.Restore(false); else r.Abandon(); });
            }
        }

        internal bool Valid() { try { return _h != null && _root != null && _b[_hips].T != null; } catch { return false; } }

        internal static void Forget()
        {
            foreach (var r in All.Values) { var x = r; if (!x._ending) Mod.Guard("ragdoll.largar", x.Abandon); }
            All.Clear(); _failed.Clear();
        }

        /// O jogo vai matar ou renascer este corpo: devolver tudo antes, sem mexer na pose.
        internal static void HandOver(Il2Cpp.Health h)
        {
            if (All.Count == 0 || h == null) return;
            foreach (var kv in new List<KeyValuePair<ulong, Ragdoll>>(All))
                if (kv.Value._h != null && kv.Value._h.Pointer == h.Pointer)
                {
                    All.Remove(kv.Key);
                    if (!kv.Value._ending) kv.Value.Restore(false);
                    if (kv.Key == Net.Self) { HeadCam.End(true); Victim.Unlock(); }
                }
        }

        bool Begin(Peer p)
        {
            _id = p.Id; _h = p.Health; _root = p.Root; _hardAt = U.Now + 1f; _hideAt = U.Now + 1.5f;
            if (!Collect(p)) { Mod.Log("ragdoll indisponivel para " + p.Name + "; fica deitado como antes"); return false; }

            _ls = p.Pn.leftShoulder != null ? p.Pn.leftShoulder.transform : _h.LArm;
            _rs = p.Pn.rightShoulder != null ? p.Pn.rightShoulder.transform : _h.RArm;
            _head = _h.Head; _belly = _h.Stomach;
            _hips = 0;
            for (int i = 0; i < _b.Count; i++) if (_b[i].Parent < 0) { _hips = i; break; }
            _chest = Nearest((_ls.position + _rs.position) * 0.5f, _hips);

            DisableAnimation();
            IgnorePlayers();
            float total = 0f; foreach (var b in _b) total += b.Mass;
            _mass = total > 1f ? Mathf.Clamp(90f / total, 0.5f, 20f) : 1f;      // homem equipado: uns 90 kg
            _total = Mathf.Max(20f, total * _mass);
            MapLimbs();
            Detach();

            foreach (var b in _b)
            {
                if (b.Col != null) { b.Col.isTrigger = false; b.Col.enabled = true; }
                b.Rb.useGravity = true;
                b.Rb.isKinematic = false;
                b.Rb.linearDamping = 0.05f;
                b.Rb.mass = b.Mass * _mass;
                b.Rb.angularDamping = 0.4f;
                b.Rb.maxAngularVelocity = 20f;
                b.Rb.maxDepenetrationVelocity = 2.5f;
                b.Rb.linearVelocity = Vector3.zero;
                b.Rb.angularVelocity = Vector3.zero;
            }
            if (!_described)
            {
                _described = true;
                var names = new List<string>(); foreach (var o in _off) names.Add(o.GetIl2CppType().Name);
                Mod.Log("ragdoll: " + _b.Count + " ossos, quadril " + _b[_hips].T.name + ", peito " + _b[_chest].T.name
                    + ", massa original " + total.ToString("0") + " kg, pausados: " + string.Join(" ", names.ToArray()));
            }
            return true;
        }

        bool Collect(Peer p)
        {
            var src = new List<Rigidbody>();
            var arr = _h.ragdollRBs;
            if (arr == null || arr.Length == 0) arr = _h.ragdollRigidBodys;
            if (arr != null) for (int i = 0; i < arr.Length; i++) if (arr[i] != null) src.Add(arr[i]);
            if (src.Count == 0 && _h.ragdoll != null)
            {
                var found = _h.ragdoll.GetComponentsInChildren<Rigidbody>(true);
                for (int i = 0; i < found.Length; i++) src.Add(found[i]);
            }

            // so corpos ligados por juntas: exclui a capsula do jogador e armas
            var linked = new HashSet<System.IntPtr>();
            foreach (var rb in src)
            {
                var j = rb.GetComponent<Joint>();
                if (j == null || j.connectedBody == null) continue;
                linked.Add(rb.Pointer); linked.Add(j.connectedBody.Pointer);
            }
            var seen = new HashSet<System.IntPtr>();
            foreach (var rb in src)
            {
                if (!linked.Contains(rb.Pointer) || !seen.Add(rb.Pointer)) continue;
                if (rb.transform.Pointer == _root.Pointer || !rb.gameObject.activeInHierarchy) continue;
                var c = rb.GetComponent<Collider>();
                _b.Add(new Bone
                {
                    Rb = rb, T = rb.transform, Col = c, Kin = rb.isKinematic, Grav = rb.useGravity, Trig = c != null && c.isTrigger, On = c != null && c.enabled,
                    Mass = rb.mass, LinDamp = rb.linearDamping, AngDamp = rb.angularDamping, MaxAng = rb.maxAngularVelocity,
                    Pos = rb.transform.localPosition, Rot = rb.transform.localRotation
                });
            }
            foreach (var b in _b)
                for (var t = b.T.parent; t != null && b.Parent < 0; t = t.parent)
                    for (int i = 0; i < _b.Count; i++) if (_b[i].T.Pointer == t.Pointer) { b.Parent = i; break; }
            return _b.Count >= 6;
        }

        int Nearest(Vector3 pos, int not)
        {
            int best = not; float d = 1e9f;
            for (int i = 0; i < _b.Count; i++)
            {
                if (i == not) continue;
                // o peito tem pelo menos dois filhos (bracos/cabeca)
                int kids = 0; foreach (var o in _b) if (o.Parent == i) kids++;
                float s = (_b[i].T.position - pos).sqrMagnitude + (kids >= 2 ? 0f : 0.5f);
                if (s < d) { d = s; best = i; }
            }
            return best;
        }

        void DisableAnimation()
        {
            var seen = new HashSet<System.IntPtr>();
            System.Action<Behaviour> add = x => { if (x != null && x.enabled && seen.Add(x.Pointer)) _off.Add(x); };

            var anims = _root.GetComponentsInChildren<Animator>(true);
            for (int i = 0; i < anims.Length; i++) if (_b[_hips].T.IsChildOf(anims[i].transform)) { add(anims[i]); _anims.Add(anims[i]); }
            var iks = _root.GetComponentsInChildren<Il2CppRootMotion.FinalIK.IK>(true);
            for (int i = 0; i < iks.Length; i++) add(iks[i]);
            var gr = _root.GetComponentsInChildren<Il2CppRootMotion.FinalIK.Grounder>(true);
            for (int i = 0; i < gr.Length; i++) add(gr[i]);
            var ex = _root.GetComponentsInChildren<Il2CppRootMotion.FinalIK.IKExecutionOrder>(true);
            for (int i = 0; i < ex.Length; i++) add(ex[i]);
            var arms = _root.GetComponentsInChildren<Il2Cpp.PlayerArmRig>(true);
            for (int i = 0; i < arms.Length; i++) add(arms[i]);

            // PlayerArmRig religa as maos ao ser desligado, entao ele vai primeiro
            _off.Sort((x, y) => Rank(x).CompareTo(Rank(y)));
            foreach (var x in _off) x.enabled = false;
        }

        static int Rank(Behaviour x) { return x.TryCast<Il2Cpp.PlayerArmRig>() != null ? 0 : 1; }

        float _hideAt;

        void HideWeapon(Peer p)
        {
            var w = p.Pn.activeWeapon;
            if (w == null) return;
            foreach (var b in _b) if (w.transform.IsChildOf(b.T)) return;   // ja acompanha a mao
            var rs = w.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < rs.Length; i++) if (rs[i].enabled) { rs[i].enabled = false; _hidden.Add(rs[i]); }
        }

        void IgnorePlayers()
        {
            var mine = new HashSet<System.IntPtr>();
            foreach (var b in _b) if (b.Col != null) mine.Add(b.Col.Pointer);
            foreach (var p in State.Peers.Values)
            {
                if (p.Root == null) continue;
                var cs = p.Root.GetComponentsInChildren<Collider>(true);
                for (int i = 0; i < cs.Length; i++)
                {
                    var c = cs[i];
                    if (c == null || c.isTrigger || mine.Contains(c.Pointer)) continue;
                    foreach (var b in _b) if (b.Col != null) Physics.IgnoreCollision(b.Col, c, true);
                }
            }
        }

        /// Tempo para o corpo passar do ragdoll para a pose deitada.
        internal const float RiseSeconds = 1.1f;
        float _snapAt;
        static bool _snapLogged;
        readonly List<Animator> _anims = new List<Animator>();

        /// Poe a animacao direto na postura atual (deitado), sem passar pela pose em pe.
        void Snap()
        {
            Mod.Guard("pose deitada", () =>
            {
                int done = 0;
                foreach (var a in _anims)
                {
                    if (a == null || !a.isActiveAndEnabled) continue;
                    for (int layer = 0; layer < a.layerCount; layer++)
                        foreach (int state in new[] { Il2Cpp.MasterController.PronePoseState, Il2Cpp.Health.ProneMovementState })
                            if (a.HasState(layer, state)) { a.Play(state, layer, 0f); done++; break; }
                }
                if (done == 0)
                {
                    var p = State.Find(_id);
                    if (p != null && p.Pn != null) p.Pn.masterController.SnapStanceAnimators();
                }
                if (!_snapLogged) { _snapLogged = true; Mod.Log("pose deitada: " + (done > 0 ? done + " camada(s)" : "pela funcao do jogo")); }
            });
        }

        void StartGettingUp()
        {
            if (_id == Net.Self) HeadCam.End(false);
            Attach();
            foreach (var b in _b) b.EndRot = b.T.localRotation;
            _endPos = _b[_hips].T.localPosition;
            Restore(true);
            _ending = true; _endAt = U.Now + RiseSeconds; _snapAt = U.Now + 0.1f;
            Snap();
        }

        void Restore(bool pose)
        {
            Attach();
            foreach (var b in _b)
            {
                if (b.Rb == null) continue;
                if (!b.Rb.isKinematic) { b.Rb.linearVelocity = Vector3.zero; b.Rb.angularVelocity = Vector3.zero; }
                b.Rb.isKinematic = b.Kin; b.Rb.useGravity = b.Grav;
                b.Rb.mass = b.Mass; b.Rb.linearDamping = b.LinDamp; b.Rb.angularDamping = b.AngDamp; b.Rb.maxAngularVelocity = b.MaxAng;
                if (b.Col != null) { b.Col.isTrigger = b.Trig; b.Col.enabled = b.On; }
                if (pose) { b.T.localPosition = b.Pos; b.T.localRotation = b.Rot; }
            }
            for (int i = _off.Count - 1; i >= 0; i--) if (_off[i] != null) _off[i].enabled = true;
            foreach (var r in _hidden) if (r != null) r.enabled = true;
            _off.Clear(); _hidden.Clear();
        }

        // ---- fisica ----

        internal static void FixedTick()
        {
            foreach (var r in All.Values) if (!r._ending && r.Valid()) r.Simulate();
        }

        /// Para onde a barriga aponta.
        Vector3 Front()
        {
            Vector3 up = (_head != null ? _head.position : ChestPos) - (_belly != null ? _belly.position : _b[_hips].T.position);
            return Vector3.Cross(_rs.position - _ls.position, up).normalized;
        }

        internal bool FaceDown { get { return Front().y < 0f; } }

        /// Quanto falta girar, em graus, para a barriga apontar para o lado combinado.
        float RollError(int face, out Vector3 spine)
        {
            spine = _b[_chest].Rb.position - _b[_hips].Rb.position; spine.y = 0f;
            if (spine.sqrMagnitude < 0.0025f) { spine = Vector3.forward; return 0f; }
            spine = spine.normalized;
            Vector3 f = Vector3.ProjectOnPlane(Front(), spine);
            return f.sqrMagnitude < 0.02f ? 0f : Vector3.SignedAngle(f, face == 1 ? Vector3.down : Vector3.up, spine);
        }

        /// Vira o corpo inteiro como uma peca so, levantando um pouco do chao para os bracos nao travarem.
        bool Roll(Peer p)
        {
            if (p.Face != _face)
            {
                _straighten = _face == 1 && p.Face == 2;         // alguem virou: deitar reto
                _face = p.Face; _tries = 0; _checkAt = 0f;
            }
            if (_face == 0) return false;

            Vector3 spine; float a = RollError(_face, out spine);
            Vector3 pivot = (_b[_hips].Rb.position + _b[_chest].Rb.position) * 0.5f;
            if (!_rolling)
            {
                if (p.Draggers.Count > 0) { _straighten = false; return false; }
                if (U.Now < _checkAt) return false;
                _checkAt = U.Now + 0.5f;
                bool turn = Mathf.Abs(a) >= (_face == 1 ? 60f : 35f) && _tries < 2;
                if (!turn && !_straighten) return false;
                _tries++; _rolling = true; _rollSign = Mathf.Sign(a); _rollEnd = U.Now + 3f; _rollY = pivot.y;
                _slope = Slope(pivot);
                foreach (var b in _b) { b.Rb.linearVelocity = Vector3.zero; b.Rb.angularVelocity = Vector3.zero; b.Rb.isKinematic = true; }
            }

            float left = a * _rollSign;
            if (left < -90f) left += 360f;                       // passou dos 180: manter o mesmo sentido
            Vector3 line = Vector3.ProjectOnPlane(spine, _slope).normalized;       // acompanha a inclinacao do chao
            float bend = _straighten ? Bend(line) : 0f;
            if ((left < 5f && bend < 10f) || U.Now > _rollEnd)
            {
                _rolling = false; _checkAt = U.Now + 1.4f;
                foreach (var b in _b) { b.Rb.isKinematic = false; b.Rb.linearVelocity = Vector3.zero; b.Rb.angularVelocity = Vector3.zero; }
                Mod.Log("virou " + p.Name + ", faltaram " + left.ToString("0") + " graus" + (_straighten ? ", dobra " + bend.ToString("0") : ""));
                if (_straighten) { TakeRest(); _set = true; _firm = true; _straighten = false; }
                else { _set = false; _hardAt = U.Now + 0.8f; }
                return false;
            }

            Vector3 w = left < 5f ? Vector3.zero : spine * (_rollSign * Mathf.Clamp(left * Mathf.Deg2Rad * 3f, 0.7f, 2.6f));
            float dt = Time.fixedDeltaTime;
            float lift = Mathf.Clamp((_rollY + 0.05f + 0.18f * Mathf.Clamp01(left / 45f) - pivot.y) * 7f, -1.2f, 1.6f);
            // move osso por osso, com as juntas exatas; a fisica volta quando terminar
            foreach (int i in _order)
            {
                var b = _b[i];
                Quaternion turn = Step(w, dt), rot = Step(_straighten ? w + Straighten(i, line) : w, dt) * b.Rb.rotation;
                Vector3 pos;
                if (b.Parent < 0) pos = pivot + turn * (b.Rb.position - pivot) + Vector3.up * (lift * dt);
                else
                {
                    var par = _b[b.Parent];
                    pos = par.NewPos + par.NewRot * (Quaternion.Inverse(par.Rb.rotation) * (b.Rb.position - par.Rb.position));
                }
                b.NewPos = pos; b.NewRot = rot;
            }
            foreach (var b in _b) { b.Rb.MovePosition(b.NewPos); b.Rb.MoveRotation(b.NewRot); }
            return true;
        }

        Vector3 _slope = Vector3.up;

        static Quaternion Step(Vector3 w, float dt)
        {
            float a = w.magnitude;
            return a < 0.0001f ? Quaternion.identity : Quaternion.AngleAxis(a * dt * Mathf.Rad2Deg, w / a);
        }

        static Vector3 Slope(Vector3 at)
        {
            var hits = Physics.RaycastAll(at + Vector3.up * 0.6f, Vector3.down, 2.5f, ~0, QueryTriggerInteraction.Ignore);
            float best = 99f; Vector3 n = Vector3.up;
            if (hits != null) for (int i = 0; i < hits.Length; i++)
            {
                var t = hits[i].transform;
                if (t == null || hits[i].distance >= best || Owns(t.root)) continue;
                bool player = false;
                foreach (var p in State.Peers.Values) if (p.Root != null && p.Root.Pointer == t.root.Pointer) { player = true; break; }
                if (player) continue;
                best = hits[i].distance; n = hits[i].normal;
            }
            return n.y > 0.6f ? n : Vector3.up;
        }

        // ---- deitar reto ----

        enum Limb { Torso, Head, LeftArm, RightArm, Leg }
        Limb[] _limb; int[] _order; Vector3[] _axis; int _legL = -1, _legR = -1;
        bool _straighten, _firm;

        void TakeRest()
        { foreach (var b in _b) if (b.Parent >= 0) b.Rest = Quaternion.Inverse(_b[b.Parent].Rb.rotation) * b.Rb.rotation; }

        int Kid(int i) { for (int k = 0; k < _b.Count; k++) if (_b[k].Parent == i) return k; return -1; }

        bool Under(int i, int top) { for (; i >= 0; i = _b[i].Parent) if (i == top) return true; return false; }

        /// Descobre o que e braco, perna, cabeca e tronco pela propria arvore de ossos.
        void MapLimbs()
        {
            int n = _b.Count;
            _limb = new Limb[n]; _axis = new Vector3[n];
            var order = new List<int>();
            while (order.Count < n)
            {
                int before = order.Count;
                for (int i = 0; i < n; i++) if (!order.Contains(i) && (_b[i].Parent < 0 || order.Contains(_b[i].Parent))) order.Add(i);
                if (order.Count == before) break;
            }
            _order = order.ToArray();

            for (int i = 0; i < n; i++)
            {
                var b = _b[i];
                if (Under(_chest, i))                                   // quadril, coluna e peito
                {
                    _limb[i] = Limb.Torso;
                    Vector3 next = _head != null ? _head.position : (_ls.position + _rs.position) * 0.5f;
                    if (i != _chest) for (int k = 0; k < n; k++) if (_b[k].Parent == i && Under(_chest, k)) next = _b[k].T.position;
                    _axis[i] = (Quaternion.Inverse(b.T.rotation) * (next - b.T.position)).normalized;
                    continue;
                }
                int top = i; while (_b[top].Parent >= 0 && !Under(_chest, _b[top].Parent)) top = _b[top].Parent;
                if (!Under(i, _chest)) {
                    _limb[i] = Limb.Leg;
                    if (top == i)
                    {
                        if ((b.T.position - _ls.position).sqrMagnitude < (b.T.position - _rs.position).sqrMagnitude) _legL = i; else _legR = i;
                    }
                }
                else if (Kid(top) < 0) _limb[i] = Limb.Head;
                else
                {
                    Vector3 at = _b[top].T.position;
                    _limb[i] = (at - _ls.position).sqrMagnitude < (at - _rs.position).sqrMagnitude ? Limb.LeftArm : Limb.RightArm;
                }
                // para onde o osso aponta: proximo osso com corpo, ou o filho mais distante (mao, pe)
                Vector3 tip = b.T.position; int kid = Kid(i);
                if (kid >= 0) tip = _b[kid].T.position;
                else
                {
                    float far = 0f;
                    for (int c = 0; c < b.T.childCount; c++)
                    {
                        Vector3 q = b.T.GetChild(c).position; float d = (q - b.T.position).sqrMagnitude;
                        if (d > far) { far = d; tip = q; }
                    }
                    if (far < 0.0025f) tip = b.Rb.worldCenterOfMass;
                }
                _axis[i] = (Quaternion.Inverse(b.T.rotation) * (tip - b.T.position)).normalized;
            }
        }

        /// Giro que falta para o osso ficar no lugar, em radianos.
        Vector3 Missing(int i, Vector3 spine)
        {
            var b = _b[i]; Vector3 ax;
            Vector3 side = Vector3.ProjectOnPlane(_rs.position - _ls.position, spine).normalized;
            Vector3 want = spine;                                    // tronco e cabeca
            if (_limb[i] == Limb.Leg) want = -spine;
            else if (_limb[i] == Limb.LeftArm) want = (-spine - side * 0.22f).normalized;
            else if (_limb[i] == Limb.RightArm) want = (-spine + side * 0.22f).normalized;
            Vector3 cur = b.Rb.rotation * _axis[i];
            ax = Vector3.Cross(cur, want);
            float ang = Mathf.Atan2(ax.magnitude, Vector3.Dot(cur, want));
            Vector3 miss = ax.sqrMagnitude < 0.000001f ? (ang > 1f ? Vector3.up * ang : Vector3.zero) : ax.normalized * ang;
            if (i == _hips && _legL >= 0 && _legR >= 0)
            {
                // quadril virado para o mesmo lado dos ombros
                Vector3 legs = Vector3.ProjectOnPlane(_b[_legR].Rb.position - _b[_legL].Rb.position, spine);
                if (legs.sqrMagnitude > 0.001f && side.sqrMagnitude > 0.1f)
                    miss += spine * (Vector3.SignedAngle(legs, side, spine) * Mathf.Deg2Rad);
            }
            return miss;
        }

        Vector3 Straighten(int i, Vector3 spine) { return Vector3.ClampMagnitude(Missing(i, spine) * 5f, 4f); }

        float Bend(Vector3 spine)
        {
            float worst = 0f;
            for (int i = 0; i < _b.Count; i++) worst = Mathf.Max(worst, Missing(i, spine).magnitude);
            return worst * Mathf.Rad2Deg;
        }

        void Simulate()
        {
            var p = State.Find(_id);
            if (p == null || !p.Live) return;
            float dt = Time.fixedDeltaTime;
            float stiff = Mathf.Clamp01(Cfg.Rigidez.Value);

            if (Roll(p)) return;
            if (_firm) stiff = Mathf.Max(stiff, 0.25f);           // depois de esticado, fica esticado

            // cai solto; ao assentar ganha so um pouco de tonus, para nao parecer pano
            if (!_set && U.Now > _hardAt)
            {
                _set = true;
                TakeRest();
            }
            float k = _set ? 90f * stiff : 0f, d = _set ? 1.5f + 8f * stiff : 0.8f;
            foreach (var b in _b)
            {
                if (b.Parent < 0) continue;
                var par = _b[b.Parent].Rb;
                Vector3 acc = (par.angularVelocity - b.Rb.angularVelocity) * d;
                if (k > 0f)
                {
                    float ang; Vector3 axis;
                    AngleAxis(par.rotation * b.Rest * Quaternion.Inverse(b.Rb.rotation), out ang, out axis);
                    acc += axis * (ang * k);
                }
                b.Rb.AddTorque(Vector3.ClampMagnitude(acc, 60f), ForceMode.Acceleration);
            }

            var hips = _b[_hips].Rb;
            bool pulled = Pull(p, dt);

            // desacordado nao senta: se o tronco ficar em pe sozinho, ele cede
            if (p.Draggers.Count == 0 && U.Now > _hardAt + 0.3f && _b[_chest].Rb.position.y - hips.position.y > 0.2f)
            {
                _b[_chest].Rb.AddForce(Vector3.down * (_total * 6f), ForceMode.Force);
                if (_set && !_firm) { _set = false; _hardAt = U.Now + 0.5f; }       // esquece a pose sentada
            }

            // quem caiu e o dono da posicao: o boneco dele segue o corpo (Follow). Nos outros PCs o corpo corrige aos poucos.
            Vector3 off = p.Pos - hips.position; float up = off.y; off.y = 0f;
            float far = off.magnitude;
            if (_id != Net.Self && far > (pulled ? 0.6f : 0.35f))
            {
                hips.AddForce(Drive(Vector3.ClampMagnitude(off * 2f, 1.8f), hips.linearVelocity) * (pulled ? 0.4f : 1f), ForceMode.Force);
            }
            _lost = far > 2.6f || up > 1.5f ? _lost + dt : 0f;
            if (_lost > 1f)
            {
                _lost = 0f;
                Vector3 move = p.Pos + Vector3.up * 0.4f - hips.position;
                foreach (var b in _b) { b.Rb.position += move; b.Rb.linearVelocity = Vector3.zero; }
            }
        }

        // ---- puxar ----

        const float G = 9.81f;
        float _total = 90f;

        /// Forca para levar o corpo todo a uma velocidade, ja descontando o atrito com o chao.
        Vector3 Drive(Vector3 want, Vector3 now)
        {
            want.y = 0f; now.y = 0f;
            Vector3 f = (want - now) * (_total * 8f);
            float w = want.magnitude;
            if (w > 0.01f) f += want / w * (_total * G * 0.35f * Mathf.Min(1f, w / 0.3f));
            return Vector3.ClampMagnitude(f, _total * 11f);
        }

        class Rope { internal float Len, Since, Speed; internal Vector3 Last; internal bool Seen; }
        readonly Dictionary<ulong, Rope> _ropes = new Dictionary<ulong, Rope>();

        /// Quanto o braco de quem puxa ja esticou alem do normal, em metros.
        internal float Stretch(ulong by, Vector3 pos)
        {
            Rope r; if (!_ropes.TryGetValue(by, out r)) return 0f;
            Vector3 d = pos - ChestPos; d.y = 0f;
            return Mathf.Max(0f, d.magnitude - r.Len);
        }

        /// O braco funciona como uma corda: folgado nao faz nada, esticado arrasta o peito.
        bool Pull(Peer p, float dt)
        {
            foreach (var r in _ropes.Values) r.Seen = false;
            var chest = _b[_chest].Rb;
            Vector3 vel = Vector3.zero; float lift = 0f, ground = 0f; int n = 0, tight = 0;
            foreach (var id in p.Draggers)
            {
                var by = State.Find(id);
                if (by == null || !by.Live) continue;
                n++;
                Vector3 pos = by.Pos, d = pos - chest.position; d.y = 0f;
                float dist = d.magnitude;
                Rope r;
                if (!_ropes.TryGetValue(id, out r))
                    _ropes[id] = r = new Rope { Len = Mathf.Clamp(dist, 0.6f, 1.05f), Since = U.Now, Last = pos };
                r.Seen = true;
                Vector3 m = pos - r.Last; m.y = 0f; r.Last = pos;
                r.Speed = Mathf.Lerp(r.Speed, Mathf.Min(m.magnitude / dt, 6f), 0.15f);
                // com o tempo a pega encurta sozinha, sem puxao
                r.Len = Mathf.MoveTowards(r.Len, 0.8f, dt * 0.15f);

                float grip = Mathf.Clamp01((U.Now - r.Since) / 0.8f);
                lift += grip; ground += pos.y;
                float over = dist - r.Len;
                if (over <= 0.02f || dist < 0.05f) continue;
                tight++;
                vel += d / dist * (Mathf.Min(over * 5f, Mathf.Max(0.35f, r.Speed * 1.25f)) * grip);
            }
            if (n < _ropes.Count)
            {
                var gone = new List<ulong>();
                foreach (var kv in _ropes) if (!kv.Value.Seen) gone.Add(kv.Key);
                foreach (var id in gone) _ropes.Remove(id);
            }
            if (n == 0) return false;

            var hips = _b[_hips].Rb;
            if (tight > 0)
            {
                Vector3 f = Drive(vel / tight, chest.linearVelocity);
                chest.AddForce(f * 0.85f, ForceMode.Force);
                hips.AddForce(f * 0.15f, ForceMode.Force);
            }
            // ombros fora do chao, como na alca do colete; quadril e pernas arrastam
            float high = ground / n + 0.34f * (lift / n) - chest.position.y;
            if (high > -0.05f)
            {
                float up = _total * (high * 60f - chest.linearVelocity.y * 8f + G * 0.5f);
                chest.AddForce(Vector3.up * Mathf.Clamp(up, 0f, _total * G * 0.9f), ForceMode.Force);
            }
            return tight > 0;
        }

        internal Vector3 HipsPos { get { return _b[_hips].T.position; } }

        /// Direcao do quadril para a cabeca, no plano do chao.
        internal Vector3 HeadWay
        { get { Vector3 h = _b[_chest].T.position - _b[_hips].T.position; h.y = 0f; return h.normalized; } }

        internal static bool Owns(Transform root)
        {
            foreach (var r in All.Values) if (r._b.Count > 0 && r._b[r._hips].T != null && r._b[r._hips].T.root.Pointer == root.Pointer) return true;
            return false;
        }

        // ---- soltar o esqueleto do boneco, para ele nao ser carregado junto ----

        Transform _home; int _slot; Vector3 _homeScale; float _mass = 1f;

        void Detach()
        {
            var t = _b[_hips].T;
            _home = t.parent; _slot = t.GetSiblingIndex(); _homeScale = t.localScale;
            t.SetParent(null, true);
        }

        void Attach()
        {
            if (_home == null || _b.Count == 0) return;
            var t = _b[_hips].T;
            if (t != null) { t.SetParent(_home, true); t.SetSiblingIndex(_slot); t.localScale = _homeScale; }
            _home = null;
        }

        // ---- replay ----

        int[] _named; ushort _sign;

        /// Ossos em ordem de nome, igual em todos os PCs, e uma soma para conferir.
        int[] Named()
        {
            if (_named != null) return _named;
            var l = new List<int>(); var name = new List<string>();
            for (int i = 0; i < _b.Count; i++) { l.Add(i); name.Add(_b[i].T.name); }
            l.Sort((x, y) => { int c = string.CompareOrdinal(name[x], name[y]); return c != 0 ? c : x.CompareTo(y); });
            l.Remove(_hips); l.Insert(0, _hips);
            uint h = 2166136261;
            foreach (int i in l) foreach (char c in name[i]) h = (h ^ c) * 16777619;
            _sign = (ushort)(h ^ (h >> 16));
            return _named = l.ToArray();
        }

        internal Frame Capture()
        {
            if (!Valid()) return null;
            var o = Named();
            var f = new Frame { Bones = _sign, P = new float[o.Length * 3], Q = new float[o.Length * 4] };
            for (int i = 0; i < o.Length; i++)
            {
                var t = _b[o[i]].T; Vector3 p = t.position; Quaternion q = t.rotation;
                f.P[i * 3] = p.x; f.P[i * 3 + 1] = p.y; f.P[i * 3 + 2] = p.z;
                f.Q[i * 4] = q.x; f.Q[i * 4 + 1] = q.y; f.Q[i * 4 + 2] = q.z; f.Q[i * 4 + 3] = q.w;
            }
            return f;
        }

        int[] _down1st;

        /// Boneco do replay: sem fisica, so repete as poses gravadas.
        internal static Ragdoll Puppet(Peer p, ushort bones, int count)
        {
            var r = new Ragdoll { _id = p.Id, _h = p.Health, _root = p.Root };
            if (!r.Collect(p)) return null;
            for (int i = 0; i < r._b.Count; i++) if (r._b[i].Parent < 0) { r._hips = i; break; }
            Transform ls = p.Pn.leftShoulder != null ? p.Pn.leftShoulder.transform : p.Health.LArm;
            Transform rs = p.Pn.rightShoulder != null ? p.Pn.rightShoulder.transform : p.Health.RArm;
            r._chest = r.Nearest((ls.position + rs.position) * 0.5f, r._hips);
            var named = r.Named();
            if (r._sign != bones || named.Length != count) return null;

            // pais antes dos filhos
            var order = new List<int>(); var depth = new int[count];
            for (int i = 0; i < count; i++)
            {
                order.Add(i);
                for (int k = r._b[named[i]].Parent; k >= 0 && depth[i] < 40; k = r._b[k].Parent) depth[i]++;
            }
            order.Sort((x, y) => depth[x] != depth[y] ? depth[x].CompareTo(depth[y]) : x.CompareTo(y));
            r._down1st = order.ToArray();
            r.DisableAnimation();
            return r;
        }

        internal void Show(Frame f)
        {
            foreach (var x in _off) if (x != null && x.enabled) x.enabled = false;
            foreach (int i in _down1st)
            {
                var t = _b[_named[i]].T;
                if (t == null) continue;
                t.SetPositionAndRotation(new Vector3(f.P[i * 3], f.P[i * 3 + 1], f.P[i * 3 + 2]),
                    new Quaternion(f.Q[i * 4], f.Q[i * 4 + 1], f.Q[i * 4 + 2], f.Q[i * 4 + 3]));
            }
        }

        static readonly List<Ragdoll> _leaving = new List<Ragdoll>();

        internal void EndPuppet(bool lying)
        {
            for (int i = _off.Count - 1; i >= 0; i--) if (_off[i] != null) _off[i].enabled = true;
            _off.Clear();
            if (_h.isDead) return;
            if (lying) { Snap(); _snapAt = U.Now + 0.1f; }
            _leaving.Add(this);
        }

        /// Antes da animacao do quadro seguinte: ossos de volta ao comprimento original.
        internal static void PuppetsUpdate()
        {
            for (int k = _leaving.Count - 1; k >= 0; k--)
            {
                var r = _leaving[k];
                if (!r.Valid() || r._h.isDead) { _leaving.RemoveAt(k); continue; }
                if (r._down1st != null)
                {
                    foreach (var b in r._b) if (b.T != null) b.T.localPosition = b.Pos;
                    r._down1st = null;
                }
                if (r._snapAt <= 0f || U.Now >= r._snapAt) { _leaving.RemoveAt(k); if (r._snapAt > 0f) r.Snap(); }
            }
        }

        /// O mesmo corpo vai ser usado de novo: terminar ja o que faltava.
        internal static void Settle(Peer p)
        {
            for (int k = _leaving.Count - 1; k >= 0; k--)
            {
                var r = _leaving[k];
                if (!r.Valid()) { _leaving.RemoveAt(k); continue; }
                if (r._h.Pointer != p.Health.Pointer) continue;
                if (r._down1st != null) foreach (var x in r._b) if (x.T != null) x.T.localPosition = x.Pos;
                _leaving.RemoveAt(k);
            }
        }

        /// O jogador sumiu (saiu da sala): nao deixar o esqueleto orfao.
        void Abandon()
        {
            if (_b.Count == 0 || _b[_hips].T == null) return;
            if (_home != null) Attach();
            else if (_b[_hips].T.parent == null) Object.Destroy(_b[_hips].T.gameObject);
        }

        static void AngleAxis(Quaternion q, out float rad, out Vector3 axis)
        {
            if (q.w < 0f) q = new Quaternion(-q.x, -q.y, -q.z, -q.w);
            axis = new Vector3(q.x, q.y, q.z);
            float s = axis.magnitude;
            if (s < 0.001f) { rad = 0f; axis = Vector3.zero; return; }
            axis = axis / s;
            rad = 2f * Mathf.Atan2(s, q.w);
        }

        internal static void LateTick()
        {
            foreach (var r in All.Values)
            {
                if (!r.Valid()) continue;
                if (!r._ending) { foreach (var x in r._off) if (x != null && x.enabled) x.enabled = false; continue; }
                if (r._snapAt > 0f && U.Now >= r._snapAt) { r._snapAt = 0f; r.Snap(); }
                float t = 1f - Mathf.Clamp01((r._endAt - U.Now) / RiseSeconds);
                t = t * t * (3f - 2f * t);
                var hip = r._b[r._hips].T;
                hip.localPosition = Vector3.Lerp(r._endPos, hip.localPosition, t);
                foreach (var b in r._b) if (b.T != null) b.T.localRotation = Quaternion.Slerp(b.EndRot, b.T.localRotation, t);
            }
        }
    }
}
