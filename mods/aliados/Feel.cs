// Aliados - tratar, arrastar e reviver aliados no OPERATOR (V10)
// Baseado no FireteamRoles, (C) 2026 Archduke, Operator Development Group.
// Reescrito e adaptado em dezembro de 2026. SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using Il2CppInterop.Runtime.InteropTypes.Arrays;

namespace Aliados
{
    /// Grito do abatido enquanto alguem o trata. Provisorio: UserData\Aliados\grito.wav substitui o som embutido.
    internal static class Scream
    {
        static readonly Dictionary<ulong, AudioSource> _src = new Dictionary<ulong, AudioSource>();
        static AudioClip _clip;
        static bool _broken;

        internal static void Forget() { _src.Clear(); }

        internal static void Tick()
        {
            if (_broken || !Cfg.Grito.Value) return;
            foreach (var p in State.Peers.Values)
            {
                bool on = p.Downed && p.Live && p.Treated;
                AudioSource s; _src.TryGetValue(p.Id, out s);
                if (s == null)
                {
                    if (!on) continue;
                    s = Create(p);
                    if (s == null) { _broken = true; return; }
                    _src[p.Id] = s;
                }
                if (on)
                {
                    s.transform.position = p.BodyPos;
                    if (!s.isPlaying) { s.volume = 0f; s.Play(); }
                }
                else if (!s.isPlaying) continue;
                float full = Cfg.R(Cfg.VolumeGrito, 0f, 1f) * (p.Id == Net.Self ? 0.6f : 1f);
                s.volume = Mathf.MoveTowards(s.volume, on ? full : 0f, Time.deltaTime * 3f);
                if (!on && s.volume <= 0.001f) s.Stop();
            }
        }

        static AudioSource Create(Peer p)
        {
            if (_clip == null) _clip = Load();
            if (_clip == null) return null;
            var go = new GameObject("Aliados_Grito");
            go.transform.SetParent(p.Root, false);
            var s = go.AddComponent<AudioSource>();
            s.clip = _clip; s.loop = true; s.playOnAwake = false; s.volume = 0f;
            s.spatialBlend = p.Id == Net.Self ? 0f : 1f;
            s.minDistance = 1.5f; s.maxDistance = 40f; s.rolloffMode = AudioRolloffMode.Logarithmic;
            Mod.Guard("grito.mixer", () =>
            {
                var v = p.Health.characterVoicePlayer;
                if (v != null && v.Source != null) s.outputAudioMixerGroup = v.Source.outputAudioMixerGroup;
            });
            return s;
        }

        static AudioClip Load()
        {
            byte[] wav = null;
            string own = Path.Combine(MelonLoader.Utils.MelonEnvironment.UserDataDirectory, "Aliados", "grito.wav");
            if (File.Exists(own)) wav = File.ReadAllBytes(own);
            var clip = wav != null ? Decode(wav) : null;
            if (wav != null) Mod.Log(clip != null ? "usando o seu grito.wav" : "grito.wav invalido: precisa ser WAV PCM de 16 bits");
            if (clip != null) return clip;
            using (var st = typeof(Scream).Assembly.GetManifestResourceStream("grito.wav"))
            using (var ms = new MemoryStream()) { st.CopyTo(ms); return Decode(ms.ToArray()); }
        }

