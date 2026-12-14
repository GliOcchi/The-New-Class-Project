using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game;
using Game.UI;
using GripDigital.Poe2;
using GripDigital.Poe2.UI;
using TMPro;
using UnityEngine;

namespace TNCP
{
    public sealed class OptionsMenu : MonoBehaviour
    {
        private const string Hint = "Hover over a setting for details. Restart Deadfire after changing progression.";
        private static OptionsMenu current;
        private GameObject native, page;
        private UIMultiSpriteImageButton source, entry, defaults, back, apply;
        private Transform textSource;
        private TextMeshPro help, status;
        private readonly UIMultiSpriteImageButton[] toggles = new UIMultiSpriteImageButton[Settings.Titles.Length];
        private bool[] pending;
        private bool busy, confirming, ready;
        private Transform docs;
        private Vector3 docsPosition, refreshPosition, docsScale, refreshScale;
        private UIGrid buttonGrid;
        private float nativeSpacing;
        private readonly List<GameObject> hidden = new List<GameObject>();

        internal static void Attach(UIOptionsManager __instance)
        {
            try
            {
                var host = __instance.NormalSubWindow.transform;
                var panel = host.Find("UnlitContent/ModManager");
                if (!panel || panel.GetComponent<OptionsMenu>()) return;
                var text = host.Find("UnlitContent/Game/GridLayoutCheckboxes/00_QuestUpdates/Label");
                var original = panel.Find("UnlitContent");
                var docs = panel.Find("UnlitContent/GlobalButtons/BUT_ViewDocs");
                var refresh = __instance.RefreshModButton;
                if (!docs || !refresh || !ButtonLabel(refresh) || !text || !text.GetComponent<TextMeshPro>())
                    throw new InvalidOperationException("Expected the Deadfire 5.1 options layout.");
                var menu = panel.gameObject.AddComponent<OptionsMenu>();
                current = menu;
                menu.native = original.gameObject;
                menu.docs = docs;
                menu.source = refresh;
                menu.textSource = text;
                menu.docsPosition = docs.localPosition;
                menu.refreshPosition = refresh.transform.localPosition;
                menu.docsScale = docs.localScale;
                menu.refreshScale = refresh.transform.localScale;
                menu.buttonGrid = refresh.transform.parent.GetComponent<UIGrid>();
                if (menu.buttonGrid) menu.nativeSpacing = menu.buttonGrid.cellWidth;
                menu.Build();
                menu.ready = true;
                if (menu.isActiveAndEnabled) menu.ShowEntry();
                Settings.Log.LogInfo("TNCP Settings attached to the native Mod Manager.");
            }
            catch (Exception error)
            {
                if (current && !current.ready)
                {
                    if (current.page) Destroy(current.page);
                    if (current.entry) Destroy(current.entry.gameObject);
                }
                Settings.Log.LogError("Leaving the native Mod Manager intact. " + error);
            }
        }

        // The Mod Manager can still be inactive when Options starts. In this
        // case the native button has not cached its TextMeshPro component yet.
        private static TextMeshPro ButtonLabel(UIMultiSpriteImageButton button)
        {
            return button.TextLabel ? button.TextLabel : button.GetComponentInChildren<TextMeshPro>(true);
        }

        // Clone the native parchment button and its hit target. The original
        // OptionsManager has already registered its own controls at this point.
        private UIMultiSpriteImageButton Button(Transform parent, string name, float x, float y,
                                                float width, Action click)
        {
            var button = Instantiate(source, parent, false);
            button.gameObject.name = "TNCP " + name;
            button.transform.localPosition = new Vector3(x, y, -2);
            button.transform.localScale = new Vector3(width / 350f, 1, 1);
            button.onClick = default;
            button.IsToggle = false;
            button.onClick += new Action<GameObject>(go => click());
            var text = ButtonLabel(button);
            var stretch = text.GetComponent<UIStretch>();
            if (stretch) stretch.enabled = false;
            SetText(text, name, 22f);
            text.transform.localScale = new Vector3(350f / width, 1, 1);
            text.rectTransform.sizeDelta = new Vector2(width - 34, 36);
            text.alignment = TextAlignmentOptions.Center;
            button.gameObject.SetActive(true);
            return button;
        }

        private static void SetText(TextMeshPro text, string value, float size)
        {
            var database = text.GetComponent<DatabaseStringLabel>();
            if (database) database.enabled = false;
            var dynamicSize = text.GetComponent<UIDynamicFontSize>();
            if (dynamicSize) dynamicSize.enabled = false;
            text.enableAutoSizing = true;
            text.fontSizeMin = 16;
            text.fontSizeMax = size;
            text.fontSize = size;
            text.text = value;
        }

