using System;
using System.Collections.Generic;
using UIRethemed.Core;
using UnityEngine;
using Verse;

namespace BetterPawnControlForked.UIRethemed
{
    /// <summary>
    /// BPC's controls drawn with UI Rethemed - Core. BPC binds these methods by name
    /// (PresetLook in BPC's own assembly), so their names and signatures are that contract.
    /// Each returns -1 once Core has turned BPC's drawing off after a failure, and BPC then draws the
    /// game's own control; otherwise 1 for a click and 0 for none.
    /// </summary>
    public static class CoreLook
    {
        private const string FailsafeName = "Better Pawn Control";

        private static bool off;
        private static Texture2D copyIcon;
        private static Texture2D pasteIcon;
        private static Texture2D deleteIcon;
        private static Texture2D menuIcon;

        // Failsafe.Run's steps, done here so a control's arguments travel in a struct instead of a closure, and
        // drawing allocates nothing each frame. Watch is called from this assembly, so Core credits the right mod.
        private static int Draw<T>(T args, Func<T, bool> draw)
        {
            if (off)
            {
                return -1;
            }

            Failsafe.Watch();
            bool clicked = false;
            try
            {
                clicked = draw(args);
            }
            catch (Exception e)
            {
                Failsafe.Caught(e);
                Theme.Reset();
            }

            if (!Failsafe.Unwatch(FailsafeName))
            {
                off = true;
                return -1;
            }

            return clicked ? 1 : 0;
        }

        public static int Caption(Rect rect, string text) => Draw((rect, text), static a =>
        {
            CoreWidgets.Line(a.rect, a.text, Theme.TextFaint, GameFont.Tiny, TextAnchor.LowerLeft);
            return false;
        });

        public static int Button(Rect rect, string label, string tip) =>
            Draw((rect, label, tip), static a => CoreWidgets.Button(a.rect, a.label, null, Theme.HighlightGreen, tip: a.tip));

        public static int IconButton(Rect rect, string icon, string tip) =>
            Draw((rect, icon, tip), static a => a.icon == "close"
                ? CoreWidgets.IconButton(a.rect, CoreWidgets.CloseTex, a.tip, null, accent: Theme.HighlightRed)
                : CoreWidgets.IconButton(a.rect, IconTex(a.icon), a.tip, null));

        public static int Strip(Rect rect) => WindowBackground(rect);

        public static int WindowBackground(Rect rect) => Draw(rect, static r =>
        {
            Rounded.WindowBackground(r, Corners.All);
            return false;
        });

        public static int Panel(Rect rect) => Draw(rect, static r =>
        {
            Rounded.Fill(r, Theme.BGLight, Corners.All);
            return false;
        });

        // style is PresetLook.LabelStyle: 0 title, 1 centred, 2 name, 3 caption, 4 note.
        public static int Label(Rect rect, string text, int style) => Draw((rect, text, style), static a =>
        {
            switch (a.style)
            {
                case 0:
                    CoreWidgets.Line(a.rect, a.text, Theme.TextBright, GameFont.Medium, TextAnchor.MiddleCenter);
                    break;
                case 1:
                    CoreWidgets.Line(a.rect, a.text, Theme.TextBright, GameFont.Small, TextAnchor.MiddleCenter);
                    break;
                case 2:
                    CoreWidgets.Line(a.rect, a.text, Theme.TextBright, GameFont.Small, TextAnchor.MiddleLeft);
                    break;
                case 3:
                    CoreWidgets.Line(a.rect, a.text, Theme.TextFaint, GameFont.Tiny, TextAnchor.MiddleCenter);
                    break;
                case 4:
                    CoreWidgets.Line(a.rect, a.text, Theme.TextDim, GameFont.Tiny, TextAnchor.MiddleCenter);
                    break;
                default:
                    throw new ArgumentException("Unknown BPC label style: " + a.style);
            }
            return false;
        });

