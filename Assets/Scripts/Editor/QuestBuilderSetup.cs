#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

public static class QuestBuilderSetup
{
    public static void Install()
    {
        if (QuestAuthoringConditions.Catalog != null) return;
        if (!AssetDatabase.IsValidFolder("Assets/Editor")) AssetDatabase.CreateFolder("Assets", "Editor");
        var catalog = ScriptableObject.CreateInstance<QuestConditionCatalog>();
        void Add(string title, string key, string help = "") => catalog.counters.Add(new QuestConditionCatalog.Counter {title = title, key = key, description = help});
        Add("Вылазки/Вернуться из вылазки", "foundation.expeditions.returned", "Общее число успешных возвращений через портал.");
        Add("Разведка/Доставить найденную разведкой руду", "foundation.quest.scouted_ore_delivered");
        Add("Башня/Создать первое кольцо снарядов", "foundation.quest.first_bolts_ring_created");
        foreach (var pair in new[]
        {
            ("hired", "Войска/Нанять первых копейщиков"), ("military_returned", "Войска/Вернуться после боевого урока с войсками"),
            ("crafted", "Ремесло/Изготовить предмет в обучении"), ("laboratory", "Лаборатория/Выполнить первый научный урок"),
            ("ring_rotated", "Башня/Повернуть кольцо в обучении"), ("ring_stats", "Башня/Открыть характеристики кольца"),
            ("ring_upgraded", "Башня/Улучшить сектор в обучении"), ("ring_assigned", "Башня/Назначить оружие в слот"),
            ("ring_complete", "Башня/Завершить урок кольца"), ("tower_returned", "Башня/Вернуться после боя с оружием башни")
        }) Add(pair.Item2, "foundation.tutorial.required." + pair.Item1, "Сохранённый этап обязательного обучения. Порог обычно равен 1; для найма – 2.");
        AssetDatabase.CreateAsset(catalog, QuestAuthoringConditions.CatalogPath); AssetDatabase.SaveAssetIfDirty(catalog); QuestAuthoringConditions.Invalidate();
    }
}
#endif
