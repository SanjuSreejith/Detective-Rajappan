using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace RajappanRoomStudio.Editor
{
    /// <summary>
    /// Lightweight, consistent UI Toolkit design system for Rajappan Room Studio.
    /// </summary>
    public static class RRSUIStyles
    {
        public static readonly Color WindowBg = new Color(0.16f, 0.165f, 0.175f, 1f);
        public static readonly Color HeaderBg = new Color(0.12f, 0.125f, 0.135f, 1f);
        public static readonly Color SidebarBg = new Color(0.135f, 0.14f, 0.15f, 1f);
        public static readonly Color CardBg = new Color(0.20f, 0.205f, 0.215f, 1f);
        public static readonly Color SubCardBg = new Color(0.155f, 0.16f, 0.17f, 1f);
        public static readonly Color BorderColor = new Color(0.10f, 0.105f, 0.115f, 1f);

        public static readonly Color AccentBlue = new Color(0.26f, 0.58f, 0.92f, 1f);
        public static readonly Color PrimaryButtonBg = new Color(0.20f, 0.44f, 0.72f, 1f);
        public static readonly Color SuccessGreen = new Color(0.32f, 0.78f, 0.48f, 1f);
        public static readonly Color WarningAmber = new Color(0.95f, 0.72f, 0.22f, 1f);
        public static readonly Color ErrorRed = new Color(0.92f, 0.34f, 0.32f, 1f);
        public static readonly Color MutedText = new Color(0.66f, 0.69f, 0.73f, 1f);
        public static readonly Color PrimaryText = new Color(0.92f, 0.93f, 0.95f, 1f);

        public static VisualElement CreateCard(string titleText, string subtitleText = null)
        {
            var box = new VisualElement();
            box.style.backgroundColor = CardBg;
            box.style.borderTopWidth = 1f;
            box.style.borderBottomWidth = 1f;
            box.style.borderLeftWidth = 1f;
            box.style.borderRightWidth = 1f;
            box.style.borderTopColor = BorderColor;
            box.style.borderBottomColor = BorderColor;
            box.style.borderLeftColor = BorderColor;
            box.style.borderRightColor = BorderColor;
            box.style.borderTopLeftRadius = 5f;
            box.style.borderTopRightRadius = 5f;
            box.style.borderBottomLeftRadius = 5f;
            box.style.borderBottomRightRadius = 5f;
            box.style.paddingLeft = 10f;
            box.style.paddingRight = 10f;
            box.style.paddingTop = 8f;
            box.style.paddingBottom = 8f;
            box.style.marginBottom = 8f;

            if (!string.IsNullOrEmpty(titleText))
            {
                var heading = new Label(titleText);
                heading.style.fontSize = 12f;
                heading.style.unityFontStyleAndWeight = FontStyle.Bold;
                heading.style.color = PrimaryText;
                heading.style.marginBottom = string.IsNullOrEmpty(subtitleText) ? 6f : 2f;
                box.Add(heading);
            }

            if (!string.IsNullOrEmpty(subtitleText))
            {
                var sub = new Label(subtitleText);
                sub.style.fontSize = 10f;
                sub.style.color = MutedText;
                sub.style.whiteSpace = WhiteSpace.Normal;
                sub.style.marginBottom = 6f;
                box.Add(sub);
            }

            return box;
        }

        public static VisualElement CreateSubCard(string titleText = null)
        {
            var box = new VisualElement();
            box.style.backgroundColor = SubCardBg;
            box.style.borderTopLeftRadius = 4f;
            box.style.borderTopRightRadius = 4f;
            box.style.borderBottomLeftRadius = 4f;
            box.style.borderBottomRightRadius = 4f;
            box.style.paddingLeft = 8f;
            box.style.paddingRight = 8f;
            box.style.paddingTop = 6f;
            box.style.paddingBottom = 6f;
            box.style.marginBottom = 6f;

            if (!string.IsNullOrEmpty(titleText))
            {
                var heading = new Label(titleText);
                heading.style.fontSize = 11f;
                heading.style.unityFontStyleAndWeight = FontStyle.Bold;
                heading.style.color = PrimaryText;
                heading.style.marginBottom = 4f;
                box.Add(heading);
            }

            return box;
        }

        public static Button CreatePrimaryButton(string text, Action onClick, string tooltip = null)
        {
            var btn = new Button(onClick)
            {
                text = text,
                tooltip = tooltip ?? string.Empty
            };
            btn.style.height = 24f;
            btn.style.backgroundColor = PrimaryButtonBg;
            btn.style.color = Color.white;
            btn.style.unityFontStyleAndWeight = FontStyle.Bold;
            btn.style.borderTopLeftRadius = 3f;
            btn.style.borderTopRightRadius = 3f;
            btn.style.borderBottomLeftRadius = 3f;
            btn.style.borderBottomRightRadius = 3f;
            return btn;
        }

        public static Button CreateSecondaryButton(string text, Action onClick, string tooltip = null)
        {
            var btn = new Button(onClick)
            {
                text = text,
                tooltip = tooltip ?? string.Empty
            };
            btn.style.height = 22f;
            btn.style.borderTopLeftRadius = 3f;
            btn.style.borderTopRightRadius = 3f;
            btn.style.borderBottomLeftRadius = 3f;
            btn.style.borderBottomRightRadius = 3f;
            return btn;
        }

        public static Label CreateBadge(string text, Color bgColor, Color textColor)
        {
            var badge = new Label(text);
            badge.style.fontSize = 10f;
            badge.style.unityFontStyleAndWeight = FontStyle.Bold;
            badge.style.color = textColor;
            badge.style.backgroundColor = bgColor;
            badge.style.paddingLeft = 6f;
            badge.style.paddingRight = 6f;
            badge.style.paddingTop = 2f;
            badge.style.paddingBottom = 2f;
            badge.style.borderTopLeftRadius = 3f;
            badge.style.borderTopRightRadius = 3f;
            badge.style.borderBottomLeftRadius = 3f;
            badge.style.borderBottomRightRadius = 3f;
            return badge;
        }

        public static VisualElement CreateSeparator()
        {
            var sep = new VisualElement();
            sep.style.height = 1f;
            sep.style.backgroundColor = BorderColor;
            sep.style.marginTop = 6f;
            sep.style.marginBottom = 6f;
            return sep;
        }

        public static HelpBox CreateEmptyState(string message, HelpBoxMessageType type = HelpBoxMessageType.Info)
        {
            var box = new HelpBox(message, type);
            box.style.marginTop = 4f;
            box.style.marginBottom = 4f;
            return box;
        }
    }
}
