using UnityEngine;
using UnityEngine.UI;
using TMPro;
using GameFoundation.UI;

namespace GameFoundation.InputSupport
{
    public sealed class ControllerGuide : MonoBehaviour
    {
        private GameObject panel;
        private TMP_Text label;
        private bool shown;
        private RectTransform windowRect;
        private void Start()
        {
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 32767;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280,800); scaler.matchWidthOrHeight = .5f;
            gameObject.AddComponent<GraphicRaycaster>();
            var theme = Resources.Load<ButtonVisualTheme>("UI/ButtonVisualTheme");
            panel = new GameObject("Controller help",typeof(RectTransform),typeof(Image));panel.transform.SetParent(transform,false);
            var dim = panel.GetComponent<Image>();dim.color = new Color(0,0,0,.75f);
            var rect = (RectTransform)panel.transform;rect.anchorMin=Vector2.zero;rect.anchorMax=Vector2.one;rect.offsetMin=rect.offsetMax=Vector2.zero;
            var window = new GameObject("Window",typeof(RectTransform),typeof(Image));window.transform.SetParent(rect,false);
            var frame=window.GetComponent<Image>();frame.sprite=theme!=null?theme.popupPanelSprite:null;frame.type=Image.Type.Sliced;
            if(frame.sprite!=null)frame.pixelsPerUnitMultiplier=canvas.referencePixelsPerUnit/(frame.sprite.pixelsPerUnit*2f);
            frame.color=Color.white;
            var wr=(RectTransform)window.transform;wr.sizeDelta=new Vector2(1100,760);window.AddComponent<CanvasWindowFit>();
            windowRect = wr;
            label=Label("Controls",wr,24);label.alignment=TextAlignmentOptions.MidlineLeft;label.rectTransform.anchorMin=Vector2.zero;label.rectTransform.anchorMax=Vector2.one;
            label.rectTransform.offsetMin=new Vector2(28,28);label.rectTransform.offsetMax=new Vector2(-28,-28);
            panel.SetActive(false);
        }
        private TMP_Text Label(string name,Transform parent,float size)
        {
            var text = new GameObject(name,typeof(RectTransform),typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
            text.transform.SetParent(parent,false);text.font=Resources.Load<TMP_FontAsset>("Fonts/Pixellari Reading UI");
            text.fontSize=size;text.alignment=TextAlignmentOptions.Center;text.color=new Color(.94f,.90f,.79f);text.raycastTarget=false;
            return text;
        }
        private void LateUpdate()
        {
            if(panel==null)return;
            bool requested = ControllerInput.Active&&ControllerInput.HelpVisible;
            if (requested != shown)
            {
                shown = requested;
                if (shown) { panel.SetActive(true); PopupMotion.Show(panel,windowRect,panel.GetComponent<Image>()); }
                else PopupMotion.Hide(panel);
            }
            if(panel.activeSelf)InlineKeycaps.SetText(label, ControllerHelp.Text);
        }
    }
}