        static AudioClip Decode(byte[] d)
        {
            if (d.Length < 44 || d[0] != 'R' || d[8] != 'W') return null;
            int ch = 0, hz = 0, bits = 0, fmt = 0;
            for (int i = 12; i + 8 <= d.Length;)
            {
                int size = BitConverter.ToInt32(d, i + 4), at = i + 8;
                if (d[i] == 'f' && d[i + 1] == 'm' && at + 16 <= d.Length)
                { fmt = BitConverter.ToInt16(d, at); ch = BitConverter.ToInt16(d, at + 2); hz = BitConverter.ToInt32(d, at + 4); bits = BitConverter.ToInt16(d, at + 14); }
                if (d[i] == 'd' && d[i + 1] == 'a')
                {
                    if ((fmt != 1 && fmt != -2) || bits != 16 || ch < 1 || hz < 1) return null;
                    if (size < 0 || at + size > d.Length) size = d.Length - at;
                    int frames = size / (2 * ch);
                    var pcm = new float[frames];                        // mono, para soar no lugar certo
                    for (int f = 0; f < frames; f++)
                    {
                        int sum = 0;
                        for (int c = 0; c < ch; c++) sum += BitConverter.ToInt16(d, at + (f * ch + c) * 2);
                        pcm[f] = sum / (32768f * ch);
                    }
                    var clip = AudioClip.Create("Aliados_Grito", frames, 1, hz, false);
                    clip.hideFlags = HideFlags.DontUnloadUnusedAsset;
                    clip.SetData(new Il2CppStructArray<float>(pcm), 0);
                    return clip;
                }
                if (size < 0) return null;
                i = at + size + (size & 1);
            }
            return null;
        }
    }

    /// Camera presa a cabeca do proprio ragdoll. So muda na hora de desenhar; o jogo recebe a camera dele de volta.
    internal static class HeadCam
    {
        static UnityEngine.Events.UnityAction _cb;
        static Camera _cam; static Transform _head;
        static bool _on, _moved, _logged;
        static Vector3 _eye, _savedPos; static Quaternion _face, _savedRot, _smooth;
        static float _weight; static Vector2 _look;

        internal static void Install()
        {
            _cb = (Action)BeforeRender;
            Application.add_onBeforeRender(_cb);
        }

        internal static void Begin(Transform head, Transform body)
        {
            _cam = Camera.main; _head = head;
            if (_cam == null || head == null) return;
            var t = _cam.transform;
            _eye = Vector3.ClampMagnitude(Quaternion.Inverse(head.rotation) * (t.position - head.position), 0.16f);
            Vector3 f = t.forward; f.y = 0f;
            if (f.sqrMagnitude < 0.01f) f = body.forward;
            _face = Quaternion.Inverse(head.rotation) * Quaternion.LookRotation(f.normalized, Vector3.up);
            _smooth = t.rotation; _look = Vector2.zero; _weight = 0f; _on = true;
        }

        internal static void End(bool now) { _on = false; if (now) _weight = 0f; }

        /// Desfaz a troca do quadro anterior, antes de o jogo usar a camera.
        internal static void Undo()
        {
            if (!_moved) return;
            _moved = false;
            if (_cam != null) { _cam.transform.localPosition = _savedPos; _cam.transform.localRotation = _savedRot; }
        }

        internal static void Tick()
        {
            _weight = Mathf.MoveTowards(_weight, _on ? 1f : 0f, Time.deltaTime * (_on ? 4f : 1f));
            if (!_on) return;
            Vector2 m = Vector2.zero;
            try { m = Il2Cpp.InputLayer.MouseMovementUnscaled; } catch { }
            _look.x = Mathf.Clamp(_look.x + m.x * 0.05f, -50f, 50f);
            _look.y = Mathf.Clamp(_look.y - m.y * 0.05f, -35f, 35f);
        }

        static void BeforeRender() { Mod.Guard("camera", Apply); }

        static void Apply()
        {
            if (_moved || _weight <= 0f || _cam == null || _head == null) return;
            var t = _cam.transform;
            _savedPos = t.localPosition; _savedRot = t.localRotation; _moved = true;
            Vector3 pos = _head.position + _head.rotation * _eye;
            _smooth = Quaternion.Slerp(_smooth, _head.rotation * _face, 1f - Mathf.Exp(-14f * Time.deltaTime));
            Quaternion rot = _smooth * Quaternion.Euler(_look.y, _look.x, 0f);
            float w = _weight * _weight * (3f - 2f * _weight);
            t.position = Vector3.Lerp(t.position, pos, w);
            t.rotation = Quaternion.Slerp(t.rotation, rot, w);
            if (!_logged) { _logged = true; Mod.Log("camera na cabeca: ok"); }
        }
    }
}
