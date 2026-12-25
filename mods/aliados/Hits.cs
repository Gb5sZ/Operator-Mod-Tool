// Aliados - tratar, arrastar e reviver aliados no OPERATOR (V10)
// Baseado no FireteamRoles, (C) 2026 Archduke, Operator Development Group.
// Reescrito e adaptado em dezembro de 2026. SPDX-License-Identifier: GPL-3.0-or-later

using System.Collections.Generic;
using UnityEngine;

namespace Aliados
{
    /// O jogo responde "cabeca" quando a bala acerta uma parte do jogador sem etiqueta (capsula, equipamento).
    /// Aqui isso vira a parte do corpo mais proxima do ponto de impacto.
    internal static class Hits
    {
        internal static Il2Cpp.BulletInstance Bullet;
        static int _fixed;
        static readonly Dictionary<System.IntPtr, List<string>> _log = new Dictionary<System.IntPtr, List<string>>();

        internal static void Fix(Component tagged, ref Il2Cpp.HealthBodyPart result)
        {
            if (result != Il2Cpp.HealthBodyPart.Head || tagged == null || tagged.CompareTag("Head")) return;
            var h = tagged.GetComponentInParent<Il2Cpp.Health>();
            if (h == null)
                foreach (var p in State.Peers.Values)
                    if (p.Root != null && p.Health != null && p.Root.Pointer == tagged.transform.root.Pointer) { h = p.Health; break; }
            if (h != null && h.isBot) return;

            var part = Il2Cpp.HealthBodyPart.Chest;
            if (h != null && Bullet != null)
            {
                Vector3 at = Bullet.hit.point;
                float best = 4f;                       // mais de 2 m: ponto invalido, fica peito
                var boxes = new[] { h.Head, h.Chest, h.Stomach, h.LArm, h.RArm, h.LLeg, h.RLeg };
                for (int i = 0; i < boxes.Length; i++)
                {
                    var t = boxes[i];
                    if (t == null) continue;
                    var c = t.GetComponent<Collider>();
                    float d = ((c != null && c.enabled ? c.ClosestPoint(at) : t.position) - at).sqrMagnitude;
                    if (d < best) { best = d; part = Body.Parts[i]; }
                }
            }
            if (_fixed++ < 10) Mod.Log("tiro em parte sem etiqueta (" + tagged.gameObject.name + "): contado como " + Body.Name(part) + ", nao cabeca");
            result = part;
        }

        // ultimos golpes de cada jogador, para explicar uma morte no registro
        internal static void Note(Il2Cpp.Health h, Il2Cpp.HealthBodyPart part, float damage)
        {
            if (h == null || h.isBot) return;
            List<string> l;
            if (!_log.TryGetValue(h.Pointer, out l)) _log[h.Pointer] = l = new List<string>();
            l.Add(Body.Name(part) + " " + damage.ToString("0"));
            if (l.Count > 6) l.RemoveAt(0);
        }

        internal static string Take(Il2Cpp.Health h)
        {
            List<string> l;
            if (!_log.TryGetValue(h.Pointer, out l)) return "nenhum";
            _log.Remove(h.Pointer);
            return string.Join(", ", l.ToArray());
        }

        internal static void Forget() { _log.Clear(); Bullet = null; }
    }
}
