using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Playlio.Profiles
{
    /// <summary>
    /// Code-built "Edit Profile" / "Add Profile" panel shown over the picker:
    /// big avatar preview, name field, 6 colour swatches, Kids switch, Save, Cancel (top right)
    /// and Delete (edit only, tap twice to confirm; the last profile cannot be deleted).
    /// </summary>
    public sealed class ProfileEditPanel : MonoBehaviour
    {
        private const int SortingOrder = 1002;
        private const float PreviewSize = 260f;
        private const float SwatchSize = 120f;

        public event Action Closed;

        private PlaylioProfileService service;
        private PlayerProfile editing;      // null = adding a new profile
        private int colorIndex;
        private bool isKids;
        private bool busy;
        private bool deleteArmed;

        private RectTransform preview;
        private TMP_InputField nameField;
        private TMP_InputField ageField;
        private Button genderButton;
        private TextMeshProUGUI genderLabel;
        private int genderIndex = -1;       // index into ProfileGender.Values, -1 = not chosen
        private Image[] swatchRings;
        private Button kidsButton;
        private TextMeshProUGUI kidsLabel;
        private Button saveButton;
        private Button deleteButton;
        private TextMeshProUGUI deleteLabel;
        private TextMeshProUGUI statusLabel;

        public static ProfileEditPanel Show(Transform parent, PlaylioProfileService profileService, PlayerProfile profileOrNull)
        {
            var root = new GameObject("ProfileEditPanel", typeof(RectTransform));
            root.transform.SetParent(parent, false);
            var panel = root.AddComponent<ProfileEditPanel>();
            panel.service = profileService;
            panel.editing = profileOrNull;
            panel.colorIndex = profileOrNull != null ? profileOrNull.colorIndex : NextFreeColor(profileService);
            panel.isKids = profileOrNull != null && profileOrNull.isKids;
            panel.genderIndex = profileOrNull != null ? Array.IndexOf(ProfileGender.Values, profileOrNull.gender) : -1;
            panel.Build();
            return panel;
        }

        private static int NextFreeColor(PlaylioProfileService profileService)
        {
            int count = profileService != null ? profileService.Profiles.Count : 0;
            return count % ProfileColors.Count;
        }

        // ---------------- building ----------------

        private void Build()
        {
            ProfileUi.MakeOverlay(gameObject, SortingOrder, Color.black);
            BuildTopBar();

            var content = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            content.transform.SetParent(transform, false);
            var rect = (RectTransform)content.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = new Vector2(0f, -60f);
            rect.sizeDelta = new Vector2(900f, 0f);

            var layout = content.GetComponent<VerticalLayoutGroup>();
            layout.spacing = 34f;
            layout.childAlignment = TextAnchor.UpperCenter;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;
            content.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var holder = new GameObject("PreviewHolder", typeof(RectTransform));
            holder.transform.SetParent(content.transform, false);
            ProfileUi.SetSize(holder, PreviewSize, PreviewSize);
            preview = ProfileAvatarView.Create((RectTransform)holder.transform, PreviewSize,
                new PlayerProfile { colorIndex = colorIndex, isKids = isKids });

            nameField = CreateInput(content.transform);
            nameField.text = editing != null ? editing.name : string.Empty;

            // Age (4-120) and gender, required by the Lootlio profile API (age drives purchase rules).
            ageField = CreateInput(content.transform);
            ageField.contentType = TMP_InputField.ContentType.IntegerNumber;
            ageField.characterLimit = 3;
            if (ageField.placeholder is TMP_Text ageHint)
                ageHint.text = "Age (" + ProfileGender.MinAge + "-" + ProfileGender.MaxAge + ")";
            ageField.text = editing != null && editing.age > 0 ? editing.age.ToString() : string.Empty;
            ProfileUi.SetSize(ageField.gameObject, 900f, 110f);

            genderButton = ProfileUi.CreateOutlinedButton(content.transform, string.Empty, out genderLabel);
            ProfileUi.SetSize(genderButton.gameObject, 900f, 110f);
            genderButton.onClick.AddListener(NextGender);
            UpdateGenderLabel();

            TextMeshProUGUI colorTitle = ProfileUi.CreateText(content.transform, "Avatar colour", 36, FontStyles.Normal, ProfileUi.TextGrey);
            ProfileUi.SetSize(colorTitle.gameObject, 900f, 50f);
            BuildSwatches(content.transform);

            kidsButton = ProfileUi.CreateOutlinedButton(content.transform, string.Empty, out kidsLabel);
            ProfileUi.SetSize(kidsButton.gameObject, 900f, 110f);
            kidsButton.onClick.AddListener(ToggleKids);

            saveButton = ProfileUi.CreateFilledButton(content.transform, "Save", Color.white, Color.black, out _);
            ProfileUi.SetSize(saveButton.gameObject, 900f, 120f);
            saveButton.onClick.AddListener(Save);

            bool canDelete = editing != null && service != null && service.Profiles.Count > 1;
            deleteButton = ProfileUi.CreateFilledButton(content.transform, "Delete Profile", ProfileUi.ScreenBlack, ProfileUi.ErrorRed, out deleteLabel);
            ProfileUi.SetSize(deleteButton.gameObject, 900f, 100f);
            deleteButton.onClick.AddListener(Delete);
            deleteButton.gameObject.SetActive(canDelete);

            statusLabel = ProfileUi.CreateText(content.transform, string.Empty, 36, FontStyles.Normal, ProfileUi.TextGrey);
            ProfileUi.SetSize(statusLabel.gameObject, 900f, 90f);

            UpdateKidsLabel();
            UpdateSwatches();
        }

        private void BuildTopBar()
        {
            TextMeshProUGUI title = ProfileUi.CreateText(transform, editing != null ? "Edit Profile" : "Add Profile", 52, FontStyles.Bold, Color.white);
            RectTransform titleRect = title.rectTransform;
            titleRect.anchorMin = new Vector2(0f, 1f);
            titleRect.anchorMax = new Vector2(1f, 1f);
            titleRect.pivot = new Vector2(0.5f, 1f);
            titleRect.sizeDelta = new Vector2(0f, 160f);
            titleRect.anchoredPosition = new Vector2(0f, -60f);

            var cancelGo = new GameObject("Cancel", typeof(RectTransform), typeof(Image), typeof(Button));
            cancelGo.transform.SetParent(transform, false);
            var cancelHit = cancelGo.GetComponent<Image>();
            cancelHit.color = Color.clear;
            var cancel = cancelGo.GetComponent<Button>();
            cancel.targetGraphic = cancelHit;
            cancel.onClick.AddListener(Close);
            var cancelRect = (RectTransform)cancelGo.transform;
            cancelRect.anchorMin = cancelRect.anchorMax = cancelRect.pivot = new Vector2(1f, 1f);
            cancelRect.sizeDelta = new Vector2(240f, 160f);
            cancelRect.anchoredPosition = new Vector2(-30f, -60f);

            TextMeshProUGUI cancelLabel = ProfileUi.CreateText(cancelGo.transform, "Cancel", 44, FontStyles.Normal, ProfileUi.LinkBlue);
            ProfileUi.Stretch(cancelLabel.rectTransform);
        }

        private void BuildSwatches(Transform parent)
        {
            var row = new GameObject("Swatches", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            row.transform.SetParent(parent, false);
            var layout = row.GetComponent<HorizontalLayoutGroup>();
            layout.spacing = 26f;
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;
            ProfileUi.SetSize(row, 900f, SwatchSize + 20f);

            swatchRings = new Image[ProfileColors.Count];
            for (int i = 0; i < ProfileColors.Count; i++)
            {
                // ring (white when chosen) with the colour square inset on top
                var ringGo = new GameObject("Swatch" + i, typeof(RectTransform), typeof(Image), typeof(Button));
                ringGo.transform.SetParent(row.transform, false);
                ProfileUi.SetSize(ringGo, SwatchSize, SwatchSize);
                Image ring = ringGo.GetComponent<Image>();
                swatchRings[i] = ring;

                Image colour = ProfileUi.CreateImage(ringGo.transform, "Colour", ProfileColors.Get(i));
                ProfileUi.Stretch(colour.rectTransform);
                colour.rectTransform.offsetMin = new Vector2(8f, 8f);
                colour.rectTransform.offsetMax = new Vector2(-8f, -8f);

                var button = ringGo.GetComponent<Button>();
                button.targetGraphic = colour;
                int index = i;
                button.onClick.AddListener(() => PickColor(index));
            }
        }

        private static TMP_InputField CreateInput(Transform parent)
        {
            GameObject go = TMP_DefaultControls.CreateInputField(new TMP_DefaultControls.Resources());
            go.transform.SetParent(parent, false);
            ProfileUi.SetSize(go, 900f, 120f);

            var background = go.GetComponent<Image>();
            if (background != null)
                background.color = new Color(0.20f, 0.20f, 0.20f, 1f);

            var field = go.GetComponent<TMP_InputField>();
            field.contentType = TMP_InputField.ContentType.Standard;
            field.lineType = TMP_InputField.LineType.SingleLine;
            field.characterLimit = ProfileColors.MaxNameLength;

            if (field.textComponent != null)
            {
                field.textComponent.fontSize = 44;
                field.textComponent.color = Color.white;
            }
            if (field.placeholder is TMP_Text hint)
            {
                hint.text = "Profile name";
                hint.fontSize = 44;
                hint.color = new Color(1f, 1f, 1f, 0.4f);
            }
            field.ForceLabelUpdate();
            return field;
        }

        // ---------------- behaviour ----------------

        private void PickColor(int index)
        {
            if (busy)
                return;
            colorIndex = index;
            UpdateSwatches();
            ProfileAvatarView.Redraw(preview, PreviewSize, colorIndex, isKids);
        }

        private void ToggleKids()
        {
            if (busy)
                return;
            isKids = !isKids;
            UpdateKidsLabel();
            ProfileAvatarView.Redraw(preview, PreviewSize, colorIndex, isKids);
        }

        private void UpdateKidsLabel()
        {
            kidsLabel.text = isKids ? "KIDS PROFILE: ON" : "KIDS PROFILE: OFF";
            kidsLabel.color = isKids ? Color.white : ProfileUi.TextGrey;
        }

        private void NextGender()
        {
            if (busy)
                return;
            genderIndex = (genderIndex + 1) % ProfileGender.Values.Length;
            UpdateGenderLabel();
        }

        private void UpdateGenderLabel()
        {
            bool chosen = genderIndex >= 0 && genderIndex < ProfileGender.Labels.Length;
            genderLabel.text = chosen ? "GENDER: " + ProfileGender.Labels[genderIndex].ToUpperInvariant() : "GENDER: TAP TO CHOOSE";
            genderLabel.color = chosen ? Color.white : ProfileUi.TextGrey;
        }

        private void UpdateSwatches()
        {
            for (int i = 0; i < swatchRings.Length; i++)
                swatchRings[i].color = i == colorIndex ? Color.white : Color.clear;
        }

        private void Save()
        {
            if (busy)
                return;
            string name = nameField.text != null ? nameField.text.Trim() : string.Empty;
            if (name.Length == 0)
            {
                SetStatus("Enter a profile name.", ProfileUi.ErrorRed);
                return;
            }
            int age;
            if (!int.TryParse(ageField.text, out age) || !ProfileGender.IsValidAge(age))
            {
                SetStatus("Enter an age from " + ProfileGender.MinAge + " to " + ProfileGender.MaxAge + ".", ProfileUi.ErrorRed);
                return;
            }
            if (genderIndex < 0 || genderIndex >= ProfileGender.Values.Length)
            {
                SetStatus("Tap GENDER to choose one.", ProfileUi.ErrorRed);
                return;
            }
            string gender = ProfileGender.Values[genderIndex];

            SetBusy(true);
            SetStatus("Saving…", ProfileUi.TextGrey);
            if (editing == null)
            {
                service.Add(name, colorIndex, isKids, age, gender, OnDone);
            }
            else
            {
                PlayerProfile changed = editing.Copy();
                changed.name = name;
                changed.colorIndex = colorIndex;
                changed.isKids = isKids;
                changed.age = age;
                changed.gender = gender;
                service.Edit(changed, OnDone);
            }
        }

        private void Delete()
        {
            if (busy || editing == null)
                return;
            if (!deleteArmed)
            {
                deleteArmed = true;   // first tap only asks for confirmation
                deleteLabel.text = "Tap again to delete " + editing.name;
                return;
            }

            SetBusy(true);
            SetStatus("Deleting…", ProfileUi.TextGrey);
            service.Remove(editing.id, OnDone);
        }

        private void OnDone(bool ok, string message)
        {
            if (this == null)
                return;   // closed while the request ran
            if (ok)
            {
                Close();
                return;
            }
            SetBusy(false);
            deleteArmed = false;
            deleteLabel.text = "Delete Profile";
            SetStatus(message, ProfileUi.ErrorRed);
        }

        private void SetBusy(bool value)
        {
            busy = value;
            saveButton.interactable = !value;
            deleteButton.interactable = !value;
            kidsButton.interactable = !value;
            nameField.interactable = !value;
            ageField.interactable = !value;
            genderButton.interactable = !value;
        }

        private void SetStatus(string message, Color color)
        {
            statusLabel.text = message;
            statusLabel.color = color;
        }

        private void Close()
        {
            Closed?.Invoke();
            Destroy(gameObject);
        }
    }
}
