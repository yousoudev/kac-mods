using I2.Loc;
using UnityEngine;
using UnityEngine.UI;

namespace ContourWallBuilding
{
    internal static class ModeHint
    {
        private const string Contour = "ContourWallBuilding/Contour";
        private const string Standard = "ContourWallBuilding/Standard";
        private const string ContourText = "<b>Contour Mode</b>\nHold Ctrl for standard building";
        private const string StandardText = "<b>Standard Mode</b>\nRelease Ctrl for contour building";
        private static readonly Vector3[] Corners = new Vector3[4];
        private static Tooltip hint;
        private static LanguageSourceData source;
        private static string language;
        private static bool lastStandard;

        internal static void Show(bool relevant, bool standard)
        {
            TownNameUI town = TownNameUI.inst;
            if (!relevant || town == null || !town.isActiveAndEnabled ||
                !town.cityNameInput.gameObject.activeInHierarchy)
            {
                if (hint != null && hint.gameObject.activeSelf) hint.gameObject.SetActive(false);
                return;
            }
            if (hint == null)
            {
                if (GameUI.inst.toolTip == null) return;
                hint = Object.Instantiate(GameUI.inst.toolTip, town.transform, false);
                hint.name = "ContourWallBuilding Mode";
                hint.rt = (RectTransform)hint.transform;
                hint.rt.pivot = Vector2.zero;
                hint.rt.localScale = Vector3.one;
                foreach (Graphic graphic in hint.GetComponentsInChildren<Graphic>(true))
                    graphic.raycastTarget = false;
                language = null;
            }
            if (!hint.gameObject.activeSelf) hint.gameObject.SetActive(true);
            string current = LocalizationManager.CurrentLanguage;
            if (current != language || standard != lastStandard || language == null)
            {
                if (LocalizationManager.Sources.Count > 0 && source != LocalizationManager.Sources[0])
                {
                    source = LocalizationManager.Sources[0];
                    Register(Contour, ContourText, "<b>Contourmodus</b>\nHoud Ctrl vast voor standaardbouw");
                    Register(Standard, StandardText, "<b>Standaardmodus</b>\nLaat Ctrl los voor contourbouw");
                }
                string translated = LocalizationManager.GetTranslation(standard ? Standard : Contour);
                hint.tipText.text = string.IsNullOrEmpty(translated) ? (standard ? StandardText : ContourText) : translated;
                language = current;
                lastStandard = standard;
            }
            // Use both real HUD labels. Their world corners already reflect
            // the player's canvas scale, aspect ratio and localized layout.
            var name = (RectTransform)town.cityNameInput.transform;
            name.GetWorldCorners(Corners);
            Vector3 topLeft = Corners[1];
            town.citySizeLabel.rectTransform.GetWorldCorners(Corners);
            topLeft.y = Mathf.Max(topLeft.y, Corners[1].y);
            hint.rt.position = topLeft + town.transform.TransformVector(Vector3.up * 4f);
        }

        private static void Register(string key, string english, string dutch)
        {
            TermData term = source.AddTerm(key, eTermType.Text, false);
            for (int i = 0; i < source.mLanguages.Count; i++)
                term.Languages[i] = source.mLanguages[i].Code == "nl" ? dutch : english;
        }
    }
}
