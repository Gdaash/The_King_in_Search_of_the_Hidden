using System;
using System.Collections.Generic;
using System.Linq;
using GameFoundation.Combat;
using GameFoundation.MetaProgression;
using GameFoundation.Localization;
using GameFoundation.UI;
using GameFoundation.Quests;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GameFoundation.Base
{
    public sealed class BarracksEquipmentView : MonoBehaviour
    {
        EquipmentItem weapon, armor, draft;
        Button personButton, weaponButton, armorButton, arm;
        enum Picker { Person, Weapon, Armor }
        Picker picker;
        MilitaryProfile person;
        int draftPerson;
        readonly List<(MilitaryProfile profile, int count)> people = new();
        readonly List<(MilitaryProfile profile, int count)> personChoices = new();
        RectTransform modal, window;
        int page;
        int PageSize => cells.Length;
        readonly List<EquipmentItem> choices = new();
        Button[] cells;
        PopupChoiceRowStyle[] personFrames;
        static string T(string ru) => GameText.Get(ru);
        static string Grade(EquipmentItem item) => PortalArsenalPopup.T("ring.quality."+item.quality, new[]{"Серое","Зелёное","Синее","Фиолетовое","Легендарное"}[item.quality]);
        static TMP_Text TextAt(Transform parent,string path) => parent.Find(path).GetComponent<TMP_Text>();
        static void Caption(Button button,string text) => button.GetComponentInChildren<TMP_Text>(true).text=text;
        static bool Guided => RequiredTutorialProgress.NeedsRecruitment;
        void Awake()
        {
            personButton=FieldControls.Bind(transform,"HumanSelect",()=>Open(Picker.Person));
            weaponButton=FieldControls.Bind(transform,"WeaponSelect",()=>Open(Picker.Weapon));
            armorButton=FieldControls.Bind(transform,"ArmorSelect",()=>Open(Picker.Armor));
            arm=FieldControls.Bind(transform,"Arm",Arm);
            QuestTutorialArrow.Attach(weaponButton,()=>Guided && modal==null && weapon==null,true);
            QuestTutorialArrow.Attach(arm,()=>Guided && modal==null && weapon?.type=="Spear" && arm.IsInteractable(),true);
        }
        void OnEnable()
        {
            GlobalResourceManager.OnResourceChanged+=Changed;
            Refresh();
        }
        void OnDisable()
        {
            GlobalResourceManager.OnResourceChanged-=Changed;
            if(modal!=null)Destroy(modal.gameObject);
            modal=null;
        }
        void Changed(ResourceType resource,int count)=>Refresh();
        static void Icon(Transform root,string path,ResourceType resource)
        {
            var icon=root.Find(path).GetComponent<Image>();
            icon.enabled=resource!=null;
            if(resource!=null) ResourceIconSizing.Apply(icon,resource.resourceIcon);
        }
        void FindPeople()
        {
            people.Clear();
            var stock = GlobalResourceManager.Instance;
            int residents = CraftProduction.FreeResidents(ResourceCatalog.Find("Human"));
            var trained = MilitaryExperienceService.TrainedResidents().Take(residents).ToList();
            int ordinary = residents - trained.Count;
            if (ordinary > 0) people.Add((null, ordinary));
            foreach (var group in trained.GroupBy(p => p.experience))
            {
                if (ordinary > 0 && group.Key == 0) people[0] = (null, ordinary + group.Count());
                else people.Add((group.FirstOrDefault(p => p == person) ?? group.First(), group.Count()));
            }
            foreach (var unit in ResourceCatalog.All.Where(BuildingUpgradeService.IsGarrisonUnit))
                foreach (var soldier in MilitaryExperienceService.GetStored(unit, stock.GetResourceAmount(unit)))
                    people.Add((soldier, 1));
        }

        void SelectPerson(MilitaryProfile selected)
        {
            person = selected;
            weapon = EquipmentStock.Worn(person, false);
            armor = EquipmentStock.Worn(person, true);
        }

        static string PersonName(MilitaryProfile selected, int count = 1)
        {
            if (!EquipmentStock.Armed(selected)) return count == 1 ? T("Житель") : T("Жители") + " ×" + count;
            var definition = Resources.Load<UnitDescriptionDefinition>("UI/Unit Details/" + selected.type + " Description");
            return definition != null ? definition.Title : ResourceCatalog.Find(selected.type).DisplayName;
        }

        static string Experience(MilitaryProfile selected)
        {
            int rank = MilitaryExperienceService.Stars(selected);
            string level = GameText.Format("Уровень {0}", MilitaryExperienceService.DisplayLevel(rank));
            string xp = GameText.Format("Опыт: {0}", selected?.experience ?? 0);
            return (MilitaryExperienceService.IsVeteran(rank) ? T("Ветеран") + "\n" : "") + level + "\n" + xp;
        }

        public void Refresh()
        {
            if(arm==null || GlobalResourceManager.Instance==null)return;
            FindPeople();
            if (!people.Any(entry => entry.profile == person)) SelectPerson(people.FirstOrDefault().profile);
            if (weapon != null && weapon.id != EquipmentStock.Worn(person, false)?.id && !EquipmentStock.Owns(weapon)) weapon = null;
            if (armor != null && armor.id != EquipmentStock.Worn(person, true)?.id && !EquipmentStock.Owns(armor)) armor = null;
            Icon(transform, "Human/Icon", people.Count > 0 ? ResourceCatalog.Find(person?.type ?? "Human") : null);
            Icon(transform,"Weapon/Icon",weapon!=null?ResourceCatalog.Find(weapon.type):null);
            Icon(transform,"Armor/Icon",armor!=null?ResourceCatalog.Find(armor.type):null);
            TextAt(transform,"HumanLabel").text = PersonName(person) + (person != null ? "\n" + Experience(person) : "");
            personButton.gameObject.SetActive(people.Count > 1 || person != null);
            Caption(personButton, T("Выбрать"));
            TextAt(transform,"WeaponLabel").text=weapon==null?T("Оружие"):Name(weapon);
            TextAt(transform,"ArmorLabel").text=armor==null?T("Броня"):Name(armor);
            Caption(weaponButton,T(weapon==null?"Выбрать":"Сменить"));
            Caption(armorButton,T(armor==null?"Выбрать":"Сменить"));
            Caption(arm,T(EquipmentStock.Armed(person) ? "Сменить экипировку" : "Вооружить"));
            TextAt(transform,"Stats/Title").text=T("Характеристики");
            TextAt(transform,"Stats/Values").text=Description(weapon,armor,true,person);
            arm.interactable=EquipmentStock.CanEquip(weapon,armor,person);
        }
        static string Name(EquipmentItem item)=>ResourceCatalog.Find(item.type).DisplayName+" · "+Grade(item);
        static string Description(EquipmentItem w, EquipmentItem a,bool total, MilitaryProfile selected = null)
        {
            if(w==null && a==null)return "";
            var profile=new MilitaryProfile{weaponItem=w,armorItem=a};
            float rankBonus = total ? MilitaryExperienceService.StatMultiplier(selected == null ? RecruitTraining.Level("barracks") : MilitaryExperienceService.Stars(selected)) : 1f;
            var lines=new List<string>();
            void Line(string key,float value,string suffix="")=>lines.Add(T(key)+"   "+value.ToString("0.##")+suffix);
            if(w!=null)
            {
                string role=EquipmentItem.Unit(w.type);
                var definition=Resources.Load<UnitDescriptionDefinition>("UI/Unit Details/"+role+" Description");
                var combat=definition?.unitPrefab?.GetComponent<Combatant>();
                if(combat!=null)
                {
                    lines.Add(total ? definition.Title : definition.Description);
                    Line("Урон",combat.DamageFor(profile) * rankBonus);
                    Line("Интервал",combat.IntervalFor(profile) / rankBonus,UnitDescriptionText.Get("unit.details.seconds", " с"));
                    Line("Дальность",combat.RangeBeforeLevel * rankBonus);
                    if(w.push>1)Line("Отталкивание",(w.push-1)*100,"%");
                    if(total){Line("Здоровье",combat.HealthFor(profile) * rankBonus);Line("Защита",combat.ArmorFor(profile,1));Line("Скорость",combat.SpeedFor(profile));}
                }
            }
            if(a!=null && (w==null || !total))
            {
                float armorHealth = Combatant.ArmorHealthBonus(a);
                float health = total ? (Combatant.UnarmoredHealth + armorHealth) * rankBonus : armorHealth;
                Line("Здоровье", health * Combatant.WarriorHealthAndDamageMultiplier);
                Line("Защита",a.armor);
                Line("Скорость",(a.speed-1)*100,"%");
            }
            return string.Join("\n",lines);
        }
        void Arm()
        {
            if(!TutorialInputGate.Allows(arm) || !EquipmentStock.Equip(weapon, armor, person))return;
            SelectPerson(null);
            Refresh();
        }
        void Open(Picker kind)
        {
            if (modal != null) return;
            picker = kind;
            bool wantArmor = kind == Picker.Armor;
            draft = wantArmor ? armor : weapon;
            var canvas = GetComponentInParent<Canvas>().rootCanvas;
            modal = FieldControls.Rect(canvas.transform, "Barracks inventory", 0, 0, 0, 0);
            modal.anchorMin = Vector2.zero;
            modal.anchorMax = Vector2.one;
            modal.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, .72f);
            string title = kind == Picker.Person ? "Жители и воины" : wantArmor ? "Броня" : "Оружие";
            window = FieldControls.Dialog(modal, T(title), 1100, 618, Close);
            var body = FieldControls.Panel(window, "Equipment Inventory");
            bool pickingPerson = kind == Picker.Person;
            var itemGrid = body.Find("Grid");
            var personGrid = body.Find("People Grid");
            itemGrid.gameObject.SetActive(!pickingPerson);
            personGrid.gameObject.SetActive(pickingPerson);
            cells = (pickingPerson ? personGrid : itemGrid).GetComponentsInChildren<Button>(true);
            personFrames = pickingPerson ? cells.Select(cell => new PopupChoiceRowStyle(cell, cell.image)).ToArray() : null;
            choices.Clear();
            personChoices.Clear();
            if (kind == Picker.Person)
            {
                personChoices.AddRange(people);
                draftPerson = personChoices.FindIndex(row => row.profile == person);
                page = Mathf.Max(0, draftPerson) / PageSize;
            }
            else
            {
                var current = EquipmentStock.Worn(person, wantArmor);
                if (current != null) choices.Add(current);
                foreach (var type in EquipmentItem.Types.Where(t => EquipmentItem.IsArmor(t) == wantArmor))
                    choices.AddRange(EquipmentStock.Items(ResourceCatalog.Find(type)));
                page = Mathf.Max(0, choices.FindIndex(item => item.id == draft?.id)) / PageSize;
            }
            for (int i = 0; i < cells.Length; i++)
            {
                int slot = i;
                cells[i].onClick.AddListener(() =>
                {
                    int index = page * PageSize + slot;
                    if (picker == Picker.Person) draftPerson = index;
                    else draft = choices[index];
                    DrawPicker();
                });
                if (kind == Picker.Weapon)
                    QuestTutorialArrow.Attach(cells[i], () => Guided && draft?.type != "Spear" &&
                        choices.FindIndex(item => item.type == "Spear") == page * PageSize + slot, true);
            }
            FieldControls.Bind(body, "Prev", () => { page--; DrawPicker(); });
            FieldControls.Bind(body, "Next", () => { page++; DrawPicker(); });
            FieldControls.Bind(body, "None", () => { draft = null; DrawPicker(); }, "Без брони").gameObject.SetActive(wantArmor);
            FieldControls.Bind(body, "Cancel", Close, "Отмена");
            var apply = FieldControls.Bind(body, "Apply", () =>
            {
                if (picker == Picker.Person)
                {
                    var selected = personChoices[draftPerson].profile;
                    if (EquipmentStock.Available(selected) && selected != person) SelectPerson(selected);
                }
                else if (wantArmor) armor = draft;
                else weapon = draft;
                Close();
                Refresh();
            }, "Выбрать");
            if (kind == Picker.Weapon) QuestTutorialArrow.Attach(apply, () => Guided && draft?.type == "Spear", true);
            DrawPicker();
            PopupMotion.Show(modal.gameObject, window, modal.GetComponent<Image>());
            var first = cells.FirstOrDefault(c => c.gameObject.activeSelf) ?? body.Find("Cancel").GetComponent<Button>();
            EventSystem.current?.SetSelectedGameObject(first.gameObject);
        }

        string PersonInfo()
        {
            if (draftPerson < 0 || draftPerson >= personChoices.Count) return "";
            var (selected, count) = personChoices[draftPerson];
            string info = PersonName(selected, count) + "\n" + Experience(selected);
            if (EquipmentStock.Armed(selected))
            {
                var worn = EquipmentStock.Worn(selected, false);
                var protection = EquipmentStock.Worn(selected, true);
                if (worn != null) info += "\n\n" + Name(worn);
                info += "\n" + (protection == null ? T("Без брони") : Name(protection));
            }
            return info;
        }

        void DrawPicker()
        {
            var body = cells[0].transform.parent.parent;
            bool persons = picker == Picker.Person;
            int count = persons ? personChoices.Count : choices.Count;
            for (int i = 0; i < cells.Length; i++)
            {
                int index = page * PageSize + i;
                var cell = cells[i];
                cell.gameObject.SetActive(index < count);
                if (index >= count) continue;
                if (persons)
                {
                    var entry = personChoices[index];
                    Icon(cell.transform, "Icon", ResourceCatalog.Find(entry.profile?.type ?? "Human"));
                    cell.transform.Find("Rank").GetComponent<MilitaryStarsView>().SetStars(MilitaryExperienceService.Stars(entry.profile));
                    TextAt(cell.transform, "Count").text = entry.count > 1 ? "×" + entry.count : string.Empty;
                    personFrames[i].SetSelected(index == draftPerson);
                }
                else
                {
                    var item = choices[index];
                    Icon(cell.transform, "Icon", ResourceCatalog.Find(item.type));
                    cell.transform.Find("Quality").GetComponent<Image>().color = EquipmentItem.Colors[item.quality];
                    cell.image.color = item.id == draft?.id ? new Color(1, .82f, .42f) : Color.white;
                }
            }
            bool pickArmor = picker == Picker.Armor;
            TextAt(body,"Info").text = persons ? PersonInfo() : draft == null ? "" :
                Name(draft) + "\n\n" + Description(pickArmor ? null : draft, pickArmor ? draft : null, false);
            body.Find("Apply").GetComponent<Button>().interactable = persons ? draftPerson >= 0 : pickArmor || draft != null;
            body.Find("Prev").GetComponent<Button>().interactable = page > 0;
            body.Find("Next").GetComponent<Button>().interactable = (page + 1) * PageSize < count;
            TextAt(body,"Page").text = (page + 1) + " / " + Mathf.Max(1, Mathf.CeilToInt(count / (float)PageSize));
            FieldControls.ConfineNavigation(window.GetComponentsInChildren<Button>());
        }

        void Close()
        {
            if (modal == null) return;
            modal.gameObject.SetActive(false);
            Destroy(modal.gameObject);
            modal = null;
            var button = picker == Picker.Person ? personButton : picker == Picker.Armor ? armorButton : weaponButton;
            EventSystem.current?.SetSelectedGameObject(button.gameObject);
        }
    }
}
