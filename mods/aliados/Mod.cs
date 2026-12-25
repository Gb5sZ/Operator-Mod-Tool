// Aliados - tratar, arrastar e reviver aliados no OPERATOR (V10)
// Baseado no FireteamRoles, (C) 2026 Archduke, Operator Development Group.
// Reescrito e adaptado em dezembro de 2026. SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.Globalization;
using MelonLoader;
using UnityEngine;

[assembly: MelonInfo(typeof(Aliados.Mod), "Aliados", "1.6.0", "Aliados (base: ArchdukePierre / ODG)")]
[assembly: MelonGame(null, null)]

namespace Aliados
{
    public class Mod : MelonMod
    {
        static readonly Dictionary<string, int> _errs = new Dictionary<string, int>();

        public override void OnInitializeMelon()
        {
            Cfg.Load();
            Hooks.Install(HarmonyInstance);
            Guard("camera.instalar", HeadCam.Install);
        }

        internal static void Log(string s) { MelonLogger.Msg(s); }

        internal static void Guard(string where, Action a)
        {
            try { a(); }
            catch (Exception e)
            {
                int n; _errs.TryGetValue(where, out n); _errs[where] = n + 1;
                if (n < 3) MelonLogger.Error("[" + where + "] " + e);
            }
        }

        public override void OnUpdate()
        {
            Guard("camera.volta", HeadCam.Undo);
            Guard("interface", Hud.ToggleKey);
            Guard("replay.bonecos", Ragdoll.PuppetsUpdate);
            Guard("rede", State.Tick);
            if (!State.Enabled) return;
            Guard("host", Host.Tick);
            Guard("vitima", Victim.Tick);
            Guard("socorro", Medic.Tick);
            Guard("corpo", Ragdoll.Tick);
            Guard("mao", Grip.Tick);
            Guard("socorro.avisar", Medic.Announce);
            Guard("grito", Scream.Tick);
            Guard("camera.tick", HeadCam.Tick);
        }

        public override void OnLateUpdate()
        {
            Guard("replay", Replay.LateTick);
            if (!State.Enabled) return;
            Guard("velocidade", Medic.LateTick);
            Guard("corpo.pose", Ragdoll.LateTick);
            Guard("vitima.trava", Victim.LateTick);
            Guard("replay.gravar", Replay.Record);
        }

        public override void OnFixedUpdate()
        {
            if (Ragdoll.All.Count > 0) Guard("corpo.fisica", Ragdoll.FixedTick);
        }

        public override void OnGUI() { Guard("tela", Hud.Draw); }

        public override void OnSceneWasInitialized(int buildIndex, string sceneName)
        {
            Guard("cena", () => { Host.Clear("troca de mapa"); Medic.Cancel(); Victim.Reset(); Ragdoll.Forget(); Grip.Forget(); Scream.Forget(); Hits.Forget(); Replay.Scene(); HeadCam.End(true); State.OnScene(); });
        }
    }

    internal static class Cfg
    {
        internal static MelonPreferences_Entry<string> TeclaArrastar, TeclaTratar, TeclaDesistir, TeclaVirar, TeclaInterface;
        internal static MelonPreferences_Entry<float> SegundosAteMorrer, SegundosPorCurativo, SegundosParaReviver,
            VelocidadeArrastando, VelocidadeEmDupla, Alcance, DistanciaParaPuxar, VidaAoReviver, Rigidez, VolumeGrito;
        internal static MelonPreferences_Entry<int> RevividasPorMissao;
        internal static MelonPreferences_Entry<bool> ExigirItens, TiroNaCabecaMata, Ragdoll, MaoNoColete, VirarParaReviver, Grito, EsconderInterface, LargarArma, CorpoNoReplay;

