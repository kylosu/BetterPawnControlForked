using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using Verse;

namespace BetterPawnControlForked
{
    /// <summary>
    /// BPC's controls (the preset row, the Manage Policies window and the Rename window), drawn in the game's own look or,
    /// when the add-on in v1.7/Mods/UIRethemedCore is loaded (LoadFolders.xml loads it only with
    /// [LFS] UI Rethemed - Core), in that theme's look. The add-on is built against Core on .NET for 1.7
    /// and this assembly against the 1.6 references, so neither can reference the other at compile time:
    /// this class finds the add-on by name and binds its static methods as delegates. Each themed method
    /// returns -1 when it drew nothing (Core turned it off after a failure), and the game's own control is
    /// drawn instead.
    /// </summary>
    internal static class PresetLook
    {
        private const string AddonType = "BetterPawnControlForked.UIRethemed.CoreLook";

        internal const string SettingsIcon = "settings";
        internal const string CopyIcon = "copy";
        internal const string PasteIcon = "paste";
        internal const string DeleteIcon = "delete";
        internal const string CloseIcon = "close";

        private static Func<Rect, string, int> caption;
        private static Func<Rect, string, string, int> button;
        private static Func<Rect, string, string, int> iconButton;
        private static Func<Rect, int> strip;
        private static Func<Rect, int> panel;
        private static Func<Rect, int> windowBackground;
        private static Func<Rect, string, string[], bool[], Action[], Texture2D[], int> menu;
        private static Func<Rect, string, int, int> label;
        private static Func<Rect, string, Texture2D, string, int> heading;
        private static Func<Rect, string, float, Action, int> titleBar;
        private static Func<Rect, string, string, int, string> textBox;

        /// <summary>The height of the themed title bar, as CoreLook draws it.</summary>
        internal const float TitleHeight = 40f;

        /// <summary>How a label looks; the add-on maps each to the theme's font and colour.</summary>
        internal enum LabelStyle
        {
            Title = 0,
            Centered = 1,
            Name = 2,
            Caption = 3,
            Note = 4,
        }

        // The screen rect of the button that is opening a menu; Core opens its menu against it.
        private static Rect menuAnchor;

        internal static bool Themed => button != null;

        internal static void Bind()
        {
            var type = AccessTools.TypeByName(AddonType);
            if (type == null)
            {
                return;
            }

            try
            {
                caption = Make<Func<Rect, string, int>>(type, "Caption");
                button = Make<Func<Rect, string, string, int>>(type, "Button");
                iconButton = Make<Func<Rect, string, string, int>>(type, "IconButton");
                strip = Make<Func<Rect, int>>(type, "Strip");
                panel = Make<Func<Rect, int>>(type, "Panel");
                windowBackground = Make<Func<Rect, int>>(type, "WindowBackground");
                menu = Make<Func<Rect, string, string[], bool[], Action[], Texture2D[], int>>(type, "Menu");
                label = Make<Func<Rect, string, int, int>>(type, "Label");
                heading = Make<Func<Rect, string, Texture2D, string, int>>(type, "Heading");
                titleBar = Make<Func<Rect, string, float, Action, int>>(type, "TitleBar");
                textBox = Make<Func<Rect, string, string, int, string>>(type, "TextBox");
            }
            catch (Exception e)
            {
                label = null;
                heading = null;
                titleBar = null;
                textBox = null;
                caption = null;
                button = null;
                iconButton = null;
                strip = null;
                panel = null;
                windowBackground = null;
                menu = null;
                Log.Warning("[BPC] The UI Rethemed look couldn't be loaded, so BPC keeps the game's look: " + e.Message);
            }
        }

        private static T Make<T>(Type type, string name) where T : Delegate
        {
            MethodInfo method = AccessTools.Method(type, name) ?? throw new MissingMethodException(type.FullName, name);
            return (T)Delegate.CreateDelegate(typeof(T), method);
        }

        internal static void Caption(Rect rect, string text)
        {
            if (caption != null && caption(rect, text) >= 0)
            {
                return;
            }

            Text.Font = GameFont.Tiny;
            Text.Anchor = TextAnchor.LowerCenter;
            Widgets.Label(rect, text);
            Text.Font = GameFont.Small;
            Text.Anchor = TextAnchor.UpperLeft;
        }

        /// <summary>A text button: the themed one, or the game's with the current font.</summary>
        internal static bool TextButton(Rect rect, string label)
        {
            int themed = button?.Invoke(rect, label, null) ?? -1;
            return themed >= 0 ? themed > 0 : Widgets.ButtonText(rect, label, true, false, true);
        }

        /// <summary>A square icon button: the themed one for this icon key, or the game's with this texture.</summary>
        internal static bool IconButton(Rect rect, string icon, Texture2D fallback, string tip)
        {
            int themed = iconButton?.Invoke(rect, icon, tip) ?? -1;
            if (themed >= 0)
            {
                return themed > 0;
            }

            if (tip != null)
            {
                TooltipHandler.TipRegion(rect, tip);
            }
            return Widgets.ButtonImage(rect, fallback);
        }

