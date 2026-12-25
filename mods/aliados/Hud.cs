// Aliados - tratar, arrastar e reviver aliados no OPERATOR (V10)
// Baseado no FireteamRoles, (C) 2026 Archduke, Operator Development Group.
// Reescrito e adaptado em dezembro de 2026. SPDX-License-Identifier: GPL-3.0-or-later

using UnityEngine;

namespace Aliados
{
    internal static class Hud
    {
        static GUIStyle _mid;
        static string _toast = "";
        static float _toastUntil;

        internal static void Toast(string s) { _toast = s; _toastUntil = U.Now + 3.5f; }

        /// Esconde ou mostra tudo que o mod desenha na tela.
        internal static void ToggleKey()
        {
            if (!Keys.Pressed(Cfg.Key(Cfg.TeclaInterface, KeyCode.Home)) || Keys.Typing()) return;
            Cfg.EsconderInterface.Value = !Cfg.EsconderInterface.Value;
            MelonLoader.MelonPreferences.Save();
        }

        static void Text(float cx, float y, string s, Color c, int size)
        {
            float k = Screen.height / 1080f;
            if (_mid == null) { _mid = new GUIStyle(GUI.skin.label); _mid.alignment = TextAnchor.MiddleCenter; _mid.fontStyle = FontStyle.Bold; }
            _mid.fontSize = Mathf.Max(10, Mathf.RoundToInt(size * k));
            var r = new Rect(cx - 600f * k, y - 20f * k, 1200f * k, 40f * k);
            GUI.color = new Color(0f, 0f, 0f, 0.85f);
            GUI.Label(new Rect(r.x + 2f, r.y + 2f, r.width, r.height), s, _mid);
            GUI.color = c;
            GUI.Label(r, s, _mid);
            GUI.color = Color.white;
        }

        static void Bar(float cx, float y, float v, Color c)
        {
            float k = Screen.height / 1080f, w = 360f * k, h = 12f * k;
            GUI.color = new Color(0f, 0f, 0f, 0.7f);
            GUI.DrawTexture(new Rect(cx - w / 2f - 2f, y - 2f, w + 4f, h + 4f), Texture2D.whiteTexture);
            GUI.color = c;
            GUI.DrawTexture(new Rect(cx - w / 2f, y, w * Mathf.Clamp01(v), h), Texture2D.whiteTexture);
            GUI.color = Color.white;
        }

        internal static void Draw()
        {
            if (Cfg.EsconderInterface.Value) return;
            if (Event.current == null || Event.current.type != EventType.Repaint) return;
            float cx = Screen.width / 2f, h = Screen.height;
            var red = new Color(0.95f, 0.35f, 0.3f); var green = new Color(0.5f, 0.85f, 0.5f);

            if (U.Now < _toastUntil) Text(cx, h * 0.2f, _toast, Color.white, 24);
            if (!State.Enabled) return;
            var me = State.Me;
            if (me == null || !me.Live) return;

            if (Victim.Down)
            {
                Text(cx, h * 0.62f, "DOWN  -  " + Left(me) + " s", red, 34);
                var names = new System.Collections.Generic.List<string>();
                foreach (var id in me.Draggers) { var d = State.Find(id); if (d != null) names.Add(d.Name); }
                string by = names.Count == 0 ? "Hold [" + Cfg.TeclaDesistir.Value + "] to give up"
                    : string.Join(" and ", names.ToArray()) + (names.Count > 1 ? " are" : " is") + " dragging you";
                Text(cx, h * 0.66f, by, Color.white, 20);
                if (Victim.GiveUp > 0f) Bar(cx, h * 0.69f, Victim.GiveUp / 3f, red);
                return;
            }

            Markers(red);

            if (Medic.Treating != 0UL || Medic.Turning != 0UL)
            {
                Text(cx, h * 0.7f, Medic.Doing, Color.white, 22);
                Bar(cx, h * 0.73f, Medic.Progress, green);
                return;
            }
            if (Medic.Dragging != 0UL)
            {
                var d = State.Find(Medic.Dragging);
                Text(cx, h * 0.7f, "[" + Cfg.TeclaArrastar.Value + "] release" + (d != null && d.Draggers.Count > 1 ? "   two-person drag" : ""), Color.white, 22);
                return;
            }
            var v = Medic.Look(me, true);
            if (v == null) return;
            string no = v.Downed ? Medic.GrabProblem(me, v) : "";
            Text(cx, h * 0.7f, v.Downed
                ? v.Name + " (" + Left(v) + " s)   hold [" + Cfg.TeclaTratar.Value + "] treat   [" + Cfg.TeclaArrastar.Value + "] " + (no.Length > 0 ? no : v.Draggers.Count == 1 ? "help drag" : "drag by vest")
                    + (v.Face == 1 ? "   hold [" + Cfg.TeclaVirar.Value + "] turn over" : "")
                : v.Name + " is wounded   hold [" + Cfg.TeclaTratar.Value + "] treat", v.Downed ? red : Color.white, 22);
        }

        static int Left(Peer p) { return Mathf.Max(0, Mathf.CeilToInt(p.DiesAt - U.Now)); }

        static void Markers(Color c)
        {
            var cam = Camera.main;
            if (cam == null) return;
            foreach (var p in State.Peers.Values)
            {
                if (!p.Downed || p.Id == Net.Self || !p.Live) continue;
                var s = cam.WorldToScreenPoint(p.BodyPos + Vector3.up * 0.6f);
                if (s.z <= 0f) continue;
                float x = s.x * Screen.width / Mathf.Max(1, cam.pixelWidth), y = s.y * Screen.height / Mathf.Max(1, cam.pixelHeight);
                Text(x, Screen.height - y, "+ " + p.Name + "  " + Mathf.RoundToInt(s.z) + " m  " + Left(p) + " s", c, 18);
            }
        }
    }
}