        internal static void Load()
        {
            var c = MelonPreferences.CreateCategory("Aliados");
            TeclaArrastar = c.CreateEntry("TeclaArrastar", "X", description: "Pegar / soltar um aliado abatido");
            TeclaTratar = c.CreateEntry("TeclaTratar", "V", description: "Segurar: tratar ferimentos e reviver");
            TeclaDesistir = c.CreateEntry("TeclaDesistir", "Backspace", description: "Segurar 3 s, quando abatido: morrer logo");
            TeclaVirar = c.CreateEntry("TeclaVirar", "J", description: "Segurar: virar de barriga para cima quem caiu de brucos");
            VelocidadeEmDupla = c.CreateEntry("VelocidadeEmDupla", 2.7f, description: "Metros por segundo com dois puxando");
            Ragdoll = c.CreateEntry("Ragdoll", true, description: "Corpo solto e semirrigido em quem esta abatido");
            LargarArma = c.CreateEntry("LargarArma", true, description: "Quem e abatido larga o que tem nas maos");
            CorpoNoReplay = c.CreateEntry("CorpoNoReplay", true, description: "Grava o corpo dos abatidos dentro do replay do jogo. Vale o valor do host");
            Grito = c.CreateEntry("Grito", true, description: "Abatido grita enquanto e tratado");
            VolumeGrito = c.CreateEntry("VolumeGrito", 0.8f, description: "0 a 1");
            Rigidez = c.CreateEntry("Rigidez", 0.12f, description: "0 = mole, 1 = quase duro");
            MaoNoColete = c.CreateEntry("MaoNoColete", true, description: "A mao de quem puxa segura a alca do colete");
            VirarParaReviver = c.CreateEntry("VirarParaReviver", false, description: "true: so da para reanimar de barriga para cima. Vale o valor do host");
            Alcance = c.CreateEntry("Alcance", 2.5f, description: "Distancia maxima, em metros, para tratar ou virar");
            DistanciaParaPuxar = c.CreateEntry("DistanciaParaPuxar", 0.85f, description: "Distancia maxima, em metros, entre voce e o peito do abatido para pegar. 0.6 a 1.4");
            VelocidadeArrastando = c.CreateEntry("VelocidadeArrastando", 1.6f, description: "Metros por segundo");
            SegundosPorCurativo = c.CreateEntry("SegundosPorCurativo", 2.5f);
            SegundosParaReviver = c.CreateEntry("SegundosParaReviver", 5f);
            ExigirItens = c.CreateEntry("ExigirItens", false, description: "true: sem o item certo nao da para tratar. false: improvisa no dobro do tempo");
            SegundosAteMorrer = c.CreateEntry("SegundosAteMorrer", 120f, description: "Vale o valor do host");
            RevividasPorMissao = c.CreateEntry("RevividasPorMissao", 2, description: "Por jogador. Vale o valor do host");
            VidaAoReviver = c.CreateEntry("VidaAoReviver", 0.6f, description: "0.1 a 1.0. Vale o valor do host");
            TiroNaCabecaMata = c.CreateEntry("TiroNaCabecaMata", true, description: "Tiro fatal na cabeca nao pode ser revivido. Vale o valor do host");
            TeclaInterface = c.CreateEntry("TeclaInterface", "Home", description: "Esconder / mostrar toda a interface do mod");
            EsconderInterface = c.CreateEntry("EsconderInterface", false);
            var rev = c.CreateEntry("Revisao", 0, description: "Uso interno");
            if (rev.Value < 1)
            {
                if (Mathf.Abs(Rigidez.Value - 0.5f) < 0.01f) Rigidez.Value = 0.12f;     // padrao antigo, duro demais
                rev.Value = 1;
            }
            if (rev.Value < 2) { TiroNaCabecaMata.Value = true; rev.Value = 2; }        // novo padrao
            MelonPreferences.Save();
        }

        internal static float R(MelonPreferences_Entry<float> e, float lo, float hi)
        { return float.IsNaN(e.Value) ? lo : Mathf.Clamp(e.Value, lo, hi); }

        internal static KeyCode Key(MelonPreferences_Entry<string> e, KeyCode fallback)
        { KeyCode k; return Enum.TryParse(e.Value, true, out k) ? k : fallback; }
    }

    internal static class Keys
    {
        internal static bool Held(KeyCode k)
        { try { return Il2Cpp.InputLayer.GetPhysicalHeld(k); } catch { return Input.GetKey(k); } }

        internal static bool Pressed(KeyCode k)
        { try { return Il2Cpp.InputLayer.GetPhysicalPressed(k); } catch { return Input.GetKeyDown(k); } }

        internal static bool Typing()
        { try { return Il2Cpp.InputLayer.TypingText(); } catch { return false; } }
    }

    internal static class U
    {
        internal static float Now { get { return Time.realtimeSinceStartup; } }
        internal static int Int(string s) { int v; return int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out v) ? v : 0; }
        internal static ulong Id(string s) { ulong v; return ulong.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out v) ? v : 0UL; }
    }
}