        internal static void Strip(Rect rect)
        {
            if (strip == null || strip(rect) < 0)
            {
                Widgets.DrawWindowBackground(rect);
            }
        }

        /// <summary>Fills a panel in the theme's look; false when the caller should draw its own.</summary>
        internal static bool Panel(Rect rect) => panel != null && panel(rect) >= 0;

        /// <summary>Fills a window in the theme's look; false when the caller should draw its own.</summary>
        internal static bool WindowBackground(Rect rect) => windowBackground != null && windowBackground(rect) >= 0;

        /// <summary>A one-line label in the theme's font and colour for this style, or the game's.</summary>
        internal static void Label(Rect rect, string text, LabelStyle style)
        {
            if (label != null && label(rect, text, (int)style) >= 0)
            {
                return;
            }

            switch (style)
            {
                case LabelStyle.Title:
                    Text.Font = GameFont.Medium;
                    Text.Anchor = TextAnchor.MiddleCenter;
                    break;
                case LabelStyle.Name:
                    Text.Anchor = TextAnchor.MiddleLeft;
                    break;
                case LabelStyle.Caption:
                    GUI.color = Color.gray;
                    Text.Font = GameFont.Tiny;
                    Text.Anchor = TextAnchor.MiddleCenter;
                    break;
                case LabelStyle.Note:
                    Text.Font = GameFont.Tiny;
                    Text.Anchor = TextAnchor.MiddleCenter;
                    break;
                default:
                    Text.Anchor = TextAnchor.MiddleCenter;
                    break;
            }

            Widgets.Label(rect, text);
            GUI.color = Color.white;
            Text.Font = GameFont.Small;
            Text.Anchor = TextAnchor.UpperLeft;
        }

        /// <summary>
        /// A section heading across the rect, with an optional icon and tip after the text. False when the
        /// caller should draw the game's own.
        /// </summary>
        internal static bool Heading(Rect rect, string text, Texture2D icon, string tip) =>
            heading != null && heading(rect, text, icon, tip) >= 0;

        /// <summary>
        /// A themed window's frame: its background and a title bar with a close button that calls close. The
        /// body starts below TitleHeight. Without the theme it draws the game's background, the title and a close X.
        /// </summary>
        internal static void WindowFrame(Rect inRect, string title, float age, Action close)
        {
            if (!WindowBackground(inRect))
            {
                Widgets.DrawWindowBackground(inRect);
            }

            if (titleBar != null && titleBar(inRect, title, age, close) >= 0)
            {
                return;
            }

            Text.Font = GameFont.Medium;
            Text.Anchor = TextAnchor.MiddleLeft;
            Widgets.Label(new Rect(18f, 0f, inRect.width - 60f, TitleHeight), title);
            Text.Font = GameFont.Small;
            Text.Anchor = TextAnchor.UpperLeft;
            if (Widgets.ButtonImage(new Rect(inRect.xMax - 18f - 22f, 9f, 22f, 22f), TexButton.CloseXSmall))
            {
                close();
            }
        }

        /// <summary>A one-line text box named controlName; returns the text as typed, cut to maxLength.</summary>
        internal static string TextBox(Rect rect, string text, string controlName, int maxLength)
        {
            string typed = textBox?.Invoke(rect, text, controlName, maxLength);
            if (typed != null)
            {
                return typed;
            }

            GUI.SetNextControlName(controlName);
            typed = Widgets.TextField(rect, text);
            return typed.Length > maxLength ? typed.Substring(0, maxLength) : typed;
        }

        /// <summary>Records the button about to open a menu, given in the current GUI group's coordinates.</summary>
        internal static void AnchorNextMenu(Rect guiRect) => menuAnchor = UI.GUIToScreenRect(guiRect);

        /// <summary>Opens a pick-one menu; the lit entry is the one in use. Icons are optional, per entry.</summary>
        internal static void Menu(string title, List<string> labels, List<bool> lit, List<Action> picks, List<Texture2D> icons = null)
        {
            Rect anchor = menuAnchor;
            menuAnchor = default;
            if (menu != null && menu(anchor, title, labels.ToArray(), lit.ToArray(), picks.ToArray(), icons?.ToArray()) >= 0)
            {
                return;
            }

            var options = new List<FloatMenuOption>();
            for (int i = 0; i < labels.Count; i++)
            {
                Texture2D icon = icons?[i];
                options.Add(icon == null
                    ? new FloatMenuOption(labels[i], picks[i])
                    : new FloatMenuOption(labels[i], picks[i], MenuOptionPriority.Default,
                        extraPartWidth: 30,
                        extraPartOnGUI: rect =>
                        {
                            Rect iconRect = new Rect(0f, 0f, 24f, 24f).CenteredOnXIn(rect).CenteredOnYIn(rect);
                            GUI.DrawTexture(iconRect, icon);
                            return false;
                        }));
            }

            Find.WindowStack.Add(new FloatMenu(options));
        }
    }

    [StaticConstructorOnStartup]
    internal static class PresetLookStartup
    {
        static PresetLookStartup() => PresetLook.Bind();
    }
}