        private TextMeshPro Label(string name, string value, float x, float y, float w, float h, float size)
        {
            var item = Instantiate(textSource, page.transform, false);
            item.name = name;
            var label = item.GetComponent<TextMeshPro>();
            SetText(label, value, size);
            var rect = label.rectTransform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(w,h);
            rect.localPosition = new Vector3(x,y,-3);
            rect.localScale = Vector3.one;
            label.alignment = TextAlignmentOptions.MidlineLeft;
            label.enableWordWrapping = true;
            item.gameObject.SetActive(true);
            return label;
        }

        private void Build()
        {
            // The stock group is centered at x=-37 and has 970 units available.
            // Keep both original links and fit the third button between them.
            entry = Button(source.transform.parent, "TNCP Settings", 0, 0, 286, Open);
            entry.gameObject.SetActive(false);
            entry.transform.SetSiblingIndex(source.transform.GetSiblingIndex());
            page = new GameObject("The New Class Project Settings");
            page.SetActive(false);
            page.layer = native.layer;
            // Keep the native UIPanel and its render queue. Only the list, links,
            // scrollbar and other stock content are hidden while settings are open.
            page.transform.SetParent(native.transform, false);
            Label("Heading", "The New Class Project", -37, 250, 890, 54, 35).alignment = TextAlignmentOptions.Center;
            for (int i = 0; i < toggles.Length; i++)
            {
                int index = i;
                float y = 181 - 55 * i;
                var label = Label("Option " + i, Settings.Titles[i], -159, y, 644, 42, 23);
                var toggle = Button(page.transform, "On", 303, y, 200, () => Toggle(index));
                toggle.name = "TNCP " + Settings.Titles[i];
                toggle.OnHoverAlways.Subscribe((go, over) => { if (over) Explain(index); });
                var hit = label.gameObject.AddComponent<BoxCollider>();
                hit.size = new Vector3(644,46,1);
                var listener = UIEventListener.Get(label.gameObject);
                listener.onHover += new Action<GameObject,bool>((go,over) => { if (over) Explain(index); });
                listener.onClick += new Action<GameObject>(go => Toggle(index));
                toggles[i] = toggle;
            }
            help = Label("Tooltip", Hint, -37, -178, 890, 86, 21);
            status = Label("Status", "", -37, -263, 890, 66, 20);
            status.alignment = TextAlignmentOptions.Center;
            back = Button(page.transform, "Back", -352, -342, 292, Close);
            defaults = Button(page.transform, "Restore Defaults", -37, -342, 310, Defaults);
            apply = Button(page.transform, "Apply", 278, -342, 292, Apply);
        }

        private void OnEnable()
        {
            if (ready) ShowEntry();
        }

        private void ShowEntry()
        {
            bool show = !GameState.IsInGameSession && ModManager.GetAllModData().Any(mod =>
                mod.Exists && mod.Enabled && mod.Manifest?.Title != null &&
                mod.Manifest.Title.TryGetValue("en", out var title) && title == "The New Class Project" &&
                mod.Manifest.ModVersion?.StartsWith("2.",StringComparison.Ordinal) == true);
            docs.localPosition = show ? new Vector3(-311,0,0) : docsPosition;
            source.transform.localPosition = show ? new Vector3(311,0,0) : refreshPosition;
            docs.localScale = show ? new Vector3(.9f,1,1) : docsScale;
            source.transform.localScale = show ? new Vector3(.9f,1,1) : refreshScale;
            entry.gameObject.SetActive(show);
            if (buttonGrid)
            {
                buttonGrid.cellWidth = show ? 311f : nativeSpacing;
                buttonGrid.Reposition();
            }
            if (show) LinkEntry();
        }

        // The game rewrites these links when the mod list is rebuilt.
        internal static void NavigationReady()
        {
            if (current && current.ready && current.entry.gameObject.activeInHierarchy) current.LinkEntry();
        }

        private void LinkEntry()
        {
            var left = NavigationFactory.Get<MultiSpriteButtonNavigation>(docs);
            var right = NavigationFactory.Get<MultiSpriteButtonNavigation>(source);
            var center = NavigationFactory.Get<MultiSpriteButtonNavigation>(entry);
            left.NavRight = right.NavLeft = center;
            center.NavLeft = left;
            center.NavRight = right;
            center.NavUp = left.NavUp;
            center.NavDown = right.NavDown;
        }

        private void OnDisable()
        {
            if (!ready) return;
            StopAllCoroutines();
            busy = confirming = false;
            RestoreNative();
        }

        private void RestoreNative()
        {
            if (page) page.SetActive(false);
            foreach (var item in hidden)
                if (item) item.SetActive(true);
            hidden.Clear();
        }

