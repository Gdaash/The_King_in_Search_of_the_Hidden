#if UNITY_EDITOR
using System;
using System.Linq;
using GameFoundation.Quests;
using UnityEditor;
using UnityEngine;

public sealed class QuestBuilderWindow : EditorWindow
{
    [SerializeField] private QuestDefinition selected;
    [SerializeField] private QuestDialogueDefinition conversation;
    [SerializeField] private string search = "";
    [SerializeField] private int tab;
    [SerializeField] private int mode;
    [SerializeField] private string previewLanguage = "ru";
    private Vector2 listScroll, bodyScroll;
    private QuestDefinition[] quests = Array.Empty<QuestDefinition>();
    private QuestDialogueDefinition[] dialogues = Array.Empty<QuestDialogueDefinition>();
    private SerializedObject questData, dialogueData;

    [MenuItem("Tools/Those UnderHex/Конструктор квестов")]
    public static QuestBuilderWindow Open()
    {
        var window = GetWindow<QuestBuilderWindow>("Конструктор квестов");
        window.minSize = new Vector2(800, 600); window.Show(); return window;
    }
    public static void Open(QuestDefinition quest) { var window = Open(); window.Select(quest); }
    public void Select(QuestDefinition quest)
    {
        selected = quest; conversation = dialogues.FirstOrDefault(d => d.quest == quest);
        questData = quest == null ? null : new SerializedObject(quest); dialogueData = conversation == null ? null : new SerializedObject(conversation);
        if (questData != null) foreach (string list in new[] {"requirements", "resourceRewards", "unlockRewards"}) questData.FindProperty(list).isExpanded = true;
        bodyScroll = Vector2.zero; Repaint();
    }
    private void OnEnable() { RefreshAssets(); Undo.undoRedoPerformed += RefreshAfterUndo; EditorApplication.projectChanged += RefreshAssets; }
    private void OnDisable() { Undo.undoRedoPerformed -= RefreshAfterUndo; EditorApplication.projectChanged -= RefreshAssets; }
    private void RefreshAfterUndo() { questData?.Update(); dialogueData?.Update(); QuestAuthoringConditions.Invalidate(); Repaint(); }
    private void RefreshAssets()
    {
        quests = QuestAuthoringConditions.Quests(); dialogues = QuestAuthoringService.Dialogues(); QuestAuthoringConditions.Invalidate();
        if (selected != null) { questData = new SerializedObject(selected); if (conversation == null || conversation.quest != selected) conversation = dialogues.FirstOrDefault(d => d.quest == selected); }
        if (conversation != null) dialogueData = new SerializedObject(conversation);
        Repaint();
    }
    private void OnGUI()
    {
        float previousWidth = EditorGUIUtility.labelWidth;
        bool previousMode = EditorGUIUtility.wideMode;
        EditorGUIUtility.labelWidth = Mathf.Clamp((position.width - Mathf.Min(260, position.width * .25f) - 20) * .47f, 220, 360);
        EditorGUIUtility.wideMode = true;
        try { DrawWindow(); }
        finally { EditorGUIUtility.labelWidth = previousWidth; EditorGUIUtility.wideMode = previousMode; }
    }
    private void DrawWindow()
    {
        using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
        {
            GUILayout.Label("КВЕСТЫ", EditorStyles.boldLabel, GUILayout.Width(100));
            mode = EditorGUILayout.Popup(mode, new[] {"Сюжетные задания", "Задания на вылазку"}, EditorStyles.toolbarPopup, GUILayout.Width(160));
            search = GUILayout.TextField(search, EditorStyles.toolbarSearchField, GUILayout.MinWidth(100));
            if (GUILayout.Button("Обновить", EditorStyles.toolbarButton, GUILayout.Width(85))) RefreshAssets();
            using (new EditorGUI.DisabledScope(EditorApplication.isPlaying))
            {
                if (GUILayout.Button("Создать", EditorStyles.toolbarButton, GUILayout.Width(85))) Create(false);
                using (new EditorGUI.DisabledScope(selected == null))
                {
                    if (GUILayout.Button("Копия", EditorStyles.toolbarButton, GUILayout.Width(70))) Create(true);
                    if (GUILayout.Button("Сохранить", EditorStyles.toolbarButton, GUILayout.Width(100))) Save();
                }
            }
        }
        if (mode == 1) { DrawExpeditionTasks(); return; }
        using (new EditorGUILayout.HorizontalScope())
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox, GUILayout.Width(Mathf.Min(260, position.width * .25f))))
            {
                listScroll = EditorGUILayout.BeginScrollView(listScroll);
                foreach (var quest in quests.Where(q => string.IsNullOrEmpty(search) || (q.title + " " + q.id).IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0))
                {
                    bool active = selected == quest;
                    var style = new GUIStyle(EditorStyles.helpBox) {wordWrap = true, alignment = TextAnchor.MiddleLeft, padding = new RectOffset(10,10,9,9), fontStyle = active ? FontStyle.Bold : FontStyle.Normal};
                    var color = GUI.backgroundColor; if (active) GUI.backgroundColor = new Color(.5f, .7f, 1f);
                    if (GUILayout.Button(string.IsNullOrEmpty(quest.title) ? quest.name : quest.title, style, GUILayout.MinHeight(42), GUILayout.ExpandWidth(true))) Select(quest);
                    GUI.backgroundColor = color;
                }
                EditorGUILayout.EndScrollView();
                GUILayout.Label(quests.Length + " заданий в проекте", EditorStyles.miniLabel);
                if (GUILayout.Button("Справочник условий")) { var catalog = QuestAuthoringConditions.Catalog; if (catalog != null) Selection.activeObject = catalog; }
            }
            using (new EditorGUILayout.VerticalScope())
            {
                if (selected == null) { EditorGUILayout.HelpBox("Выберите задание слева или создайте новое. Изменения сохраняются в настоящих ассетах квестов.", MessageType.Info); return; }
                GUILayout.Space(8); EditorGUILayout.LabelField(selected.title, new GUIStyle(EditorStyles.boldLabel) {fontSize = 18}, GUILayout.Height(28));
                EditorGUILayout.LabelField(AssetDatabase.GetAssetPath(selected), EditorStyles.miniLabel);
                tab = GUILayout.Toolbar(tab, new[] {"Текст и цели", "Награды", "Выдача", "Предпросмотр"}, GUILayout.Height(30));
                bodyScroll = EditorGUILayout.BeginScrollView(bodyScroll);
                if (EditorApplication.isPlaying) EditorGUILayout.HelpBox("Во время Play Mode конструктор открыт только для просмотра.", MessageType.Info);
                using (new EditorGUI.DisabledScope(EditorApplication.isPlaying))
                {
                    questData ??= new SerializedObject(selected); questData.Update();
                    if (tab == 0) DrawQuest(); else if (tab == 1) DrawRewards(); else if (tab == 2) DrawDialogue(); else DrawPreview();
                    if (questData.ApplyModifiedProperties()) QuestAuthoringConditions.Invalidate();
                }
                GUILayout.Space(10);
                var issues = QuestAuthoringService.Validate(selected, conversation);
                foreach (var issue in issues) EditorGUILayout.HelpBox(issue, MessageType.Warning);
                if (issues.Count == 0) EditorGUILayout.HelpBox("Проверка задания: ошибок не найдено.", MessageType.Info);
                EditorGUILayout.EndScrollView();
            }
        }
    }
    private void DrawExpeditionTasks()
    {
        bodyScroll = EditorGUILayout.BeginScrollView(bodyScroll);
        EditorGUILayout.LabelField("Задания поста разведки", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox("Все цели здесь относятся к одной вылазке. X/Y/Z – лёгкий, средний и сложный вариант. Шесть карточек и их награды создаются из этого пула; уже выданные задания сохраняют прежние значения.", MessageType.Info);
        var source = GameFoundation.Base.EntityBalance.Find("reconnaissance");
        if (source == null) EditorGUILayout.HelpBox("Не найдены настройки поста разведки.", MessageType.Error);
        else using (new EditorGUI.DisabledScope(EditorApplication.isPlaying))
        {
            var data = new SerializedObject(source); data.Update();
            EditorGUILayout.PropertyField(data.FindProperty("contracts"), new GUIContent("Пул целей и оценка наград"), true);
            data.ApplyModifiedProperties();
            if (GUILayout.Button("Сохранить настройки заданий", GUILayout.Height(30))) PrefabUtility.SavePrefabAsset(source.transform.root.gameObject);
        }
        EditorGUILayout.EndScrollView();
    }
    private void Q(string field, string title) => EditorGUILayout.PropertyField(questData.FindProperty(field), new GUIContent(title), true);
    private void D(string field, string title) => EditorGUILayout.PropertyField(dialogueData.FindProperty(field), new GUIContent(title), true);
    private void DrawQuest()
    {
        EditorGUILayout.HelpBox("Все цели выполняются совместно. Выберите условие из списка у каждой цели. Существующие ID связаны с сохранениями.", MessageType.Info);
        Q("id", "Постоянный ID"); Q("title", "Заголовок"); Q("inProgressStatus", "Краткий текст / статус"); Q("description", "Полное описание (необязательно)");
        GUILayout.Space(8); Q("requirements", "Цели задания");
        Q("hintsOnAccept", "Подсказки при принятии");
    }
    private void DrawRewards()
    {
        Q("resourceRewards", "Ресурсы в награду"); Q("unlockRewards", "Открываемые здания и контент"); Q("unlockRewardsOnCompletion", "Открыть сразу при выполнении");
        GUILayout.Space(8); Q("deadlineDays", "Дней до срока (0 – без срока)"); Q("consumeRequirementsOnClaim", "Забрать ресурсы при сдаче");
        Q("penaltyResource", "Ресурс штрафа"); Q("penaltyAmount", "Размер штрафа"); Q("confiscateResourcesOnFailure", "Конфискация при провале"); Q("protectedResources", "Защищённые от конфискации");
        GUILayout.Space(8); Q("parallelQuest", "Параллельное задание"); Q("opportunisticTutorial", "Контекстный урок вне очереди"); Q("allowOverPopups", "Показывать поверх попапов (исключение)");
    }
    private void DrawDialogue()
    {
        var choices = dialogues.Where(d => d.quest == selected).ToList();
        if (choices.Count > 0)
        {
            int index = Mathf.Max(0, choices.IndexOf(conversation));
            int next = EditorGUILayout.Popup("Диалог выдачи", index, choices.Select(d => d.name).ToArray());
            if (conversation != choices[next]) { conversation = choices[next]; dialogueData = new SerializedObject(conversation); }
        }
        if (conversation == null)
        {
            EditorGUILayout.HelpBox("У задания нет диалога выдачи. Создайте его, настройте условия и включите в цепочку.", MessageType.Info);
            if (GUILayout.Button("Создать диалог выдачи"))
            {
                string path = EditorUtility.SaveFilePanelInProject("Диалог задания", selected.name + " Dialogue", "prefab", "Выберите место для диалога", "Assets/Prefabs/Quests");
                if (!string.IsNullOrEmpty(path)) { conversation = QuestAuthoringService.CreateDialogue(selected, path); RefreshAssets(); }
            }
            return;
        }
        dialogueData ??= new SerializedObject(conversation); dialogueData.Update();
        D("id", "Постоянный ID диалога"); D("speakerName", "Персонаж"); D("portrait", "Портрет"); D("lines", "Реплики по порядку");
        GUILayout.Space(8); EditorGUILayout.LabelField("Когда выдавать", EditorStyles.boldLabel);
        D("prerequisite", "Предыдущее задание"); D("prerequisiteAccepted", "Достаточно принятия предыдущего"); D("prerequisiteNextDay", "Дождаться следующего дня после награды"); D("continueChainSameDay", "Разрешить продолжение в тот же день");
        QuestAuthoringConditions.DrawBuilding(dialogueData.FindProperty("requiredBuilding"), "После постройки здания");
        QuestAuthoringConditions.DrawBuilding(dialogueData.FindProperty("requiredBuildingAfterNight"), "После ночи со зданием");
        D("minimumReturnedExpeditions", "Минимум возвращений из вылазки"); D("requiredEnemyKillsId", "ID врага для счётчика убийств"); D("requiredEnemyKills", "Нужно убить врагов"); D("onlyBeforeEnhancing", "Пока не усилено оружие"); D("allowOverPopups", "Диалог поверх попапов (исключение)");
        dialogueData.ApplyModifiedProperties();
        bool registered = QuestAuthoringService.Registered(selected, conversation);
        EditorGUILayout.HelpBox(registered ? "Задание подключено к каталогу и диалогам игры." : "Задание пока не подключено к игре. Подключение добавляет ссылки, но не выдаёт его в текущем сохранении.", registered ? MessageType.Info : MessageType.Warning);
        using (new EditorGUI.DisabledScope(registered || QuestAuthoringService.Validate(selected, conversation).Count > 0))
            if (GUILayout.Button("Включить в цепочку игры", GUILayout.Height(30))) QuestAuthoringService.Register(selected, conversation);
    }
    private string Translated(string source)
    {
        var table = AssetDatabase.LoadAssetAtPath<GameFoundation.Localization.LocalizationTable>("Assets/Resources/Localization/Base Localization.asset");
        int ru = table.languages.IndexOf("ru"), language = table.languages.IndexOf(previewLanguage);
        var entry = table.entries.FirstOrDefault(e => e.values.Count > ru && e.values[ru] == source);
        return entry != null && language >= 0 && entry.values.Count > language && !string.IsNullOrEmpty(entry.values[language]) ? entry.values[language] : source;
    }
    private void DrawPreview()
    {
        string[] languages = {"ru", "en", "fr", "zh-Hans", "it", "de", "es-ES", "pt-BR"};
        previewLanguage = languages[EditorGUILayout.Popup("Язык предпросмотра", Mathf.Max(0, Array.IndexOf(languages, previewLanguage)), languages)];
        EditorGUILayout.HelpBox("Это предпросмотр содержимого, не точная игровая вёрстка. Непереведённый текст показан на русском. Изменение языка здесь не меняет настройки игры.", MessageType.Info);
        using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
        {
            GUILayout.Label(Translated(selected.title), EditorStyles.boldLabel);
            foreach (var goal in selected.requirements)
                if (goal != null) GUILayout.Label(QuestAuthoringConditions.Text(goal) + "  0 / " + goal.amount, EditorStyles.wordWrappedLabel);
            if (!string.IsNullOrEmpty(selected.inProgressStatus)) GUILayout.Label(Translated(selected.inProgressStatus), EditorStyles.wordWrappedLabel);
            if (!string.IsNullOrEmpty(selected.description)) GUILayout.Label(Translated(selected.description), EditorStyles.wordWrappedLabel);
        }
        if (conversation != null)
        {
            GUILayout.Label(Translated(conversation.speakerName), EditorStyles.boldLabel);
            foreach (string line in conversation.lines ?? Array.Empty<string>()) GUILayout.Label(Translated(line), EditorStyles.helpBox);
        }
        GUILayout.Label("Награда", EditorStyles.boldLabel);
        foreach (var reward in selected.resourceRewards.Where(r => r?.resource != null))
            GUILayout.Label(new GUIContent("+" + reward.amount + "  " + reward.resource.resourceName, reward.resource.resourceIcon?.texture), GUILayout.Height(28));
        if (GUILayout.Button("Найти таблицу локализации")) Selection.activeObject = AssetDatabase.LoadAssetAtPath<UnityEngine.Object>("Assets/Resources/Localization/Base Localization.asset");
    }
    private void Create(bool duplicate)
    {
        string path = EditorUtility.SaveFilePanelInProject("Новое задание", duplicate && selected != null ? selected.name + " Copy" : "New Quest", "asset", "Сохранить задание", "Assets/Resources/Quests");
        if (string.IsNullOrEmpty(path)) return;
        var created = QuestAuthoringService.Create(path, duplicate ? selected : null); RefreshAssets(); Select(created);
    }
    private void Save()
    {
        questData?.ApplyModifiedProperties(); dialogueData?.ApplyModifiedProperties(); AssetDatabase.SaveAssetIfDirty(selected);
        if (conversation != null) PrefabUtility.SavePrefabAsset(conversation.transform.root.gameObject);
        ShowNotification(new GUIContent("Сохранено"));
    }
}

[CustomEditor(typeof(QuestDefinition)), CanEditMultipleObjects]
public sealed class QuestBuilderInspector : Editor
{
    public override void OnInspectorGUI()
    {
        if (targets.Length == 1 && GUILayout.Button("Открыть в конструкторе квестов", GUILayout.Height(28))) QuestBuilderWindow.Open((QuestDefinition)target);
        DrawDefaultInspector();
    }
}
#endif