        // The text centred across rect with a divider line either side; icon (drawn as is) and its tip are optional.
        public static int Heading(Rect rect, string text, Texture2D icon, string tip) => Draw((rect, text, icon, tip), static a =>
        {
            var (rect, text, icon, tip) = a;
            const float iconSize = 18f;
            const float iconGap = 6f;
            const float lineGap = 12f;
            float iconRoom = icon != null ? iconGap + iconSize : 0f;
            float textWidth = Mathf.Min(CoreWidgets.Width(text, GameFont.Tiny), rect.width - 2f * lineGap - iconRoom);
            float x = rect.center.x - (textWidth + iconRoom) / 2f;
            float end = x + textWidth + iconRoom;

            CoreWidgets.Line(new Rect(x, rect.y, textWidth, rect.height), text, Theme.TextDim, GameFont.Tiny, TextAnchor.MiddleLeft);
            if (icon != null)
            {
                var iconRect = new Rect(x + textWidth + iconGap, rect.center.y - iconSize / 2f, iconSize, iconSize);
                GUI.DrawTexture(iconRect, icon);
                if (!string.IsNullOrEmpty(tip))
                {
                    CoreWidgets.Tip(iconRect, tip);
                }
            }

            Theme.Divider(rect.x, rect.center.y, x - lineGap - rect.x);
            Theme.Divider(end + lineGap, rect.center.y, rect.xMax - end - lineGap);
            return false;
        });

        private const float TitleHeight = 40f;
        private static Texture2D titleIcon;

        // window is the whole window; the bar takes its top TitleHeight. close runs when its close button is pressed.
        public static int TitleBar(Rect window, string title, float age, Action close) => Draw((window, title, age, close), static a =>
        {
            titleIcon ??= CoreWidgets.Icon("users-three");
            CoreWidgets.TitleBar(new Rect(a.window.x, a.window.y, a.window.width, TitleHeight), titleIcon, a.title, a.age, a.close);
            Rounded.WindowBorder(a.window, Corners.All);
            return false;
        });

        // Returns the text as typed (cut to maxLength), or null once Core has turned BPC's drawing off.
        public static string TextBox(Rect rect, string text, string controlName, int maxLength)
        {
            if (off)
            {
                return null;
            }

            // Draw's steps inline, since the text comes back through ref.
            string typed = text;
            Failsafe.Watch();
            try
            {
                SearchField.TextBox(rect, ref typed, controlName, null, maxLength);
            }
            catch (Exception e)
            {
                Failsafe.Caught(e);
                Theme.Reset();
            }

            if (!Failsafe.Unwatch(FailsafeName))
            {
                off = true;
                return null;
            }

            return typed;
        }

        // anchor is the button that opened the menu in screen coordinates, or empty; icons may be null.
        public static int Menu(Rect anchor, string title, string[] labels, bool[] lit, Action[] picks, Texture2D[] icons)
        {
            if (off)
            {
                return -1;
            }

            menuIcon ??= CoreWidgets.Icon("list");
            Find.WindowStack.Add(new ChoiceMenu(title, menuIcon, () =>
            {
                var section = new ChoiceSection();
                for (int i = 0; i < labels.Length; i++)
                {
                    section.items.Add(new ChoiceItem
                    {
                        label = labels[i],
                        on = lit[i],
                        accent = lit[i] ? Theme.HighlightGreen : Theme.HighlightGray,
                        icon = icons?[i],
                        action = picks[i],
                    });
                }

                return new List<ChoiceSection> { section };
            }, anchor.width > 0f ? anchor : null, null));
            return 1;
        }

        private static Texture2D IconTex(string icon)
        {
            switch (icon)
            {
                case "copy":
                    return copyIcon ??= CoreWidgets.Icon("copy");
                case "paste":
                    return pasteIcon ??= CoreWidgets.Icon("clipboard-text");
                case "delete":
                    return deleteIcon ??= CoreWidgets.Icon("trash");
                case "settings":
                    return CoreWidgets.SettingsTex;
                default:
                    throw new ArgumentException("Unknown BPC icon: " + icon);
            }
        }
    }
}
