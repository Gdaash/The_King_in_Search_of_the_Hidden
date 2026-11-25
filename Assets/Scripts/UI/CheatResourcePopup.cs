using GameFoundation.MetaProgression;
using Input = GameFoundation.InputSupport.PlayerInput;
using System;
using System.Collections.Generic;
using System.Linq;
using GameFoundation.Base;
using GameFoundation.Localization;
using GameFoundation.Quests;
using GameFoundation.Saves;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public sealed class CheatResourcePopup : MonoBehaviour
{
    [Serializable]
    public sealed class ResourceRow
    {
        public ResourceType resource;
        public bool crystalDust;
        public Image icon;
        public Text nameText;
        public Text amountText;
        public Button subtractHundred;
        public Button subtractTen;
        public Button subtractFive;
        public Button subtractOne;
        public Button addOne;
        public Button addFive;
        public Button addTen;
        public Button addHundred;
    }

    [SerializeField] private GameObject window;
    [SerializeField] private GameObject dimmer;
    [SerializeField] private Button closeButton;
    [SerializeField] private Button unlockAllBuildingsButton;
    [SerializeField] private Button addAllHundredButton;
    [SerializeField] private Button subtractAllHundredButton;
    [SerializeField] private Button refreshWarriorsButton;
    private bool changingAllResources;
    private TMP_Text questDayLabel;
    private readonly List<Button> dayButtons = new();
    [SerializeField] private Button resetCurrentSaveButton;
    [SerializeField] private ContentUnlockDefinition[] buildingUnlocks;
    [SerializeField] private List<ResourceRow> rows = new List<ResourceRow>();
#if UNITY_EDITOR || DEVELOPMENT_BUILD
    private GameObject resetBuildingsRail;
    private readonly List<Button> buildingResetButtons = new();
#endif

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void RegisterSceneStartup()
    {
        UnityEngine.SceneManagement.SceneManager.sceneLoaded -= EnableHotkeyListener;
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += EnableHotkeyListener;
    }

    private static void EnableHotkeyListener(UnityEngine.SceneManagement.Scene scene,
        UnityEngine.SceneManagement.LoadSceneMode mode)
    {
        foreach (var root in scene.GetRootGameObjects())
            if (!root.activeSelf && root.TryGetComponent<CheatResourcePopup>(out _))
                root.SetActive(true);
    }

    private void Awake()
    {
        unlockAllBuildingsButton?.onClick.AddListener(UnlockAllBuildings);
        addAllHundredButton?.onClick.AddListener(AddAllHundred);
        subtractAllHundredButton?.onClick.AddListener(SubtractAllHundred);
        resetCurrentSaveButton?.onClick.AddListener(CurrentSaveReset.Reload);
        if (closeButton != null)
            closeButton.onClick.AddListener(Close);

        CreateResourceList();
        foreach (ResourceRow row in rows)
        {
            if (row == null || (!row.crystalDust && row.resource == null)) continue;
            Bind(row.subtractHundred, row, -100);
            Bind(row.subtractTen, row, -10);
            Bind(row.subtractFive, row, -5);
            Bind(row.subtractOne, row, -1);
            Bind(row.addOne, row, 1);
            Bind(row.addFive, row, 5);
            Bind(row.addTen, row, 10);
            Bind(row.addHundred, row, 100);

            if (row.icon != null)
            {
                var sprite = row.crystalDust ? Resources.Load<Sprite>("UI/Crystal Dust") : row.resource.resourceIcon;
                ResourceIconSizing.Apply(row.icon, sprite);
                row.icon.enabled = sprite != null;
            }
            if (row.nameText != null)
            {
                row.nameText.text = row.crystalDust ? "Кристальная пыль" : row.resource.resourceName;
                var label = row.nameText.rectTransform;
                label.offsetMin += new Vector2(18f, 0);
            }
        }

        refreshWarriorsButton?.onClick.AddListener(RefreshWarriors);
        CreateQuestDayControls();
        if (window != null)
            window.SetActive(false);
        if (dimmer != null)
            dimmer.SetActive(false);
    }

    private void CreateResourceList()
    {
        var template = rows.FirstOrDefault(row => row?.amountText != null && row.resource != null);
        if (template == null || template.amountText.transform.parent is not RectTransform templateRect ||
            templateRect.parent is not RectTransform panel) return;

        var size = templateRect.rect.size;
        const float spacing = 2f;
        const float scrollbarGutter = 18f;
        float height = rows.Count * (size.y + spacing) - spacing;
        var position = templateRect.anchoredPosition;
        var scroll = PortalExpeditionPanel.CreateVerticalScroll(panel, "Cheat resource list",
            size.x + scrollbarGutter, height, position.y + (size.y - height) * .5f);
        ((RectTransform)scroll.transform).anchoredPosition = new Vector2(position.x + scrollbarGutter * .5f,
            position.y + (size.y - height) * .5f);
        scroll.viewport.offsetMax = new Vector2(-scrollbarGutter, 0);
        var existing = new HashSet<ResourceType>(rows.Where(row => row?.resource != null).Select(row => row.resource));
        foreach (var resource in ResourceCatalog.All.Append(null))
        {
            if (resource != null && !existing.Add(resource)) continue;
            var clone = Instantiate(templateRect, scroll.content);
            clone.name = resource != null ? resource.Id : "Crystal Dust";
            T Copy<T>(T original) where T : Component =>
                original == null ? null : clone.Find(original.transform.name)?.GetComponent<T>();
            rows.Add(new ResourceRow
            {
                resource = resource,
                crystalDust = resource == null,
                icon = Copy(template.icon),
                nameText = Copy(template.nameText),
                amountText = Copy(template.amountText),
                subtractHundred = Copy(template.subtractHundred),
                subtractTen = Copy(template.subtractTen),
                subtractFive = Copy(template.subtractFive),
                subtractOne = Copy(template.subtractOne),
                addOne = Copy(template.addOne),
                addFive = Copy(template.addFive),
                addTen = Copy(template.addTen),
                addHundred = Copy(template.addHundred)
            });
        }
        scroll.content.sizeDelta = new Vector2(0, rows.Count * (size.y + spacing) - spacing);
        for (int i = 0; i < rows.Count; i++)
        {
            if (rows[i]?.amountText == null) continue;
            var row = (RectTransform)rows[i].amountText.transform.parent;
            row.SetParent(scroll.content, false);
            row.anchorMin = row.anchorMax = new Vector2(.5f, 1);
            row.pivot = new Vector2(.5f, .5f);
            row.sizeDelta = size;
            row.anchoredPosition = new Vector2(0, -size.y * .5f - i * (size.y + spacing));
        }
        scroll.verticalNormalizedPosition = 1;
    }

    private void OnEnable()
    {
        GlobalResourceManager.OnResourceChanged += OnResourceChanged;
    }

    private void OnDisable()
    {
        GlobalResourceManager.OnResourceChanged -= OnResourceChanged;
    }

    private void Update()
    {
        if (GameFoundation.MetaProgression.PortalCloudTransition.IsLoading) return;
        if (GameFoundation.Base.ForestForagingService.IsPending || GameFoundation.MetaProgression.PortalTowerProgression.IsChoosingUpgrade) return;
        if (!GameFoundation.Base.BuildingConstructionEffect.BlocksInput && Input.GetKeyDown(KeyCode.L) && !IsEditingText())
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (window != null && !window.activeSelf) PrepareBuildingResets();
#endif
            if (window != null) window.SetActive(!window.activeSelf);
            if (dimmer != null) dimmer.SetActive(window != null && window.activeSelf);
            Refresh();
        }
        else if (window != null && window.activeSelf && Input.GetKeyDown(KeyCode.Escape))
        {
            Close();
        }

        // MainMenu has no resource manager until a save slot has been opened.
        if (window != null && window.activeSelf && _lastManager != GlobalResourceManager.Instance)
            Refresh();
    }

    private void CreateQuestDayControls()
    {
        if (addAllHundredButton == null) return;
        var parent = addAllHundredButton.transform.parent;
        questDayLabel = new GameObject("Quest days",typeof(RectTransform),typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
        questDayLabel.transform.SetParent(parent,false); questDayLabel.font = Resources.Load<TMP_FontAsset>("Fonts/Pixellari Reading UI");
        questDayLabel.fontSize=24;questDayLabel.alignment=TextAlignmentOptions.Center;questDayLabel.raycastTarget=false;
        questDayLabel.rectTransform.sizeDelta=new Vector2(300,50);questDayLabel.rectTransform.anchoredPosition=new Vector2(535,-235);
        int[] offsets={-1,-5,-10,1,5,10};
        for(int i=0;i<offsets.Length;i++)
        {
            int delta=offsets[i];var button=Instantiate(delta<0 && subtractAllHundredButton!=null ? subtractAllHundredButton : addAllHundredButton,parent);button.name="Quest day "+delta;
            foreach(var localizer in button.GetComponentsInChildren<MonoBehaviour>(true))
                if(localizer is LocalizedText || localizer is LocalizedGameText) { localizer.enabled=false;Destroy(localizer); }
            button.onClick.RemoveAllListeners();button.onClick.AddListener(()=>{GameFoundation.MetaProgression.DayCycleService.Instance?.ShiftQuestDays(delta);Refresh();});
            var rect=(RectTransform)button.transform;rect.sizeDelta=new Vector2(92,52);rect.anchoredPosition=new Vector2(437+(i%3)*98,-290-(i/3)*62);
            string text=(delta>0?"+":"")+delta;
            foreach(var label in button.GetComponentsInChildren<Text>(true)){label.text=text;label.fontSize=24;label.resizeTextForBestFit=false;}
            foreach(var label in button.GetComponentsInChildren<TMP_Text>(true)){label.text=text;label.fontSize=24;label.enableAutoSizing=false;}
            dayButtons.Add(button);
        }
    }

    private GlobalResourceManager _lastManager;

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    private void PrepareBuildingResets()
    {
        if (resetBuildingsRail != null || unlockAllBuildingsButton == null) return;
        var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        var entries = new SortedDictionary<string, string>(StringComparer.CurrentCulture);
        var ids = new HashSet<string>();
        foreach (var construction in FindObjectsByType<BaseBuildingConstruction>(FindObjectsInactive.Include))
        {
            if (construction.gameObject.scene != scene || string.IsNullOrEmpty(construction.BuildingId) || !ids.Add(construction.BuildingId)) continue;
            entries[construction.DisplayName] = construction.BuildingId;
        }

        if (ids.Contains("housing"))
            foreach (string id in new[] { GameFoundation.MetaProgression.ExpeditionTasks.Coop,
                GameFoundation.MetaProgression.ExpeditionTasks.Tannery, HousingDistrict.Fields })
            {
                var annex = BuildingUpgradeService.Catalog?.Find(id);
                if (annex != null) entries[CheatText(annex.nameKey, annex.displayName)] = id;
            }
        entries[CheatText("base.base_panel.portal.label", "Портал")] = GameFoundation.MetaProgression.PortalProgression.BuildingId;
        GlobalStats lab = null;
        foreach (var list in FindObjectsByType<LaboratoryUpgradeList>(FindObjectsInactive.Include))
            if (list.gameObject.scene == scene && list.portalProgression == null && list.stats?.UpgradeTable != null)
            { lab = list.stats; break; }

        var expandedPanel = (RectTransform)unlockAllBuildingsButton.transform.parent;
        float originalPanelWidth = expandedPanel.rect.width;
        const float railWidth = 332f;
        var children = new List<Transform>();
        foreach (Transform child in expandedPanel) children.Add(child);
        var originalContent = ResetRect(expandedPanel, "Resource controls", expandedPanel.rect.size, Vector2.right * (railWidth / 2));
        foreach (var child in children) child.SetParent(originalContent, false);
        expandedPanel.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, originalPanelWidth + railWidth);
        var fit = expandedPanel.GetComponent<GameFoundation.UI.CanvasWindowFit>() ??
            expandedPanel.gameObject.AddComponent<GameFoundation.UI.CanvasWindowFit>();
        fit.Fit();
        var rail = ResetRect(expandedPanel, "Building resets", new Vector2(294, expandedPanel.rect.height - 60),
            Vector2.left * (originalPanelWidth / 2));
        resetBuildingsRail = rail.gameObject;
        var theme = Resources.Load<GameFoundation.UI.ButtonVisualTheme>("UI/ButtonVisualTheme");
        var frame = rail.gameObject.AddComponent<Image>();
        frame.sprite = theme?.popupPanelSprite;
        frame.type = Image.Type.Sliced;
        frame.raycastTarget = false;
        float top = rail.rect.height / 2;
        var heading = ResetLabel(rail, "Heading", new Vector2(272, 48), Vector2.up * (top - 30), 24);
        heading.text = CheatText("cheat.reset_buildings", "Сброс построек");
        heading.color = new Color(.91f, .77f, .48f);
        float step = Mathf.Min(62, (rail.rect.height - 84) / (entries.Count + 2));
        for (int i = 0; i < 2; i++)
        {
            bool unlock = i == 0;
            string caption = unlock ? "Открыть всё оружие" : "Закрыть всё оружие";
            var rect = ResetRect(rail, caption, new Vector2(262, Mathf.Min(52, step - 6)),
                Vector2.up * (top - 74 - step * i));
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = theme?.textButtonSprite;
            image.type = Image.Type.Sliced;
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.transition = Selectable.Transition.None;
            rect.gameObject.AddComponent<GameFoundation.UI.UnifiedButtonFeedback>();
            var label = ResetLabel(rect, "Caption", new Vector2(248, rect.rect.height - 4), Vector2.zero, 22);
            label.text = caption;
            button.onClick.AddListener(() => PortalArsenalProgress.SetCheatWeaponUnlocks(unlock));
        }
        int index = 2;
        foreach (var entry in entries)
        {
            string id = entry.Value;
            var buttonRect = ResetRect(rail, "Reset " + id, new Vector2(262, Mathf.Min(52, step - 6)),
                Vector2.up * (top - 74 - step * index++));
            var image = buttonRect.gameObject.AddComponent<Image>();
            image.sprite = theme?.textButtonSprite;
            image.type = Image.Type.Sliced;
            var button = buttonRect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.transition = Selectable.Transition.None;
            buttonRect.gameObject.AddComponent<GameFoundation.UI.UnifiedButtonFeedback>();
            var label = ResetLabel(buttonRect, "Caption", new Vector2(238, buttonRect.rect.height - 4), Vector2.zero, 22);
            label.text = entry.Key;
            var color = buttonRect.gameObject.AddComponent<GameFoundation.UI.ActionButtonLabelColor>();
            color.Configure(null, label);
            color.Negative = true;
            button.onClick.AddListener(() =>
            {
                BuildingCheatReset.Reset(id, lab);
                Refresh();
            });
            buildingResetButtons.Add(button);
        }
    }

    private static string CheatText(string key, string fallback)
    {
        string value = LocalizationService.Instance?.Get(key);
        return string.IsNullOrEmpty(value) || value == key ? fallback : value;
    }

    private static RectTransform ResetRect(Transform parent, string name, Vector2 size, Vector2 position)
    {
        var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one * .5f;
        rect.sizeDelta = size;
        rect.anchoredPosition = position;
        return rect;
    }

    private static TMP_Text ResetLabel(RectTransform parent, string name, Vector2 size, Vector2 position, int fontSize)
    {
        var label = ResetRect(parent, name, size, position).gameObject.AddComponent<TextMeshProUGUI>();
        var font = Resources.Load<TMP_FontAsset>("Fonts/Pixellari Reading UI");
        if (font != null) label.font = font;
        label.fontSize = fontSize;
        label.alignment = TextAlignmentOptions.Center;
        label.raycastTarget = false;
        return label;
    }