        private void OnDestroy()
        {
            if (current == this) current = null;
        }

        private void Open()
        {
            if (GameState.IsInGameSession || page.activeSelf) return;
            pending = Settings.Read();
            foreach (Transform node in native.transform)
                if (node.gameObject != page && node.gameObject.activeSelf) hidden.Add(node.gameObject);
            foreach (var item in hidden) item.SetActive(false);
            page.SetActive(true);
            help.text = Hint;
            Refresh();
            var first = NavigationFactory.Get<MultiSpriteButtonNavigation>(toggles[0]);
            var last = first;
            for (int i = 1; i < toggles.Length; i++)
            {
                var next = NavigationFactory.Get<MultiSpriteButtonNavigation>(toggles[i]);
                last.NavDown = next;
                next.NavUp = last;
                last = next;
            }
            var cancel = NavigationFactory.Get<MultiSpriteButtonNavigation>(back);
            var restore = NavigationFactory.Get<MultiSpriteButtonNavigation>(defaults);
            var save = NavigationFactory.Get<MultiSpriteButtonNavigation>(apply);
            last.NavDown = save;
            cancel.NavUp = restore.NavUp = save.NavUp = last;
            cancel.NavRight = restore;
            restore.NavLeft = cancel;
            restore.NavRight = save;
            save.NavLeft = restore;
            if (GameInput.UsingGamepad) GamepadInputController.CurrentSelected = first;
        }

        private void Close()
        {
            StopAllCoroutines();
            busy = confirming = false;
            RestoreNative();
            ShowEntry();
            if (GameInput.UsingGamepad && entry.gameObject.activeInHierarchy)
                GamepadInputController.CurrentSelected = NavigationFactory.Get<MultiSpriteButtonNavigation>(entry);
        }

        private void Explain(int i)
        {
            help.text = i == Settings.Cap && Settings.CapMod == null
                ? "Install The New Class Project - Level Cap 33 to enable this option." : Settings.Help[i];
        }

        private void Toggle(int i)
        {
            if (busy) return;
            Explain(i);
            if (i == Settings.Cap && Settings.CapMod == null) return;
            pending[i] = !pending[i];
            Refresh();
        }

        private void Defaults()
        {
            if (busy) return;
            for (int i = 0; i < pending.Length; i++)
                pending[i] = i != Settings.Cap || Settings.CapMod != null;
            Refresh();
        }

        private void Refresh()
        {
            confirming = false;
            ButtonLabel(apply).text = "Apply";
            for (int i = 0; i < pending.Length; i++)
                ButtonLabel(toggles[i]).text = (i == Settings.Cap && Settings.CapMod == null)
                    ? "Not installed" : (pending[i] ? "On" : "Off");
            status.text = pending.SequenceEqual(Settings.Read()) ? "Settings apply to all campaigns." : "Unsaved changes";
        }

        private void Apply()
        {
            if (busy || GameState.IsInGameSession) return;
            if (!pending[Settings.Cap] && Settings.CapMod?.Enabled == true && !confirming)
            {
                StartCoroutine(CheckSaves());
                return;
            }
            try
            {
                bool progression = !Settings.Read().Take(Settings.Scale).SequenceEqual(pending.Take(Settings.Scale));
                Settings.Apply(pending);
                Refresh();
                status.text = progression ? "Saved. Restart Deadfire before loading or starting a campaign." : "Settings saved.";
            }
            catch (Exception ex)
            {
                status.text = "Settings could not be saved. See the BepInEx log.";
                Settings.Log.LogError(ex);
            }
        }

        private IEnumerator CheckSaves()
        {
            busy = true;
            status.text = "Checking local saves before lowering the level cap...";
            yield return null;
            string[] files = null;
            try { files = Directory.GetFiles(SaveLoadUtils.SaveGamePath, "*.savegame"); }
            catch (Exception ex) { Settings.Log.LogWarning(ex.Message); }
            bool unknown = files == null;
            foreach (var path in files ?? Array.Empty<string>())
            {
                int level = -1;
                try { level = SaveLevels.Read(path); }
                catch (Exception ex) { Settings.Log.LogWarning("Cannot verify save level: " + ex.Message); }
                if (level > 20)
                {
                    busy = false;
                    status.text = "Level Cap 33 is still on. A local party above level 20 was found. No changes were saved.";
                    yield break;
                }
                if (level < 0) unknown = true;
                yield return null;
            }
            busy = false;
            confirming = true;
            status.text = (unknown ? "Some saves could not be checked. " : "") +
                          "Never load a party above level 20 with this off. Confirm to lower the cap.";
            ButtonLabel(apply).text = "Confirm";
        }
    }
}
