using GameFoundation.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GameFoundation.InputSupport
{
    // Explicitly attached to mouse-control artwork, never to resource icons.
    [RequireComponent(typeof(Image))]
    public sealed class AdaptiveInputIcon : MonoBehaviour
    {
        public ControllerAction action;
        private Image image;
        private Sprite mouseSprite;
        private Image.Type mouseType;
        private Vector2 mouseSize;
        private float mousePPU;
        private TMP_Text caption;
        private string scheme;
        private void Awake()
        {
            image = GetComponent<Image>(); mouseSprite=image.sprite; mouseType=image.type;
            mouseSize=image.rectTransform.sizeDelta; mousePPU=image.pixelsPerUnitMultiplier;
            caption=new GameObject("Controller key",typeof(RectTransform),typeof(TextMeshProUGUI)).GetComponent<TMP_Text>();
            caption.transform.SetParent(transform,false); caption.font=Resources.Load<TMP_FontAsset>("Fonts/Pixellari Reading UI");
            caption.fontSize=24; caption.alignment=TextAlignmentOptions.Center; caption.raycastTarget=false;
            caption.rectTransform.anchorMin=Vector2.zero; caption.rectTransform.anchorMax=Vector2.one;
            caption.rectTransform.offsetMin=caption.rectTransform.offsetMax=Vector2.zero;
        }
        private void LateUpdate()
        {
            if(scheme==ControllerGlyphs.Scheme)return; scheme=ControllerGlyphs.Scheme;
            bool pad=ControllerInput.Active; caption.gameObject.SetActive(pad);
            image.sprite=pad?Resources.Load<ButtonVisualTheme>("UI/ButtonVisualTheme").textButtonSprite:mouseSprite;
            image.type=pad?Image.Type.Sliced:mouseType;
            image.pixelsPerUnitMultiplier=pad?image.canvas.referencePixelsPerUnit/(image.sprite.pixelsPerUnit*2):mousePPU;
            if(pad)caption.text=ControllerBindings.Label(action);
            var size=pad?new Vector2(Mathf.Max(48,caption.GetPreferredValues().x+20),44):mouseSize;
            image.rectTransform.sizeDelta=size;
            if(TryGetComponent<LayoutElement>(out var layout)){layout.preferredWidth=size.x;layout.preferredHeight=size.y;}
        }
    }
}
