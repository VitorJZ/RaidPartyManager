using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace RaidPartyManager.Presentation
{
    // Only opt in the decorative layers. A panel can also contain portraits, items,
    // book covers, and QR codes which must never be processed as interface art.
    internal static class ChildrenInterface
    {
        private const string Theme = "miniature-world";
        private static readonly HashSet<VisualElement> Documents = new();
        private static readonly string[] SheetNames = { "ChildrenInterface", "AdventureChildren", "CompanyChildren" };
        private static readonly StyleSheet[] Sheets = new StyleSheet[SheetNames.Length];

        internal static void Bind(VisualElement root)
        {
            if (!Documents.Add(root)) return;
            for (int i = 0; i < Sheets.Length; i++)
            {
                if (Sheets[i] == null) Sheets[i] = Resources.Load<StyleSheet>(SheetNames[i]);
                if (Sheets[i] != null) root.styleSheets.Add(Sheets[i]);
            }
            root.AddToClassList(Theme);
        }

        internal static void Unbind(VisualElement root)
        {
            if (!Documents.Remove(root)) return;
            root.RemoveFromClassList(Theme);
            foreach (var sheet in Sheets)
                if (sheet != null) root.styleSheets.Remove(sheet);
        }

        // Standard buttons double as invisible hit targets in several scenes. Wait until the caller
        // has specified the fill, any custom skin and the actual label before choosing the default art.
        internal static void FitButton(AttachToPanelEvent evt)
        {
            if (evt.target is not Button button || string.IsNullOrWhiteSpace(button.text) ||
                button.style.backgroundColor.keyword == StyleKeyword.Undefined ||
                button.style.backgroundImage.value.texture != null) return;
            foreach (var style in button.GetClasses())
                if (style.StartsWith("toy-", System.StringComparison.Ordinal)) return;
            button.AddToClassList(button.ClassListContains("rpm-primary") ? "toy-gold" : "toy-button");
        }

        internal static Texture2D Art(string key) => Resources.Load<Texture2D>("Miniatures/Ui/" + key);

        internal static void Paint(VisualElement element, Texture2D texture)
        {
            element.style.backgroundImage = new StyleBackground(MiniatureInk.Paint(texture));
        }

        internal static Image Icon(Image image)
        {
            if (image.image is not Texture2D texture) return image;
            var painted = MiniatureInk.Paint(texture);
            if (painted == texture) return image;
            var cell = image.sourceRect;
            image.image = painted;
            if (cell.width > 0 && cell.height > 0) image.sourceRect = cell;
            return image;
        }
    }
}
