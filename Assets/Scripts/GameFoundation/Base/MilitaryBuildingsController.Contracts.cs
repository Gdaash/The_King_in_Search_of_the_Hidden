using System;
using System.Linq;
using GameFoundation.Localization;
using GameFoundation.MetaProgression;
using GameFoundation.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GameFoundation.Base
{
    public sealed partial class MilitaryBuildingsController
    {
        private GameObject fieldContractWindow;
        private Action returnToRecon;
        private Action closeFieldContracts;
        private RectTransform fieldContractPanel;
        private RectTransform contracts, contractCards;
        private Text contractsTitle, contractsLockText, takeContractLabel, claimContractLabel;
        private Image contractsShade;
        private Button takeContract, claimContract;
        private readonly Button[] contractButtons = new Button[6];
        private readonly PopupChoiceRowStyle[] contractStyles = new PopupChoiceRowStyle[6];
        private readonly Image[] acceptedFrames = new Image[6];
        private readonly Text[] contractTitles = new Text[6];
        private readonly ExpeditionRewardStrip[] contractRewards = new ExpeditionRewardStrip[6];
        private ExpeditionRewardStrip claimRewards;
        private int inspectedContract = -1;

        internal bool OpenReconContracts(Action onClosed)
        {
            var portal=FindFirstObjectByType<PortalPopupView>();
            if(pages==null || portal==null || !Reconnaissance.ContractsUnlocked || fieldContractWindow!=null)return false;
            if(district==null)CreateDistrict();
            var overlay=FieldControls.Rect(portal.transform,"Scout contracts",0,0,0,0);
            overlay.anchorMin=Vector2.zero;
            overlay.anchorMax=Vector2.one;
            var shade=overlay.gameObject.AddComponent<Image>();
            shade.color=new Color(0,0,0,.65f);
            var home=contracts.parent;
            var original=contracts.anchoredPosition;
            var originalSize = contracts.sizeDelta;
            bool closing = false;
            void CloseContracts()
            {
                if (closing) return;
                closing = true;
                PopupMotion.Hide(overlay.gameObject,()=>{
                    contracts.SetParent(home,false);
                    contracts.anchoredPosition=original;
                    contracts.sizeDelta=originalSize;
                    closeFieldContracts=null;
                    fieldContractPanel=null;
                    contracts.gameObject.SetActive(false);
                    fieldContractWindow=null;
                    Destroy(overlay.gameObject);
                    onClosed?.Invoke();
                });
            }
            var window=FieldControls.Dialog(overlay,GameText.Get("Задания на вылазку"),1136,560,CloseContracts);
            closeFieldContracts=CloseContracts;
            fieldContractPanel=window;
            contracts.SetParent(window,false);
            contracts.anchoredPosition=Vector2.zero;
            fieldContractWindow=overlay.gameObject;
            inspectedContract=ExpeditionContracts.SelectedIndex;
            RefreshContracts();
            var close=window.Find("Close").GetComponent<Button>();
            close.transform.SetAsLastSibling();
            close.image.color=Color.white;
            PopupMotion.Show(overlay.gameObject,window,shade);
            EventSystem.current?.SetSelectedGameObject((ExpeditionContracts.Locked?close:
                contractButtons[Mathf.Max(0,inspectedContract)]).gameObject);
            return true;
        }

        private void CreateContracts(RectTransform details, Text template)
        {
            contracts = Rect(details, "Expedition contracts", new Vector2(1060, 555), new Vector2(0, -30));
            contractsTitle = Label(contracts, template, "Contracts title", new Vector2(1040, 36),
                new Vector2(0, 258), 24, TextAnchor.MiddleLeft);
            contractCards = Rect(contracts, "Contract cards", new Vector2(1060, 414), new Vector2(0, 48));
            for (int i = 0; i < contractButtons.Length; i++)
            {
                int index = i;
                var card = Rect(contractCards, $"Contract {i + 1}", new Vector2(516, 130),
                    new Vector2(i % 2 == 0 ? -267 : 267, 142 - i / 2 * 142));
                var surface = card.gameObject.AddComponent<Image>();
                var button = card.gameObject.AddComponent<Button>();
                button.targetGraphic = surface;
                contractButtons[i] = button;
                contractStyles[i] = new PopupChoiceRowStyle(button, surface);
                var accepted = Rect(card, "Accepted frame", new Vector2(506, 120), Vector2.zero).gameObject.AddComponent<Image>();
                accepted.sprite = Resources.Load<Sprite>("UI/Popup Choice Frame Selected");
                accepted.type = Image.Type.Sliced;
                accepted.fillCenter = false;
                accepted.color = new Color(.52f, 1f, .54f);
                accepted.raycastTarget = false;
                acceptedFrames[i] = accepted;
                contractTitles[i] = Label(card, template, "Condition", new Vector2(476, 60), new Vector2(0, 23), 22, TextAnchor.MiddleLeft);
                contractRewards[i] = new ExpeditionRewardStrip(Rect(card, "Rewards", new Vector2(300, 46), new Vector2(-88, -27)), template);
                button.onClick.AddListener(() => { inspectedContract = index; RefreshContracts(); });
            }
            contractsShade = Rect(contractCards, "Contracts locked", new Vector2(1060, 414), Vector2.zero).gameObject.AddComponent<Image>();
            contractsShade.color = new Color(0, 0, 0, .78f);
            contractsLockText = Label(contractsShade.transform, template, "Lock message", new Vector2(1000, 72), Vector2.zero, 28, TextAnchor.MiddleCenter);
            takeContract = ContractAction(template, "Accept contract", new Vector2(0, -190), out takeContractLabel);
            takeContract.onClick.AddListener(() =>
            {
                if (!ExpeditionContracts.Select(inspectedContract)) return;
                if (closeFieldContracts != null) closeFieldContracts();
                else RefreshContracts();
            });
            claimContract = ContractAction(template, "Claim contract", new Vector2(270, -253), out claimContractLabel);
            claimContract.onClick.AddListener(() => { ExpeditionContracts.Claim(); RefreshContracts(); });
            claimRewards = new ExpeditionRewardStrip(Rect(contracts, "Pending reward", new Vector2(300, 46), new Vector2(-128, -253)), template);
        }

        private Button ContractAction(Text template, string name, Vector2 position, out Text label)
        {
            var rect = Rect(contracts, name, new Vector2(440, 52), position);
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = Resources.Load<ButtonVisualTheme>("UI/ButtonVisualTheme").textButtonSprite;
            image.type = Image.Type.Sliced;
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            rect.gameObject.AddComponent<UnifiedButtonFeedback>();
            label = Label(rect, template, "Caption", new Vector2(414, 48), Vector2.zero, 24, TextAnchor.MiddleCenter);
            return button;
        }

        private void RefreshContracts()
        {
            bool visible = (fieldContractWindow!=null || selected == ReconTab) && Reconnaissance.ContractsUnlocked;
            contracts.gameObject.SetActive(visible);
            if (!visible) return;
            var offers = ExpeditionContracts.Offers;
            int accepted = ExpeditionContracts.SelectedIndex;
            bool locked = ExpeditionContracts.Locked;
            contractsTitle.gameObject.SetActive(fieldContractWindow == null);
            contractsTitle.text = GameText.Get("Задания на вылазку");
            contractsLockText.text = GameText.Get("Новое задание можно взять завтра");
            contractsShade.gameObject.SetActive(locked);
            for (int i = 0; i < contractButtons.Length; i++)
            {
                var offer = offers[i];
                var location = DayCycleService.GetPortalLocations().FirstOrDefault(l => l.LocationId == offer.location);
                contractButtons[i].interactable = !locked;
                contractStyles[i].SetSelected(i == inspectedContract);
                acceptedFrames[i].enabled = i == accepted;
                string prefix = i == accepted ? GameText.Get("Взято") + " · " : "";
                string place = location == null ? "" : PortalProgression.Name(location) + " · ";
                contractTitles[i].text = prefix + place + offer.Description;
                contractRewards[i].Show(offer);
            }
            takeContract.gameObject.SetActive(!locked);
            takeContractLabel.text = GameText.Get("Взять");
            takeContract.interactable = inspectedContract >= 0 && inspectedContract != accepted;
            var reward = ExpeditionContracts.PendingReward;
            claimContract.gameObject.SetActive(reward != null);
            claimContractLabel.text = GameText.Get("Забрать награду");
            claimRewards.Show(reward);
            if (fieldContractPanel == null) return;
            const float header = 84, padding = 24, gap = 14, actionHeight = 52;
            float cardHeight = contractCards.rect.height;
            float height = header + cardHeight + (!locked ? gap + actionHeight : 0) + (reward != null ? gap + actionHeight : 0) + padding;
            fieldContractPanel.sizeDelta = new Vector2(fieldContractPanel.sizeDelta.x, height);
            contracts.sizeDelta = new Vector2(1060, height);
            contractCards.anchoredPosition = new Vector2(0, height * .5f - header - cardHeight * .5f);
            float actionY = height * .5f - header - cardHeight - gap - actionHeight * .5f;
            ((RectTransform)takeContract.transform).anchoredPosition = new Vector2(0, actionY);
            float claimY = locked ? actionY : actionY - gap - actionHeight;
            ((RectTransform)claimContract.transform).anchoredPosition = new Vector2(210, claimY);
            claimRewards.SetPosition(new Vector2(-160, claimY));
            fieldContractPanel.GetComponent<CanvasWindowFit>().Fit();
            var close = fieldContractPanel.Find("Close").GetComponent<Button>();
            FieldControls.ConfineNavigation(contractButtons.Concat(new[] { takeContract, claimContract, close }));
        }
    }

    internal sealed class ExpeditionRewardStrip
    {
        private readonly RectTransform root;
        private readonly Image[] icons = new Image[3];
        private readonly Text[] amounts = new Text[3];

        public ExpeditionRewardStrip(RectTransform root, Text template)
        {
            this.root = root;
            for (int i = 0; i < icons.Length; i++)
            {
                var icon = new GameObject("Reward icon", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                icon.transform.SetParent(root, false);
                icon.rectTransform.anchorMin = icon.rectTransform.anchorMax = new Vector2(0, .5f);
                icon.rectTransform.anchoredPosition = new Vector2(24 + 98 * i, 0);
                icon.raycastTarget = false;
                icons[i] = icon;
                var text = new GameObject("Reward amount", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
                text.transform.SetParent(root, false);
                text.font = template.font;
                text.color = template.color;
                text.fontStyle = template.fontStyle;
                text.rectTransform.anchorMin = text.rectTransform.anchorMax = new Vector2(0, .5f);
                text.rectTransform.sizeDelta = new Vector2(50, 40);
                text.rectTransform.anchoredPosition = new Vector2(72 + 98 * i, 0);
                text.alignment = TextAnchor.MiddleLeft;
                text.fontSize = 22;
                text.raycastTarget = false;
                amounts[i] = text;
            }
        }

        internal void SetPosition(Vector2 position) => root.anchoredPosition = position;

        public void Show(ExpeditionContracts.Offer offer)
        {
            root.gameObject.SetActive(offer != null);
            if (offer == null) return;
            int index = 0;
            foreach (var reward in offer.Rewards())
            {
                ResourceIconSizing.Apply(icons[index], reward.icon);
                amounts[index].text = "+" + reward.amount;
                icons[index].gameObject.SetActive(true);
                amounts[index].gameObject.SetActive(true);
                index++;
            }
            for (; index < icons.Length; index++)
            {
                icons[index].gameObject.SetActive(false);
                amounts[index].gameObject.SetActive(false);
            }
        }
    }
}