#endif

    private static bool IsEditingText()
    {
        GameObject selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
        return selected != null &&
               (selected.GetComponent<InputField>() != null || selected.GetComponent<TMP_InputField>() != null);
    }

    private void Bind(Button button, ResourceRow row, int delta)
    {
        if (button != null)
            button.onClick.AddListener(() =>
            {
                if (row.crystalDust)
                {
                    WeaponRingDiagram.AddDust(delta);
                    Refresh();
                }
                else Change(row.resource, delta);
            });
    }

    private void Change(ResourceType resource, int delta)
    {
        GlobalResourceManager manager = GlobalResourceManager.Instance;
        if (manager == null || resource == null) return;

        int current = manager.GetResourceAmount(resource);
        if (delta < 0 && current < -delta) return;

        int next = (int)Math.Min(int.MaxValue, (long)current + delta);
        manager.SetResourceAmount(resource, next);
        Refresh();
    }

    public void RefreshWarriors()
    {
        if (GlobalResourceManager.Instance == null) return;
        foreach (var deployment in FindObjectsByType<GameFoundation.MetaProgression.WorldMilitaryDeploymentController>(FindObjectsSortMode.None))
            deployment.RefreshAndDeployStoredWarriors();
        foreach (var roster in FindObjectsByType<GameFoundation.MetaProgression.WorldMilitaryRosterView>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            roster.RebuildRoster();
        foreach (var roster in FindObjectsByType<GameFoundation.Base.BaseMilitaryOverview>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            roster.RebuildRoster();
        Canvas.ForceUpdateCanvases();
        Refresh();
    }

    private void AddAllHundred() => ChangeAll(100);
    private void SubtractAllHundred() => ChangeAll(-100);
    private void ChangeAll(int delta)
    {
        var manager = GlobalResourceManager.Instance;
        if (manager == null) return;
        changingAllResources = true;
        try
        {
            WeaponRingDiagram.AddDust(delta);
            foreach (var resource in ResourceCatalog.All.Distinct())
            {
                if (resource == null || resource.isMilitaryUnit) continue;
                int next = (int)Math.Max(0L, Math.Min(int.MaxValue, (long)manager.GetResourceAmount(resource) + delta));
                manager.SetResourceAmount(resource, next);
            }
        }
        finally { changingAllResources = false; Refresh(); }
    }

    private void OnResourceChanged(ResourceType _, int __)
    {
        if (!changingAllResources && window != null && window.activeSelf)
            Refresh();
    }

    private void Refresh()
    {
        _lastManager = GlobalResourceManager.Instance;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        foreach (var button in buildingResetButtons) SetInteractable(button, _lastManager != null);
#endif
        var calendar = GameFoundation.MetaProgression.DayCycleService.Instance;
        foreach(var button in dayButtons) SetInteractable(button,calendar!=null);
        if(questDayLabel!=null)questDayLabel.text=(LocalizationService.Instance?.Get("cheat.quest_days")??"Quest days")+": "+(calendar?.Day??1);
        SetInteractable(refreshWarriorsButton, _lastManager != null &&
            (FindFirstObjectByType<GameFoundation.MetaProgression.WorldMilitaryDeploymentController>() != null ||
             FindFirstObjectByType<GameFoundation.Base.BaseMilitaryOverview>() != null));
        SetInteractable(addAllHundredButton, _lastManager != null);
        SetInteractable(subtractAllHundredButton, _lastManager != null);
        foreach (ResourceRow row in rows)
        {
            if (row == null) continue;
            bool available = row.crystalDust || (_lastManager != null && row.resource != null);
            int amount = row.crystalDust ? WeaponRingDiagram.Dust : available ? _lastManager.GetResourceAmount(row.resource) : 0;
            if (row.crystalDust)
            {
                if (row.nameText != null) row.nameText.text = PortalArsenalPopup.T("ring.dust", "Кристальная пыль");
                if (row.icon != null) ResourceIconSizing.Apply(row.icon, Resources.Load<Sprite>("UI/Crystal Dust"));
            }
            if (row.amountText != null)
                row.amountText.text = available ? amount.ToString() : "–";
            if (row.nameText != null && row.resource != null)
            {
                string key = "resource." + row.resource.Id + ".name";
                string translated = LocalizationService.Instance != null ? LocalizationService.Instance.Get(key) : key;
                row.nameText.text = translated != key ? translated : row.resource.resourceName;
            }

            SetInteractable(row.subtractHundred, available && amount >= 100);
            SetInteractable(row.subtractTen, available && amount >= 10);
            SetInteractable(row.subtractFive, available && amount >= 5);
            SetInteractable(row.subtractOne, available && amount >= 1);
            SetInteractable(row.addOne, available && amount < int.MaxValue);
            SetInteractable(row.addFive, available && amount <= int.MaxValue - 5);
            SetInteractable(row.addTen, available && amount <= int.MaxValue - 10);
            SetInteractable(row.addHundred, available && amount <= int.MaxValue - 100);
        }
    }

    private static void SetInteractable(Button button, bool value)
    {
        if (button != null) button.interactable = value;
    }

    private void UnlockAllBuildings()
    {
        foreach (var unlock in buildingUnlocks ?? System.Array.Empty<ContentUnlockDefinition>())
            if (unlock != null) ContentUnlocks.Grant(unlock);
        foreach (var unlock in Resources.LoadAll<ContentUnlockDefinition>("Quests/BuildingUnlocks"))
            ContentUnlocks.Grant(unlock);
        SaveSlotPrefs.Save();
        ContentUnlocks.NotifyChanged();
    }

    private void OnDestroy()
    {
        unlockAllBuildingsButton?.onClick.RemoveListener(UnlockAllBuildings);
        addAllHundredButton?.onClick.RemoveListener(AddAllHundred);
        subtractAllHundredButton?.onClick.RemoveListener(SubtractAllHundred);
        resetCurrentSaveButton?.onClick.RemoveListener(CurrentSaveReset.Reload);
        refreshWarriorsButton?.onClick.RemoveListener(RefreshWarriors);
    }

    private void Close()
    {
        if (window != null) window.SetActive(false);
        if (dimmer != null) dimmer.SetActive(false);
    }
}
