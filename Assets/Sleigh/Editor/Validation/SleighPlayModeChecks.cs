#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Sleigh.Editor
{
    [InitializeOnLoad]
    public static class SleighPlayModeChecks
    {
        const string Active = "Sleigh.Smoke.Active", Step = "Sleigh.Smoke.Step", Stamp = "Sleigh.Smoke.Stamp";
        const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        static bool finishing;
        static SleighPlayModeChecks()
        { if (SessionState.GetBool(Active, false)) Register(); }
        static void Register()
        {
            EditorApplication.update -= Tick; EditorApplication.update += Tick;
            Application.logMessageReceived -= Log; Application.logMessageReceived += Log;
            EditorApplication.playModeStateChanged -= Mode; EditorApplication.playModeStateChanged += Mode;
        }
        public static void StartBatch()
        {
            if (!Application.isBatchMode || !Application.dataPath.Contains("ProjectOrganizationAudit/UnityValidation"))
                throw new InvalidOperationException("Play smoke tests run only in the isolated validation project.");
            PlayerSettings.companyName = "CodexValidation"; PlayerSettings.productName = "SlayTheNianPlaySmoke";
            AssetDatabase.SaveAssets();
            PlayerPrefs.SetInt("Sleigh.ReduceMotion", 0);
            EditorSceneManager.OpenScene(SleighProjectSetup.ScenePath);
            SessionState.SetBool(Active, true); SessionState.SetBool("Sleigh.Smoke.Reloaded", false); SessionState.SetInt(Step, 0);
            SessionState.SetFloat(Stamp, (float)EditorApplication.timeSinceStartup);
            SessionState.SetInt("Sleigh.Smoke.HandStep", 0);
            SessionState.SetInt("Sleigh.Smoke.Roster", 0);
            SessionState.SetInt("Sleigh.Smoke.EffectCard", 0); SessionState.SetBool("Sleigh.Smoke.SawBattleEffect", false);
            SessionState.SetBool("Sleigh.Smoke.SawCardDissolve", false);
            SessionState.SetInt("Sleigh.Smoke.IrisOpenSamples", 0);
            SessionState.SetFloat("Sleigh.Smoke.IrisLastReveal", 0);
            SessionState.SetBool("Sleigh.Smoke.IrisOpenedFromCentre", false);
            Register(); EditorApplication.EnterPlaymode();
        }
        static void Log(string message, string stack, LogType type)
        { if (!finishing && (type == LogType.Exception || type == LogType.Error || type == LogType.Assert)) Finish(false, message + "\n" + stack); }
        static void Mode(PlayModeStateChange mode)
        {
            if (mode == PlayModeStateChange.EnteredEditMode && SessionState.GetBool(Active, false))
            { SessionState.SetBool(Active, false); EditorApplication.delayCall += () => EditorApplication.Exit(SessionState.GetBool("Sleigh.Smoke.Passed", false) ? 0 : 1); }
        }
        static void Advance()
        {
            SessionState.SetInt(Step, SessionState.GetInt(Step, 0) + 1);
            SessionState.SetFloat(Stamp, (float)EditorApplication.timeSinceStartup);
        }
        static void Call(GameRoot root, string name, params object[] args)
        { root.GetType().GetMethod(name, Private).Invoke(root, args); }
        static Hotspot Button(GameRoot root, string caption)
        {
            var label = root.Stage.canvas.GetComponentsInChildren<PixelLabel>().FirstOrDefault(l => l.text == Chinese.Text(caption));
            if (!label) throw new Exception("Missing active button: " + caption);
            var button = label.transform.parent.GetComponentInChildren<Hotspot>();
            if (!button || button.click == null || !button.enabledAction) throw new Exception("Unbound button: " + caption);
            return button;
        }
        static void Click(Hotspot button)
        {
            Canvas.ForceUpdateCanvases();
            if (!EventSystem.current) throw new Exception("No active EventSystem");
            var rect = (RectTransform)button.transform;
            var point = RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(rect.rect.center));
            var data = new PointerEventData(EventSystem.current) { position = point, button = PointerEventData.InputButton.Left };
            var hits = new System.Collections.Generic.List<RaycastResult>(); EventSystem.current.RaycastAll(data, hits);
            if (hits.Count == 0 || hits[0].gameObject.GetComponent<Hotspot>() != button)
                throw new Exception("Button blocked by " + (hits.Count == 0 ? "empty raycast" : hits[0].gameObject.name));
            button.OnPointerClick(data);
        }
        // Compare visible text to the model only after the cue queue has settled.
        // Pool reuse must not carry text or health geometry across HUD bindings.
        static void VerifyBattleCounters(GameRoot root)
        {
            var b = root.battle;
            void Check(PixelLabel label, string expected, string name)
            {
                if (!label || !label.isActiveAndEnabled || label.text != Chinese.Text(expected))
                    throw new Exception("Stale battle counter " + name + " expected " + expected);
            }
            void Counter(string name, string expected) =>
                Check((PixelLabel)typeof(GameRoot).GetField(name, Private).GetValue(root), expected, name);
            Counter("orbNumber", b.Energy + "/" + b.MaxEnergy);
            Counter("drawNumber", b.DrawPile.Count.ToString());
            Counter("discardNumber", b.Discard.Count.ToString());
            Counter("consumedNumber", b.Consumed.Count.ToString());
            Counter("hudHp", b.Player.Hp + "/" + b.Player.MaxHp);
            Counter("hudCookies", root.run.cookies.ToString());
            var actors = (System.Collections.IDictionary)typeof(GameRoot).GetField("actors", Private).GetValue(root);
            foreach (var unit in b.Foes().Concat(new[] { b.Player }))
            {
                var actor = actors[unit];
                var type = actor.GetType();
                Check((PixelLabel)type.GetField("hpLabel").GetValue(actor), unit.Hp + "/" + unit.MaxHp, unit.Id);
                var bar = (Image)type.GetField("healthFill").GetValue(actor);
                if (!bar || !bar.isActiveAndEnabled || bar.rectTransform.sizeDelta.x != 56 * unit.Hp / unit.MaxHp)
                    throw new Exception("Stale health bar for " + unit.Id);
            }
        }

        // Exercise real hand raycasts at maximum density. Use only the isolated
        // smoke run, and leave two slots for the existing effect fixtures.
        static bool VerifyCardSequence(GameRoot root)
        {
            const string key = "Sleigh.Smoke.HandStep";
            var battle = root.battle;
            VerifyBattleCounters(root);
            int phase = SessionState.GetInt(key, 0);
            if (phase == 0)
            {
                SleighPolishChecks.VerifyCombatInput(root);
                foreach (var foe in battle.Foes()) foe.Hp = foe.MaxHp = 400;
                while (battle.Hand.Count < 9) battle.AddToHand("mitten", true);
                battle.AddToHand("sock", true);
                Call(root, "PlayBattleCues");
                SessionState.SetInt(key, 1);
                return false;
            }
            if (phase == 1 || phase == 10)
            {
                var hand = (RectTransform)typeof(GameRoot).GetField("handRoot", Private).GetValue(root);
                var buttons = hand.GetComponentsInChildren<Hotspot>();
                if (buttons.Length != 10) throw new Exception("Ten-card hand expected");
                var guard = buttons.Single(h => h.transform.parent.name.StartsWith("Gift " + battle.Hand[8].Uid + ":"));
                var attack = buttons.Single(h => h.transform.parent.name.StartsWith("Gift " + battle.Hand[9].Uid + ":"));
                if (phase == 1)
                {
                    Call(root, "TickHand", 1f);
                    foreach (var button in buttons)
                    {
                        button.enter(); Call(root, "TickHand", 1f); Canvas.ForceUpdateCanvases();
                        var point = RectTransformUtility.WorldToScreenPoint(null, button.transform.position);
                        var data = new PointerEventData(EventSystem.current) { position = point };
                        var hits = new System.Collections.Generic.List<RaycastResult>();
                        EventSystem.current.RaycastAll(data, hits);
                        if (hits.Count == 0 || hits[0].gameObject != button.gameObject)
                            throw new Exception("Hover blocked a slot in the ten-card hand");
                        button.exit();
                    }
                    // The nested hand canvas has its own raycaster. A deck dialog must
                    // still cover every slot, including at the start of its fade-in.
                    Call(root, "OpenBag", root.run.bag, "YOUR SACK");
                    if (hand.GetComponent<GraphicRaycaster>().isActiveAndEnabled)
                        throw new Exception("Hand is clickable while the dialog fades in");
                    SessionState.SetInt(key, 10);
                    return false;
                }
                var modal = (RectTransform)typeof(GameRoot).GetField("modal", Private).GetValue(root);
                if (modal.GetComponent<CanvasGroup>().alpha < 1) return false;
                Canvas.ForceUpdateCanvases();
                foreach (var button in buttons)
                {
                    var data = new PointerEventData(EventSystem.current)
                        { position = RectTransformUtility.WorldToScreenPoint(null, button.transform.position) };
                    var hits = new System.Collections.Generic.List<RaycastResult>();
                    EventSystem.current.RaycastAll(data, hits);
                    if (hits.Count == 0 || !hits[0].gameObject.transform.IsChildOf(modal))
                        throw new Exception("Deck coverage failure at " + data.position + " hit " + (hits.Count == 0 ? "none" : hits[0].gameObject.name));
                }
                Click(Button(root, "BACK"));
                if (!hand.GetComponent<GraphicRaycaster>().isActiveAndEnabled)
                    throw new Exception("Hand raycasting did not resume after the dialog closed");
                var pending = typeof(GameRoot).GetField("queuedGift", Private);
                var next = battle.Hand[9];
                Click(guard);
                Call(root, "TickHand", 1f);
                Click(attack); Call(root, "ClickUnit", battle.Foes().First());
                if (pending.GetValue(root) != next || !battle.Hand.Contains(next))
                    throw new Exception("Second command was lost or executed early");
                Call(root, "CancelAim");
                if (pending.GetValue(root) != null) throw new Exception("Queue failed to cancel");
                Click(attack); Call(root, "ClickUnit", battle.Foes().First());
                SessionState.SetInt(key, 2);
                return false;
            }
            if (battle.Hand.Count != 8 || battle.Played != 2 || battle.Hand.Any(g => g.Id == "sock" && g.FreeThisTurn))
                throw new Exception("Buffered cards failed to resolve once, in order");
            Debug.Log("CARD_SEQUENCE_PASS: ten-card fan, modal occlusion, RaycastAll, cancellable buffered play and HUD refresh.");
            return true;
        }
        static void VerifyFestivalBackground(GameRoot root, string asset)
        {
            var background = root.Stage.views.Single(v => v.name == root.ScreenName).background;
            var expected = Resources.Load<Sprite>("Sleigh/Art/Backgrounds/" + asset);
            var images = background.GetComponentsInChildren<Image>().Where(i => i.isActiveAndEnabled && i.sprite).ToArray();
            if (!expected || images.Length != 1 || images[0].sprite != expected)
                throw new Exception(root.ScreenName + " must display the imported " + asset + " background at runtime.");
            if (background.GetComponentsInChildren<SpringFestivalBackdrop>().Any(b => b.isActiveAndEnabled))
                throw new Exception(root.ScreenName + " still has the old procedural village active.");
        }
        static void Tick()
        {
            if (finishing || !SessionState.GetBool(Active, false) || !EditorApplication.isPlaying) return;
            try
            {
                double elapsed = EditorApplication.timeSinceStartup - SessionState.GetFloat(Stamp, 0);
                int step = SessionState.GetInt(Step, 0); var root = GameRoot.Instance;
                if (root && root.ScreenName == "CharacterSelect" && root.Stage.IsTransitioning && root.Stage.irisTransition)
                {
                    float reveal = root.Stage.irisTransition.Reveal;
                    if (reveal > SessionState.GetFloat("Sleigh.Smoke.IrisLastReveal", 0) && reveal < 1)
                    {
                        SessionState.SetFloat("Sleigh.Smoke.IrisLastReveal", reveal);
                        SessionState.SetInt("Sleigh.Smoke.IrisOpenSamples", SessionState.GetInt("Sleigh.Smoke.IrisOpenSamples", 0) + 1);
                        if (reveal < .2f) SessionState.SetBool("Sleigh.Smoke.IrisOpenedFromCentre", true);
                    }
                }
                if (root && root.Stage.battleEffects && root.Stage.battleEffects.ActiveCount > 0)
                    SessionState.SetBool("Sleigh.Smoke.SawBattleEffect", true);
                if (root && !SessionState.GetBool("Sleigh.Smoke.SawCardDissolve", false))
                {
                    var dissolving = root.Stage.canvas.GetComponentsInChildren<CardSurfaceEffects>()
                        .FirstOrDefault(c => c.Dissolve > .25f && c.Dissolve < .75f);
                    if (dissolving)
                    {
                        SessionState.SetBool("Sleigh.Smoke.SawCardDissolve", true);
                    }
                }
                if (elapsed > 35) throw new Exception("Timeout step " + step + ", root=" + root + ", screen=" + root?.ScreenName + ", enabled=" + root?.enabled);
                if (elapsed < 1 || !root || root.Stage.IsTransitioning) return;
                switch (step)
                {
                    case 0:
                        if (root.ScreenName != "Title") return;
                        if (!SessionState.GetBool("Sleigh.Smoke.Reloaded", false))
                        {
                            SessionState.SetBool("Sleigh.Smoke.Reloaded", true);
                            SessionState.SetFloat(Stamp, (float)EditorApplication.timeSinceStartup);
                            EditorUtility.RequestScriptReload(); return;
                        }
                        if (Application.companyName != "CodexValidation" || Application.productName != "SlayTheNianPlaySmoke") throw new Exception("Unexpected PlayerPrefs scope");
                        for (int slot = 0; slot < Run.SaveSlotCount; slot++) Run.DeleteSave(slot);
                        var startLabel = root.Stage.canvas.GetComponentsInChildren<PixelLabel>().FirstOrDefault(l => l.text == Chinese.Text("NEW RUN"));
                        var startButton = startLabel ? startLabel.transform.parent.GetComponentInChildren<Hotspot>() : null;
                        // OnEnable recovery finishes on the next player frame after domain reload.
                        if (!startButton || startButton.click == null) return;
                        Click(Button(root, "NEW RUN")); Advance(); break;
                    case 1:
                        if (root.ScreenName != "CharacterSelect") return;
                        if (SessionState.GetInt("Sleigh.Smoke.IrisOpenSamples", 0) < 4 ||
                            !SessionState.GetBool("Sleigh.Smoke.IrisOpenedFromCentre", false))
                            throw new Exception("Iris opening skipped the small central circle or intermediate frames.");
                        int pick = SessionState.GetInt("Sleigh.Smoke.Roster", 0);
                        string[] order = { "tinsel", "rudolph", "mrs" };
                        if (pick < order.Length)
                        {
                            string id = order[pick];
                            var choices = root.Stage.canvas.GetComponentsInChildren<Hotspot>()
                                .Where(h => h.name.StartsWith("Guardian ", StringComparison.Ordinal)).ToArray();
                            if (choices.Length != 3) throw new Exception("Expected three selectable guardians");
                            Click(choices.Single(h => h.name == "Guardian " + id));
                            var names = (string[])typeof(GameRoot).GetField("characters", Private).GetValue(root);
                            int selected = (int)typeof(GameRoot).GetField("characterIndex", Private).GetValue(root);
                            if (names[selected] != id) throw new Exception("Wrong guardian selected for " + id);
                            SessionState.SetInt("Sleigh.Smoke.Roster", pick + 1);
                            SessionState.SetFloat(Stamp, (float)EditorApplication.timeSinceStartup);
                            return;
                        }
                        Debug.Log("GUARDIANS_PASS: three independent character hits and return to the lamp keeper.");
                        Click(Button(root, "BEGIN >")); Advance(); break;
                    case 2:
                        Click(Button(root, "保存并开始")); Advance(); break;
                    case 3:
                        if (root.ScreenName != "Intro") return;
                        var skip = (Action)root.GetType().GetField("skipPoem", Private).GetValue(root);
                        if (skip == null) return; skip(); Advance(); break;
                    case 4:
                        if (root.ScreenName != "Map") return;
                        VerifyFestivalBackground(root, "FestivalMapBackground");
                        Call(root, "EnterNode", "battle"); Advance(); break;
                    case 5:
                        if (root.ScreenName != "Combat" || (bool)root.GetType().GetField("busy", Private).GetValue(root)) return;
                        VerifyFestivalBackground(root, "FestivalBattleBackground");
                        if (!VerifyCardSequence(root)) return;
                        root.battle.Player.Hp = Mathf.Max(1, root.battle.Player.MaxHp - 12);
                        Advance(); break;
                    case 6:
                        if ((bool)root.GetType().GetField("busy", Private).GetValue(root)) return;
                        string[] effectCards = { "sock", "mitten", "icicle", "bellslam", "fireplace", "checktwice", "spiked", "baubles", "sledsweep", "f_gingerling" };
                        int effectIndex = SessionState.GetInt("Sleigh.Smoke.EffectCard", 0);
                        if (effectIndex > 0) VerifyBattleCounters(root);
                        if (effectIndex < effectCards.Length)
                        {
                            var gift = root.battle.AddToHand(effectCards[effectIndex], true);
                            if (!root.battle.Play(gift, root.battle.Foes().First())) throw new Exception("Effect fixture card could not be played: " + gift.Id);
                            Call(root, "PlayBattleCues");
                            SessionState.SetInt("Sleigh.Smoke.EffectCard", effectIndex + 1);
                            SessionState.SetFloat(Stamp, (float)EditorApplication.timeSinceStartup);
                            return;
                        }
                        if (!SessionState.GetBool("Sleigh.Smoke.SawBattleEffect", false)) throw new Exception("Card resolution did not display any festival effect.");
                        if (!SessionState.GetBool("Sleigh.Smoke.SawCardDissolve", false)) throw new Exception("Played cards did not dissolve.");
                        if (!root.Stage.battleEffects || root.Stage.battleEffects.raycastTarget) throw new Exception("Battle effects missing or intercepting input.");
                        Click(Button(root, "END TURN")); Advance(); break;
                    case 7:
                        if (root.battle.Turn < 2 || (bool)root.GetType().GetField("busy", Private).GetValue(root)) return;
                        VerifyBattleCounters(root);
                        Debug.Log("BATTLE_COUNTERS_PASS: hand, energy, piles, HP, health bars and cookies after turn change.");
                        root.StartBattle(new[] { "santa" }, "boss"); Advance(); break;
                    case 8:
                        if (root.ScreenName == "Combat" && root.battle.Kind == "boss")
                        {
                            VerifyFestivalBackground(root, "YearPass");
                            Finish(true, "Title, raycasts, character choice, save panel, intro, map, ordinary battle, turn and boss startup passed.");
                        }
                        break;
                }
            }
            catch (Exception error) { Finish(false, error.ToString()); }
        }
        static void Finish(bool passed, string message)
        {
            if (finishing) return; finishing = true;
            SessionState.SetBool("Sleigh.Smoke.Passed", passed);
            string output = Path.GetFullPath(Path.Combine(Application.dataPath, "../Logs/PlaySmokeResult.txt"));
            Directory.CreateDirectory(Path.GetDirectoryName(output)); File.WriteAllText(output, (passed ? "PASS: " : "FAIL: ") + message);
            Debug.Log((passed ? "PLAY_SMOKE_PASS: " : "PLAY_SMOKE_FAIL: ") + message);
            EditorApplication.ExitPlaymode();
        }
    }
}
#endif
