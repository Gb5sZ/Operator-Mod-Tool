// Aliados - tratar, arrastar e reviver aliados no OPERATOR (V10)
// Baseado no FireteamRoles, (C) 2026 Archduke, Operator Development Group.
// Reescrito e adaptado em dezembro de 2026. SPDX-License-Identifier: GPL-3.0-or-later

using System;
using HarmonyLib;
using UnityEngine;
using MelonLoader;

namespace Aliados
{
    internal static class Hooks
    {
        static int _ok, _all;

        internal static void Install(HarmonyLib.Harmony h)
        {
            var health = typeof(Il2Cpp.Health);
            Patch(h, health, "Die", 2, nameof(PreDie), null);
            Patch(h, health, "ApplyAcceptedDamage", 8, nameof(PreDamage), null);
            Patch(h, health, "GetBodyPartFromTagOf", 1, null, nameof(PostPart));
            Patch(h, typeof(Il2Cpp.BulletInstance), "ProcessBullet", 0, nameof(PreBullet), nameof(PostBullet));
            Patch(h, health, "SERVER_DieFromGore", 2, nameof(PreGore), nameof(PostGore));
            Patch(h, health, "ApplyDeath", 2, nameof(PreHandOver), null);
            Patch(h, health, "ClientResetForRespawn", 1, nameof(PreHandOver), null);
            Patch(h, health, "ServerResetForRespawn", 0, nameof(PreRespawn), null);
            Patch(h, typeof(Il2Cpp.InputLayer), "ActionInputSuppressed", 1, null, nameof(PostSuppressed));
            Patch(h, typeof(Il2Cpp.MasterController), "TrySetStance", 2, nameof(PreStance), null);
            Patch(h, typeof(Il2Cpp.GameManagerNetwork), "SERVER_FailOperation", 0, nameof(PreOpEnd), null);
            Patch(h, typeof(Il2Cpp.ReplayViewer), "ScanSpawnMoments", 1, nameof(PreScan), null);
            MelonLogger.Msg(_ok + "/" + _all + " ganchos ativos" + (_ok == _all ? "" : " - o jogo mudou, o mod precisa ser atualizado"));
        }

        static void Patch(HarmonyLib.Harmony h, Type t, string name, int args, string pre, string post)
        {
            _all++;
            try
            {
                System.Reflection.MethodInfo m = null;
                foreach (var x in AccessTools.GetDeclaredMethods(t))
                    if (x.Name == name && x.GetParameters().Length == args) { m = x; break; }
                if (m == null) { MelonLogger.Error("nao encontrado: " + t.Name + "." + name); return; }
                h.Patch(m, pre == null ? null : new HarmonyMethod(typeof(Hooks), pre), post == null ? null : new HarmonyMethod(typeof(Hooks), post));
                _ok++;
            }
            catch (Exception e) { MelonLogger.Error("falhou: " + t.Name + "." + name + ": " + e.Message); }
        }

        static bool PreDie(Il2Cpp.Health __instance, Il2Cpp.HealthBodyPart causeOfDeath, int shooterID)
        {
            bool block = false;
            Mod.Guard("morte", () => block = Host.InterceptDeath(__instance, causeOfDeath, shooterID));
            return !block;
        }

        static void PreBullet(Il2Cpp.BulletInstance __instance) { Hits.Bullet = __instance; }
        static void PostBullet() { Hits.Bullet = null; }

        static void PostPart(Component tagged, ref Il2Cpp.HealthBodyPart __result)
        {
            var part = __result;
            Mod.Guard("parte do corpo", () => Hits.Fix(tagged, ref part));
            __result = part;
        }

        static bool PreDamage(Il2Cpp.Health __instance, float damage, Il2Cpp.HealthBodyPart part)
        {
            if (Host.IsDown(__instance)) return false;
            Mod.Guard("golpes", () => Hits.Note(__instance, part, damage));
            return true;
        }

        // Desmembramento mata de verdade; quem ja esta abatido fica protegido.
        static bool PreGore(Il2Cpp.Health __instance, ref bool __result)
        {
            if (Host.IsDown(__instance)) { __result = false; return false; }
            Host.AllowDeath = true;
            return true;
        }

        static void PostGore() { Host.AllowDeath = false; }

        static void PreRespawn(Il2Cpp.Health __instance) { Mod.Guard("renascer", () => Host.Forget(__instance)); }

        static void PreHandOver(Il2Cpp.Health __instance) { Mod.Guard("corpo.devolver", () => { Ragdoll.HandOver(__instance); Replay.HandOver(__instance); }); }

        static void PreScan(Il2Cpp.ReplayFileReader reader) { Mod.Guard("replay.abrir", () => Replay.Open(reader)); }

        // abatido nao levanta, agacha nem deita por conta propria
        static bool PreStance(Il2Cpp.MasterController __instance, ref bool __result)
        {
            if (!Victim.Locked || Victim.ChangingStance) return true;
            var me = State.Me;
            try { if (me == null || !me.Live || me.Pn.masterController.Pointer != __instance.Pointer) return true; }
            catch { return true; }
            __result = false;
            return false;
        }

        static void PreOpEnd() { Mod.Guard("fim", () => Host.Clear("missao falhou")); }

        static void PostSuppressed(Il2Cpp.InputKey action, ref bool __result)
        {
            if (__result) return;
            if (!Victim.Locked && Medic.Treating == 0UL && Medic.Dragging == 0UL && Medic.Turning == 0UL) return;
            if (!State.Enabled) return;

            switch (action)
            {
                case Il2Cpp.InputKey.Voicechat:
                case Il2Cpp.InputKey.RadioChat:
                case Il2Cpp.InputKey.Freelook:
                case Il2Cpp.InputKey.Console:
                case Il2Cpp.InputKey.Pause:
                case Il2Cpp.InputKey.ToggleHelp:
                case Il2Cpp.InputKey.UIConfirm:
                case Il2Cpp.InputKey.UICancel:
                    return;
            }
            if (Victim.Locked || Medic.Treating != 0UL || Medic.Turning != 0UL) { __result = true; return; }

            // arrastando com uma mao: andar, mirar e atirar, mas nada que precise das duas
            switch (action)
            {
                case Il2Cpp.InputKey.WalkForward:
                case Il2Cpp.InputKey.WalkBackward:
                case Il2Cpp.InputKey.WalkLeft:
                case Il2Cpp.InputKey.WalkRight:
                case Il2Cpp.InputKey.Crouch:
                case Il2Cpp.InputKey.Shoot:
                case Il2Cpp.InputKey.Aim:
                case Il2Cpp.InputKey.AimOver:
                case Il2Cpp.InputKey.Firemode:
                case Il2Cpp.InputKey.LeanLeft:
                case Il2Cpp.InputKey.LeanRight:
                case Il2Cpp.InputKey.SwitchBetweenSights:
                case Il2Cpp.InputKey.LasersToggle:
                case Il2Cpp.InputKey.FlashlightsToggle:
                    return;
            }
            __result = true;
        }
    }
}
